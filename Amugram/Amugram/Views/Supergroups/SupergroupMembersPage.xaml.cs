using System.ComponentModel;
using Amugram.Common;
using Amugram.Navigation;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Supergroups;

namespace Amugram.Views.Supergroups
{
    public sealed partial class SupergroupMembersPage : HostedPage, INavigablePage, ISearchablePage
    {
        public SupergroupMembersPage()
        {
            InitializeComponent();
            DataContext = View.DataContext = TLContainer.Current.Resolve<SupergroupMembersViewModel, ISupergroupDelegate>(View);

            Header = View.Header;
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
        {
            View.OnBackRequested(args);
        }

        public void Search()
        {
            View.Search();
        }
    }
}
