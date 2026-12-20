// Unigram 2738a528, GPL-3.0. Mobile navigation adapter.
using Amugram.Common;
using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Windows.UI.Xaml;
namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPrivacyGiftsPage : HostedPage
    {
        public DesktopPrivacyGiftsViewModel ViewModel => DataContext as DesktopPrivacyGiftsViewModel;
        public DesktopPrivacyGiftsPage() { InitializeComponent(); DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>().AutosaveGiftsRules; }
        private Visibility ConvertAlways(PrivacyValue value) => value != PrivacyValue.AllowAll ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertNever(PrivacyValue value) => value != PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
        private void ChangeAllowLimited_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeAllowLimited();
        private void ChangeAllowUnlimited_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeAllowUnlimited();
        private void ChangeAllowUnique_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeAllowUnique();
        private void ChangeAllowFromChannels_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeAllowFromChannels();
        private void ChangeAllowPremium_Click(object sender, RoutedEventArgs e) => ViewModel.ChangeAllowPremium();
    }
}
