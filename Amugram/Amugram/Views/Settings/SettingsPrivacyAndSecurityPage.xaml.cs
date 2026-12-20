using Amugram.Common;
using Amugram.ViewModels.Settings;
using Amugram.Views.Settings.Privacy;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Settings
{
    public sealed partial class SettingsPrivacyAndSecurityPage : HostedPage
    {
        public SettingsPrivacyAndSecurityViewModel ViewModel => DataContext as SettingsPrivacyAndSecurityViewModel;

        public SettingsPrivacyAndSecurityPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>();
        }

        private void Passkeys_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(Amugram.Views.Desktop.DesktopPasskeysPage));
        }

        private void WebSessions_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsWebSessionsPage));
        }

        private void BlockedUsers_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsBlockedChatsPage));
        }

        private void ShowPhone_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPrivacyShowPhonePage));
        }

        private void StatusTimestamp_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPrivacyShowStatusPage));
        }

        private void ProfilePhoto_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPrivacyShowPhotoPage));
        }

        private void Forwards_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPrivacyShowForwardedPage));
        }

        private void PhoneCall_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPrivacyAllowCallsPage));
        }

        private void ChatInvite_Click(object sender, RoutedEventArgs e)
        {
            Frame.Navigate(typeof(SettingsPrivacyAllowChatInvitesPage));
        }

        private void Bio_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(SettingsPrivacyShowBioPage));
        private void Birthdate_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(Desktop.DesktopPrivacyShowBirthdatePage));
        private void ProfileAudio_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(Desktop.DesktopPrivacyShowProfileAudioPage));
        private void Gifts_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(Desktop.DesktopPrivacyGiftsPage));
        private void Voice_Click(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(Desktop.DesktopPrivacyVoicePage));
        private void Messages_Click(object sender, RoutedEventArgs e)
        {
            StartupDiagnostics.TraceImmediate("privacy.newChat.navigate.begin");
            Frame.Navigate(typeof(Desktop.DesktopPrivacyNewChatPage));
            StartupDiagnostics.TraceImmediate("privacy.newChat.navigate.returned");
        }
        private async void Archive_Click(object sender, RoutedEventArgs e)
            => await new Desktop.DesktopArchivePopup(ViewModel.ProtoService, ViewModel.CacheService).ShowQueuedAsync();
        private async void AutoDelete_Click(object sender, RoutedEventArgs e)
            => await new Desktop.DesktopAutoDeleteView(ViewModel.ProtoService).ShowQueuedAsync(ViewModel.NavigationService);
        private string ConvertDefaultTtl(int seconds) => seconds == 0 ? Strings.Resources.ShortMessageLifetimeForever : Locale.FormatTtl(seconds);

        #region Binding

        private string ConvertOnOff(bool value)
        {
            return value ? Strings.Resources.PasswordOn : Strings.Resources.PasswordOff;
        }

        private string ConvertSync(bool sync)
        {
            return sync ? Strings.Resources.SyncContactsInfoOn : Strings.Resources.SyncContactsInfoOff;
        }

        private string ConvertP2P(int mode)
        {
            switch (mode)
            {
                case 0:
                default:
                    return Strings.Resources.LastSeenEverybody;
                case 1:
                    return Strings.Resources.LastSeenContacts;
                case 2:
                    return Strings.Resources.LastSeenNobody;
            }
        }

        private string ConvertTtl(int days)
        {
            if (days >= 365)
            {
                return Locale.Declension("Years", days / 365);
            }

            return Locale.Declension("Months", days / 30);
        }

        #endregion
    }
}
