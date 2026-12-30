using System;
using System.Globalization;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Automation;

namespace Amugram.Views.Popups
{
    // Implements the Android-style per-chat translation controls with Amugram's
    // existing TDLib TranslateMessageText pipeline. No Android Java is copied.
    public sealed class ChatTranslationPopup : ModernFeaturePopup
    {
        public static string Key(IProtoService service, long chatId) => "ChatTranslation_" + service.SessionId + "_" + service.Options.MyId + "_" + chatId;

        public ChatTranslationPopup(IProtoService service, long chatId, Action reset)
            : base(service, LocaleService.Current.GetString("Additional.BackportText095"))
        {
            var languageLabel = LocaleService.Current.GetString("Additional.BackportText378");
            var language = new ComboBox
            {
                Header = languageLabel,
                Style = Application.Current.Resources["PlainComboBoxStyle"] as Style,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinWidth = 0,
                MinHeight = 48,
                Margin = new Thickness(0, 0, 0, 8),
                FontSize = (double)Application.Current.Resources["AmugramMobileTypeBody"]
            };
            AutomationProperties.SetName(language, languageLabel);

            var selected = ApplicationData.Current.LocalSettings.Values[Key(service, chatId)] as string
                ?? ApplicationData.Current.LocalSettings.Values["MessageTranslationLanguage"] as string
                ?? (LocaleService.Current.Language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName).Split('-', '_')[0];
            foreach (var code in TranslationLanguages.Codes)
            {
                var item = new ComboBoxItem { Content = TranslationLanguages.Name(code), Tag = code };
                language.Items.Add(item);
                if (string.Equals(code, selected, StringComparison.OrdinalIgnoreCase)) language.SelectedItem = item;
            }
            if (language.SelectedItem == null)
            {
                var fallback = Array.IndexOf(TranslationLanguages.Codes, "en");
                language.SelectedIndex = fallback >= 0 ? fallback : 0;
            }

            var actions = new StackPanel();
            actions.Children.Add(language);
            var enable = Action(
                LocaleService.Current.GetString("Additional.BackportText096"),
                async () =>
                {
                    var me = await Request(new GetMe()) as User;
                    var chat = Service.GetChat(chatId);
                    var allowed = me?.IsPremium == true
                        || chat?.Type is ChatTypeSupergroup group && Service.GetSupergroup(group.SupergroupId)?.HasAutomaticTranslation == true;
                    if (!allowed) throw new InvalidOperationException(LocaleService.Current.GetString("Additional.BackportText097"));

                    if (!(language.SelectedItem is ComboBoxItem item) || !(item.Tag is string code)) return;
                    ApplicationData.Current.LocalSettings.Values[Key(service, chatId)] = code;
                    reset?.Invoke();
                    Hide();
                }, Symbol.Forward);
            StyleActionRow(enable);
            Panel.Children.Remove(enable);
            actions.Children.Add(enable);

            actions.Children.Add(new Border
            {
                Height = 1,
                Margin = new Thickness(12, 0, 12, 0),
                Background = Application.Current.Resources["SystemControlForegroundBaseLowBrush"] as Windows.UI.Xaml.Media.Brush
            });

            var disable = Action(
                LocaleService.Current.GetString("Additional.BackportText098"),
                () =>
                {
                    ApplicationData.Current.LocalSettings.Values.Remove(Key(service, chatId));
                    reset?.Invoke();
                    Hide();
                    return Task.CompletedTask;
                }, Symbol.Forward);
            StyleActionRow(disable);
            Panel.Children.Remove(disable);
            actions.Children.Add(disable);

            var card = new Border
            {
                Style = Application.Current.Resources["AmugramMobileSurfaceCardStyle"] as Style,
                Padding = new Thickness(12, 12, 12, 8),
                Margin = new Thickness(12, 8, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Child = actions
            };
            Panel.Children.Add(card);
        }

        private static void StyleActionRow(Button button)
        {
            button.Style = Application.Current.Resources["EmptyButtonStyle"] as Style;
            button.MinHeight = 52;
            button.Margin = new Thickness(0);
            button.Padding = new Thickness(8, 4, 8, 4);
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment = HorizontalAlignment.Left;
            button.VerticalContentAlignment = VerticalAlignment.Center;
        }
    }
}
