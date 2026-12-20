using System;
using Amugram.Common;
using System.ComponentModel;
using Amugram.Navigation;
using Amugram.ViewModels;
using Amugram.ViewModels.Delegates;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class ChatPage : HostedPage, INavigablePage, ISearchablePage, IActivablePage
    {
        public DialogViewModel ViewModel => DataContext as DialogViewModel;
        public ChatView View => Content as ChatView;

        public ChatPage()
        {
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "P0";
#endif
            InitializeComponent();
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "P1";
#endif

            Content = new ChatView(deleg =>
            {
#if DEBUG
                Amugram.Common.StartupDiagnostics.ChatStage = "PV";
#endif
                return (DataContext = TLContainer.Current.Resolve<DialogViewModel, IDialogDelegate>(deleg)) as DialogViewModel;
            });
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "P2";
#endif
            Header = View.Header;
            NavigationCacheMode = NavigationCacheMode.Required;
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "P3";
#endif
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
