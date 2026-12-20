using System;
using Unigram.Common;
using System.ComponentModel;
using Unigram.Navigation;
using Unigram.ViewModels;
using Unigram.ViewModels.Delegates;
using Windows.UI.Xaml.Navigation;

namespace Unigram.Views
{
    public sealed partial class ChatPage : HostedPage, INavigablePage, ISearchablePage, IActivablePage
    {
        public DialogViewModel ViewModel => DataContext as DialogViewModel;
        public ChatView View => Content as ChatView;

        public ChatPage()
        {
#if DEBUG
            Windows.Storage.ApplicationData.Current.LocalSettings.Values["PortChatStage"] = "P0";
#endif
            InitializeComponent();
#if DEBUG
            Windows.Storage.ApplicationData.Current.LocalSettings.Values["PortChatStage"] = "P1";
#endif

            Content = new ChatView(deleg =>
            {
#if DEBUG
                Windows.Storage.ApplicationData.Current.LocalSettings.Values["PortChatStage"] = "PV";
#endif
                return (DataContext = TLContainer.Current.Resolve<DialogViewModel, IDialogDelegate>(deleg)) as DialogViewModel;
            });
#if DEBUG
            Windows.Storage.ApplicationData.Current.LocalSettings.Values["PortChatStage"] = "P2";
#endif
            Header = View.Header;
            NavigationCacheMode = NavigationCacheMode.Required;
#if DEBUG
            Windows.Storage.ApplicationData.Current.LocalSettings.Values["PortChatStage"] = "P3";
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
