// ProfileCell, Unigram 2738a528, GPL-3.0. Retained Mobile photo/name adapters.
using System.Text;
using Amugram.Common;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    public sealed class DesktopProfileCell : ContentControl
    {
        private ProfilePicture _photo;
        private RichTextBlock _title;
        private TextBlock _subtitle;
        private FrameworkElement _titlePanel;
        private IProtoService _service;
        private Chat _chat;
        private User _user;
        private string _caption = string.Empty;
        public DesktopProfileCell() { DefaultStyleKey = typeof(DesktopProfileCell); }
        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();
            _photo = GetTemplateChild("Photo") as ProfilePicture;
            _title = GetTemplateChild("TitleLabel") as RichTextBlock;
            _subtitle = GetTemplateChild("SubtitleLabel") as TextBlock;
            _titlePanel = GetTemplateChild("TitlePanel") as FrameworkElement;
            Bind();
        }
        public void UpdateMessageSender(IProtoService service, MessageSender sender)
        {
            _service = service;
            var value = sender == null ? null : service.GetMessageSender(sender);
            _chat = value as Chat;
            _user = value as User;
            _caption = string.Empty;
            Bind();
        }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        internal static string ExceptionCaption(ChatNotificationSettings settings, int muteFor)
        {
            if (muteFor != 0) return Label("NotificationExceptionsAlwaysOff");
            var builder = new StringBuilder(Label("NotificationExceptionsAlwaysOn"));
            if (!settings.UseDefaultShowPreview)
                builder.Append(", ").Append(Label(settings.ShowPreview ? "NotificationExceptionsPreviewShow" : "NotificationExceptionsPreviewHide"));
            if (!settings.UseDefaultSound) builder.Append(", ").Append(Label("NotificationExceptionsSoundCustom"));
            return builder.ToString();
        }
        public void UpdateNotificationException(IProtoService service, Chat chat)
        {
            _service = service; _chat = chat; _user = null; _caption = string.Empty;
            if (chat != null)
            {
                var settings = chat.NotificationSettings;
                var scope = service.GetScopeNotificationSettings(chat);
                var muteFor = settings.UseDefaultMuteFor ? scope?.MuteFor ?? 0 : settings.MuteFor;
                _caption = ExceptionCaption(settings, muteFor);
            }
            Bind();
        }
        private void Bind()
        {
            if (_photo == null || _title == null || _subtitle == null) return;
            _title.Blocks.Clear();
            _photo.SetChat(null, null, 36);
            var chat = _chat ?? (_user == null ? null : _service?.GetChat(_user.Id));
            if (chat != null)
            {
                _photo.SetChat(_service, chat, 36);
                CustomEmojiInlineHelper.UpdateNameStatus(_service, (object)_service.GetUser(chat) ?? chat, _title, _service.GetTitle(chat), 14);
            }
            else if (_user != null)
            {
                _photo.Source = PlaceholderHelper.GetUser(_service, _user, 36);
                CustomEmojiInlineHelper.UpdateNameStatus(_service, _user, _title, _user.GetFullName(), 14);
            }
            _subtitle.Text = _caption;
            var hasSubtitle = !string.IsNullOrEmpty(_caption);
            _subtitle.Visibility = hasSubtitle ? Visibility.Visible : Visibility.Collapsed;
            _titlePanel.VerticalAlignment = hasSubtitle ? VerticalAlignment.Bottom : VerticalAlignment.Center;
            Grid.SetRowSpan(_titlePanel, hasSubtitle ? 1 : 2);
        }
    }
}
