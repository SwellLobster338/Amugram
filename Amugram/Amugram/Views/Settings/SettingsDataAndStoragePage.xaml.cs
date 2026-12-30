using libtgvoip;
using System.Text;
using System.Threading.Tasks;
using Amugram.Converters;
using Amugram.Services.Settings;
using Amugram.ViewModels.Settings;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsDataAndStoragePage : HostedPage
    {
        private bool _materializationStarted;
        public SettingsDataAndStorageViewModel ViewModel => DataContext as SettingsDataAndStorageViewModel;

        public SettingsDataAndStoragePage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsDataAndStorageViewModel>();
        }

        private async void Page_Loaded(object sender, RoutedEventArgs e)
        {
            if (_materializationStarted)
            {
                return;
            }

            _materializationStarted = true;

            // Keep the first statistics card lightweight, then materialize the long
            // preferences list in chunks so the phone can paint a real screen first.
            Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => ViewModel.IsAutoDownloadSectionLoaded = true);
            await Task.Delay(32);
            Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => ViewModel.IsDownloadAndStreamingSectionLoaded = true);
            await Task.Delay(32);
            Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => ViewModel.IsAutoplaySectionLoaded = true);
            await Task.Delay(32);
            Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => ViewModel.IsOtherPreferencesSectionLoaded = true);
        }

        private void Storage_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsStoragePage));
        }

        private void Stats_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsNetworkPage));
        }

        private void Proxy_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsProxiesPage));
        }

        #region Binding

        private Visibility ConvertResetAutoDownload(bool isDefault) => isDefault ? Visibility.Collapsed : Visibility.Visible;

        private string ConvertFilesDirectory(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                var name = Amugram.Services.LocaleService.Current.GetString("Additional.DesktopTemporaryFolder");
                return string.IsNullOrEmpty(name) ? Strings.Resources.Default : name;
            }

            return path;
        }

        private string ConvertAutoDownload(AutoDownloadType type, AutoDownloadMode mode, int limit)
        {
            int count = 0;
            var builder = new StringBuilder();

            var mask = new int[4]
            {
                mode.HasFlag(AutoDownloadMode.WifiContacts) ? 0 : -1,
                mode.HasFlag(AutoDownloadMode.WifiPrivateChats) ? 1 : -1,
                mode.HasFlag(AutoDownloadMode.WifiGroups) ? 2 : -1,
                mode.HasFlag(AutoDownloadMode.WifiChannels) ? 3 : -1
            };

            for (int a = 0; a < mask.Length; a++)
            {
                if (mask[a] != -1)
                {
                    if (builder.Length != 0)
                    {
                        builder.Append(", ");
                    }
                    switch (a)
                    {
                        case 0:
                            builder.Append(Strings.Resources.AutoDownloadContacts);
                            break;
                        case 1:
                            builder.Append(Strings.Resources.AutoDownloadPm);
                            break;
                        case 2:
                            builder.Append(Strings.Resources.AutoDownloadGroups);
                            break;
                        case 3:
                            builder.Append(Strings.Resources.AutoDownloadChannels);
                            break;
                    }
                    count++;
                }
            }

            if (count == 4)
            {
                builder.Length = 0;

                if (type == AutoDownloadType.Photos || type == AutoDownloadType.VoiceMessages)
                {
                    builder.Append(Strings.Resources.AutoDownloadOnAllChats);
                }
                else
                {
                    builder.AppendFormat(Strings.Resources.AutoDownloadUpToOnAllChats, FileSizeConverter.Convert(limit, true));
                }
            }
            else if (count == 0)
            {
                builder.Append(Strings.Resources.AutoDownloadOff);
            }
            else
            {
                if (type == AutoDownloadType.Photos || type == AutoDownloadType.VoiceMessages)
                {
                    builder = new StringBuilder(string.Format(Strings.Resources.AutoDownloadOnFor, builder.ToString()));
                }
                else
                {
                    builder = new StringBuilder(string.Format(Strings.Resources.AutoDownloadOnUpToFor, FileSizeConverter.Convert(limit, true), builder.ToString()));
                }
            }

            return builder.ToString();
        }

        private string ConvertUseLessData(DataSavingMode value)
        {
            switch (value)
            {
                default:
                case DataSavingMode.Never:
                    return Strings.Resources.UseLessDataNever;
                case DataSavingMode.MobileOnly:
                    return Strings.Resources.UseLessDataOnMobile;
                case DataSavingMode.Always:
                    return Strings.Resources.UseLessDataAlways;
            }
        }

        #endregion

    }
}
