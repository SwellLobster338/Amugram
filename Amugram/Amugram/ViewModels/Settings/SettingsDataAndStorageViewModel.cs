using System;
using System.Collections.Generic;
using System.Linq;
using Amugram.Converters;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Services.Settings;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Settings
{
    public class SettingsDataAndStorageViewModel : TLViewModelBase
    {
        public SettingsDataAndStorageViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            AutoDownloadCommand = new RelayCommand<AutoDownloadType>(AutoDownloadExecute);
            ResetAutoDownloadCommand = new RelayCommand(ResetAutoDownloadExecute);
            DownloadLocationCommand = new RelayCommand(DownloadLocationExecute);
            UseLessDataCommand = new RelayCommand(UseLessDataExecute);
            ClearDraftsCommand = new RelayCommand(ClearDraftsExecute);
            AutoDownloadPhotos = CreateAutoViewModel(protoService, cacheService, settingsService, aggregator);
            AutoDownloadVideos = CreateAutoViewModel(protoService, cacheService, settingsService, aggregator);
            AutoDownloadDocuments = CreateAutoViewModel(protoService, cacheService, settingsService, aggregator);
            AutoDownloadVoiceMessages = CreateAutoViewModel(protoService, cacheService, settingsService, aggregator);
        }

        public SettingsDataAutoViewModel AutoDownloadPhotos { get; }
        public SettingsDataAutoViewModel AutoDownloadVideos { get; }
        public SettingsDataAutoViewModel AutoDownloadDocuments { get; }
        public SettingsDataAutoViewModel AutoDownloadVoiceMessages { get; }
        public bool AutoDownloadDefault => AutoDownload.IsDefault;
        private string _storageUsage, _networkUsage;
        public string StorageUsage { get => _storageUsage; private set => Set(ref _storageUsage, value); }
        public string NetworkUsage { get => _networkUsage; private set => Set(ref _networkUsage, value); }

        private bool _isAutoDownloadSectionLoaded;
        public bool IsAutoDownloadSectionLoaded
        {
            get => _isAutoDownloadSectionLoaded;
            set { if (Set(ref _isAutoDownloadSectionLoaded, value)) RaisePropertyChanged(nameof(IsDetailsLoading)); }
        }

        private bool _isDownloadAndStreamingSectionLoaded;
        public bool IsDownloadAndStreamingSectionLoaded
        {
            get => _isDownloadAndStreamingSectionLoaded;
            set { if (Set(ref _isDownloadAndStreamingSectionLoaded, value)) RaisePropertyChanged(nameof(IsDetailsLoading)); }
        }

        private bool _isAutoplaySectionLoaded;
        public bool IsAutoplaySectionLoaded
        {
            get => _isAutoplaySectionLoaded;
            set { if (Set(ref _isAutoplaySectionLoaded, value)) RaisePropertyChanged(nameof(IsDetailsLoading)); }
        }

        private bool _isOtherPreferencesSectionLoaded;
        public bool IsOtherPreferencesSectionLoaded
        {
            get => _isOtherPreferencesSectionLoaded;
            set { if (Set(ref _isOtherPreferencesSectionLoaded, value)) RaisePropertyChanged(nameof(IsDetailsLoading)); }
        }

        public bool IsDetailsLoading => !IsAutoDownloadSectionLoaded
            || !IsDownloadAndStreamingSectionLoaded
            || !IsAutoplaySectionLoaded
            || !IsOtherPreferencesSectionLoaded;
        private SettingsDataAutoViewModel CreateAutoViewModel(IProtoService service, ICacheService cache, ISettingsService settings, IEventAggregator aggregator)
        {
            var child = new SettingsDataAutoViewModel(service, cache, settings, aggregator) { AutoSave = true };
            child.PreferencesChanged += (sender, args) =>
            {
                RaisePropertyChanged(nameof(AutoDownload));
                RaisePropertyChanged(nameof(AutoDownloadDefault));
            };
            return child;
        }
        private async Task RefreshAutoEditorsAsync()
        {
            await AutoDownloadPhotos.OnNavigatedToAsync(AutoDownloadType.Photos, NavigationMode.New, null);
            await AutoDownloadVideos.OnNavigatedToAsync(AutoDownloadType.Videos, NavigationMode.New, null);
            await AutoDownloadDocuments.OnNavigatedToAsync(AutoDownloadType.Documents, NavigationMode.New, null);
            await AutoDownloadVoiceMessages.OnNavigatedToAsync(AutoDownloadType.VoiceMessages, NavigationMode.New, null);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            RaisePropertyChanged(() => AutoDownload);
            RaisePropertyChanged(() => AutoDownloadEnabled);

            await RefreshAutoEditorsAsync();
            ProtoService.Send(new GetStorageStatisticsFast(), result =>
            {
                if (result is StorageStatisticsFast statistics)
                    BeginOnUIThread(() => StorageUsage = FileSizeConverter.Convert(statistics.FilesSize, true));
            });
            ProtoService.Send(new GetNetworkStatistics(false), result =>
            {
                if (result is NetworkStatistics statistics)
                {
                    var total = statistics.Entries.OfType<NetworkStatisticsEntryFile>().Sum(x => x.ReceivedBytes + x.SentBytes);
                    BeginOnUIThread(() => NetworkUsage = FileSizeConverter.Convert(total, true));
                }
            });
        }

        public libtgvoip.DataSavingMode UseLessData
        {
            get
            {
                return Settings.UseLessData;
            }
            set
            {
                Settings.UseLessData = value;
                RaisePropertyChanged();
            }
        }

        public Services.Settings.AutoDownloadSettings AutoDownload => Settings.AutoDownload;

        public bool AutoDownloadEnabled
        {
            get
            {
                return !Settings.AutoDownload.Disabled;
            }
            set
            {
                Settings.AutoDownload = Settings.AutoDownload.UpdateDisabled(!value);
                RaisePropertyChanged();
                RaisePropertyChanged(() => AutoDownload);
                RaisePropertyChanged(nameof(AutoDownloadDefault));
            }
        }


        public bool IsAutoPlayAnimationsEnabled
        {
            get
            {
                return Settings.IsAutoPlayAnimationsEnabled;
            }
            set
            {
                Settings.IsAutoPlayAnimationsEnabled = value;
                RaisePropertyChanged();
            }
        }

        public bool IsAutoPlayVideosEnabled
        {
            get
            {
                return Settings.IsAutoPlayVideosEnabled;
            }
            set
            {
                Settings.IsAutoPlayVideosEnabled = value;
                RaisePropertyChanged();
            }
        }

        public bool IsStreamingEnabled
        {
            get
            {
                return SettingsService.Current.IsStreamingEnabled;
            }
            set
            {
                SettingsService.Current.IsStreamingEnabled = value;
                RaisePropertyChanged();
            }
        }

        public bool CreateAndSaveGifThumbnails
        {
            get
            {
                return SettingsService.Current.CreateAndSaveGifThumbnails;
            }
            set
            {
                SettingsService.Current.CreateAndSaveGifThumbnails = value;
                RaisePropertyChanged();
            }
        }

        public bool SaveCameraMediaInGallery
        {
            get
            {
                return SettingsService.Current.SaveCameraMediaInGallery;
            }
            set
            {
                SettingsService.Current.SaveCameraMediaInGallery = value;
                RaisePropertyChanged();
            }
        }

        public string FilesDirectory
        {
            get
            {
                return Settings.FilesDirectory;
            }
            set
            {
                Settings.FilesDirectory = value;
                RaisePropertyChanged();
            }
        }

        public RelayCommand UseLessDataCommand { get; }
        private async void UseLessDataExecute()
        {
            var items = new[]
            {
                new SelectRadioItem(libtgvoip.DataSavingMode.Never, Strings.Resources.UseLessDataNever, UseLessData == libtgvoip.DataSavingMode.Never),
                new SelectRadioItem(libtgvoip.DataSavingMode.MobileOnly, Strings.Resources.UseLessDataOnMobile, UseLessData == libtgvoip.DataSavingMode.MobileOnly),
                new SelectRadioItem(libtgvoip.DataSavingMode.Always, Strings.Resources.UseLessDataAlways, UseLessData == libtgvoip.DataSavingMode.Always),
            };

            var dialog = new SelectRadioPopup(items);
            dialog.Title = Strings.Resources.VoipUseLessData;
            dialog.PrimaryButtonText = Strings.Resources.OK;
            dialog.SecondaryButtonText = Strings.Resources.Cancel;

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary && dialog.SelectedIndex is libtgvoip.DataSavingMode index)
            {
                UseLessData = index;
            }
        }

        public RelayCommand DownloadLocationCommand { get; }
        private async void DownloadLocationExecute()
        {
            var dialog = new ContentPopup();
            var stack = new StackPanel();
            stack.Margin = new Thickness(12, 16, 12, 0);
            stack.Children.Add(new RadioButton { Tag = 1, Content = "Temp folder, cleared on logout or uninstall", IsChecked = FilesDirectory == null });
            stack.Children.Add(new RadioButton { Tag = 2, Content = "Custom folder, cleared only manually", IsChecked = FilesDirectory != null });

            dialog.Title = "Choose download location";
            dialog.Content = stack;
            dialog.PrimaryButtonText = Strings.Resources.OK;
            dialog.SecondaryButtonText = Strings.Resources.Cancel;

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary)
            {
                var mode = 1;
                var path = FilesDirectory + string.Empty;
                foreach (RadioButton current in stack.Children)
                {
                    if (current.IsChecked == true)
                    {
                        mode = (int)current.Tag;
                        break;
                    }
                }

                switch (mode)
                {
                    case 0:
                        break;
                    case 1:
                        FilesDirectory = null;
                        break;
                    case 2:
                        var picker = new FolderPicker();
                        picker.SuggestedStartLocation = PickerLocationId.Downloads;
                        picker.FileTypeFilter.Add("*");

                        var folder = await picker.PickSingleFolderAsync();
                        if (folder != null)
                        {
                            StorageApplicationPermissions.FutureAccessList.AddOrReplace("FilesDirectory", folder);
                            FilesDirectory = folder.Path;
                        }

                        break;
                }

                if (string.Equals(path, FilesDirectory, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                ProtoService.Send(new Close());
            }
        }

        public RelayCommand<AutoDownloadType> AutoDownloadCommand { get; }
        public void AutoDownloadExecute(AutoDownloadType type)
        {
            NavigationService.Navigate(typeof(SettingsDataAutoPage), type);
        }

        public RelayCommand ResetAutoDownloadCommand { get; }
        private async void ResetAutoDownloadExecute()
        {
            var confirm = await MessagePopup.ShowAsync(Strings.Resources.ResetAutomaticMediaDownloadAlert, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm == ContentDialogResult.Primary)
            {
                var response = await ProtoService.SendAsync(new GetAutoDownloadSettingsPresets());
                if (response is AutoDownloadSettingsPresets presets)
                {
                    Settings.AutoDownload = Services.Settings.AutoDownloadSettings.FromPreset(presets.High);
                }
                else
                {
                    Settings.AutoDownload = Services.Settings.AutoDownloadSettings.Default;
                }

                RaisePropertyChanged(() => AutoDownloadEnabled);
                RaisePropertyChanged(() => AutoDownload);
                RaisePropertyChanged(nameof(AutoDownloadDefault));
                await RefreshAutoEditorsAsync();
            }
        }

        public RelayCommand ClearDraftsCommand { get; }
        private async void ClearDraftsExecute()
        {
            var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureClearDrafts, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            object clear;
            try
            {
                clear = await ProtoService.SendAsync(new ClearAllDraftMessages(true));
            }
            catch (Exception)
            {
                await MessagePopup.ShowAsync(ClearDraftFailureMessage(null), Strings.Resources.AppName, Strings.Resources.OK);
                return;
            }

            var error = clear as Error;
            if (error != null)
            {
                await MessagePopup.ShowAsync(ClearDraftFailureMessage(error), Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        private static string ClearDraftFailureMessage(Error error)
        {
            return string.IsNullOrWhiteSpace(error?.Message) ? Strings.Resources.ErrorOccurred : error.Message;
        }
    }
}
