using System.Linq;
using Telegram.Td.Api;
using Amugram.Controls.Cells;
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsWebSessionsPage : HostedPage
    {
        public SettingsWebSessionsViewModel ViewModel => DataContext as SettingsWebSessionsViewModel;

        public SettingsWebSessionsPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsWebSessionsViewModel>();
        }

        private void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e?.ClickedItem is ConnectedWebsite session)
            {
                ViewModel.TerminateCommand.Execute(session);
            }
        }

        private void TerminateOthers_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.TerminateOthersCommand.Execute(null);
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args == null || args.InRecycleQueue)
            {
                return;
            }

            if (args.ItemContainer.ContentTemplateRoot is WebSessionCell cell)
            {
                var session = args.Item as ConnectedWebsite;
                cell.UpdateConnectedWebsite(ViewModel.ProtoService, session);
                if (session != null)
                {
                    var details = new[] { session.DomainName, session.Browser, session.Platform, session.Location }
                        .Where(value => !string.IsNullOrWhiteSpace(value));
                    AutomationProperties.SetName(args.ItemContainer, string.Join(", ", details));
                }
                args.Handled = true;
            }
        }
    }
}
