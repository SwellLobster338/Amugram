using System.ComponentModel;
using Amugram.Common;
using Amugram.Navigation;
using Amugram.ViewModels;
using Amugram.ViewModels.Delegates;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class ChatThreadPage : HostedPage, INavigablePage, ISearchablePage, IActivablePage
    {
        public DialogThreadViewModel ViewModel => DataContext as DialogThreadViewModel;
        public ChatView View => Content as ChatView;

        public ChatThreadPage()
        {
            InitializeComponent();

            Transitions = ApiInfo.CreateSlideTransition();

            Content = new ChatView(deleg => (DataContext = TLContainer.Current.Resolve<DialogThreadViewModel, IDialogDelegate>(deleg)) as DialogThreadViewModel);
            Header = View.Header;
            NavigationCacheMode = NavigationCacheMode.Required;
        }

        public void OnBackRequested(Common.HandledRoutedEventArgs args)
        {
            View.OnBackRequested(args);
        }

        public void Search()
        {
            View.Search();
        }

        public void Dispose()
        {
            View.Dispose();
        }

        public void Activate()
        {
            View.Activate();
        }
    }
}
