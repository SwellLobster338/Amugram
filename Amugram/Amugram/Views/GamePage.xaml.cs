using System;
using System.Collections.Generic;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Views.Popups;
using Unigram.Native;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class GamePage : HostedPage
    {
        private Message _shareMessage;
        private Uri _gameUri;
        private WebView _legacyView;
#if VENETIUM_MINIAPP
        private Amugram.Venetium.MiniAppView _nativeView;
#endif

        public GamePage()
        {
            InitializeComponent();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            var bundle = e.Parameter as Dictionary<string, object>;
            if (bundle == null) return;

            bundle.TryGet("title", out string title);
            bundle.TryGet("username", out string username);
            bundle.TryGet("url", out string url);
            bundle.TryGet("message", out long messageId);
            bundle.TryGet("chat", out long chatId);

            _shareMessage = new Message { ChatId = chatId, Id = messageId };
            TitleLabel.Text = title ?? string.Empty;
            UsernameLabel.Text = "@" + (username ?? string.Empty);
            TitleLabel.Visibility = string.IsNullOrWhiteSpace(title) ? Visibility.Collapsed : Visibility.Visible;
            UsernameLabel.Visibility = string.IsNullOrWhiteSpace(username) ? Visibility.Collapsed : Visibility.Visible;

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                uri.Scheme != "https" || !string.IsNullOrEmpty(uri.UserInfo))
                return;

            _gameUri = uri;
#if VENETIUM_MINIAPP
            try
            {
                _nativeView = new Amugram.Venetium.MiniAppView();
                if (_nativeView.Root == null) throw new InvalidOperationException();
                _nativeView.WebEvent += NativeWebEvent;
                _nativeView.StartupFailed += NativeStartupFailed;
                GameContent.Children.Add(_nativeView.Root);
                _nativeView.Navigate(uri.AbsoluteUri, uri.Scheme + "://" + uri.Authority);
                return;
            }
            catch (Exception)
            {
                CloseNativeView();
            }
#endif
            NavigateLegacy();
        }

        private void NavigateLegacy()
        {
            if (_gameUri == null || _legacyView != null) return;
            _legacyView = new WebView();
            _legacyView.NavigationStarting += LegacyNavigationStarting;
            GameContent.Children.Add(_legacyView);
            _legacyView.Navigate(_gameUri);
        }

        private void LegacyNavigationStarting(WebView sender, WebViewNavigationStartingEventArgs args)
        {
            if (_gameUri == null || args.Uri == null || args.Uri.Scheme != "https" ||
                !string.Equals(args.Uri.Authority, _gameUri.Authority, StringComparison.OrdinalIgnoreCase))
            {
                args.Cancel = true;
                return;
            }
            sender.AddWebAllowedObject("TelegramWebviewProxy", new TelegramGameProxy(withMyScore =>
            {
                this.BeginOnUIThread(async () =>
                {
                    if (_shareMessage != null)
                        await SharePopup.GetForCurrentView().ShowAsync(_shareMessage, withMyScore);
                });
            }));
        }

#if VENETIUM_MINIAPP
        private void NativeWebEvent(string origin, string type, string json)
        {
            if (_gameUri == null || !Uri.TryCreate(origin, UriKind.Absolute, out var caller) ||
                caller.Scheme != "https" ||
                !string.Equals(caller.Authority, _gameUri.Authority, StringComparison.OrdinalIgnoreCase)) return;

            if (type != "share_score" && type != "share_game") return;
            var message = _shareMessage;
            if (message == null) return;
            this.BeginOnUIThread(async () =>
            {
                if (_shareMessage == message)
                    await SharePopup.GetForCurrentView().ShowAsync(message, type == "share_score");
            });
        }

        private void NativeStartupFailed()
        {
            CloseNativeView();
            NavigateLegacy();
        }

        private void CloseNativeView()
        {
            var view = _nativeView;
            _nativeView = null;
            if (view == null) return;
            view.WebEvent -= NativeWebEvent;
            view.StartupFailed -= NativeStartupFailed;
            if (view.Root != null) GameContent.Children.Remove(view.Root);
            view.Close();
        }
#endif

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _gameUri = null;
            _shareMessage = null;
#if VENETIUM_MINIAPP
            CloseNativeView();
#endif
            if (_legacyView != null)
            {
                _legacyView.NavigationStarting -= LegacyNavigationStarting;
                _legacyView.NavigateToString(string.Empty);
                GameContent.Children.Remove(_legacyView);
                _legacyView = null;
            }
        }

        private async void Share_Click(object sender, RoutedEventArgs e)
        {
            if (_shareMessage != null)
                await SharePopup.GetForCurrentView().ShowAsync(_shareMessage);
        }
    }
}