using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Views;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.Background;
using Windows.Data.Xml.Dom;
using Windows.Storage;
using Windows.UI.Notifications;

namespace Amugram.Common
{
    public class Toast
    {
        private static readonly object BackgroundRegistrationGate = new object();
        private static Task _backgroundRegistrationTask;

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ToastNotification> IncomingCalls
            = new System.Collections.Concurrent.ConcurrentDictionary<string, ToastNotification>();
        internal static string LocalImageUri(string path, string localFolder)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(localFolder)) return string.Empty;
            try
            {
                var root = Path.GetFullPath(localFolder).TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
                var fullPath = Path.GetFullPath(path);
                if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return string.Empty;
                return "ms-appdata:///local/" + string.Join("/", fullPath.Substring(root.Length)
                    .Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
            }
            catch { return string.Empty; }
        }

        public static string GetPhotoUri(Telegram.Td.Api.File file)
        {
            if (file?.Local?.IsDownloadingCompleted != true || !System.IO.File.Exists(file.Local.Path)) return string.Empty;
            return LocalImageUri(file.Local.Path, ApplicationData.Current.LocalFolder.Path);
        }

        private static string EscapeXml(string value)
        {
            return new string((value ?? string.Empty).Where(c => !char.IsControl(c)).ToArray())
                .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;")
                .Replace("\"", "&quot;").Replace("'", "&apos;");
        }

        internal static string IncomingCallPayload(int session, int callId, string name, string picture, string incoming, string answer, string decline)
        {
            var arguments = "call_id=" + callId + "&amp;session=" + session;
            return "<toast scenario='incomingCall' duration='long' launch='action=openCall&amp;" + arguments + "'>"
                + "<visual><binding template='ToastGeneric'><text>" + EscapeXml(name) + "</text><text>" + EscapeXml(incoming) + "</text>"
                + (string.IsNullOrEmpty(picture) ? "" : "<image placement='appLogoOverride' hint-crop='circle' src='" + EscapeXml(picture) + "'/>")
                + "</binding></visual><actions><action activationType='foreground' content='" + EscapeXml(answer)
                + "' arguments='action=answerCall&amp;" + arguments + "'/><action activationType='background' content='" + EscapeXml(decline)
                + "' arguments='action=declineCall&amp;" + arguments + "'/></actions>"
                + "<audio src='ms-winsoundevent:Notification.Looping.Call' loop='true'/></toast>";
        }

        public static void ShowIncomingCall(int session, Call call, User user)
        {
            var xml = new XmlDocument();
            var name = TLContainer.Current.Passcode.IsLockscreenRequired ? Strings.Resources.AppName : user?.GetFullName() ?? Strings.Resources.AppName;
            var picture = TLContainer.Current.Passcode.IsLockscreenRequired ? string.Empty : GetPhotoUri(user?.ProfilePhoto?.Small);
            xml.LoadXml(IncomingCallPayload(session, call.Id, name, picture, Strings.Resources.VoipIncoming,
                Strings.Resources.VoipAnswerCall, Strings.Resources.VoipDeclineCall));
            var notification = new ToastNotification(xml)
            {
                Tag = "call" + call.Id,
                Group = "calls" + session,
                ExpirationTime = DateTimeOffset.Now.AddMinutes(2)
            };
            var key = session + ":" + call.Id;
            IncomingCalls[key] = notification;
            try { ToastNotificationManager.CreateToastNotifier("App").Show(notification); }
            catch
            {
                IncomingCalls.TryRemove(key, out _);
                throw;
            }
        }

        public static void RemoveIncomingCall(int session, int callId)
        {
            try
            {
                if (IncomingCalls.TryRemove(session + ":" + callId, out var notification))
                    ToastNotificationManager.CreateToastNotifier("App").Hide(notification);
            }
            finally { ToastNotificationManager.History.Remove("call" + callId, "calls" + session, "App"); }
        }

        public static Task RegisterBackgroundTasks()
        {
            return CoalesceBackgroundRegistration(RegisterBackgroundTasksCore);
        }

        internal static Task CoalesceBackgroundRegistration(Func<Task> register)
        {
            lock (BackgroundRegistrationGate)
            {
                if (_backgroundRegistrationTask != null && !_backgroundRegistrationTask.IsCompleted)
                {
                    return _backgroundRegistrationTask;
                }

                _backgroundRegistrationTask = RunBackgroundRegistrationAsync(register);
                return _backgroundRegistrationTask;
            }
        }

        private static async Task RunBackgroundRegistrationAsync(Func<Task> register)
        {
            // Registration performs synchronous WinRT enumeration and unregister calls.
            // Windows 10 permits RequestAccessAsync off the UI thread.
            try { await Task.Run(register).ConfigureAwait(false); }
            finally
            {
                lock (BackgroundRegistrationGate) _backgroundRegistrationTask = null;
            }
        }

        private static async Task RegisterBackgroundTasksCore()
        {
            StartupDiagnostics.Trace("push.backgroundRegistration.begin");
            try
            {
                //BackgroundExecutionManager.RemoveAccess();

                foreach (var t in BackgroundTaskRegistration.AllTasks.Values
                    .Where(x => x.Name == "NotificationTask" || x.Name == "NewNotificationTask"
                        || x.Name.StartsWith("AmugramSync", StringComparison.Ordinal))
                    .ToArray())
                {
                    t.Unregister(false);
                }

                var access = await BackgroundExecutionManager.RequestAccessAsync();
                StartupDiagnostics.Trace("push.backgroundRegistration.access=" + access);
                if (access == BackgroundAccessStatus.DeniedByUser || access == BackgroundAccessStatus.DeniedBySystemPolicy)
                {
                    return;
                }

                Register("InProcessNotificationTask", null, () => new PushNotificationTrigger());
                //Register("NewNotificationTask2", null, () => new PushNotificationTrigger());
                Register("NewInteractiveTask", null, () => new ToastNotificationActionTrigger());
                var pushRegistered = BackgroundTaskRegistration.AllTasks.Values.Any(x => x.Name == "InProcessNotificationTask");
                StartupDiagnostics.Trace("push.backgroundRegistration.legacySyncTasksRemoved=true");
                StartupDiagnostics.Trace("push.backgroundRegistration.pushTask=" + (pushRegistered ? "registered" : "missing"));
                //BackgroundTaskManager.Register("InteractiveTask", "Amugram.Tasks.InteractiveTask", new ToastNotificationActionTrigger());
            }
            catch (Exception error)
            {
                StartupDiagnostics.Trace("push.backgroundRegistration.error=" + error.GetType().Name + ":" + error.Message);
            }
        }

        private static bool Register(string name, string entryPoint, Func<IBackgroundTrigger> trigger, Action onCompleted = null)
        {
            //var access = await BackgroundExecutionManager.RequestAccessAsync();
            //if (access == BackgroundAccessStatus.DeniedByUser || access == BackgroundAccessStatus.DeniedBySystemPolicy)
            //{
            //    return false;
            //}
            try
            {
                foreach (var t in BackgroundTaskRegistration.AllTasks)
                {
                    if (t.Value.Name == name)
                    {
                        //t.Value.Unregister(false);
                        return false;
                    }
                }

                var builder = new BackgroundTaskBuilder();
                builder.Name = name;

                if (entryPoint != null)
                {
                    builder.TaskEntryPoint = entryPoint;
                }

                builder.SetTrigger(trigger());

                var registration = builder.Register();
                if (onCompleted != null)
                {
                    registration.Completed += (s, a) =>
                    {
                        onCompleted();
                    };
                }

                return true;
            }
            catch (Exception error)
            {
                StartupDiagnostics.Trace("push.backgroundRegistration." + name + "=" + error.GetType().Name);
                return false;
            }
        }

        public static int? GetSession(IActivatedEventArgs args)
        {
            if (MiniAppHomeScreen.TryGetActivation(args, out var miniAppSession, out _, out _))
                return miniAppSession;

            string arguments = null;

            switch (args)
            {
                case ToastNotificationActivatedEventArgs toastNotification:
                    arguments = toastNotification.Argument;
                    break;
                case LaunchActivatedEventArgs launch:
                    if (launch.TileActivatedInfo != null && launch.TileActivatedInfo.RecentlyShownNotifications.Count > 0)
                    {
                        arguments = launch.TileActivatedInfo.RecentlyShownNotifications[0].Arguments;
                    }
                    break;
                case ProtocolActivatedEventArgs protocol:
                    var uri = protocol.Uri.ToString();
                    break;
            }

            var data = SplitArguments(arguments);
            if (data.TryGetValue("session", out string value) && int.TryParse(value, out int result))
            {
                // TODO: move additional checks here
                return result;
            }

            return null;
        }

        public static Dictionary<string, string> GetData(IActivatedEventArgs args)
        {
            if (args.Kind == ActivationKind.ToastNotification)
            {
                ToastNotificationActivatedEventArgs toastActivationArgs = args as ToastNotificationActivatedEventArgs;

                var dictionary = SplitArguments(toastActivationArgs.Argument);
                if (toastActivationArgs.UserInput != null && toastActivationArgs.UserInput.Count > 0)
                {
                    for (int i = 0; i < toastActivationArgs.UserInput.Count; i++)
                    {
                        dictionary.Add(toastActivationArgs.UserInput.Keys.ElementAt(i), toastActivationArgs.UserInput.Values.ElementAt(i).ToString());
                    }
                }

                return dictionary;
            }

            return null;
        }

        public static Dictionary<string, string> GetData(IBackgroundTaskInstance args)
        {
            if (args.TriggerDetails is ToastNotificationActionTriggerDetail)
            {
                ToastNotificationActionTriggerDetail details = args.TriggerDetails as ToastNotificationActionTriggerDetail;
                if (details == null)
                {
                    return null;
                }

                var dictionary = SplitArguments(details.Argument);
                if (details.UserInput != null && details.UserInput.Count > 0)
                {
                    for (int i = 0; i < details.UserInput.Count; i++)
                    {
                        dictionary.Add(details.UserInput.Keys.ElementAt(i), details.UserInput.Values.ElementAt(i).ToString());
                    }
                }

                return dictionary;
            }

            return null;
        }

        public static Dictionary<string, string> GetData(ToastNotificationActionTriggerDetail triggerDetail)
        {
            var dictionary = SplitArguments(triggerDetail.Argument);
            if (triggerDetail.UserInput != null && triggerDetail.UserInput.Count > 0)
            {
                foreach (var input in triggerDetail.UserInput)
                {
                    dictionary[input.Key] = input.Value.ToString();
                }
            }

            return dictionary;
        }

        public static Dictionary<string, string> SplitArguments(string arguments)
        {
            var dictionary = new Dictionary<string, string>();
            if (arguments == null || arguments == string.Empty || !arguments.Contains("="))
            {
                return dictionary;
            }

            string[] items = arguments.Split('&');
            foreach (string item in items)
            {
                string[] pair = item.Split('=');
                dictionary.Add(pair[0], pair[1]);
            }

            return dictionary;
        }
    }
}
