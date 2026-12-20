using System;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class ChannelDirectMessagesPopup : ModernFeaturePopup
    {
        public ChannelDirectMessagesPopup(IProtoService service, long chatId, long supergroupId) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText090"))
        {
            Opened += async (s, e) =>
            {
                try
                {
                    var full = await Request(new GetSupergroupFullInfo(supergroupId)) as SupergroupFullInfo;
                    if (IsClosed || full == null) return;
                    var enabled = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText091"), IsChecked = full.DirectMessagesChatId != 0 }; Panel.Children.Add(enabled);
                    var stars = Service.Options.TryGetValue<long>("direct_channel_message_star_count_default", out var defaultPrice) ? defaultPrice : 0;
                    if (full.DirectMessagesChatId != 0)
                    {
                        var direct = await Request(new GetChat(full.DirectMessagesChatId)) as Chat;
                        if (direct?.Type is ChatTypeSupergroup group) stars = Service.GetSupergroup(group.SupergroupId)?.PaidMessageStarCount ?? stars;
                    }
                    var price = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText092"), stars.ToString());
                    Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText093"), async () =>
                    {
                        if (!long.TryParse(price.Text, out var amount) || amount < 0) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText094"));
                        await Request(new SetChatDirectMessagesGroup(chatId, enabled.IsChecked == true, amount)); Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
                    });
                }
                catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; }
            };
        }
    }
}
