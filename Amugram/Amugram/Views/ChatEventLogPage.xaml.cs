using System.ComponentModel;
using Amugram.Common;
using Amugram.Navigation;
using Amugram.ViewModels;
using Amugram.ViewModels.Delegates;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class ChatEventLogPage : HostedPage, INavigablePage, ISearchablePage, IActivablePage
    {
        public DialogEventLogViewModel ViewModel => DataContext as DialogEventLogViewModel;
        public ChatView View => Content as ChatView;

        public ChatEventLogPage()
        {
            InitializeComponent();

            Transitions = ApiInfo.CreateSlideTransition();

            Content = new ChatView(deleg => (DataContext = TLContainer.Current.Resolve<DialogEventLogViewModel, IDialogDelegate>(deleg)) as DialogEventLogViewModel);
            Header = View.Header;
            NavigationCacheMode = NavigationCacheMode.Required;
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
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
