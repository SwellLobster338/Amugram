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
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var constructorStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            Amugram.Common.StartupDiagnostics.Trace("chat.page.ctor.begin");
            Amugram.Common.StartupDiagnostics.ChatStage = "P0";
#endif
            InitializeComponent();
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var pageXamlMs = (System.Diagnostics.Stopwatch.GetTimestamp() - constructorStarted) * 1000L / System.Diagnostics.Stopwatch.Frequency;
            Amugram.Common.StartupDiagnostics.Trace("chat.page.xaml.ms=" + pageXamlMs);
            Amugram.Common.StartupDiagnostics.ChatStage = "P1";
#endif

            Content = new ChatView(deleg =>
            {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                Amugram.Common.StartupDiagnostics.Trace("chat.page.viewmodel.resolve");
                Amugram.Common.StartupDiagnostics.ChatStage = "PV";
#endif
                return (DataContext = TLContainer.Current.Resolve<DialogViewModel, IDialogDelegate>(deleg)) as DialogViewModel;
            });
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var chatViewMs = (System.Diagnostics.Stopwatch.GetTimestamp() - constructorStarted) * 1000L / System.Diagnostics.Stopwatch.Frequency;
            Amugram.Common.StartupDiagnostics.Trace("chat.page.chatview.ready.totalMs=" + chatViewMs);
            Amugram.Common.StartupDiagnostics.ChatStage = "P2";
#endif
            Header = View.Header;
            NavigationCacheMode = NavigationCacheMode.Required;
#if DEBUG || AMUGRAM_DIAGNOSTICS
            Amugram.Common.StartupDiagnostics.Trace("chat.page.ctor.end.totalMs=" + ((System.Diagnostics.Stopwatch.GetTimestamp() - constructorStarted) * 1000L / System.Diagnostics.Stopwatch.Frequency));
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
