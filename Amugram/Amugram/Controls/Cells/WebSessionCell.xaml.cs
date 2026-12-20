using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Converters;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls.Cells
{
    public sealed partial class WebSessionCell : Grid
    {
        public WebSessionCell()
        {
            InitializeComponent();
        }

        public void UpdateConnectedWebsite(IProtoService protoService, ConnectedWebsite session)
        {
            // A recycled row must never keep the preceding website's identity.
            Photo.Source = null;
            Domain.Text = session?.DomainName ?? string.Empty;
            Title.Text = string.Empty;
            Subtitle.Text = string.Empty;
            if (session == null) return;
            var bot = protoService.GetUser(session.BotUserId);
            if (bot != null)
            {
                var chat = protoService.GetChat(bot.Id);
                if (chat != null) Photo.SetChat(protoService, chat, 44);
                else Photo.Source = PlaceholderHelper.GetUser(protoService, bot, 44);
            }
            var botName = bot?.GetFullName();
            Title.Text = string.IsNullOrEmpty(botName)
                ? string.Format("{0}, {1}", session.Browser, session.Platform)
                : string.Format("{0} \u2022 {1}, {2}", botName, session.Browser, session.Platform);
            Subtitle.Text = string.Format("{0} \u2022 {1}", session.Location, BindConvert.Current.DateExtended(session.LastActiveDate));
        }
    }
}
