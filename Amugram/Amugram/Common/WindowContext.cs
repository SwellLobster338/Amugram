using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.Navigation;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.Views;
using Amugram.Views.Popups;
using Amugram.Views.SignIn;
using Windows.ApplicationModel;
using Windows.ApplicationModel.Activation;
using Windows.ApplicationModel.Contacts;
using Windows.ApplicationModel.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Storage;
using Windows.Media.SpeechRecognition;
using Windows.UI;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    public class TLWindowContext : WindowContext
    {
        private static int _authReadyDispatchTraceWritten;
        private readonly object _authStateGate = new object();
        private readonly System.Collections.Generic.Dictionary<int, long> _authStateGenerations = new System.Collections.Generic.Dictionary<int, long>();
        private readonly Window _window;
        private readonly int _id;

        private readonly ILifetimeService _lifetime;

        public TLWindowContext(Window window, int id)
            : base(window)
        {
            _id = id;

            _window = window;
            if (!ApiInfo.IsUniversalApiContract5Present)
                _window.Activated += OnActivated;

            _lifetime = TLContainer.Current.Lifetime;

            //_placeholderHelper = PlaceholderImageHelper.GetForCurrentView();

            Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().SetPreferredMinSize(new Size(320, 500));
            SystemNavigationManager.GetForCurrentView().AppViewBackButtonVisibility = AppViewBackButtonVisibility.Collapsed;

            UpdateTitleBar();

            var app = App.Current as App;
            app.UISettings.ColorValuesChanged += UISettings_ColorValuesChanged;

            _window.CoreWindow.Closed += (s, e) =>
            {
                try
                {
                    //_placeholderHelper = null;
                    app.UISettings.ColorValuesChanged -= UISettings_ColorValuesChanged;
                }
                catch { }
            };
            _window.Closed += (s, e) =>
            {
                try
                {
                    //_placeholderHelper = null;
                    app.UISettings.ColorValuesChanged -= UISettings_ColorValuesChanged;
                }
                catch { }
            };
        }

        public int Id => _id;

        public bool IsChatOpen(int session, long chatId)
        {
            return Dispatcher.Dispatch(() =>
            {
                var service = this.NavigationServices?.GetByFrameId("Main" + session);
                if (service == null)
                {
                    return false;
                }

                if (_window.Visible && ActivationMode == CoreWindowActivationMode.ActivatedInForeground && service.CurrentPageType == typeof(ChatPage) && (long)service.CurrentPageParam == chatId)
                {
                    return true;
                }

                return false;
            });
        }

        #region UI

        private async void UISettings_ColorValuesChanged(UISettings sender, object args)
        {
            try
            {
                await _window.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, UpdateTitleBar);
            }
            catch { }
        }

        /// <summary>
        /// Update the Title and Status Bars colors.
        /// </summary>
        public void UpdateTitleBar()
        {
            Color background;
            Color foreground;
            Color buttonHover;
            Color buttonPressed;

            var app = App.Current as App;
            var current = app.UISettings.GetColorValue(UIColorType.Background);

            // Apply buttons feedback based on Light or Dark theme
            var theme = SettingsService.Current.Appearance.GetCalculatedElementTheme();
            //if (SettingsService.Current.Appearance.RequestedTheme.HasFlag(TelegramTheme.Dark) || (SettingsService.Current.Appearance.RequestedTheme.HasFlag(TelegramTheme.Default) && current == Colors.Black))
            if (theme == ElementTheme.Dark || (theme == ElementTheme.Default && current == Colors.Black))
            {
                background = Color.FromArgb(255, 43, 43, 43);
                foreground = Colors.White;
                buttonHover = Color.FromArgb(25, 255, 255, 255);
                buttonPressed = Color.FromArgb(51, 255, 255, 255);
            }
            //else if (SettingsService.Current.Appearance.RequestedTheme.HasFlag(TelegramTheme.Light) || (SettingsService.Current.Appearance.RequestedTheme.HasFlag(TelegramTheme.Default) && current == Colors.White))
            else if (theme == ElementTheme.Light || (theme == ElementTheme.Default && current == Colors.White))
            {
                background = Color.FromArgb(255, 230, 230, 230);
                foreground = Colors.Black;
                buttonHover = Color.FromArgb(25, 0, 0, 0);
                buttonPressed = Color.FromArgb(51, 0, 0, 0);
            }

            // Desktop Title Bar
            var titleBar = Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().TitleBar;
            CoreApplication.GetCurrentView().TitleBar.ExtendViewIntoTitleBar = true;

            // Background
            titleBar.BackgroundColor = background;
            titleBar.InactiveBackgroundColor = background;

            // Foreground
            titleBar.ForegroundColor = foreground;
            titleBar.ButtonForegroundColor = foreground;
            titleBar.ButtonHoverForegroundColor = foreground;

            // Buttons
            //titleBar.ButtonBackgroundColor = background;
            //titleBar.ButtonInactiveBackgroundColor = background;
            titleBar.ButtonBackgroundColor = Colors.Transparent;
            titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;

            // Buttons feedback
            titleBar.ButtonPressedBackgroundColor = buttonPressed;
            titleBar.ButtonHoverBackgroundColor = buttonHover;

            // Mobile Status Bar
            if (ApiInfo.HasStatusBar)
            {
                var statusBar = StatusBar.GetForCurrentView();
                // On cold startup the resource palette may intentionally still
                // be deferred until after the first frame. The window wrapper is
                // created earlier, so resolve this optional brush without using
                // the throwing dictionary indexer.
                object pageTitleBackground;
                statusBar.BackgroundColor = Application.Current.Resources.TryGetValue("PageTitleBackgroundBrush", out pageTitleBackground)
                    && pageTitleBackground is SolidColorBrush pageTitleBackgroundBrush
                    ? pageTitleBackgroundBrush.Color
                    : background;
                statusBar.ForegroundColor = foreground;
                statusBar.BackgroundOpacity = 1;
            }
        }

        #endregion

        private CoreWindowActivationMode _activationMode;
        public CoreWindowActivationMode ActivationMode => ApiInfo.IsUniversalApiContract5Present ? _window.CoreWindow.ActivationMode : _activationMode;

        public ContactPanel ContactPanel { get; private set; }

        public void SetContactPanel(ContactPanel panel)
        {
            ContactPanel = panel;
        }

        public bool IsContactPanel()
        {
            return ContactPanel != null;
        }

        private void OnActivated(object sender, WindowActivatedEventArgs e)
        {
            _activationMode = e.WindowActivationState == CoreWindowActivationState.Deactivated
                ? CoreWindowActivationMode.Deactivated
                : CoreWindowActivationMode.ActivatedInForeground;
        }



        private INavigationService _service;
        private IActivatedEventArgs _args;

        public void SetActivatedArgs(IActivatedEventArgs args, INavigationService service)
        {
            _args = args;
            _service = service = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId(_lifetime.ActiveItem.Id.ToString());

            UseActivatedArgs(args, service, _lifetime.ActiveItem.ProtoService.GetAuthorizationState());
        }

        private async void UseActivatedArgs(IActivatedEventArgs args, INavigationService service, AuthorizationState state)
        {
            try
            {
                switch (state)
                {
                    case AuthorizationStateReady ready:
                        //App.Current.NavigationService.Navigate(typeof(Views.MainPage));
                        UseActivatedArgs(args, service);
                        break;
                    case AuthorizationStateWaitPhoneNumber waitPhoneNumber:
                    case AuthorizationStateWaitOtherDeviceConfirmation waitOtherDeviceConfirmation:
                    case AuthorizationStateWaitPremiumPurchase waitPremiumPurchase:
                    case AuthorizationStateWaitEmailAddress waitEmailAddress:
                    case AuthorizationStateWaitEmailCode waitEmailCode:
                        service.Navigate(typeof(SignInPage));
                        break;
                    case AuthorizationStateWaitCode waitCode:
                        service.Navigate(typeof(SignInSentCodePage));
                        break;
                    case AuthorizationStateWaitRegistration waitRegistration:
                        service.Navigate(typeof(SignUpPage));
                        break;
                    case AuthorizationStateWaitPassword waitPassword:
                        if (!string.IsNullOrEmpty(waitPassword.RecoveryEmailAddressPattern))
                        {
                            await MessagePopup.ShowAsync(string.Format(Strings.Resources.RestoreEmailSent, waitPassword.RecoveryEmailAddressPattern), Strings.Resources.AppName, Strings.Resources.OK);
                        }

                        service.Navigate(typeof(SignInPasswordPage));
                        break;
                }
            }
            catch { }
        }

        private async void UseActivatedArgs(IActivatedEventArgs args, INavigationService service)
        {
            if (service == null)
            {
                service = WindowContext.GetForCurrentView().NavigationServices.FirstOrDefault();
            }

            if (service == null || args == null)
            {
                return;
            }

            if (MiniAppHomeScreen.TryGetActivation(args, out var miniAppSession, out var botId, out var link))
            {
                var active = _lifetime.ActiveItem;
                var origin = service.Frame.Content;
                bool IsCurrent() => _lifetime.ActiveItem.Id == miniAppSession &&
                    ReferenceEquals(_lifetime.ActiveItem.ProtoService, active.ProtoService) &&
                    ReferenceEquals(service.Frame.Content, origin);
                if (active.Id != miniAppSession || !IsCurrent()) return;
                if (!await MiniAppHomeScreen.VerifyActivationAsync(active.ProtoService, botId, link, IsCurrent) || !IsCurrent())
                {
                    if (IsCurrent() && !(service.Frame.Content is MainPage)) service.NavigateToMain(null);
                    return;
                }
                if (service.Frame.Content is MainPage mainPage) mainPage.Activate(link.AbsoluteUri);
                else service.NavigateToMain(link.AbsoluteUri);
                return;
            }

            if (args is ShareTargetActivatedEventArgs share)
            {
                var package = new DataPackage();
                var operation = share.ShareOperation.Data;
                if (operation.AvailableFormats.Contains(StandardDataFormats.ApplicationLink))
                {
                    package.SetApplicationLink(await operation.GetApplicationLinkAsync());
                }
                if (operation.AvailableFormats.Contains(StandardDataFormats.Bitmap))
                {
                    package.SetBitmap(await operation.GetBitmapAsync());
                }
                //if (operation.Contains(StandardDataFormats.Html))
                //{
                //    package.SetHtmlFormat(await operation.GetHtmlFormatAsync());
                //}
                //if (operation.Contains(StandardDataFormats.Rtf))
                //{
                //    package.SetRtf(await operation.GetRtfAsync());
                //}
                if (operation.AvailableFormats.Contains(StandardDataFormats.StorageItems))
                {
                    var receivedItems = await operation.GetStorageItemsAsync();
                    IEnumerable<IStorageItem> storageItems = receivedItems.ToArray();
                    package.SetStorageItems(storageItems);
                }
                if (operation.AvailableFormats.Contains(StandardDataFormats.Text))
                {
                    package.SetText(await operation.GetTextAsync());
                }
                //if (operation.Contains(StandardDataFormats.Uri))
                //{
                //    package.SetUri(await operation.GetUriAsync());
                //}
                if (operation.AvailableFormats.Contains(StandardDataFormats.WebLink))
                {
                    package.SetWebLink(await operation.GetWebLinkAsync());
                }

                var query = "tg://";

                if (ApiInfo.IsUniversalApiContract5Present) //CanShareContacts? Mobile cannot!
                {
                    var contactId = await ContactsService.GetContactIdAsync(share.ShareOperation.Contacts.FirstOrDefault());
                    if (contactId is long userId)
                    {
                        var response = await _lifetime.ActiveItem.ProtoService.SendAsync(new CreatePrivateChat(userId, false));
                        if (response is Chat chat)
                        {
                            query = $"ms-contact-profile://meh?ContactRemoteIds=u" + userId;
                            App.DataPackages[chat.Id] = package.GetView();
                        }
                        else
                        {
                            App.DataPackages[0] = package.GetView();
                        }
                    }
                    else
                    {
                        App.DataPackages[0] = package.GetView();
                    }
                }
                else
                {
                    App.DataPackages[0] = package.GetView();
                }

                App.ShareOperation = share.ShareOperation;
                App.ShareWindow = _window;

                var options = new Windows.System.LauncherOptions();
                options.TargetApplicationPackageFamilyName = Package.Current.Id.FamilyName;

                await Windows.System.Launcher.LaunchUriAsync(new Uri(query), options);
            }
            else if (args is VoiceCommandActivatedEventArgs voice)
            {
                Windows.Media.SpeechRecognition.SpeechRecognitionResult speechResult = voice.Result;
                string command = speechResult.RulePath[0];

                if (command == "ShowAllDialogs")
                {
                    service.NavigateToMain(null);
                }
                if (command == "ShowSpecificDialog")
                {
                    //#TODO: Fix that this'll open a specific dialog
                    service.NavigateToMain(null);
                }
                else
                {
                    service.NavigateToMain(null);
                }
            }
            else if (args is ContactPanelActivatedEventArgs contact)
            {
                SetContactPanel(contact.ContactPanel);

                if (Application.Current.Resources.TryGet("PageHeaderBackgroundBrush", out SolidColorBrush backgroundBrush))
                {
                    contact.ContactPanel.HeaderColor = backgroundBrush.Color;
                }

                var contactId = await ContactsService.GetContactIdAsync(contact.Contact.Id);
                if (contactId is long userId)
                {
                    var response = await _lifetime.ActiveItem.ProtoService.SendAsync(new CreatePrivateChat(userId, false));
                    if (response is Chat chat)
                    {
                        service.NavigateToChat(chat);
                    }
                    else
                    {
                        ContactPanelFallback(service);
                    }
                }
                else
                {
                    ContactPanelFallback(service);
                }
            }
            else if (args is ProtocolActivatedEventArgs protocol)
            {
                if (service?.Frame?.Content is MainPage page)
                {
                    page.Activate(protocol.Uri.ToString());
                }
                else
                {
                    service.NavigateToMain(protocol.Uri.ToString());
                }

                if (App.ShareOperation != null)
                {
                    App.ShareOperation.ReportCompleted();
                    App.ShareOperation = null;
                }

                if (App.ShareWindow != null)
                {
                    try
                    {
                        await App.ShareWindow.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                        {
                            App.ShareWindow.Close();
                            App.ShareWindow = null;
                        });
                    }
                    catch { }
                }
            }
            else if (args is FileActivatedEventArgs file)
            {
                if (service?.Frame?.Content is MainPage page)
                {
                    //page.Activate(launch);
                }
                else
                {
                    service.NavigateToMain(string.Empty);
                }

                await new ThemePreviewPopup(file.Files[0].Path).ShowQueuedAsync();
            }
            else
            {
                var activate = args as ToastNotificationActivatedEventArgs;
                var launched = args as LaunchActivatedEventArgs;
                var launch = activate?.Argument ?? launched?.Arguments;

                if (service?.Frame?.Content is MainPage page)
                {
                    page.Activate(launch);
                }
                else
                {
                    service.NavigateToMain(launch);
                }
            }
        }

        private void ContactPanelFallback(INavigationService service)
        {
            if (service == null)
            {
                return;
            }

            var hyper = new Hyperlink();
            hyper.NavigateUri = new Uri("ms-settings:privacy-contacts");
            hyper.Inlines.Add(new Run { Text = "Settings" });

            var text = new TextBlock();
            text.Padding = new Thickness(12);
            text.VerticalAlignment = VerticalAlignment.Center;
            text.TextWrapping = TextWrapping.Wrap;
            text.TextAlignment = TextAlignment.Center;
            text.Inlines.Add(new Run { Text = "This app is not able to access your contacts. Go to " });
            text.Inlines.Add(hyper);
            text.Inlines.Add(new Run { Text = " to check the contacts privacy settings." });

            var page = new ContentControl();
            page.VerticalAlignment = VerticalAlignment.Center;
            page.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            page.Content = text;

            service.Frame.Content = page;
        }

        public void Handle(ISessionService session, UpdateAuthorizationState update)
        {
            if (!session.IsActive)
            {
                return;
            }

            var generation = NextAuthStateGeneration(session.Id);
            var traceAuthReadyDispatch = update.AuthorizationState is AuthorizationStateReady
                && System.Threading.Interlocked.CompareExchange(ref _authReadyDispatchTraceWritten, 1, 0) == 0;
            var authReadyQueuedAt = traceAuthReadyDispatch ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            if (traceAuthReadyDispatch)
            {
                StartupDiagnostics.Stage("Navigation.authReady.dispatch.queued");
            }

            Dispatcher.Dispatch(() =>
            {
                if (traceAuthReadyDispatch)
                {
                    var queueMs = (System.Diagnostics.Stopwatch.GetTimestamp() - authReadyQueuedAt) * 1000L
                        / System.Diagnostics.Stopwatch.Frequency;
                    StartupDiagnostics.Stage("Navigation.authReady.dispatch.started.queueMs=" + queueMs);
                    StartupDiagnostics.Stage("Navigation.authReady.dispatch.callback.begin");
                }

                try
                {
                    // High-priority Ready callbacks can overtake already queued Normal
                    // callbacks. Only the newest auth snapshot for this session may navigate.
                    if (!IsCurrentAuthStateGeneration(session.Id, generation))
                    {
                        return;
                    }

                    var root = NavigationServices.FirstOrDefault(x => x.SessionId == session.Id && x.FrameFacade.FrameId == $"{session.Id}") as IHandle<UpdateAuthorizationState>;
                    if (root != null)
                    {
                        root.Handle(update);
                    }
                }
                finally
                {
                    if (traceAuthReadyDispatch)
                    {
                        StartupDiagnostics.Stage("Navigation.authReady.dispatch.callback.end");
                    }
                }
            }, update.AuthorizationState is AuthorizationStateReady
                ? CoreDispatcherPriority.High
                : CoreDispatcherPriority.Normal);

            //await _window.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            //{
            //    _service = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId($"{session.Id}");
            //    UseActivatedArgs(_args, _service, update.AuthorizationState);
            //});
        }

        private long NextAuthStateGeneration(int sessionId)
        {
            lock (_authStateGate)
            {
                _authStateGenerations.TryGetValue(sessionId, out var generation);
                generation++;
                _authStateGenerations[sessionId] = generation;
                return generation;
            }
        }

        private bool IsCurrentAuthStateGeneration(int sessionId, long generation)
        {
            lock (_authStateGate)
            {
                return _authStateGenerations.TryGetValue(sessionId, out var current) && current == generation;
            }
        }

        public void Handle(ISessionService session, UpdateConnectionState update)
        {
            if (!session.IsActive)
            {
                return;
            }

            Dispatcher.Dispatch(() =>
            {
                foreach (var service in NavigationServices)
                {
                    if (service.SessionId == session.Id && service.IsInMainView)
                    {
                        switch (update.State)
                        {
                            case ConnectionStateWaitingForNetwork waitingForNetwork:
                                ShowStatus(Strings.Resources.WaitingForNetwork);
                                break;
                            case ConnectionStateConnecting connecting:
                                ShowStatus(Strings.Resources.Connecting);
                                break;
                            case ConnectionStateConnectingToProxy connectingToProxy:
                                ShowStatus(Strings.Resources.ConnectingToProxy);
                                break;
                            case ConnectionStateUpdating updating:
                                ShowStatus(Strings.Resources.Updating);
                                break;
                            case ConnectionStateReady ready:
                                HideStatus();
                                return;
                        }

                        break;
                    }
                }
            });
        }

        private async void ShowStatus(string text)
        {
            Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().Title = text;

            if (ApiInfo.HasStatusBar)
            {
                StatusBar.GetForCurrentView().ProgressIndicator.Text = text;
                await StatusBar.GetForCurrentView().ProgressIndicator.ShowAsync();
            }
        }

        private async void HideStatus()
        {
            Windows.UI.ViewManagement.ApplicationView.GetForCurrentView().Title = string.Empty;

            if (ApiInfo.HasStatusBar)
            {
                StatusBar.GetForCurrentView().ProgressIndicator.Text = string.Empty;
                await StatusBar.GetForCurrentView().ProgressIndicator.HideAsync();
            }
        }



        //private static Dictionary<int, WindowContext> _windowContext = new Dictionary<int, WindowContext>();
        //public static WindowContext GetForCurrentView()
        //{
        //    var id = Windows.UI.ViewManagement.ApplicationView.GetApplicationViewIdForWindow(Window.Current.CoreWindow);
        //    if (_windowContext.TryGetValue(id, out WindowContext value))
        //    {
        //        return value;
        //    }

        //    var context = new WindowContext(null, id);
        //    _windowContext[id] = context;

        //    return context;
        //}

        public static new TLWindowContext GetForCurrentView()
        {
            return WindowContext.GetForCurrentView() as TLWindowContext;
        }
    }
}
