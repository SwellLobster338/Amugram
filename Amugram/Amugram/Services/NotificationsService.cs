using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Messages;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.Views;
using Windows.ApplicationModel.AppService;
using Windows.Data.Xml.Dom;
using Windows.Foundation.Collections;
using Windows.Networking.PushNotifications;
using Windows.UI.Notifications;
using Windows.UI.Xaml.Controls;

namespace Amugram.Services
{
    public interface INotificationsService
    {
        Task RegisterAsync();
        Task UnregisterAsync();
        Task CloseAsync();

        Task ProcessAsync(Dictionary<string, string> data);

        void PlaySound();

        #region Chats related

        void SetMuteFor(Chat chat, int muteFor);

        #endregion
    }

    public class NotificationsService : INotificationsService,
        IHandle<UpdateUnreadMessageCount>,
        IHandle<UpdateUnreadChatCount>,
        IHandle<UpdateChatReadInbox>,
        IHandle<UpdateSuggestedActions>,
        IHandle<UpdateServiceNotification>,
        IHandle<UpdateTermsOfService>,
        IHandle<UpdateAuthorizationState>,
        IHandle<UpdateUser>,
        IHandle<UpdateNotification>,
        IHandle<UpdateNotificationGroup>,
        IHandle<UpdateChatNotificationSettings>,
        IHandle<UpdateScopeNotificationSettings>,
        IHandle<UpdateHavePendingNotifications>,
        IHandle<UpdateConnectionState>,
        IHandle<UpdateActiveNotifications>
    {
        private readonly IProtoService _protoService;
        private readonly ICacheService _cacheService;
        private readonly ISessionService _sessionService;
        private readonly ISettingsService _settings;
        private readonly IEventAggregator _aggregator;

        private readonly DisposableMutex _registrationLock;
        private bool _alreadyRegistered;
        private PushNotificationChannel _pushChannel;
        private System.Threading.Timer _pushRefreshTimer;
        private bool _pushRefreshEnabled;

        private void SchedulePushRefresh(bool retry = false)
        {
            if (!_pushRefreshEnabled) return;
            var now = DateTimeOffset.UtcNow;
            var due = retry ? now.AddHours(1) : DateTimeOffset.FromUnixTimeSeconds(_settings.PushRegisteredUnixTime).AddHours(24);
            if (!retry && _pushChannel != null && _pushChannel.ExpirationTime.AddMinutes(-5) < due)
                due = _pushChannel.ExpirationTime.AddMinutes(-5);
            var delay = due - now;
            // Some platforms may return the same near-expiry channel after
            // renewal. Back off instead of repeatedly registering every minute.
            if (delay < TimeSpan.FromMinutes(1)) delay = TimeSpan.FromHours(1);
            if (_pushRefreshTimer == null)
                _pushRefreshTimer = new System.Threading.Timer(state => { _ = RefreshPushRegistrationAsync(); }, null,
                    System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
            _pushRefreshTimer.Change(delay, System.Threading.Timeout.InfiniteTimeSpan);
        }

        private async Task RefreshPushRegistrationAsync()
        {
            try { await RegisterCoreAsync(true); }
            catch (Exception) { /* A later foreground registration can retry. */ }
        }

        private void StopPushRefresh()
        {
            _pushRefreshEnabled = false;
            _pushRefreshTimer?.Dispose();
            _pushRefreshTimer = null;
        }

        // A notification can arrive as soon as the account becomes ready. Do
        // not obtain a collection notifier until its account collection has
        // been saved; UpdateUser and the first active-notification snapshot
        // may otherwise race on a cold start.
        private readonly System.Threading.SemaphoreSlim _toastCollectionGate = new System.Threading.SemaphoreSlim(1, 1);
        private long _toastCollectionUserId;
        private string _toastCollectionDisplayName;

        private bool _suppress;

        public NotificationsService(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, ISessionService sessionService, IEventAggregator aggregator)
        {
            var startupTimer = System.Diagnostics.Stopwatch.StartNew();
            Amugram.Common.StartupDiagnostics.Stage("Services.notifications.initialize.begin");
            _protoService = protoService;
            _cacheService = cacheService;
            _settings = settingsService;
            _sessionService = sessionService;
            _aggregator = aggregator;

            _registrationLock = new DisposableMutex();

            _aggregator.Subscribe(this);

            var unreadCount = _cacheService.GetUnreadCount(new ChatListMain());
            Handle(unreadCount.UnreadChatCount);
            Handle(unreadCount.UnreadMessageCount);
            Amugram.Common.StartupDiagnostics.Stage("Services.notifications.initialize.done:" + startupTimer.ElapsedMilliseconds);
        }

        private readonly object _badgeGate = new object();
        private int _lastBadgeCount = -1;
        private int _pendingBadgeCount;
        private bool _badgeUpdateScheduled;

        private void UpdateBadge(int count)
        {
            lock (_badgeGate)
            {
                if (_lastBadgeCount == count) return;
                _lastBadgeCount = count;
                _pendingBadgeCount = count;
                if (_badgeUpdateScheduled) return;
                _badgeUpdateScheduled = true;
            }

            // Tile and badge managers can block for hundreds of milliseconds on
            // Lumia during account restore. Keep those OS calls off TDLib's update
            // subscriber so chat and authorization updates continue promptly.
            _ = Task.Run(ProcessBadgeUpdates);
        }

        private void ProcessBadgeUpdates()
        {
            while (true)
            {
                int count;
                lock (_badgeGate) count = _pendingBadgeCount;
                PublishBadgeUpdate(count);

                lock (_badgeGate)
                {
                    if (_pendingBadgeCount == count)
                    {
                        _badgeUpdateScheduled = false;
                        return;
                    }
                }
            }
        }

        private void PublishBadgeUpdate(int count)
        {
            try
            {
                LiveTile.UpdateCount(count);
                var updater = BadgeUpdateManager.CreateBadgeUpdaterForApplication("App");
                if (count == 0)
                {
                    updater.Clear();
                    return;
                }

                var document = BadgeUpdateManager.GetTemplateContent(BadgeTemplateType.BadgeNumber);
                var element = document.SelectSingleNode("/badge") as XmlElement;
                element.SetAttribute("value", count.ToString());

                updater.Update(new BadgeNotification(document));
            }
            catch { }
        }

        public async void Handle(UpdateTermsOfService update)
        {
            var terms = update.TermsOfService;
            if (terms == null)
            {
                return;
            }

            if (terms.ShowPopup)
            {
                async void DeleteAccount()
                {
                    var decline = await MessagePopup.ShowAsync(Strings.Resources.TosUpdateDecline, Strings.Resources.TermsOfService, Strings.Resources.DeclineDeactivate, Strings.Resources.Back);
                    if (decline != ContentDialogResult.Primary)
                    {
                        Handle(update);
                        return;
                    }

                    var delete = await MessagePopup.ShowAsync(Strings.Resources.TosDeclineDeleteAccount, Strings.Resources.AppName, Strings.Resources.Deactivate, Strings.Resources.Cancel);
                    if (delete != ContentDialogResult.Primary)
                    {
                        Handle(update);
                        return;
                    }

                    _protoService.Send(new DeleteAccount("Decline ToS update", string.Empty));
                }

                await Task.Delay(2000);
                BeginOnUIThread(async () =>
                {
                    var confirm = await MessagePopup.ShowAsync(terms.Text, Strings.Resources.PrivacyPolicyAndTerms, Strings.Resources.Agree, Strings.Resources.Cancel);
                    if (confirm != ContentDialogResult.Primary)
                    {
                        DeleteAccount();
                        return;
                    }

                    if (terms.MinUserAge > 0)
                    {
                        var age = await MessagePopup.ShowAsync(string.Format(Strings.Resources.TosAgeText, terms.MinUserAge), Strings.Resources.TosAgeTitle, Strings.Resources.Agree, Strings.Resources.Cancel);
                        if (age != ContentDialogResult.Primary)
                        {
                            DeleteAccount();
                            return;
                        }
                    }

                    _protoService.Send(new AcceptTermsOfService(update.TermsOfServiceId));
                });
            }
        }

        public void Handle(UpdateSuggestedActions update)
        {
            BeginOnUIThread(async () =>
            {
                foreach (var action in update.AddedActions)
                {
                    if (action is SuggestedActionEnableArchiveAndMuteNewChats)
                    {
                        var confirm = await MessagePopup.ShowAsync(Strings.Resources.HideNewChatsAlertText, Strings.Resources.HideNewChatsAlertTitle, Strings.Resources.OK, Strings.Resources.Cancel);
                        if (confirm == ContentDialogResult.Primary)
                        {
                            _protoService.Options.ArchiveAndMuteNewChatsFromUnknownUsers = true;
                        }

                        _protoService.Send(new HideSuggestedAction(action));
                    }
                }
            });
        }

        public void Handle(UpdateServiceNotification update)
        {
            var caption = update.Content.GetCaption();
            if (caption == null)
            {
                return;
            }

            var text = caption.Text;
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            BeginOnUIThread(async () =>
            {
                if (update.Type.StartsWith("AUTH_KEY_DROP_"))
                {
                    var confirm = await MessagePopup.ShowAsync(text, Strings.Resources.AppName, Strings.Resources.LogOut, Strings.Resources.Cancel);
                    if (confirm == ContentDialogResult.Primary)
                    {
                        _protoService.Send(new Destroy());
                    }
                }
                else
                {
                    await MessagePopup.ShowAsync(text, Strings.Resources.AppName, Strings.Resources.OK);
                }
            });
        }

        public async void Handle(UpdateChatReadInbox update)
        {
            if (update.UnreadCount == 0)
            {
                LiveTile.RemoveChat(_sessionService.Id, update.ChatId);
                var chat = _cacheService.GetChat(update.ChatId);
                if (chat == null)
                {
                    return;
                }

                try
                {
                    // Notifications APIs like to crash
                    var collectionHistory = await GetCollectionHistoryAsync();
                    collectionHistory.RemoveGroup(GetGroup(chat));
                }
                catch { }
            }
        }

        public async void Handle(UpdateUnreadMessageCount update)
        {
            if (!_settings.Notifications.CountUnreadMessages || !_sessionService.IsActive)
            {
                return;
            }

            if (update.ChatList is ChatListMain)
            {
                if (_settings.Notifications.IncludeMutedChats)
                {
                    UpdateBadge(update.UnreadCount);
                }
                else
                {
                    UpdateBadge(update.UnreadUnmutedCount);
                }

                if (App.Connection is AppServiceConnection connection)
                {
                    await connection.SendMessageAsync(new ValueSet { { "UnreadCount", _settings.Notifications.IncludeMutedChats ? update.UnreadCount : 0 }, { "UnreadUnmutedCount", update.UnreadUnmutedCount } });
                }
            }
        }

        public async void Handle(UpdateUnreadChatCount update)
        {
            if (_settings.Notifications.CountUnreadMessages || !_sessionService.IsActive)
            {
                return;
            }

            if (update.ChatList is ChatListMain)
            {
                if (_settings.Notifications.IncludeMutedChats)
                {
                    UpdateBadge(update.UnreadCount);
                }
                else
                {
                    UpdateBadge(update.UnreadUnmutedCount);
                }

                if (App.Connection is AppServiceConnection connection)
                {
                    await connection.SendMessageAsync(new ValueSet { { "UnreadCount", _settings.Notifications.IncludeMutedChats ? update.UnreadCount : 0 }, { "UnreadUnmutedCount", update.UnreadUnmutedCount } });
                }
            }
        }

        public void Handle(UpdateUser update)
        {
            if (update.User.Id == _protoService.Options.MyId)
            {
                ObserveNotificationWork(EnsureToastCollectionAsync(update.User));
            }
        }

        public void PlaySound()
        {
            if (!_settings.Notifications.InAppSounds)
            {
                return;
            }

            Task.Run(() =>
            {
                SoundEffects.Play(SoundEffect.Sent);
            });
        }

        private readonly HashSet<Task> _notificationWork = new HashSet<Task>();
        private async void ObserveNotificationWork(Task work)
        {
            lock (_notificationWork) _notificationWork.Add(work);
            try { await work; }
            catch (Exception error) { TraceNotificationFailure(error, "delivery"); }
            finally { lock (_notificationWork) _notificationWork.Remove(work); }
        }
        public async Task<bool> DrainNotificationWorkAsync()
        {
            while (true)
            {
                Task[] pending;
                lock (_notificationWork) pending = _notificationWork.ToArray();
                if (pending.Length == 0) return true;
                await Task.WhenAll(pending);
            }
        }
        public void Handle(UpdateActiveNotifications update)
        {
            _notificationSnapshot = update;
            if (!(_protoService.GetConnectionState() is ConnectionStateReady)) return;
            ObserveNotificationWork(SynchronizeNotificationsAsync(update));
        }

        private volatile UpdateActiveNotifications _notificationSnapshot;
        public void Handle(UpdateConnectionState update)
        {
            if (!(update.State is ConnectionStateReady) || _notificationSnapshot == null) return;
            ObserveNotificationWork(SynchronizeNotificationsAsync(_notificationSnapshot));
        }

        private readonly System.Threading.SemaphoreSlim _snapshotGate = new System.Threading.SemaphoreSlim(1);
        public async Task SynchronizeNotificationsAsync(UpdateActiveNotifications update, System.Threading.CancellationToken cancellation = default(System.Threading.CancellationToken))
        {
            if (!_sessionService.IsActive && !SettingsService.Current.IsAllAccountsNotifications) return;
            await _snapshotGate.WaitAsync(cancellation);
            try
            {
                // A newer complete snapshot supersedes queued snapshots. In
                // particular, do not resurrect notifications removed while
                // waiting for the OS history query or another reconciliation.
                if (!ReferenceEquals(update, _notificationSnapshot)) return;
                var manager = await GetCollectionHistoryAsync();
                var history = manager.GetHistory();

                var hash = new HashSet<string>();

                foreach (var item in history)
                {
                    hash.Add($"{item.Tag}_{item.Group}");
                }

                foreach (var group in update.Groups)
                {
                    foreach (var notification in group.Notifications.OrderBy(x => x.Id))
                    {
                        cancellation.ThrowIfCancellationRequested();
                        if (!ReferenceEquals(update, _notificationSnapshot)) return;
                        if (hash.Contains($"{notification.Id}_{group.Id}"))
                        {
                            MarkNotificationDelivered(group.Id, notification.Id);
                            continue;
                        }

                        // History may be empty after a cold background activation.
                        // Missing from history is not proof the user dismissed it.
                        var key = DeliveryKey(group.Id);
                        var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
                        int delivered = values[key] is int previous ? previous : 0;
                        if (notification.Id <= delivered) continue;
                        await ProcessNotificationAsync(group.Id, group.ChatId, notification, cancellation);
                    }
                }
            }
            finally { _snapshotGate.Release(); }
        }

        public void Handle(UpdateHavePendingNotifications update)
        {
            // We want to ignore both delayed and unreceived notifications,
            // as they're the result of update difference on sync.
            if (update.HaveDelayedNotifications && update.HaveUnreceivedNotifications)
            {
                //_suppress = true;
            }
            else if (_suppress && !update.HaveDelayedNotifications && !update.HaveUnreceivedNotifications)
            {
                //_suppress = false;
            }
        }

        public void Handle(UpdateNotificationGroup update) => ObserveNotificationWork(ProcessNotificationGroupAsync(update));
        private async Task ProcessNotificationGroupAsync(UpdateNotificationGroup update)
        {
            if (_suppress)
            {
                // This is an unsynced message, we don't want to show a notification for it as it has been probably pushed already by WNS
                return;
            }

            if (!_sessionService.IsActive && !SettingsService.Current.IsAllAccountsNotifications)
            {
                return;
            }

            try
            {
                var collectionHistory = await GetCollectionHistoryAsync();
                foreach (var removed in update.RemovedNotificationIds)
                {
                    collectionHistory.Remove($"{removed}", $"{update.NotificationGroupId}");
                }
            }
            catch { }

            try
            {
                foreach (var notification in update.AddedNotifications.OrderBy(x => x.Id))
                    await ProcessNotificationAsync(update.NotificationGroupId, update.ChatId, notification);
            }
            catch (Exception error) { TraceNotificationFailure(error, "group"); }
        }

        public void Handle(UpdateChatNotificationSettings update) => LiveTile.RemoveChat(_sessionService.Id, update.ChatId);
        public void Handle(UpdateScopeNotificationSettings update) => LiveTile.HidePreviews();

        private bool CanPreviewOnTile(Chat chat)
        {
            var scope = _protoService.GetScopeNotificationSettings(chat);
            return !(chat.Type is ChatTypeSecret) && !TLContainer.Current.Passcode.IsLockscreenRequired
                && _settings.Notifications.InAppPreview && (chat.NotificationSettings.UseDefaultShowPreview ? scope?.ShowPreview == true : chat.NotificationSettings.ShowPreview);
        }

        public void Handle(UpdateNotification update)
        {
            var connectionState = _protoService.GetConnectionState();
            if (connectionState is ConnectionStateUpdating)
            {
                // This is an unsynced message, we don't want to show a notification for it as it has been probably pushed already by WNS
                return;
            }

            //ProcessNotification(update.NotificationGroupId, 0, update.Notification);
        }

        private readonly System.Threading.SemaphoreSlim _deliveryGate = new System.Threading.SemaphoreSlim(1);
        private async Task ProcessNotificationAsync(int group, long chatId, Telegram.Td.Api.Notification notification, System.Threading.CancellationToken cancellation = default(System.Threading.CancellationToken))
        {
            await _deliveryGate.WaitAsync(cancellation);
            try
            {
            var key = DeliveryKey(group);
            var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
            if (values[key] is int delivered && notification.Id <= delivered) return;
            // A push preview and its later full message can have distinct
            // notification IDs. Both carry the same chat and message IDs.
            long messageId = 0;
            if (notification.Type is NotificationTypeNewMessage fullMessage)
            {
                chatId = fullMessage.Message.ChatId;
                messageId = fullMessage.Message.Id;
            }
            else if (notification.Type is NotificationTypeNewPushMessage pushMessage)
            {
                messageId = pushMessage.MessageId;
            }
            var messageKey = "DeliveredMessage." + _sessionService.Id + "." + _sessionService.UserId + "." + chatId;
            var recent = messageId != 0 && chatId != 0 && values[messageKey] is string stored
                ? stored.Split(',').ToList() : new List<string>();
            var messageIdentity = messageId.ToString(CultureInfo.InvariantCulture);
            if (messageId != 0 && chatId != 0 && recent.Contains(messageIdentity))
            {
                MarkNotificationDelivered(group, notification.Id);
                return;
            }
            if (chatId != 0 && _protoService.GetChat(chatId) == null
                && !(await App.AwaitBackgroundAsync(_protoService.SendAsync(new GetChat(chatId)), cancellation) is Chat)) return;
            switch (notification.Type)
            {
                case NotificationTypeNewCall newCall:
                    break;
                case NotificationTypeNewMessage newMessage:
                    await ProcessNewMessage(group, notification.Id, newMessage.Message, notification.Date, notification.IsSilent);
                    break;
                case NotificationTypeNewPushMessage newPushMessage:
                    await ProcessNewPushMessage(group, notification.Id, chatId, newPushMessage, notification.Date, notification.IsSilent);
                    break;
                case NotificationTypeNewSecretChat newSecretChat:
                    break;
            }
            MarkNotificationDelivered(group, notification.Id);
            if (messageId != 0 && chatId != 0)
            {
                recent.Add(messageIdentity);
                if (recent.Count > 64) recent.RemoveRange(0, recent.Count - 64);
                values[messageKey] = string.Join(",", recent);
            }
            }
            finally { _deliveryGate.Release(); }
        }
        private void MarkNotificationDelivered(int group, int id)
        {
            var key = DeliveryKey(group);
            var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
            int previous = values[key] is int delivered ? delivered : 0;
            values[key] = Math.Max(previous, id);
        }
        private string DeliveryKey(int group) => "DeliveredNotification." + _sessionService.Id + "." + _sessionService.UserId + "." + group;

        private async Task ProcessNewPushMessage(int groupId, int id, long chatId, NotificationTypeNewPushMessage message, int date, bool silent)
        {
            var chat = _protoService.GetChat(chatId);
            if (chat == null)
            {
                return;
            }

            var caption = GetCaption(chat);
            var content = GetContent(chat, message);
            var sound = silent ? "silent" : string.Empty;
            var launch = GetLaunch(chat, message);
            var picture = GetPhoto(chat, message.SenderId);
            var dateTime = BindConvert.Current.DateTime(date).ToUniversalTime().ToString("s") + "Z";
            var canReply = !(chat.Type is ChatTypeSupergroup super && super.IsChannel);

            var user = _protoService.GetUser(_protoService.Options.MyId);
            var attribution = user?.GetFullName() ?? string.Empty;

            if (chat.Type is ChatTypeSecret || TLContainer.Current.Passcode.IsLockscreenRequired)
            {
                caption = Strings.Resources.AppName;
                content = Strings.Resources.YouHaveNewMessage;
                picture = string.Empty;

                canReply = false;
            }

            await UpdateAsync(chat, async () =>
            {
                await UpdateToast(caption, content, $"{_sessionService.Id}", sound, launch, $"{id}", $"{groupId}", picture, dateTime, canReply);
                var preview = CanPreviewOnTile(chat);
                if (TLContainer.Current.Passcode.IsLockscreenRequired) LiveTile.HidePreviews();
                LiveTile.Add(_sessionService.Id, chat.Id, id, preview ? caption : Strings.Resources.AppName,
                    preview ? content : Strings.Resources.YouHaveNewMessage, preview ? picture : string.Empty);
            });
        }

        private async Task ProcessNewMessage(int groupId, int id, Message message, int date, bool silent)
        {
            var chat = _protoService.GetChat(message.ChatId);
            if (chat == null)
            {
                return;
            }

            var caption = GetCaption(chat);
            var content = GetContent(chat, message);
            var sound = silent ? "silent" : string.Empty;
            var launch = GetLaunch(chat, message);
            var picture = GetPhoto(chat, message.SenderId);
            var dateTime = BindConvert.Current.DateTime(date).ToUniversalTime().ToString("s") + "Z";
            var canReply = !(chat.Type is ChatTypeSupergroup super && super.IsChannel);

            var user = _protoService.GetUser(_protoService.Options.MyId);
            var attribution = user?.GetFullName() ?? string.Empty;

            if (chat.Type is ChatTypeSecret || TLContainer.Current.Passcode.IsLockscreenRequired)
            {
                caption = Strings.Resources.AppName;
                content = Strings.Resources.YouHaveNewMessage;
                picture = string.Empty;

                canReply = false;
            }

            await UpdateAsync(chat, async () =>
            {
                await UpdateToast(caption, content, $"{_sessionService.Id}", sound, launch, $"{id}", $"{groupId}", picture, dateTime, canReply);
                var preview = CanPreviewOnTile(chat);
                if (TLContainer.Current.Passcode.IsLockscreenRequired) LiveTile.HidePreviews();
                LiveTile.Add(_sessionService.Id, chat.Id, id, preview ? caption : Strings.Resources.AppName,
                    preview ? content : Strings.Resources.YouHaveNewMessage, preview ? picture : string.Empty);
            });

            if (App.Connection is AppServiceConnection connection && _settings.Notifications.InAppFlash)
            {
                await connection.SendMessageAsync(new ValueSet { { "FlashWindow", string.Empty } });
            }
        }

        private async Task UpdateAsync(Chat chat, Func<Task> action)
        { //TODO: Simplified active chat logic?
            var open = WindowContext.ActiveWrappers.Cast<TLWindowContext>().Any(x => x.IsChatOpen(_protoService.SessionId, chat.Id));
            if (open)
            {
                return;
            }

            await action();
        }

        private async Task UpdateToast(string caption, string message, string account, string sound, string launch, string tag, string group, string picture, string date, bool canReply)
        {
            // Windows Mobile rejects oversized toast payloads, sometimes with
            // a generic System.Exception. Bound already privacy-filtered text
            // before constructing any XML, including fallback notifications.
            caption = BoundToastText(caption, 128);
            message = BoundToastText(message, 384);
            string actions = "";
            if (!string.IsNullOrEmpty(group) && canReply)
            {
                actions = "<actions><input id='input' type='text' placeHolderContent='ms-resource:Reply' /><action activationType='background' arguments='action=markAsRead&amp;";
                actions += launch;
                //actions += L"' hint-inputId='QuickMessage' content='ms-resource:Send' imageUri='ms-appx:///Assets/Icons/Toast/Send.png'/></actions>";
                actions += "' content='ms-resource:MarkAsRead'/><action activationType='background' arguments='action=reply&amp;";
                actions += launch;
                actions += "' content='ms-resource:Send'/></actions>";
            }

            string audio = "";
            if (string.Equals(sound, "silent", StringComparison.OrdinalIgnoreCase))
            {
                audio = "<audio silent='true'/>";
            }

            string xml = "<toast launch='";
            xml += launch;
            xml += "' displayTimestamp='";
            xml += date;
            //xml += L"' hint-people='remoteid:";
            //xml += group->Data();
            xml += "'>";
            //xml += L"<header id='";
            //xml += account->Data();
            //xml += L"' title='Camping!!' arguments='action = openConversation & amp; id = 6289'/>";
            xml += "<visual><binding template='ToastGeneric'>";

            if (!string.IsNullOrEmpty(picture))
            {
                xml += "<image placement='appLogoOverride' hint-crop='circle' src='";
                xml += picture.Replace("&", "&amp;").Replace("'", "&apos;");
                xml += "'/>";
            }

            xml += "<text><![CDATA[";
            xml += caption.Replace("]]>", "]]]]><![CDATA[>");
            xml += "]]></text><text><![CDATA[";
            xml += message.Replace("]]>", "]]]]><![CDATA[>");
            //xml += L"]]></text><text placement='attribution'>Amugram</text></binding></visual>";
            xml += "]]></text>";

            //xml += L"<text placement='attribution'><![CDATA[";
            //xml += attribution->Data();
            //xml += L"]]></text>";
            xml += "</binding></visual>";
            xml += actions;
            xml += audio;
            xml += "</toast>";

            var failureStage = "Get collection notifier";
            try
            {
                var user = _protoService.GetUser(_protoService.Options.MyId);
                if (user != null)
                {
                    failureStage = "Save toast collection";
                    await EnsureToastCollectionAsync(user);
                }

                failureStage = "Get collection notifier";
                //auto notifier = ToastNotificationManager::CreateToastNotifier(L"App");
                ToastNotifier notifier = await ToastNotificationManager.GetDefault().GetToastNotifierForToastCollectionIdAsync(account);

                if (notifier == null)
                {
                    notifier = ToastNotificationManager.CreateToastNotifier("App");
                }

                failureStage = "Load toast XML";
                var document = new XmlDocument();
                document.LoadXml(xml);

                failureStage = "Create toast";
                var notification = new ToastNotification(document);

                if (!string.IsNullOrEmpty(tag))
                {
                    failureStage = "Set toast tag";
                    notification.Tag = tag;
                    notification.RemoteId = tag;
                }

                if (!string.IsNullOrEmpty(group))
                {
                    failureStage = "Set toast group";
                    notification.Group = group;

                    if (!string.IsNullOrEmpty(group))
                    {
                        notification.RemoteId += "_";
                    }

                    notification.RemoteId += group;
                }

                failureStage = "Show toast";
                var toastActionCount = !string.IsNullOrEmpty(group) && canReply ? 2 : 0;
                var toastRemoteIdLength = notification.RemoteId?.Length ?? 0;
                StartupDiagnostics.Trace("toast.preflight.setting=" + notifier.Setting +
                    ":actions=" + toastActionCount.ToString(CultureInfo.InvariantCulture) +
                    ":image=" + (!string.IsNullOrEmpty(picture) ? "1" : "0") +
                    ":silent=" + (string.Equals(sound, "silent", StringComparison.OrdinalIgnoreCase) ? "1" : "0") +
                    ":tagLength=" + (tag?.Length ?? 0).ToString(CultureInfo.InvariantCulture) +
                    ":groupLength=" + (group?.Length ?? 0).ToString(CultureInfo.InvariantCulture) +
                    ":remoteIdLength=" + toastRemoteIdLength.ToString(CultureInfo.InvariantCulture) +
                    ":xmlLength=" + xml.Length.ToString(CultureInfo.InvariantCulture));
                try
                {
                    notifier.Show(notification);
                }
                catch (Exception error) when (IsToastPayloadError(error))
                {
                    // Some Mobile builds reject a full toast at Show even when
                    // its XML loads and the notifier is enabled. A failed Show
                    // has not delivered the toast, so retry without identifiers.
                    StartupDiagnostics.Trace("toast.show.retry=withoutIdentifiers");
                    try
                    {
                        notifier.Show(new ToastNotification(document));
                    }
                    catch (Exception retryError) when (IsToastPayloadError(retryError))
                    {
                        StartupDiagnostics.Trace("toast.show.retry=minimal");
                        var minimal = new XmlDocument();
                        minimal.LoadXml(CreateMinimalToastXml(caption, message, launch, audio));
                        try
                        {
                            notifier.Show(new ToastNotification(minimal));
                            StartupDiagnostics.Trace("toast.show.accepted=collectionMinimal");
                        }
                        catch (Exception minimalError) when (IsToastPayloadError(minimalError))
                        {
                            // Mobile can reject even a minimal toast scoped to a
                            // collection. The app-bound notifier is the final
                            // fallback. Launch still includes the account ID.
                            StartupDiagnostics.Trace("toast.show.retry=appNotifier");
                            ToastNotificationManager.CreateToastNotifier().Show(new ToastNotification(minimal));
                            StartupDiagnostics.Trace("toast.show.accepted=appMinimal");
                        }
                    }
                }
            }
            catch (Exception error) when (IsToastPayloadError(error))
            {
                // Construction and XML loading can reject the payload too.
                // Keep the original privacy-filtered text and launch route.
                try
                {
                    var minimal = new XmlDocument();
                    minimal.LoadXml(CreateMinimalToastXml(caption, message, launch, audio));
                    ToastNotificationManager.CreateToastNotifier().Show(new ToastNotification(minimal));
                }
                catch (Exception fallbackError)
                {
                    TraceNotificationFailure(fallbackError, "minimal");
                }
            }
            catch (Exception error)
            {
                // Record only the stage and HRESULT, without notification text
                // or launch arguments.
                TraceNotificationFailure(error, failureStage);
                // Notification delivery is best effort. A platform rejection
                // must never propagate into the TDLib update dispatcher.
            }
        }

        private static void TraceNotificationFailure(Exception error, string stage)
        {
            // A contained delivery failure must not overwrite the crash record.
            StartupDiagnostics.Trace("notification.failure=" + stage + ":hresult=0x" +
                error.HResult.ToString("X8", CultureInfo.InvariantCulture));
        }

        private static bool IsToastPayloadError(Exception error)
        {
            return error.HResult == unchecked((int)0x80070057) ||
                string.Equals(error.Message, "The size of the notification content is too large.", StringComparison.OrdinalIgnoreCase);
        }

        private static string BoundToastText(string value, int limit)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var result = new System.Text.StringBuilder(Math.Min(value.Length, limit));
            for (int i = 0; i < value.Length && result.Length < limit; i++)
            {
                char c = value[i];
                if (char.IsHighSurrogate(c))
                {
                    if (i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]) && result.Length + 2 <= limit)
                    {
                        result.Append(c);
                        result.Append(value[++i]);
                    }
                }
                else if (c == '\t' || c == '\n' || c == '\r' ||
                         (c >= 0x20 && c <= 0xD7FF) || (c >= 0xE000 && c <= 0xFFFD))
                {
                    result.Append(c);
                }
            }
            return result.ToString();
        }

        private static string CreateMinimalToastXml(string caption, string message, string launch, string audio)
        {
            // Launch is already XML-escaped by GetLaunch. Preserve the same
            // privacy-filtered text and sound as the original notification.
            return "<toast launch='" + launch + "'><visual><binding template='ToastGeneric'><text><![CDATA[" +
                (caption ?? string.Empty).Replace("]]>", "]]]]><![CDATA[>") +
                "]]></text><text><![CDATA[" + (message ?? string.Empty).Replace("]]>", "]]]]><![CDATA[>") +
                "]]></text></binding></visual>" + audio + "</toast>";
        }


        private string GetTag(Message message)
        {
            return $"{message.Id >> 20}";
        }

        private string GetGroup(Chat chat)
        {
            var group = string.Empty;
            if (chat.Type is ChatTypePrivate privata)
            {
                group = "u" + privata.UserId;
            }
            else if (chat.Type is ChatTypeSecret secret)
            {
                group = "s" + secret.SecretChatId;
            }
            else if (chat.Type is ChatTypeSupergroup supergroup)
            {
                group = "c" + supergroup.SupergroupId;
            }
            else if (chat.Type is ChatTypeBasicGroup basicGroup)
            {
                group = "c" + basicGroup.BasicGroupId;
            }

            return group;
        }

        public string GetLaunch(Chat chat, Message message)
        {
            var launch = string.Format(CultureInfo.InvariantCulture, "msg_id={0}", message.Id >> 20);

            if (chat.Type is ChatTypePrivate privata)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;from_id={1}", launch, privata.UserId);
            }
            else if (chat.Type is ChatTypeSecret secret)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;secret_id={1}", launch, secret.SecretChatId);
            }
            else if (chat.Type is ChatTypeSupergroup supergroup)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;channel_id={1}", launch, supergroup.SupergroupId);
            }
            else if (chat.Type is ChatTypeBasicGroup basicGroup)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;chat_id={1}", launch, basicGroup.BasicGroupId);
            }

            return string.Format(CultureInfo.InvariantCulture, "{0}&amp;session={1}", launch, _protoService.SessionId);
        }

        public string GetLaunch(Chat chat, NotificationTypeNewPushMessage message)
        {
            var launch = string.Format(CultureInfo.InvariantCulture, "msg_id={0}", message.MessageId >> 20);

            if (chat.Type is ChatTypePrivate privata)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;from_id={1}", launch, privata.UserId);
            }
            else if (chat.Type is ChatTypeSecret secret)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;secret_id={1}", launch, secret.SecretChatId);
            }
            else if (chat.Type is ChatTypeSupergroup supergroup)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;channel_id={1}", launch, supergroup.SupergroupId);
            }
            else if (chat.Type is ChatTypeBasicGroup basicGroup)
            {
                launch = string.Format(CultureInfo.InvariantCulture, "{0}&amp;chat_id={1}", launch, basicGroup.BasicGroupId);
            }

            return string.Format(CultureInfo.InvariantCulture, "{0}&amp;session={1}", launch, _protoService.SessionId);
        }

        public Task RegisterAsync() => RegisterCoreAsync(false);

        private async Task RegisterCoreAsync(bool refresh)
        {
            using (await _registrationLock.WaitAsync())
            {
                if (refresh && !_pushRefreshEnabled) return;
                var userId = _protoService.Options.MyId;
                if (userId == 0)
                {
                    StartupDiagnostics.Trace("push.deviceRegistration.skipped=unauthorized");
                    return;
                }
                _pushRefreshEnabled = true;

                var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var lastRegistration = _settings.PushRegisteredUnixTime;
                var registrationExpired = lastRegistration <= 0 || now < lastRegistration || now - lastRegistration >= 24 * 60 * 60;
                // A long-lived session can outlive both the server registration
                // refresh interval and the Windows channel. Do not let the in-memory
                // flag bypass the expiry checks on subsequent registration attempts.
                if (_alreadyRegistered && _pushChannel != null &&
                    _pushChannel.ExpirationTime > DateTimeOffset.UtcNow.AddMinutes(5) &&
                    _settings.PushReceiverId != 0 && !string.IsNullOrEmpty(_settings.PushToken) && !registrationExpired)
                {
                    StartupDiagnostics.Trace("push.deviceRegistration.skipped=alreadyRegistered");
                    SchedulePushRefresh();
                    return;
                }

                _alreadyRegistered = true;
                StartupDiagnostics.Trace("push.deviceRegistration.begin savedReceiver=" + (_settings.PushReceiverId != 0)
                    + " savedChannel=" + !string.IsNullOrEmpty(_settings.PushToken));

                try
                {
                    // Older installs can already have a valid WNS channel and
                    // receiver ID without the LocalSettings receiver-to-session
                    // index introduced for background activation. Rebuild both
                    // account indexes before the same-channel fast path below can
                    // skip registration.
                    var sessionSettings = TLContainer.Current.ResolveAll<ISettingsService>().ToArray();
                    RestoreSessionRoutes(sessionSettings);

                    var channel = await PushNotificationChannelManager.CreatePushNotificationChannelForApplicationAsync();
                    // Keep foreground delivery available even if server registration
                    // fails. Re-registration must not accumulate event handlers.
                    if (_pushChannel != null)
                        _pushChannel.PushNotificationReceived -= OnPushNotificationReceived;
                    _pushChannel = channel;
                    _pushChannel.PushNotificationReceived += OnPushNotificationReceived;
                    StartupDiagnostics.Trace("push.channel.handlerAttached");
                    StartupDiagnostics.Trace("push.deviceRegistration.decision channelChanged=" + (channel.Uri != _settings.PushToken)
                        + " missingReceiver=" + (_settings.PushReceiverId == 0) + " expired=" + registrationExpired);
                    if (channel.Uri != _settings.PushToken || _settings.PushReceiverId == 0 || registrationExpired ||
                        channel.ExpirationTime <= DateTimeOffset.UtcNow.AddMinutes(5))
                    {
                        var ids = new List<long>();
                        var registeredUsers = new HashSet<long>();

                        foreach (var settings in sessionSettings)
                        {
                            var otherUserId = settings.UserId;
                            if (settings.UseTestDC != _settings.UseTestDC || otherUserId <= 0 || otherUserId == userId)
                            {
                                continue;
                            }

                            if (registeredUsers.Add(otherUserId))
                            {
                                ids.Add(otherUserId);
                            }
                        }

                        BaseObject result = null;
                        for (var attempt = 0; attempt < 3; attempt++)
                        {
                            result = await _protoService.SendAsync(new RegisterDevice(new DeviceTokenWindowsPush(channel.Uri), ids));
                            StartupDiagnostics.Trace("push.deviceRegistration.attempt=" + (attempt + 1)
                                + " result=" + (result is Error registerError
                                    ? registerError.Code.ToString()
                                    : result?.GetType().Name ?? "null"));
                            if (result is PushReceiverId) break;
                            if (attempt < 2) await Task.Delay(attempt == 0 ? 1000 : 4000);
                        }

                        if (result is PushReceiverId receiverId)
                        {
                            _settings.PushReceiverId = receiverId.Id;
                            _settings.PushToken = channel.Uri;
                            _settings.PushRegisteredUnixTime = now;
                            StartupDiagnostics.Trace("push.deviceRegistration.success");
                        }
                        else
                        {
                            var error = result as Error;
                            Logs.Logger.Error(Logs.Target.Notifications, "WNS RegisterDevice failed: " + (error == null ? result?.GetType().Name ?? "null" : error.Code.ToString()));
                            _settings.PushReceiverId = 0;
                            _settings.PushToken = null;
                            _settings.PushRegisteredUnixTime = 0;
                            _alreadyRegistered = false;
                            SchedulePushRefresh(true);
                            return;
                        }
                    }
                    else
                    {
                        StartupDiagnostics.Trace("push.deviceRegistration.skipped=unchangedRecentChannel");
                    }

                }
                catch (Exception ex)
                {
                    Logs.Logger.Error(Logs.Target.Notifications, "WNS channel registration failed: " + ex.GetType().Name);
                    StartupDiagnostics.Trace("push.deviceRegistration.exception=" + ex.GetType().Name + " hresult=" + ex.HResult.ToString("X8"));
                    _alreadyRegistered = false;
                    _settings.PushToken = null;
                    _settings.PushReceiverId = 0;
                    _settings.PushRegisteredUnixTime = 0;
                }
                SchedulePushRefresh(!_alreadyRegistered);
            }
        }

        private static void RestoreSessionRoutes(IEnumerable<ISettingsService> sessionSettings)
        {
            foreach (var settings in sessionSettings)
            {
                var userId = settings.UserId;
                if (userId > 0)
                {
                    settings.UserId = userId;
                }

                var pushReceiverId = settings.PushReceiverId;
                if (pushReceiverId > 0)
                {
                    settings.PushReceiverId = pushReceiverId;
                }
            }
        }

        private async void OnPushNotificationReceived(PushNotificationChannel sender, PushNotificationReceivedEventArgs args)
        {
            StartupDiagnostics.Trace("push.foreground.received type=" + args.NotificationType);
            if (args.NotificationType == PushNotificationType.Raw)
            {
                try
                {
                    var payload = args.RawNotification?.Content;
                    if (string.IsNullOrEmpty(payload)) return;
                    var receiver = Client.Execute(new GetPushReceiverId(payload)) as PushReceiverId;
                    // Windows can reuse the application channel for several accounts.
                    if (receiver == null || receiver.Id != _settings.PushReceiverId) return;
                    // Only the owning account may consume the raw notification.
                    args.Cancel = true;
                    StartupDiagnostics.Trace("push.foreground.raw.cancelled=true");
                    var result = await _protoService.SendAsync(new ProcessPushNotification(payload));
                    StartupDiagnostics.Trace("push.running.raw.process=" + result?.GetType().Name);
                    await DrainNotificationWorkAsync();
                }
                catch (Exception error) { TraceNotificationFailure(error, "rawPush"); }
            }
        }

        private async Task EnsureToastCollectionAsync(User user)
        {
            if (user == null) return;
            await _toastCollectionGate.WaitAsync();
            try
            {
                var displayName = user.GetFullName();
                if (_toastCollectionUserId == user.Id &&
                    string.Equals(_toastCollectionDisplayName, displayName, StringComparison.Ordinal)) return;

                var launchArg = $"session={_sessionService.Id}&user_id={user.Id}";
                var icon = new Uri("ms-appx:///Assets/Logos/Square44x44Logo.png");

#if DEBUG
                displayName += " BETA";
#endif

                var sessionId = _sessionService.Id;
                // Toast collection registration can perform synchronous work before returning its async operation.
                await Task.Run(async () =>
                {
                    var collection = new ToastCollection($"{sessionId}", displayName, launchArg, icon);
                    await ToastNotificationManager.GetDefault().GetToastCollectionManager().SaveToastCollectionAsync(collection);
                });
                _toastCollectionUserId = user.Id;
                _toastCollectionDisplayName = displayName;
            }
            finally { _toastCollectionGate.Release(); }
        }

        private async Task<ToastNotificationHistory> GetCollectionHistoryAsync()
        {
            try
            {
                var collectionHistory = await ToastNotificationManager.GetDefault().GetHistoryForToastCollectionIdAsync($"{_sessionService.Id}");
                if (collectionHistory == null)
                {
                    collectionHistory = ToastNotificationManager.History;
                }

                return collectionHistory;
            }
            catch
            {
                return ToastNotificationManager.History;
            }
        }

        public async Task UnregisterAsync()
        {
            using (await _registrationLock.WaitAsync())
            {
                StopPushRefresh();
                if (_pushChannel != null)
                {
                    _pushChannel.PushNotificationReceived -= OnPushNotificationReceived;
                    _pushChannel = null;
                }
                _alreadyRegistered = false;
                _settings.PushToken = null;
            }
        }

        public async Task CloseAsync()
        {
            using (await _registrationLock.WaitAsync())
            {
                StopPushRefresh();
                // The channel is shared; detach only this account's handler.
                if (_pushChannel != null)
                {
                    _pushChannel.PushNotificationReceived -= OnPushNotificationReceived;
                    _pushChannel = null;
                }
                _alreadyRegistered = false;
            }
        }
        private readonly TaskCompletionSource<AuthorizationState> _authorizationStateTask = new TaskCompletionSource<AuthorizationState>();

        public void Handle(UpdateAuthorizationState update)
        {
            if (update.AuthorizationState is AuthorizationStateLoggingOut)
            {
                _notificationSnapshot = null;
                var values = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
                var prefix = "DeliveredNotification." + _sessionService.Id + ".";
                foreach (var key in values.Keys.Where(x => x.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
                    values.Remove(key);
            }
            switch (update.AuthorizationState)
            {
                case AuthorizationStateWaitTdlibParameters waitTdlibParameters:
                    break;
                default:
                    _authorizationStateTask.TrySetResult(update.AuthorizationState);
                    break;
            }
        }

        public async Task ProcessAsync(Dictionary<string, string> data)
        {
            var state = _protoService.GetAuthorizationState();
            if (!(state is AuthorizationStateReady))
            {
                state = await _authorizationStateTask.Task;
            }

            if (!(state is AuthorizationStateReady))
            {
                return;
            }

            if (data.TryGetValue("action", out string callAction) && callAction == "declineCall")
            {
                if (!data.TryGetValue("session", out string sessionText) || !int.TryParse(sessionText, out int sessionId)
                    || sessionId != _protoService.SessionId || !data.TryGetValue("call_id", out string callText)
                    || !int.TryParse(callText, out int callId)) return;
                await TLContainer.Current.Resolve<IVoIPService>(_protoService.SessionId).HandleIncomingCallActionAsync(callId, false);
                return;
            }

            if (data.TryGetValue("action", out string action))
            {
                var chat = default(Chat);
                if (data.TryGetValue("from_id", out string from_id) && int.TryParse(from_id, out int fromId))
                {
                    chat = await _protoService.SendAsync(new CreatePrivateChat(fromId, false)) as Chat;
                }
                else if (data.TryGetValue("channel_id", out string channel_id) && int.TryParse(channel_id, out int channelId))
                {
                    chat = await _protoService.SendAsync(new CreateSupergroupChat(channelId, false)) as Chat;
                }
                else if (data.TryGetValue("chat_id", out string chat_id) && int.TryParse(chat_id, out int chatId))
                {
                    chat = await _protoService.SendAsync(new CreateBasicGroupChat(chatId, false)) as Chat;
                }

                if (chat == null)
                {
                    return;
                }

                if (string.Equals(action, "reply", StringComparison.OrdinalIgnoreCase) && data.TryGetValue("input", out string text))
                {
                    var messageText = text.Replace("\r\n", "\n").Replace('\v', '\n').Replace('\r', '\n');
                    var formatted = Client.Execute(new ParseMarkdown(new FormattedText(messageText, new TextEntity[0]))) as FormattedText;

                    var replyToMsgId = data.ContainsKey("msg_id") ? long.Parse(data["msg_id"]) << 20 : 0;
                    var response = await _protoService.SendAsync(new SendMessage(chat.Id, null, Amugram.Common.TdExtensions.CreateLegacyReplyTo(replyToMsgId), Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, true, null), null, Amugram.Common.TdExtensions.CreateLegacyInputMessageText(formatted, false, false)));

                    if (chat.Type is ChatTypePrivate && chat.LastMessage != null)
                    {
                        await _protoService.SendAsync(Amugram.Common.TdExtensions.CreateLegacyViewMessages(chat.Id, 0, new long[] { chat.LastMessage.Id }, true));
                    }
                }
                else if (string.Equals(action, "markasread", StringComparison.OrdinalIgnoreCase))
                {
                    if (chat.LastMessage == null)
                    {
                        return;
                    }

                    await _protoService.SendAsync(Amugram.Common.TdExtensions.CreateLegacyViewMessages(chat.Id, 0, new long[] { chat.LastMessage.Id }, true));
                }
            }
        }

















        private string GetCaption(Chat chat)
        {
            if (chat.Type is ChatTypeSecret)
            {
                return Strings.Resources.AppName;
            }

            return _protoService.GetTitle(chat);
        }

        private string GetContent(Chat chat, Message message)
        {
            if (chat.Type is ChatTypeSecret)
            {
                return Strings.Resources.YouHaveNewMessage;
            }

            return UpdateFromLabel(chat, message) + GetBriefLabel(chat, message);
        }

        private string GetContent(Chat chat, NotificationTypeNewPushMessage message)
        {
            if (chat.Type is ChatTypeSecret)
            {
                return Strings.Resources.YouHaveNewMessage;
            }

            return UpdateFromLabel(chat, message) + GetBriefLabel(chat, message);
        }

        private string GetPhoto(Chat chat, MessageSender sender)
        {
            var senderPhoto = sender is MessageSenderUser person
                ? _protoService.GetUser(person.UserId)?.ProfilePhoto?.Small
                : sender is MessageSenderChat channel ? _protoService.GetChat(channel.ChatId)?.Photo?.Small : null;
            var picture = Toast.GetPhotoUri(senderPhoto);
            return string.IsNullOrEmpty(picture) ? Toast.GetPhotoUri(chat.Photo?.Small) : picture;
        }



        private string GetBriefLabel(Chat chat, Message value)
        {
            switch (value.Content)
            {
                case MessageAnimation animation:
                    return animation.Caption.Text;
                case MessageAudio audio:
                    return audio.Caption.Text;
                case MessageDocument document:
                    return document.Caption.Text;
                case MessagePhoto photo:
                    return photo.Caption.Text;
                case MessageVideo video:
                    return video.Caption.Text;
                case MessageVoiceNote voiceNote:
                    return voiceNote.Caption.Text;

                case MessageText text:
                    return text.Text.Text;

                case MessageDice dice:
                    return dice.Emoji;
            }

            return string.Empty;
        }

        private string GetBriefLabel(Chat chat, NotificationTypeNewPushMessage value)
        {
            switch (value.Content)
            {
                case PushMessageContentAnimation animation:
                    return animation.Caption;
                case PushMessageContentPhoto photo:
                    return photo.Caption;
                case PushMessageContentVideo video:
                    return video.Caption;

                case PushMessageContentText text:
                    return text.Text;
            }

            return string.Empty;
        }

        private string UpdateFromLabel(Chat chat, Message message)
        {
            if (message.IsService())
            {
                return MessageService.GetText(new ViewModels.MessageViewModel(_protoService, null, null, message));
            }

            var result = string.Empty;

            if (ShowFrom(_protoService, chat, message, out User from))
            {
                if (!string.IsNullOrEmpty(from.FirstName))
                {
                    result = $"{from.FirstName.Trim()}: ";
                }
                else if (!string.IsNullOrEmpty(from.LastName))
                {
                    result = $"{from.LastName.Trim()}: ";
                }
                else if (!string.IsNullOrEmpty(from.GetActiveUsername()))
                {
                    result = $"{from.GetActiveUsername().Trim()}: ";
                }
                else if (from.Type is UserTypeDeleted)
                {
                    result = $"{Strings.Resources.HiddenName}: ";
                }
                else
                {
                    result = $"{from.Id}: ";
                }
            }

            if (message.Content is MessageGame gameMedia)
            {
                return result + "\uD83C\uDFAE " + gameMedia.Game.Title;
            }
            if (message.Content is MessageExpiredVideo)
            {
                return result + Strings.Resources.AttachVideoExpired;
            }
            else if (message.Content is MessageExpiredPhoto)
            {
                return result + Strings.Resources.AttachPhotoExpired;
            }
            else if (message.Content is MessageVideoNote)
            {
                return result + Strings.Resources.AttachRound;
            }
            else if (message.Content is MessageSticker sticker)
            {
                if (string.IsNullOrEmpty(sticker.Sticker.Emoji))
                {
                    return result + Strings.Resources.AttachSticker;
                }

                return result + $"{sticker.Sticker.Emoji} {Strings.Resources.AttachSticker}";
            }

            string GetCaption(string caption)
            {
                return string.IsNullOrEmpty(caption) ? string.Empty : ", ";
            }

            if (message.Content is MessageVoiceNote voiceNote)
            {
                return result + Strings.Resources.AttachAudio + GetCaption(voiceNote.Caption.Text);
            }
            else if (message.Content is MessageVideo video)
            {
                return result + (video.IsSecret ? Strings.Resources.AttachDestructingVideo : Strings.Resources.AttachVideo) + GetCaption(video.Caption.Text);
            }
            else if (message.Content is MessageAnimation animation)
            {
                return result + Strings.Resources.AttachGif + GetCaption(animation.Caption.Text);
            }
            else if (message.Content is MessageAudio audio)
            {
                var performer = string.IsNullOrEmpty(audio.Audio.Performer) ? null : audio.Audio.Performer;
                var title = string.IsNullOrEmpty(audio.Audio.Title) ? null : audio.Audio.Title;

                if (performer == null && title == null)
                {
                    return result + Strings.Resources.AttachMusic + GetCaption(audio.Caption.Text);
                }
                else
                {
                    return $"{result}{performer ?? Strings.Resources.AudioUnknownArtist} - {title ?? Strings.Resources.AudioUnknownTitle}" + GetCaption(audio.Caption.Text);
                }
            }
            else if (message.Content is MessageDocument document)
            {
                if (string.IsNullOrEmpty(document.Document.FileName))
                {
                    return result + Strings.Resources.AttachDocument + GetCaption(document.Caption.Text);
                }

                return result + document.Document.FileName + GetCaption(document.Caption.Text);
            }
            else if (message.Content is MessageInvoice invoice)
            {
                return result + invoice.ProductInfo?.Title;
            }
            else if (message.Content is MessageContact)
            {
                return result + Strings.Resources.AttachContact;
            }
            else if (message.Content is MessageLocation location)
            {
                return result + (location.GetLivePeriodCompat() > 0 ? Strings.Resources.AttachLiveLocation : Strings.Resources.AttachLocation);
            }
            else if (message.Content is MessageVenue vanue)
            {
                return result + Strings.Resources.AttachLocation;
            }
            else if (message.Content is MessagePhoto photo)
            {
                return result + (photo.IsSecret ? Strings.Resources.AttachDestructingPhoto : Strings.Resources.AttachPhoto) + GetCaption(photo.Caption.Text);
            }
            else if (message.Content is MessagePoll poll)
            {
                return result + "\uD83D\uDCCA " + poll.Poll.Question.Text;
            }
            else if (message.Content is MessageCall call)
            {
                return result + call.ToOutcomeText(message.IsOutgoing);
            }
            else if (message.Content is MessageUnsupported)
            {
                return result + Strings.Resources.UnsupportedAttachment;
            }

            return result;
        }

        private string UpdateFromLabel(Chat chat, NotificationTypeNewPushMessage message)
        {
            //if (message.IsService())
            //{
            //return MessageService.GetText(new ViewModels.MessageViewModel(_protoService, null, null, message));
            //}

            var result = string.Empty;

            if (_protoService.TryGetUser(message.SenderId, out User senderUser))
            {
                if (ShowFrom(chat))
                {
                    if (!string.IsNullOrEmpty(senderUser.FirstName))
                    {
                        result = $"{senderUser.FirstName.Trim()}: ";
                    }
                    else if (!string.IsNullOrEmpty(senderUser.LastName))
                    {
                        result = $"{senderUser.LastName.Trim()}: ";
                    }
                    else if (!string.IsNullOrEmpty(senderUser.GetActiveUsername()))
                    {
                        result = $"{senderUser.GetActiveUsername().Trim()}: ";
                    }
                    else if (senderUser.Type is UserTypeDeleted)
                    {
                        result = $"{Strings.Resources.HiddenName}: ";
                    }
                    else
                    {
                        result = $"{senderUser.Id}: ";
                    }
                }
            }
            else if (ShowFrom(chat))
            {
                result = $"{message.SenderName}: ";
            }

            string FormatPinned(string key)
            {
                if (chat?.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel)
                {
                    return string.Format(key, string.Empty).Trim(' ');
                }

                return string.Format(key, message.SenderName);
            }

            if (message.Content is PushMessageContentGame gameMedia)
            {
                if (gameMedia.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedGameChannel);
                }

                return result + "\uD83C\uDFAE " + gameMedia.Title;
            }
            else if (message.Content is PushMessageContentVideoNote videoNote)
            {
                if (videoNote.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedRoundChannel);
                }

                return result + Strings.Resources.AttachRound;
            }
            else if (message.Content is PushMessageContentSticker sticker)
            {
                if (sticker.IsPinned)
                {
                    if (string.IsNullOrEmpty(sticker.Sticker?.Emoji))
                    {
                        return FormatPinned(Strings.Resources.NotificationActionPinnedStickerChannel);
                    }

                    return FormatPinned(string.Format(Strings.Resources.NotificationActionPinnedStickerEmojiChannel, "{0}", sticker.Emoji));
                }

                if (string.IsNullOrEmpty(sticker.Sticker?.Emoji))
                {
                    return result + Strings.Resources.AttachSticker;
                }

                return result + $"{sticker.Sticker.Emoji} {Strings.Resources.AttachSticker}";
            }

            string GetCaption(string caption)
            {
                return string.IsNullOrEmpty(caption) ? string.Empty : $", {caption}";
            }

            if (message.Content is PushMessageContentVoiceNote voiceNote)
            {
                if (voiceNote.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedVoiceChannel);
                }

                return result + Strings.Resources.AttachAudio;
            }
            else if (message.Content is PushMessageContentVideo video)
            {
                if (video.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedVideoChannel);
                }

                return result + (video.IsSecret ? Strings.Resources.AttachDestructingVideo : Strings.Resources.AttachVideo) + GetCaption(video.Caption);
            }
            else if (message.Content is PushMessageContentAnimation animation)
            {
                if (animation.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedGifChannel);
                }

                return result + Strings.Resources.AttachGif + GetCaption(animation.Caption);
            }
            else if (message.Content is PushMessageContentAudio audio)
            {
                if (audio.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedMusicChannel);
                }

                var performer = string.IsNullOrEmpty(audio.Audio?.Performer) ? null : audio.Audio.Performer;
                var title = string.IsNullOrEmpty(audio.Audio?.Title) ? null : audio.Audio.Title;

                if (performer == null || title == null)
                {
                    return result + Strings.Resources.AttachMusic;
                }
                else
                {
                    return $"{result}{performer} - {title}";
                }
            }
            else if (message.Content is PushMessageContentDocument document)
            {
                if (document.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedFileChannel);
                }

                if (string.IsNullOrEmpty(document.Document?.FileName))
                {
                    return result + Strings.Resources.AttachDocument;
                }

                return result + document.Document.FileName;
            }
            else if (message.Content is PushMessageContentInvoice invoice)
            {
                if (invoice.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedInvoiceChannel);
                }

                return result + invoice.Price;
            }
            else if (message.Content is PushMessageContentContact contact)
            {
                if (contact.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedContactChannel);
                }

                return result + Strings.Resources.AttachContact;
            }
            else if (message.Content is PushMessageContentLocation location)
            {
                if (location.IsPinned)
                {
                    return FormatPinned(location.IsLive ? Strings.Resources.NotificationActionPinnedGeoLiveChannel : Strings.Resources.NotificationActionPinnedGeoChannel);
                }

                return result + (location.IsLive ? Strings.Resources.AttachLiveLocation : Strings.Resources.AttachLocation);
            }
            else if (message.Content is PushMessageContentPhoto photo)
            {
                if (photo.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedPhotoChannel);
                }

                return result + (photo.IsSecret ? Strings.Resources.AttachDestructingPhoto : Strings.Resources.AttachPhoto) + GetCaption(photo.Caption);
            }
            else if (message.Content is PushMessageContentPoll poll)
            {
                if (poll.IsPinned)
                {
                    return FormatPinned(Strings.Resources.NotificationActionPinnedPollChannel);
                }

                return result + "\uD83D\uDCCA " + poll.Question;
            }
            // Service messages
            else if (message.Content is PushMessageContentBasicGroupChatCreate)
            {
                return Strings.Resources.NotificationInvitedToGroup;
            }
            else if (message.Content is PushMessageContentChatAddMembers)
            {

            }
            else if (message.Content is PushMessageContentChatChangePhoto)
            {
                if (chat?.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel)
                {
                    return Strings.Resources.ActionChannelChangedPhoto;
                }

                //Strings.Resources.NotificationMessageAlbum
                //return Strings.Resources.ActionChangedPhoto.Replace("un1", from.GetFullName());
            }
            else if (message.Content is PushMessageContentChatChangeTitle chatChangeTitle)
            {
                if (chat?.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel)
                {
                    return Strings.Resources.ActionChannelChangedTitle.Replace("un2", chatChangeTitle.Title);
                }

                //return Strings.Resources.ActionChangedTitle.Replace("un1", from.GetFullName()).Replace("un2", chatChangeTitle.Title);
            }
            else if (message.Content is PushMessageContentChatDeleteMember)
            {

            }
            else if (message.Content is PushMessageContentChatJoinByLink)
            {
                //return Strings.Resources.ActionInviteUser.Replace("un1", from.GetFullName());
            }
            else if (message.Content is PushMessageContentContactRegistered)
            {
                //return string.Format(Strings.Resources.NotificationContactJoined, from.GetFullName());
            }
            else if (message.Content is PushMessageContentGameScore)
            {
                return Strings.Resources.NotificationMessageGame;
            }
            else if (message.Content is PushMessageContentHidden)
            {
                return Strings.Resources.YouHaveNewMessage;
            }
            else if (message.Content is PushMessageContentMediaAlbum)
            {
                return Strings.Resources.NotificationMessageAlbum;
            }
            else if (message.Content is PushMessageContentMessageForwards forwards)
            {
                //return string.Format(Strings.Resources.NotificationMessageForwardFew, Locale.Declension("messages", forwards.TotalCount));
            }
            else if (message.Content is PushMessageContentScreenshotTaken)
            {
                return Strings.Resources.ActionTakeScreenshoot;
            }

            return result;
        }

        private bool ShowFrom(ICacheService cacheService, Chat chat, Message message, out User senderUser)
        {
            if (message.IsService())
            {
                senderUser = null;
                return false;
            }

            if (message.IsOutgoing)
            {
                return cacheService.TryGetUser(message.SenderId, out senderUser);
            }

            if (chat.Type is ChatTypeBasicGroup)
            {
                return cacheService.TryGetUser(message.SenderId, out senderUser);
            }

            if (chat.Type is ChatTypeSupergroup supergroup)
            {
                senderUser = null;
                return !supergroup.IsChannel && cacheService.TryGetUser(message.SenderId, out senderUser);
            }

            senderUser = null;
            return false;
        }

        private bool ShowFrom(Chat chat)
        {
            if (chat.Type is ChatTypeBasicGroup)
            {
                return true;
            }

            if (chat.Type is ChatTypeSupergroup supergroup)
            {
                return !supergroup.IsChannel;
            }

            return false;
        }

        private void BeginOnUIThread(Action action, Action fallback = null)
        {
            var dispatcher = WindowContext.Default()?.Dispatcher;
            if (dispatcher != null)
            {
                dispatcher.Dispatch(action);
            }
            else if (fallback != null)
            {
                fallback();
            }
            else
            {
                //try
                //{
                //    action();
                //}
                //catch { }
            }
        }



        public void SetMuteFor(Chat chat, int muteFor)
        {
            var settings = chat.NotificationSettings;
            var scope = _protoService.GetScopeNotificationSettings(chat);

            var useDefault = muteFor == scope.MuteFor || muteFor > 366 * 24 * 60 * 60 && scope.MuteFor > 366 * 24 * 60 * 60;
            if (useDefault)
            {
                muteFor = scope.MuteFor;
            }

            _protoService.Send(new SetChatNotificationSettings(chat.Id,
                new ChatNotificationSettings(
                    useDefault, muteFor,
                    settings.UseDefaultSound, settings.SoundId,
                    settings.UseDefaultShowPreview, settings.ShowPreview,
                    settings.UseDefaultMuteStories, settings.MuteStories,
                    settings.UseDefaultStorySound, settings.StorySoundId,
                    settings.UseDefaultShowStoryPoster, settings.ShowStoryPoster,
                    settings.UseDefaultDisablePinnedMessageNotifications, settings.DisablePinnedMessageNotifications,
                    settings.UseDefaultDisableMentionNotifications, settings.DisableMentionNotifications)));
        }
    }
}
