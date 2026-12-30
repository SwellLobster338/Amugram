using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels.Settings;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Windows.Storage;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsStoragePage : HostedPage
    {
        public SettingsStorageViewModel ViewModel => DataContext as SettingsStorageViewModel;

        public SettingsStoragePage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsStorageViewModel>();
            Loaded += OnLoaded;
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Loaded -= OnLoaded;
            await LoadDeviceStorageAsync();
        }

        private async Task LoadDeviceStorageAsync()
        {
            try
            {
                var properties = await ApplicationData.Current.LocalFolder.Properties.RetrievePropertiesAsync(
                    new[] { "System.FreeSpace", "System.Capacity" });
                if (!TryGetUInt64(properties, "System.FreeSpace", out var free)
                    || !TryGetUInt64(properties, "System.Capacity", out var capacity)
                    || capacity == 0)
                {
                    ShowDeviceStorageUnavailable();
                    return;
                }

                free = Math.Min(free, capacity);
                var used = capacity - free;
                DeviceStorageUnavailable.Visibility = Visibility.Collapsed;
                DeviceStorageDetails.Visibility = Visibility.Visible;
                DeviceStorageSummary.Text = string.Format(
                    LocaleService.Current.GetString("Additional.DeviceStorageFreeOfTotal"),
                    FormatDeviceStorageSize(free),
                    FormatDeviceStorageSize(capacity));
                DeviceStorageUsage.Value = capacity == 0 ? 0 : (double)used * 100d / capacity;
                AutomationProperties.SetName(DeviceStorageUsage, Strings.Resources.DeviceStorage);
                AutomationProperties.SetHelpText(DeviceStorageUsage, DeviceStorageSummary.Text);
            }
            catch
            {
                ShowDeviceStorageUnavailable();
            }
        }

        private static bool TryGetUInt64(IDictionary<string, object> properties, string key, out ulong value)
        {
            value = 0;
            if (properties == null || !properties.TryGetValue(key, out var raw) || raw == null)
            {
                return false;
            }

            try
            {
                value = Convert.ToUInt64(raw);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string FormatDeviceStorageSize(ulong bytes)
        {
            var safeBytes = bytes > (ulong)long.MaxValue ? long.MaxValue : (long)bytes;
            return FileSizeConverter.Convert(safeBytes, true);
        }

        private void ShowDeviceStorageUnavailable()
        {
            DeviceStorageDetails.Visibility = Visibility.Collapsed;
            DeviceStorageUnavailable.Visibility = Visibility.Visible;
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                if (args.ItemContainer.ContentTemplateRoot is Grid recycled && recycled.Children.Count > 0 && recycled.Children[0] is ProfilePicture recycledPhoto)
                {
                    recycledPhoto.Source = null;
                }
                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as Grid;
            var statistics = args.Item as StorageStatisticsByChat;

            var chat = ViewModel.ProtoService.GetChat(statistics.ChatId);
            //if (chat == null)
            //{
            //    return;
            //}

            if (args.Phase == 0)
            {
                var title = content.Children[1] as TextBlock;
                title.Text = chat == null ? Strings.Additional.SettingsStorageOtherChats : ViewModel.ProtoService.GetTitle(chat);
            }
            else if (args.Phase == 1)
            {
                var subtitle = content.Children[2] as TextBlock;
                subtitle.Text = FileSizeConverter.Convert(statistics.Size, true);
            }
            else if (args.Phase == 2)
            {
                var photo = content.Children[0] as ProfilePicture;
                photo.Source = chat == null ? null : PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 36);
                photo.Visibility = chat == null ? Visibility.Collapsed : Visibility.Visible;
            }

            if (args.Phase < 2)
            {
                args.RegisterUpdateCallback(OnContainerContentChanging);
            }

            args.Handled = true;

        }

        private void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            ViewModel.Clear(e.ClickedItem as StorageStatisticsByChat);
        }

        #region Binding

        private string FormatCacheTotal(StorageStatisticsByChat cache)
        {
            return cache == null
                ? LocaleService.Current.GetString("Additional.StorageCacheTitle")
                : string.Format(Strings.Resources.TelegramCacheSize, FileSizeConverter.Convert(cache.Size, true));
        }

        private string ConvertTtl(int days)
        {
            if (days < 1)
            {
                return Strings.Resources.KeepMediaForever;
            }
            else if (days < 7)
            {
                return Locale.Declension("Days", days);
            }
            else if (days < 30)
            {
                return Locale.Declension("Weeks", 1);
            }

            return Locale.Declension("Months", 1);
        }

        private bool ConvertEnabled(object value)
        {
            return value != null;
        }

        #endregion
    }
}
