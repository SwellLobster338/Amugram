// SettingsPrivacyNewChatPage, Unigram 2738a528, GPL-3.0. Mobile TDLib adapter.
using System;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels.Settings;
using Amugram.ViewModels.Settings.Privacy;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopPrivacyNewChatPage : HostedPage
    {
        public DesktopPrivacyNewChatViewModel ViewModel => DataContext as DesktopPrivacyNewChatViewModel;
        public DesktopPrivacyNewChatPage()
        {
            StartupDiagnostics.TraceImmediate("privacy.newChat.constructor.begin");
            InitializeComponent();
            StartupDiagnostics.TraceImmediate("privacy.newChat.initializeComponent.done");
            DataContext = TLContainer.Current.Resolve<SettingsPrivacyAndSecurityViewModel>().NewChatRules;
            StartupDiagnostics.TraceImmediate("privacy.newChat.dataContext.done");
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private void PrivacyChoice_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            PrivacyValue value;
            if (button == null || !Enum.TryParse(button.Tag as string, out value)) return;
            if (value != PrivacyValue.AllowAll && !ViewModel.CanSetNewChatPrivacySettings)
            {
                ViewModel.Enable();
                return;
            }
            ViewModel.SelectedItem = value;
        }
        private string ConvertFooter(PrivacyValue value) => Label(value == PrivacyValue.DisallowAll ? "PrivateMessagesChargePriceInfo" : "PrivacyMessagesInfo");
        private Visibility ConvertFee(PrivacyValue value) => value == PrivacyValue.DisallowAll && ViewModel.CanSetNewChatPrivacySettings ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertAllowAll(PrivacyValue value) => value == PrivacyValue.AllowAll ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertAllowContacts(PrivacyValue value) => value == PrivacyValue.AllowContacts ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertDisallowAll(PrivacyValue value) => value == PrivacyValue.DisallowAll ? Visibility.Visible : Visibility.Collapsed;
        private Visibility ConvertLocked(bool canSet) => canSet ? Visibility.Collapsed : Visibility.Visible;
        private string ConvertPriceValue(int value) => Locale.Declension("Desktop.StarsCount", value);
        private string ConvertPriceFee(int value)
        {
            long rate = ViewModel.ProtoService.Options.GetValue<long>("thousand_star_to_usd_rate");
            if (rate <= 0) return string.Empty;
            return string.Format(Label("PrivateMessagesPriceInfo"), 85, Locale.FormatCurrency((long)(value / 1000d * rate), "USD"));
        }
    }
}
