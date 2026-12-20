using System;
using System.Globalization;
using Telegram.Td.Api;
using Amugram.Services;
using Amugram.Common;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class ChatTranslationPopup : ModernFeaturePopup
    {
        public static string Key(IProtoService service, long chatId) => "ChatTranslation_" + service.SessionId + "_" + service.Options.MyId + "_" + chatId;
        public ChatTranslationPopup(IProtoService service, long chatId, System.Action reset) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText095"))
        {
            var language = new ComboBox { Style = Application.Current.Resources["PlainComboBoxStyle"] as Style };
            var selected = ApplicationData.Current.LocalSettings.Values[Key(service, chatId)] as string
                ?? ApplicationData.Current.LocalSettings.Values["MessageTranslationLanguage"] as string ?? "ru";
            foreach (var code in TranslationLanguages.Codes)
            {
                var item = new ComboBoxItem { Content = TranslationLanguages.Name(code), Tag = code }; language.Items.Add(item);
                if (code == selected) language.SelectedItem = item;
            }
            if (language.SelectedItem == null) language.SelectedIndex = Array.IndexOf(TranslationLanguages.Codes, "en");
            Panel.Children.Add(language);
            Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText096"), async () =>
            {
                var me = await Request(new GetMe()) as User;
                var chat = Service.GetChat(chatId);
                var allowed = me?.IsPremium == true || chat?.Type is ChatTypeSupergroup group && Service.GetSupergroup(group.SupergroupId)?.HasAutomaticTranslation == true;
                if (!allowed) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText097"));
                ApplicationData.Current.LocalSettings.Values[Key(service, chatId)] = (string)((ComboBoxItem)language.SelectedItem).Tag;
                reset(); Hide();
            });
            Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText098"), () =>
            {
                ApplicationData.Current.LocalSettings.Values.Remove(Key(service, chatId)); reset(); Hide(); return System.Threading.Tasks.Task.CompletedTask;
            });
        }
    }
}
