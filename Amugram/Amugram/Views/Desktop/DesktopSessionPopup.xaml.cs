// SettingsSessionPopup, Unigram 2738a528, GPL-3.0. Static Mobile icon adapter.
using Amugram.Controls;
using Amugram.Controls.Cells;
using Amugram.Converters;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopSessionPopup : ContentPopup
    {
        public DesktopSessionPopup(Session session)
        {
            InitializeComponent();
            var icon = SessionCell.IconForSession(session);
            IconBackground.Background = new SolidColorBrush(icon.Background);
            Icon.Text = string.IsNullOrEmpty(icon.Glyph) ? "\uE977" : icon.Glyph;
            Title.Text = session.DeviceModel;
            Subtitle.Text = session.IsCurrent ? Strings.Resources.Online : BindConvert.Current.DateExtended(session.LastActiveDate);
            Application.Content = string.Format("{0} {1}", session.ApplicationName, session.ApplicationVersion);
            Update(Location, session.Location);
            Update(Address, session.IpAddress);
            AcceptCalls.IsChecked = session.CanAcceptCalls;
            AcceptSecretChats.IsChecked = session.CanAcceptSecretChats;
            AcceptSecretChatsPanel.Visibility = session.ApiId == 2040 || session.ApiId == 2496 ? Visibility.Collapsed : Visibility.Visible;
            PrimaryButtonText = session.IsCurrent ? string.Empty : Label("Terminate");
            SecondaryButtonText = Label("Done");
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private static void Update(DesktopSettingsButton button, string value)
        {
            button.Visibility = string.IsNullOrEmpty(value) ? Visibility.Collapsed : Visibility.Visible;
            button.Content = value;
        }
        public bool CanAcceptCalls => AcceptCalls.IsChecked == true;
        public bool CanAcceptSecretChats => AcceptSecretChats.IsChecked == true;
        private void AcceptCallsPanel_Click(object sender, RoutedEventArgs e) => AcceptCalls.IsChecked = AcceptCalls.IsChecked != true;
        private void AcceptSecretChatsPanel_Click(object sender, RoutedEventArgs e) => AcceptSecretChats.IsChecked = AcceptSecretChats.IsChecked != true;
    }
}
