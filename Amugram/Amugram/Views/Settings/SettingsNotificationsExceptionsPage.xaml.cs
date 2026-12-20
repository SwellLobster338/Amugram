using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsNotificationsExceptionsPage : HostedPage
    {
        public SettingsNotificationsExceptionsViewModel ViewModel => DataContext as SettingsNotificationsExceptionsViewModel;

        public SettingsNotificationsExceptionsPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsNotificationsExceptionsViewModel>();
        }

        private void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is Chat chat)
            {
                ViewModel.NavigationService.NavigateToChat(chat);
            }
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var cell = args.ItemContainer.ContentTemplateRoot as DesktopProfileCell;
            if (cell == null) return;
            cell.UpdateNotificationException(ViewModel.ProtoService, args.InRecycleQueue ? null : args.Item as Chat);
            args.Handled = true;
        }

        public void Handle(UpdateFile update)
        {
            this.BeginOnUIThread(() =>
            {
                if (ViewModel.Items == null) return;
                foreach (var chat in ViewModel.Items)
                {
                    if (!chat.UpdateFile(update.File)) continue;
                    var container = List.ContainerFromItem(chat) as ListViewItem;
                    (container?.ContentTemplateRoot as DesktopProfileCell)?.UpdateNotificationException(ViewModel.ProtoService, chat);
                }
            });
        }
    }
}
