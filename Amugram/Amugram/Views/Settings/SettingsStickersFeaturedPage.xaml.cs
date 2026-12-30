using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels.Settings;
using Amugram.Views.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsStickersFeaturedPage : HostedPage, IHandle<UpdateFile>
    {
        private readonly StickerSetThumbnailUpdates _thumbnails = new StickerSetThumbnailUpdates();
        public SettingsStickersTrendingViewModel ViewModel => DataContext as SettingsStickersTrendingViewModel;

        public SettingsStickersFeaturedPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsStickersTrendingViewModel>();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e) => ViewModel.Aggregator.Subscribe(this);

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            ViewModel.Aggregator.Unsubscribe(this);
            _thumbnails.Clear();
        }

        public void Handle(UpdateFile update) => _thumbnails.Update(update.File, Dispatcher);

        private async void Retry_Click(object sender, RoutedEventArgs e) => await ViewModel.Items.RetryAsync();

        private async void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            StartupDiagnostics.TraceImmediate("stickers.featured.itemClick received=" + (e.ClickedItem is StickerSetInfo));
            if (e.ClickedItem is StickerSetInfo stickerSet)
            {
                await StickerSetPopup.GetForCurrentView().ShowAsync(stickerSet.Id);
                StartupDiagnostics.TraceImmediate("stickers.featured.popup.completed");
            }
        }

        #region Recycle

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                if (args.ItemContainer.ContentTemplateRoot is Grid recycled && recycled.Children.Count > 0)
                    _thumbnails.Unbind(recycled.Children[0] as Windows.UI.Xaml.Controls.Image);
                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as Grid;
            var stickerSet = args.Item as StickerSetInfo;

            if (args.Phase == 0)
            {
                var title = content.Children[1] as TextBlock;
                title.Text = stickerSet.Title;
            }
            else if (args.Phase == 1)
            {
                var subtitle = content.Children[2] as TextBlock;
                subtitle.Text = Locale.Declension("Stickers", stickerSet.Size);
            }
            else if (args.Phase == 2)
            {
                var photo = content.Children[0] as Image;

                _thumbnails.Bind(photo, stickerSet, ViewModel.ProtoService);
            }

            if (args.Phase < 2)
            {
                args.RegisterUpdateCallback(OnContainerContentChanging);
            }

            args.Handled = true;
        }

        #endregion

    }
}
