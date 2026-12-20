using Amugram.ViewModels;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views
{
    public sealed partial class InvitePage : Page
    {
        public InviteViewModel ViewModel => DataContext as InviteViewModel;

        public InvitePage()
        {
            InitializeComponent();
        }
    }
}
