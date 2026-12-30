$ErrorActionPreference = 'Stop'

# The production Get* load path is callback-based and exposes no cancellation
# token. Cancellation is therefore exercised on the SendAsync save task below.

$scopeSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsNotificationsViewModel.cs'))
$viewModelSource = $scopeSource

function Extract-Member([string]$source, [string]$marker) {
    $start = $source.IndexOf($marker)
    if ($start -lt 0) { throw "Missing production member: $marker" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing body for production member: $marker" }

    $depth = 1
    $end = $open + 1
    while ($depth -gt 0 -and $end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unbalanced production member: $marker" }
    return $source.Substring($start, $end - $start)
}

$scope = Extract-Member $scopeSource 'public class SettingsNotificationsScope : TLViewModelBase'
$navigation = Extract-Member $viewModelSource 'public override async Task OnNavigatedToAsync('
$navigation = $navigation.Replace('public override async Task OnNavigatedToAsync(', 'public async Task OnNavigatedToAsync(')

$stubs = @'
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml.Navigation;

namespace Telegram.Td.Api
{
    public class BaseObject { }
    public sealed class Ok : BaseObject { }
    public sealed class Error : BaseObject
    {
        public string Message { get; private set; }
        public Error(string message) { Message = message; }
    }

    public class NotificationSettingsScope { }
    public sealed class NotificationSettingsScopePrivateChats : NotificationSettingsScope { }
    public sealed class NotificationSettingsScopeGroupChats : NotificationSettingsScope { }
    public sealed class NotificationSettingsScopeChannelChats : NotificationSettingsScope { }

    public sealed class ScopeNotificationSettings : BaseObject
    {
        public int MuteFor { get; private set; }
        public long SoundId { get; private set; }
        public bool ShowPreview { get; private set; }
        public bool UseDefaultMuteStories { get; private set; }
        public bool MuteStories { get; private set; }
        public long StorySoundId { get; private set; }
        public bool ShowStoryPoster { get; private set; }
        public bool DisablePinnedMessageNotifications { get; private set; }
        public bool DisableMentionNotifications { get; private set; }

        public ScopeNotificationSettings(int muteFor, long soundId, bool showPreview,
            bool useDefaultMuteStories, bool muteStories, long storySoundId, bool showStoryPoster,
            bool disablePinnedMessageNotifications, bool disableMentionNotifications)
        {
            MuteFor = muteFor;
            SoundId = soundId;
            ShowPreview = showPreview;
            UseDefaultMuteStories = useDefaultMuteStories;
            MuteStories = muteStories;
            StorySoundId = storySoundId;
            ShowStoryPoster = showStoryPoster;
            DisablePinnedMessageNotifications = disablePinnedMessageNotifications;
            DisableMentionNotifications = disableMentionNotifications;
        }
    }

    public sealed class GetScopeNotificationSettings
    {
        public NotificationSettingsScope Scope { get; private set; }
        public GetScopeNotificationSettings(NotificationSettingsScope scope) { Scope = scope; }
    }

    public sealed class GetChatNotificationSettingsExceptions
    {
        public NotificationSettingsScope Scope { get; private set; }
        public bool CompareSound { get; private set; }
        public GetChatNotificationSettingsExceptions(NotificationSettingsScope scope, bool compareSound)
        { Scope = scope; CompareSound = compareSound; }
    }

    public sealed class SetScopeNotificationSettings
    {
        public NotificationSettingsScope Scope { get; private set; }
        public ScopeNotificationSettings Settings { get; private set; }
        public SetScopeNotificationSettings(NotificationSettingsScope scope, ScopeNotificationSettings settings)
        { Scope = scope; Settings = settings; }
    }

    public sealed class Chats : BaseObject
    {
        public List<long> ChatIds { get; private set; }
        public Chats(params long[] chatIds) { ChatIds = new List<long>(chatIds); }
    }

    public sealed class UpdateScopeNotificationSettings
    {
        public NotificationSettingsScope Scope { get; set; }
        public ScopeNotificationSettings NotificationSettings { get; set; }
    }
}

namespace Amugram.Services
{
    using Telegram.Td.Api;

    public interface IProtoService
    {
        void Send(object request, Action<BaseObject> callback);
        Task<BaseObject> SendAsync(object request);
    }

    public interface IVibrationService { Task<bool> GetAvailabilityAsync(); }

    public sealed class MockProtoService : IProtoService
    {
        public sealed class PendingLoad
        {
            public object Request;
            public Action<BaseObject> Callback;
        }

        public readonly List<PendingLoad> Loads = new List<PendingLoad>();
        public readonly List<object> Writes = new List<object>();
        public readonly Queue<Task<BaseObject>> PlannedResponses = new Queue<Task<BaseObject>>();
        public BaseObject NextResponse = new Ok();

        public void Send(object request, Action<BaseObject> callback)
        { Loads.Add(new PendingLoad { Request = request, Callback = callback }); }

        public Task<BaseObject> SendAsync(object request)
        {
            Writes.Add(request);
            return PlannedResponses.Count > 0 ? PlannedResponses.Dequeue() : Task.FromResult(NextResponse);
        }

        public void CompleteLoad(int index, BaseObject result) { Loads[index].Callback(result); }
    }

    public sealed class MockVibrationService : IVibrationService
    {
        public int Calls;
        public Task<bool> GetAvailabilityAsync() { Calls++; return Task.FromResult(true); }
    }
}

namespace Amugram.Common
{
    public sealed class RelayCommand { }

    public static class Locale
    {
        public static string Declension(string key, int count) { return key + ":" + count; }
    }
}

namespace Amugram.ViewModels
{
    using Amugram.Services;

    public class MockNavigationService
    {
        public Type Page;
        public object Parameter;
        public int Calls;
        public void Navigate(Type page, object parameter) { Page = page; Parameter = parameter; Calls++; }
    }

    public class TLViewModelBase
    {
        protected TLViewModelBase(IProtoService protoService, object cacheService, object settingsService, object aggregator)
        { ProtoService = protoService; NavigationService = new MockNavigationService(); }

        protected IProtoService ProtoService { get; private set; }
        public MockNavigationService NavigationService { get; private set; }
        protected bool Set<T>(ref T field, T value)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            return true;
        }
        protected void RaisePropertyChanged<T>(Expression<Func<T>> property) { }
        protected void BeginOnUIThread(Action action) { action(); }
    }
}

namespace Amugram.Views.Settings
{
    public sealed class SettingsNotificationsExceptionsPage { }
}

namespace Amugram.ViewModels.Settings
{
    public enum SettingsNotificationsExceptionsScope { PrivateChats, GroupChats, ChannelChats }
}

namespace Amugram.Views.Popups
{
    public static class MessagePopup
    {
        public static int Calls;
        public static string LastMessage;
        public static Task ShowAsync(string message, string title, string ok, string cancel)
        { Calls++; LastMessage = message; return Task.CompletedTask; }
    }
}

namespace Windows.UI.Xaml.Navigation
{
    public enum NavigationMode { New, Back, Forward, Refresh }
}

public static class Strings
{
    public static class Resources
    {
        public static string AppName = "Test";
        public static string OK = "OK";
    }
}

namespace Amugram.ViewModels.Settings
{
    using Amugram.Services;
    using Telegram.Td.Api;

    public class NotificationsNavigationProbe
    {
        private readonly IVibrationService _vibrationService;
        public List<SettingsNotificationsScope> Scopes { get; private set; }
        public bool IsVibrationAvailable { get; private set; }

        public NotificationsNavigationProbe(List<SettingsNotificationsScope> scopes, IVibrationService vibrationService)
        { Scopes = scopes; _vibrationService = vibrationService; }

        __NAVIGATION__
    }

    public static class NotificationLifecycleTests
    {
        private static void Check(bool condition, string message)
        { if (!condition) throw new Exception(message); }

        private static void WaitFor(Func<bool> condition, string message)
        {
            var until = DateTime.UtcNow.AddSeconds(5);
            while (!condition() && DateTime.UtcNow < until) Thread.Sleep(10);
            Check(condition(), message);
        }

        public static void Run()
        {
            MessagePopup.Calls = 0;
            var proto = new MockProtoService();
            var scopes = new List<SettingsNotificationsScope>
            {
                new SettingsNotificationsScope(proto, typeof(NotificationSettingsScopePrivateChats), "Private"),
                new SettingsNotificationsScope(proto, typeof(NotificationSettingsScopeGroupChats), "Groups"),
                new SettingsNotificationsScope(proto, typeof(NotificationSettingsScopeChannelChats), "Channels")
            };

            Check(proto.Loads.Count == 0 && proto.Writes.Count == 0,
                "Constructing/materializing the notification scope rows performed network work.");
            scopes[0].SendExecute();
            Check(proto.Writes.Count == 0, "Unloaded scope allowed a save before settings were read.");

            var vibration = new MockVibrationService();
            var page = new NotificationsNavigationProbe(scopes, vibration);
            page.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
            Check(vibration.Calls == 1 && page.IsVibrationAvailable, "Notification page navigation did not finish its existing vibration capability load.");
            Check(proto.Loads.Count == 6 && proto.Writes.Count == 0,
                "Initial navigation must read the three scopes and exception counts without writing settings.");

            for (var i = 0; i < proto.Loads.Count; i += 2)
            {
                Check(proto.Loads[i].Request is GetScopeNotificationSettings, "Scope load used a non-read request.");
                Check(proto.Loads[i + 1].Request is GetChatNotificationSettingsExceptions, "Exception badge load used a non-read request.");
                var exceptionRequest = (GetChatNotificationSettingsExceptions)proto.Loads[i + 1].Request;
                Check(!exceptionRequest.CompareSound, "Exception count query unexpectedly compared sound settings.");
            }

            var first = scopes[0];
            proto.CompleteLoad(0, new Error("mock load failure"));
            proto.CompleteLoad(1, new Chats());
            Check(!first.IsEditable, "Failed settings load made the scope editable.");
            first.SendExecute();
            Check(proto.Writes.Count == 0, "A load error still permitted a settings write.");
            Check(first.ExceptionsCount == "Chats:0", "Empty exceptions result was not reflected in the badge.");

            first.Update();
            Check(proto.Loads.Count == 8 && proto.Writes.Count == 0, "Retrying a failed load wrote settings or failed to issue both reads.");
            var original = new ScopeNotificationSettings(7200, 41, true, true, false, 77, true, false, true);
            proto.CompleteLoad(6, original);
            proto.CompleteLoad(7, new Chats(100, 101, 102));
            Check(first.IsEditable && !first.Alert && first.Preview, "Retried settings load did not hydrate editable values.");
            Check(first.ExceptionsCount == "Chats:3", "Retried exceptions load did not update its count.");
            Check(proto.Writes.Count == 0, "Hydrating settings/exceptions triggered an unsolicited write.");

            first.Alert = true;
            first.Preview = false;
            proto.NextResponse = new Error("mock save failure");
            first.SendExecute();
            Check(proto.Writes.Count == 1 && proto.Writes[0] is SetScopeNotificationSettings,
                "Explicit save did not issue exactly one SetScopeNotificationSettings request.");
            var rejected = ((SetScopeNotificationSettings)proto.Writes[0]).Settings;
            Check(rejected.MuteFor == 0 && !rejected.ShowPreview && rejected.SoundId == original.SoundId,
                "Save request changed fields outside the selected alert/preview state.");
            Check(first.IsEditable && !first.Alert && first.Preview,
                "Error response failed to restore the server settings and unlock retry.");
            Check(MessagePopup.Calls == 1 && MessagePopup.LastMessage == "mock save failure",
                "Error response was not surfaced through the existing message path.");

            first.Preview = false;
            var cancelled = new TaskCompletionSource<BaseObject>();
            proto.PlannedResponses.Enqueue(cancelled.Task);
            var oldContext = SynchronizationContext.Current;
            var capture = new NotificationCancellationContext();
            try
            {
                SynchronizationContext.SetSynchronizationContext(capture);
                first.SendExecute();
                Check(!first.IsEditable && proto.Writes.Count == 2, "Pending save did not enter the non-editable state exactly once.");
                first.SendExecute();
                Check(proto.Writes.Count == 2, "Repeated activation started a second save while one was pending.");
                cancelled.SetCanceled();
                WaitFor(() => capture.CapturedException != null && first.IsEditable,
                    "Cancelled save did not finish its finally path and re-enable the scope.");
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(oldContext);
            }
            Check(capture.CapturedException is OperationCanceledException,
                "Mock cancellation was not observed by the async save path.");
            Check(!first.Preview && first.IsEditable,
                "Cancellation lost the user's pending edit or left the scope locked.");

            proto.NextResponse = new Ok();
            first.SendExecute();
            Check(proto.Writes.Count == 3 && first.IsEditable && !first.Preview,
                "A successful retry after cancellation did not commit the edit and unlock the scope.");
            var saved = ((SetScopeNotificationSettings)proto.Writes[2]).Settings;
            Check(!saved.ShowPreview && saved.SoundId == original.SoundId
                && saved.UseDefaultMuteStories == original.UseDefaultMuteStories
                && saved.MuteStories == original.MuteStories
                && saved.StorySoundId == original.StorySoundId
                && saved.ShowStoryPoster == original.ShowStoryPoster
                && saved.DisablePinnedMessageNotifications == original.DisablePinnedMessageNotifications
                && saved.DisableMentionNotifications == original.DisableMentionNotifications,
                "Successful retry did not preserve unedited sound/story/pin/mention settings.");

            var expectedRoutes = new[]
            {
                SettingsNotificationsExceptionsScope.PrivateChats,
                SettingsNotificationsExceptionsScope.GroupChats,
                SettingsNotificationsExceptionsScope.ChannelChats
            };
            for (var i = 0; i < scopes.Count; i++)
            {
                scopes[i].ExceptionsExecute();
                Check(scopes[i].NavigationService.Page == typeof(SettingsNotificationsExceptionsPage)
                    && scopes[i].NavigationService.Parameter.Equals(expectedRoutes[i]),
                    "Exception navigation did not preserve the matching chat scope.");
            }
        }
    }
}

public sealed class NotificationCancellationContext : SynchronizationContext
{
    public volatile Exception CapturedException;
    public override void Post(SendOrPostCallback callback, object state)
    {
        Task.Run(() =>
        {
            try { callback(state); }
            catch (Exception error) { CapturedException = error; }
        });
    }
}
'@

$typeDefinition = $stubs.Replace('__NAVIGATION__', $navigation) + "`r`nnamespace Amugram.ViewModels.Settings {`r`n" + $scope + "`r`n}"
Add-Type -TypeDefinition $typeDefinition -Language CSharp
[Amugram.ViewModels.Settings.NotificationLifecycleTests]::Run()
'PASS: production notification scope/load/save/exception-routing lifecycle passed mock tests.'
