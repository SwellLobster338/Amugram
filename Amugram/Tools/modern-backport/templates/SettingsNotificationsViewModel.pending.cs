using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Views.Settings;
using Amugram.Views;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsNotificationsViewModel : TLMultipleViewModelBase, IHandle<UpdateScopeNotificationSettings>, IHandle<UpdateOption>
    {
        private readonly IVibrationService _vibrationService;

        private bool _suppressUpdating;

        public SettingsNotificationsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IVibrationService vibrationService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _vibrationService = vibrationService;

            Scopes = new MvxObservableCollection<SettingsNotificationsScope>
            {
                new SettingsNotificationsScope(protoService, typeof(NotificationSettingsScopePrivateChats), LocaleService.Current.GetString("Desktop.NotificationsPrivateChats")),
                new SettingsNotificationsScope(protoService, typeof(NotificationSettingsScopeGroupChats), LocaleService.Current.GetString("Desktop.NotificationsGroups")),
                new SettingsNotificationsScope(protoService, typeof(NotificationSettingsScopeChannelChats), LocaleService.Current.GetString("Desktop.NotificationsChannels")),
            };

            foreach (var scope in Scopes)
            {
                Children.Add(scope);
            }

            ResetCommand = new RelayCommand(ResetExecute);

            Aggregator.Subscribe(this);
            PropertyChanged += OnPropertyChanged;
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            foreach (var scope in Scopes)
            {
                scope.Update();
            }

            IsVibrationAvailable = await _vibrationService.GetAvailabilityAsync();
        }

        private async void OnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (_suppressUpdating)
            {
                return;
            }

            if (e.PropertyName.Equals(nameof(InAppVibrate)) && InAppVibrate && IsVibrationAvailable)
            {
                await _vibrationService.VibrateAsync();
            }
        }

        public MvxObservableCollection<SettingsNotificationsScope> Scopes { get; private set; }
        public Windows.UI.Xaml.Visibility IsAllAccountsAvailable => TLContainer.Current.Resolve<ILifetimeService>().Items.Count > 1
            ? Windows.UI.Xaml.Visibility.Visible : Windows.UI.Xaml.Visibility.Collapsed;

        #region InApp

        private bool _isVibrationAvailable;
        public bool IsVibrationAvailable
        {
            get
            {
                return _isVibrationAvailable;
            }
            set
            {
                Set(ref _isVibrationAvailable, value);
            }
        }

        public bool InAppFlash
        {
            get
            {
                return Settings.Notifications.InAppFlash;
            }
            set
            {
                Settings.Notifications.InAppFlash = value;
                RaisePropertyChanged();
            }
        }

        public bool InAppSounds
        {
            get
            {
                return Settings.Notifications.InAppSounds;
            }
            set
            {
                Settings.Notifications.InAppSounds = value;
                RaisePropertyChanged();
            }
        }

        public bool InAppVibrate
        {
            get
            {
                return Settings.Notifications.InAppVibrate;
            }
            set
            {
                Settings.Notifications.InAppVibrate = value;
                RaisePropertyChanged();
            }
        }

        public bool InAppPreview
        {
            get
            {
                return Settings.Notifications.InAppPreview;
            }
            set
            {
                Settings.Notifications.InAppPreview = value;
                RaisePropertyChanged();
            }
        }

        #endregion

        public bool IsContactEnabled
        {
            get
            {
                return !CacheService.Options.DisableContactRegisteredNotifications && Settings.Notifications.IsContactEnabled;
            }
            set
            {
                CacheService.Options.DisableContactRegisteredNotifications = !(Settings.Notifications.IsContactEnabled = value);
                RaisePropertyChanged();
            }
        }

        public bool IsPinnedEnabled
        {
            get
            {
                return !CacheService.Options.DisablePinnedMessageNotifications && Settings.Notifications.IsPinnedEnabled;
            }
            set
            {
                CacheService.Options.DisablePinnedMessageNotifications = !(Settings.Notifications.IsPinnedEnabled = value);
                RaisePropertyChanged();
            }
        }

        public bool IsAllAccountsNotifications
        {
            get
            {
                return SettingsService.Current.IsAllAccountsNotifications;
            }
            set
            {
                SettingsService.Current.IsAllAccountsNotifications = value;
                RaisePropertyChanged();
            }
        }

        public bool IncludeMutedChats
        {
            get
            {
                return Settings.Notifications.IncludeMutedChats;
            }
            set
            {
                Settings.Notifications.IncludeMutedChats = value;
                RaisePropertyChanged();

                var unreadCount = CacheService.GetUnreadCount(new ChatListMain());
                Aggregator.Publish(unreadCount.UnreadChatCount);
                Aggregator.Publish(unreadCount.UnreadMessageCount);
            }
        }

        public bool CountUnreadMessages
        {
            get
            {
                return Settings.Notifications.CountUnreadMessages;
            }
            set
            {
                Settings.Notifications.CountUnreadMessages = value;
                RaisePropertyChanged();

                var unreadCount = CacheService.GetUnreadCount(new ChatListMain());
                Aggregator.Publish(unreadCount.UnreadChatCount);
                Aggregator.Publish(unreadCount.UnreadMessageCount);
            }
        }

        public void Handle(UpdateScopeNotificationSettings update)
        {
            foreach (var scope in Scopes)
            {
                scope.Update(update);
            }
        }

        public void Handle(UpdateOption update)
        {
            if (update.Name == "disable_contact_registered_notifications")
            {
                BeginOnUIThread(() => RaisePropertyChanged(() => IsContactEnabled));
            }
            else if (update.Name == "disable_pinned_message_notifications")
            {
                BeginOnUIThread(() => RaisePropertyChanged(() => IsPinnedEnabled));
            }
        }

        public RelayCommand ResetCommand { get; }
        private async void ResetExecute()
        {
            var confirm = await MessagePopup.ShowAsync(Strings.Resources.ResetNotificationsAlert, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm == ContentDialogResult.Primary)
            {
                var response = await ProtoService.SendAsync(new ResetAllNotificationSettings());
                if (!(response is Ok))
                {
                    if (response is Error error)
                    {
                        await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK, null);
                    }
                    return;
                }

                _suppressUpdating = true;
                InAppSounds = true;
                InAppPreview = true;
                InAppVibrate = true;
                _suppressUpdating = false;

                foreach (var scope in Scopes)
                {
                    scope.Update();
                }
            }
        }
    }

    public class SettingsNotificationsScope : TLViewModelBase
    {
        private readonly Type _type;
        private readonly string _title;

        public SettingsNotificationsScope(IProtoService protoService, Type type, string title)
            : base(protoService, null, null, null)
        {
            _type = type;
            _title = title;
        }

        public string Title => _title;
        public string Glyph => _type == typeof(NotificationSettingsScopePrivateChats) ? "\uE77B"
            : _type == typeof(NotificationSettingsScopeGroupChats) ? "\uE716" : "\uE789";
        public int MuteFor => _notificationSettings?.MuteFor ?? 0;
        public long SoundId => _notificationSettings?.SoundId ?? -1;
        public string SoundTitle => Sound;

        private bool _alert;
        public bool Alert
        {
            get { return _alert; }
            set { Set(ref _alert, value); }
        }

        private bool _preview;
        public bool Preview
        {
            get { return _preview; }
            set { Set(ref _preview, value); }
        }

        private string _sound;
        public string Sound
        {
            get { return _sound; }
            set { Set(ref _sound, value); }
        }

        private string _exceptionsCount;
        public string ExceptionsCount
        {
            get { return _exceptionsCount; }
            set { Set(ref _exceptionsCount, value); }
        }

        private ScopeNotificationSettings _notificationSettings;
        private DateTimeOffset _notificationSettingsReceivedAt;
        private bool _isSaving;

        public bool IsEditable => _notificationSettings != null && !_isSaving;

        private void ApplySettings(ScopeNotificationSettings settings)
        {
            _notificationSettings = settings;
            _notificationSettingsReceivedAt = DateTimeOffset.UtcNow;
            Alert = settings.MuteFor == 0;
            Preview = settings.ShowPreview;
            RaisePropertyChanged(nameof(MuteFor));
            RaisePropertyChanged(nameof(SoundId));
            ReloadSound();
            RaisePropertyChanged(() => IsEditable);
        }
        private async void ReloadSound()
        {
            var id = SoundId;
            Sound = id == 0 ? LocaleService.Current.GetString("Desktop.NoSound") : Strings.Resources.SoundDefault;
            RaisePropertyChanged(nameof(SoundTitle));
            if (id <= 0) return;
            try
            {
                var result = await ProtoService.SendAsync(new GetSavedNotificationSound(id));
                if (id == SoundId && result is NotificationSound sound)
                {
                    Sound = string.IsNullOrEmpty(sound.Title) ? Strings.Resources.SoundDefault : sound.Title;
                    RaisePropertyChanged(nameof(SoundTitle));
                }
            }
            catch (Exception ex) { Logs.Logger.Error(Logs.Target.API, ex.Message); }
        }

        internal static ScopeNotificationSettings CreateUpdatedSettings(ScopeNotificationSettings current, bool alert, bool preview, int elapsedSeconds = 0)
        {
            // Keep timed mutes and every parameter not edited by this page.
            var muteFor = alert ? 0 : current.MuteFor > 0
                ? current.MuteFor == int.MaxValue ? int.MaxValue : Math.Max(0, current.MuteFor - elapsedSeconds)
                : int.MaxValue;
            return new ScopeNotificationSettings(muteFor, current.SoundId, preview,
                current.UseDefaultMuteStories, current.MuteStories, current.StorySoundId,
                current.ShowStoryPoster, current.DisablePinnedMessageNotifications,
                current.DisableMentionNotifications);
        }

        public void Reset()
        {
            Alert = true;
            Preview = true;
            Sound = string.Empty;
        }

        public void Update(UpdateScopeNotificationSettings update)
        {
            if (update.Scope.GetType() == _type)
            {
                BeginOnUIThread(() =>
                {
                    ApplySettings(update.NotificationSettings);
                });
            }
        }

        public void Update()
        {
            ProtoService.Send(new GetScopeNotificationSettings(GetScope()), result =>
            {
                if (result is ScopeNotificationSettings settings)
                {
                    BeginOnUIThread(() =>
                    {
                        ApplySettings(settings);
                    });
                }
            });

            ProtoService.Send(new GetChatNotificationSettingsExceptions(GetScope(), false), result =>
            {
                if (result is Telegram.Td.Api.Chats chats)
                {
                    BeginOnUIThread(() =>
                    {
                        ExceptionsCount = Locale.Declension("Chats", chats.ChatIds.Count);
                    });
                }
            });
        }

        public RelayCommand SendCommand { get; }
        public async void SendExecute()
        {
            try
            {
                var result = await SaveAsync();
                if (result is Error error) await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK, null);
            }
            catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK, null); }
        }
        internal async Task<BaseObject> SaveAsync(int? muteFor = null, long? soundId = null)
        {
            if (!IsEditable)
            {
                return new Error(400, Strings.Resources.Loading);
            }

            var elapsed = (int)Math.Min(int.MaxValue, Math.Max(0,
                (DateTimeOffset.UtcNow - _notificationSettingsReceivedAt).TotalSeconds));
            var settings = CreateUpdatedSettings(_notificationSettings, Alert, Preview, elapsed);
            if (muteFor.HasValue) settings.MuteFor = Math.Max(0, muteFor.Value);
            if (soundId.HasValue) settings.SoundId = soundId.Value;
            var receivedAt = _notificationSettingsReceivedAt;
            _isSaving = true;
            RaisePropertyChanged(() => IsEditable);
            try
            {
                var response = await ProtoService.SendAsync(new SetScopeNotificationSettings(GetScope(), settings));
                if (response is Ok)
                {
                    ApplySettings(settings);
                }
                else
                {
                    ApplySettings(_notificationSettings);
                    _notificationSettingsReceivedAt = receivedAt;
                }
                return response;
            }
            catch
            {
                ApplySettings(_notificationSettings);
                _notificationSettingsReceivedAt = receivedAt;
                throw;
            }
            finally
            {
                _isSaving = false;
                RaisePropertyChanged(() => IsEditable);
            }
        }

        public RelayCommand ExceptionsCommand { get; }
        public void ExceptionsExecute()
        {
            switch (GetScope())
            {
                case NotificationSettingsScopePrivateChats privateChats:
                    NavigationService.Navigate(typeof(SettingsNotificationsExceptionsPage), SettingsNotificationsExceptionsScope.PrivateChats);
                    break;
                case NotificationSettingsScopeGroupChats groupChats:
                    NavigationService.Navigate(typeof(SettingsNotificationsExceptionsPage), SettingsNotificationsExceptionsScope.GroupChats);
                    break;
                case NotificationSettingsScopeChannelChats channelChats:
                    NavigationService.Navigate(typeof(SettingsNotificationsExceptionsPage), SettingsNotificationsExceptionsScope.ChannelChats);
                    break;
            }
        }

        private NotificationSettingsScope GetScope()
        {
            return Activator.CreateInstance(_type) as NotificationSettingsScope;
        }
    }
}
