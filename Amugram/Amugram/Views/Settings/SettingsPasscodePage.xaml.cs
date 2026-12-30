using System;
using Amugram.Common;
using Amugram.ViewModels.Settings;
using Windows.Security.Credentials;
using Windows.UI.Xaml;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsPasscodePage : HostedPage
    {
        private bool _initializing = true;
        private bool _toggling;

        public SettingsPasscodeViewModel ViewModel => DataContext as SettingsPasscodeViewModel;

        public SettingsPasscodePage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsPasscodeViewModel>();
        }

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Biometrics.Visibility = await KeyCredentialManager.IsSupportedAsync() ? Visibility.Visible : Visibility.Collapsed;
            IsEnabled.IsOn = ViewModel.IsEnabled;
            _initializing = false;
        }

        #region Binding

        private string ConvertAutolock(int seconds)
        {
            return Locale.FormatAutoLock(seconds);
        }

        #endregion

        private async void ToggleSwitch_ToggledAsync(object sender, RoutedEventArgs e)
        {
            if (_initializing || _toggling || IsEnabled.IsOn == ViewModel.IsEnabled) return;
            _toggling = true;
            try
            {
                await ViewModel.TogglePasscode();
            }
            finally
            {
                IsEnabled.IsOn = ViewModel.IsEnabled;
                _toggling = false;
            }
        }
    }
}
