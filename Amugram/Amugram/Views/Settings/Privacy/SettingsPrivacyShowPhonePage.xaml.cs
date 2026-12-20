using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Windows.UI.Xaml;

namespace Amugram.Views.Settings.Privacy
{
    public sealed partial class SettingsPrivacyShowPhonePage : HostedPage
    {
        public SettingsPrivacyPhoneViewModel ViewModel => DataContext as SettingsPrivacyPhoneViewModel;

        public SettingsPrivacyShowPhonePage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsPrivacyPhoneViewModel>();
        }

        #region Binding

        private Visibility ConvertNever(PrivacyValue value)
        {
            return value == PrivacyValue.AllowAll || value == PrivacyValue.AllowContacts ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility ConvertAlways(PrivacyValue value)
        {
            return value == PrivacyValue.AllowContacts || value == PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility ConvertFinding(PrivacyValue value)
        {
            return value == PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility ConvertPhoneLink(PrivacyValue first, PrivacyValue second)
            => first != PrivacyValue.DisallowAll || second == PrivacyValue.AllowAll ? Visibility.Visible : Visibility.Collapsed;
        private Thickness ConvertPhoneLinkMargin(PrivacyValue value)
            => value != PrivacyValue.DisallowAll ? new Thickness(24, -16, 24, 0) : new Thickness(24, 0, 24, 0);

        private string ConvertFooter(PrivacyValue value)
        {
            if (value == PrivacyValue.AllowAll)
            {
                return Strings.Resources.PrivacyPhoneInfo2;
            }

            return Strings.Resources.PrivacyPhoneInfo3;
        }

        #endregion

    }
}
