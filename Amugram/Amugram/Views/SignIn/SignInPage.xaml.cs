using System.Numerics;
using System;
using System.Linq;
using Amugram.Common;
using Amugram.Entities;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.SignIn;
using Windows.ApplicationModel;
using Windows.Foundation;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.SignIn
{
    public sealed partial class SignInPage : Page, ISignInDelegate
    {
        public SignInViewModel ViewModel => DataContext as SignInViewModel;

        public SignInPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SignInViewModel, ISignInDelegate>(this);

            Transitions = ApiInfo.CreateSlideTransition();

            Diagnostics.Text = Package.Current.DisplayName + " " + GetVersion() + "\r\nPUBLIC BUILD";


        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            SystemNavigationManager.GetForCurrentView().BackRequested += Country_BackRequested;
            ViewModel.PropertyChanged += OnPropertyChanged;
            UpdateQrCodeMode(ViewModel.PreferPhone ? QrCodeMode.Secondary
                : ViewModel.ProtoService.GetAuthorizationState() is Telegram.Td.Api.AuthorizationStateWaitOtherDeviceConfirmation
                    ? QrCodeMode.Primary : QrCodeMode.Secondary);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            SystemNavigationManager.GetForCurrentView().BackRequested -= Country_BackRequested;
            ViewModel.PropertyChanged -= OnPropertyChanged;
        }

        private string GetVersion()
        {
            PackageVersion version = Services.SettingsService.GetAppVersion();
            return $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}";
        }

        private void OnPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case "PHONE_NUMBER_INVALID":
                    VisualUtilities.ShakeView(PrimaryInput);
                    PhoneErrorText.Visibility = Visibility.Visible;
                    AnnounceLiveRegion(PhoneErrorText);
                    break;
                case "IsLoading":
                    if (ViewModel.IsLoading)
                    {
                        PhoneErrorText.Visibility = Visibility.Collapsed;
                        AnnounceLiveRegion(PhoneLoadingText);
                    }
                    break;
            }
        }

        private void PhoneNumber_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (PhoneErrorText.Visibility == Visibility.Visible)
            {
                PhoneErrorText.Visibility = Visibility.Collapsed;
            }
        }

        private void AnnounceLiveRegion(TextBlock textBlock)
        {
            var peer = FrameworkElementAutomationPeer.FromElement(textBlock);
            if (peer != null)
            {
                peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(OnPagePointerPressed), true);
            if (PhonePanel.Visibility == Visibility.Visible) PrimaryInput.Focus(FocusState.Keyboard);
        }

        private void OnPagePointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (Switch2.Visibility != Visibility.Visible || Switch2.ActualWidth <= 0 || Switch2.ActualHeight <= 0)
            {
                return;
            }

            var point = e.GetCurrentPoint(this).Position;
            var bounds = Switch2.TransformToVisual(this).TransformBounds(
                new Rect(0, 0, Switch2.ActualWidth, Switch2.ActualHeight));
            if (!bounds.Contains(point))
            {
                return;
            }

            e.Handled = true;
            StartupDiagnostics.Stage("signin.qr.tap");
            ViewModel?.SwitchCommand?.Execute(null);
        }

        private async void CountryPicker_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel == null) return;
            CountrySearch.Text = string.Empty;
            FilterCountries();
            CountryPanel.Visibility = Visibility.Visible;
            if (ViewModel.SelectedCountry != null)
            {
                CountryList.SelectedItem = ViewModel.SelectedCountry;
                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                {
                    if (CountryPanel.Visibility == Visibility.Visible)
                        CountryList.ScrollIntoView(ViewModel.SelectedCountry);
                });
            }
        }

        private void CountryBack_Click(object sender, RoutedEventArgs e) => CloseCountryPanel();

        private void Country_BackRequested(object sender, BackRequestedEventArgs e)
        {
            if (CountryPanel.Visibility == Visibility.Visible)
            {
                e.Handled = true;
                CloseCountryPanel();
            }
        }

        private void CloseCountryPanel()
        {
            CountryPanel.Visibility = Visibility.Collapsed;
        }

        private void CountrySearch_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (CountryPanel?.Visibility == Visibility.Visible) FilterCountries();
        }

        private void FilterCountries()
        {
            var query = CountrySearch.Text.Trim().TrimStart('+');
            CountryList.ItemsSource = ViewModel.Countries.Where(country =>
                string.IsNullOrEmpty(query) ||
                (country.DisplayName ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                (country.Name ?? string.Empty).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0 ||
                (country.Code ?? string.Empty).Equals(query, StringComparison.OrdinalIgnoreCase) ||
                (country.PhoneCode ?? string.Empty).StartsWith(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(country => country.Code == "YL").ToList();
        }

        private void CountryList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is Country country)
            {
                ViewModel.SelectedCountry = country;
                CloseCountryPanel();
                PrimaryInput.Focus(FocusState.Keyboard);
            }
        }

        private void PhoneNumber_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                ViewModel.SendCommand.Execute(null);
                e.Handled = true;
            }
        }

        private int _advanced;

        private void Diagnostics_Click(object sender, RoutedEventArgs e)
        {
            _advanced++;

            if (_advanced >= 10)
            {
                _advanced = 0;

                Frame.Navigate(typeof(DiagnosticsPage));
            }
        }

        private void Switch1_Click(object sender, RoutedEventArgs e)
        {
            ViewModel.PreferPhone = true;
            UpdateQrCodeMode(QrCodeMode.Secondary);
            PrimaryInput.Focus(FocusState.Keyboard);
        }

        public void UpdateQrCodeMode(QrCodeMode mode)
        {
            StartupDiagnostics.Stage("signin.qr.mode:" + mode);
            if (mode == QrCodeMode.Loading)
            {
                LoadingVisualization.IsActive = true;
                ProxyButton.Visibility = Visibility.Visible;
                TokenPanelScrollViewer.Visibility = Visibility.Collapsed;
                TokenPanel.Visibility = Visibility.Collapsed;
                PhonePanel.Visibility = Visibility.Collapsed;
            }
            else if (mode == QrCodeMode.Disabled || mode == QrCodeMode.Secondary)
            {
                ViewModel.IsLoading = false;
                LoadingVisualization.IsActive = false;
                ProxyButton.Visibility = Visibility.Visible;
                TokenPanelScrollViewer.Visibility = Visibility.Collapsed;
                TokenPanel.Visibility = Visibility.Collapsed;
                PhonePanel.Visibility = Visibility.Visible;
                Switch2.Visibility = mode == QrCodeMode.Secondary
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            else if (mode == QrCodeMode.Primary)
            {
                LoadingVisualization.IsActive = false;
                ProxyButton.Visibility = Visibility.Collapsed;
                TokenPanelScrollViewer.Visibility = Visibility.Visible;
                TokenPanel.Visibility = Visibility.Visible;
                PhonePanel.Visibility = Visibility.Collapsed;
                Switch2.Visibility = Visibility.Visible;
            }
        }

        public void UpdateQrCode(string code)
        {
            // Every rotated TDLib token replaces the image, including after switching pages.
            Token.Text = code;
        }
    }
}
