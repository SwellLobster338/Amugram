// Unigram 2738a528 privacy layout/behavior; GPL-3.0.
using Amugram.Common;
using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Amugram.Controls;
using Windows.UI.Xaml;
namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPrivacyShowBirthdatePage : HostedPage
    {
        public DesktopPrivacyBirthdateViewModel ViewModel => DataContext as DesktopPrivacyBirthdateViewModel;
        public DesktopPrivacyShowBirthdatePage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>().ShowBirthdateRules;
        }
        private void SetBirthdate_Click(object sender, DesktopTextUrlClickEventArgs e) => ViewModel.SetBirthdate();
        private Visibility ConvertAlways(PrivacyValue value) => value != PrivacyValue.AllowAll ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertNever(PrivacyValue value) => value != PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
    }
}
