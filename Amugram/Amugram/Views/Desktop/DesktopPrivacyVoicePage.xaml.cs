// Unigram 2738a528, GPL-3.0. Mobile navigation adapter.
using Amugram.Common;
using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Windows.UI.Xaml;
namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPrivacyVoicePage : HostedPage
    {
        public DesktopPrivacyVoiceViewModel ViewModel => DataContext as DesktopPrivacyVoiceViewModel;
        public DesktopPrivacyVoicePage() { InitializeComponent(); DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>().VoiceRules; }
        private Visibility ConvertAlways(PrivacyValue value) => value != PrivacyValue.AllowAll ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertNever(PrivacyValue value) => value != PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
        private void Enable_Click(object sender, RoutedEventArgs e) => ViewModel.Enable();
    }
}
