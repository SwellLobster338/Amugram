using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Services;
using Amugram.Services.Settings;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsDataAutoViewModel : TLViewModelBase
    {
        private AutoDownloadType _type;
        private bool _initializing = true;
        public bool AutoSave { get; set; }
        public event System.EventHandler PreferencesChanged;
        private void AutoSaveIfReady()
        {
            if (AutoSave && !_initializing) ApplyPreferences();
        }

        public SettingsDataAutoViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            SendCommand = new RelayCommand(SendExecute);
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode navigationMode, IDictionary<string, object> state)
        {
            if (parameter is AutoDownloadType type)
            {
                _initializing = true;
                _type = type;
                AutoDownloadMode mode;
                int limit;
                var preferences = Settings.AutoDownload;

                switch (type)
                {
                    case AutoDownloadType.Photos:
                        Title = Strings.Resources.AutoDownloadPhotos;
                        Header =  Strings.Resources.AutoDownloadPhotosTitle;
                        mode = preferences.Photos;
                        limit = 0;
                        break;
                    case AutoDownloadType.Videos:
                        Title = Strings.Resources.AutoDownloadVideos;
                        Header = Strings.Resources.AutoDownloadVideosTitle;
                        mode = preferences.Videos;
                        limit = preferences.MaximumVideoSize;
                        break;
                    case AutoDownloadType.VoiceMessages:
                        Title = Strings.Resources.AudioAutodownload;
                        Header = Strings.Additional.AutoDownloadAudioTitle;
                        mode = preferences.VoiceMessages;
                        limit = 0;
                        break;
                    case AutoDownloadType.Documents:
                    default:
                        Title = Strings.Resources.AutoDownloadFiles;
                        Header = Strings.Resources.AutoDownloadFilesTitle;
                        mode = preferences.Documents;
                        limit = preferences.MaximumDocumentSize;
                        break;
                }

                Contacts = mode.HasFlag(AutoDownloadMode.WifiContacts);
                PrivateChats = mode.HasFlag(AutoDownloadMode.WifiPrivateChats);
                Groups = mode.HasFlag(AutoDownloadMode.WifiGroups);
                Channels = mode.HasFlag(AutoDownloadMode.WifiChannels);
                Limit = limit;
                RaisePropertyChanged(nameof(IsLimitSupported));
                _initializing = false;
            }

            return Task.CompletedTask;
        }

        private string _title;
        public string Title
        {
            get => _title;
            set => Set(ref _title, value);
        }

        private string _header;
        public string Header
        {
            get => _header;
            set => Set(ref _header, value);
        }

        private bool _contacts;
        public bool Contacts
        {
            get => _contacts;
            set { if (Set(ref _contacts, value)) AutoSaveIfReady(); }
        }

        private bool _privateChats;
        public bool PrivateChats
        {
            get => _privateChats;
            set { if (Set(ref _privateChats, value)) AutoSaveIfReady(); }
        }

        private bool _groups;
        public bool Groups
        {
            get => _groups;
            set { if (Set(ref _groups, value)) AutoSaveIfReady(); }
        }

        private bool _channels;
        public bool Channels
        {
            get => _channels;
            set { if (Set(ref _channels, value)) AutoSaveIfReady(); }
        }

        private int _limit;
        public int Limit
        {
            get => _limit;
            set { if (Set(ref _limit, value)) AutoSaveIfReady(); }
        }

        public bool IsLimitSupported => _type != AutoDownloadType.Photos && _type != AutoDownloadType.VoiceMessages;

        public RelayCommand SendCommand { get; }
        private void SendExecute()
        {
            ApplyPreferences();
            NavigationService.GoBack();
        }
        internal void ApplyPreferences()
        {
            var preferences = Settings.AutoDownload;
            // This page edits Wi-Fi categories only. Preserve cellular flags.
            var mode = _type == AutoDownloadType.Photos ? preferences.Photos
                : _type == AutoDownloadType.VoiceMessages ? preferences.VoiceMessages
                : _type == AutoDownloadType.Videos ? preferences.Videos
                : preferences.Documents;
            mode &= ~(AutoDownloadMode.WifiContacts | AutoDownloadMode.WifiPrivateChats
                | AutoDownloadMode.WifiGroups | AutoDownloadMode.WifiChannels);

            if (_contacts)
            {
                mode |= AutoDownloadMode.WifiContacts;
            }
            if (_privateChats)
            {
                mode |= AutoDownloadMode.WifiPrivateChats;
            }
            if (_groups)
            {
                mode |= AutoDownloadMode.WifiGroups;
            }
            if (_channels)
            {
                mode |= AutoDownloadMode.WifiChannels;
            }

            switch (_type)
            {
                case AutoDownloadType.Photos:
                    preferences = preferences.UpdatePhotosMode(mode);
                    break;
                case AutoDownloadType.VoiceMessages:
                    preferences = preferences.UpdateVoiceMessagesMode(mode);
                    break;
                case AutoDownloadType.Videos:
                    preferences = preferences.UpdateVideosMode(mode, _limit);
                    break;
                case AutoDownloadType.Documents:
                    preferences = preferences.UpdateDocumentsMode(mode, _limit);
                    break;
            }

            Settings.AutoDownload = preferences;
            PreferencesChanged?.Invoke(this, System.EventArgs.Empty);
        }
    }
}
