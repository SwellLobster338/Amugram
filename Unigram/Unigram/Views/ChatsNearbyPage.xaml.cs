using Unigram.Common;
using Unigram.Controls;
using Unigram.Converters;
using Unigram.ViewModels;
using Windows.UI.Xaml.Controls;

namespace Unigram.Views
{
    public sealed partial class ChatsNearbyPage : HostedPage
    {
        public ChatsNearbyViewModel ViewModel => DataContext as ChatsNearbyViewModel;

        public ChatsNearbyPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<ChatsNearbyViewModel>();
        }

        private void OnElementPrepared(
            Microsoft.UI.Xaml.Controls.ItemsRepeater sender,
            Microsoft.UI.Xaml.Controls.ItemsRepeaterElementPreparedEventArgs args)
        {
        }
    }
}