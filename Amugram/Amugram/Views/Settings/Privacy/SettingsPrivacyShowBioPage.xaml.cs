using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Windows.UI.Xaml;

namespace Amugram.Views.Settings.Privacy
{
    public sealed partial class SettingsPrivacyShowBioPage : HostedPage
    {
        public SettingsPrivacyViewModelBase ViewModel => DataContext as SettingsPrivacyViewModelBase;

        public SettingsPrivacyShowBioPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>().ShowBioRules;
        }

        private Visibility ConvertNever(PrivacyValue value)
        {
            return value == PrivacyValue.AllowAll || value == PrivacyValue.AllowContacts
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private Visibility ConvertAlways(PrivacyValue value)
        {
            return value == PrivacyValue.AllowContacts || value == PrivacyValue.DisallowAll
                ? Visibility.Visible
                : Visibility.Collapsed;
        }
    }
}
