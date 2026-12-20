using System;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class ReceivedGiftPopup : ModernFeaturePopup
    {
        public ReceivedGiftPopup(IProtoService service, ReceivedGift gift, long ownerChatId = 0, bool? canManage = null) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173"))
        {
            var section = Panel.Children.Count;
            var title = gift.Gift is SentGiftUpgraded upgraded ? upgraded.Gift.Title + " #" + upgraded.Gift.Number
                + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText271") + upgraded.Gift.Model.Name + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText179") + upgraded.Gift.Symbol.Name + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText180") + upgraded.Gift.Backdrop.Name
                : gift.Gift is SentGiftRegular regular ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText244") + regular.Gift.StarCount + " Stars" : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173");
            Panel.Children.Add(new TextBlock { Text = title + "\n" + gift.Text?.Text, TextWrapping = TextWrapping.Wrap });
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText182")); section = Panel.Children.Count;
            var own = canManage ?? (ownerChatId == 0 || Service.GetChat(ownerChatId)?.Type is ChatTypePrivate user && user.UserId == Service.Options.MyId);
            if (!own) return;
            if (gift.Gift is SentGiftUpgraded unique)
            {
                var price = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText272"), (unique.Gift.ResaleParameters?.StarCount ?? 0).ToString());
                Action(Symbol.Save, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText273"), async () =>
                {
                    if (!long.TryParse(price.Text, out var stars) || stars < 0) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText274"));
                    var fresh = await Request(new GetReceivedGift(gift.ReceivedGiftId)) as ReceivedGift;
                    if (IsClosed) return;
                    if (!(fresh?.Gift is SentGiftUpgraded) || fresh.NextResaleDate > DateTimeOffset.UtcNow.ToUnixTimeSeconds()) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText275"));
                    if (await Amugram.Controls.MessagePopup.ShowAsync(stars == 0 ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText276") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText277") + stars + "?", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText278"), Strings.Resources.OK, Strings.Resources.Cancel) != ContentDialogResult.Primary || IsClosed) return;
                    await Request(new SetGiftResalePrice(gift.ReceivedGiftId, stars == 0 ? null : new GiftResalePriceStar(stars))); Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText279");
                });
                if (unique.Gift.CraftProbabilityPerMille > 0) Action(Symbol.Edit, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText280"), async () => await new GiftCraftPopup(Service, unique.Gift.RegularGiftId).ShowQueuedAsync());
            }
            if (Panel.Children.Count > section) { Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText281")); section = Panel.Children.Count; }
            var shown = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText282"), IsChecked = gift.IsSaved }; Panel.Children.Add(shown);
            Action(Symbol.Save, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText283"), async () =>
            {
                await Request(new ToggleGiftIsSaved(gift.ReceivedGiftId, shown.IsChecked == true)); Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText018");
            });
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText284")); section = Panel.Children.Count;
            if (gift.CanBeUpgraded && gift.Gift is SentGiftRegular original)
                Action(Symbol.Favorite, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText285"), async () =>
                {
                    var preview = await Request(new GetGiftUpgradePreview(original.Gift.Id)) as GiftUpgradePreview;
                    var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                    var price = preview?.Prices.Where(x => x.Date <= now).OrderByDescending(x => x.Date).FirstOrDefault();
                    if (price == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText286"));
                    var confirmation = Panel.Children.Count;
                    var consent = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText287") + price.StarCount + " Stars" }; Panel.Children.Add(consent);
                    Action(Symbol.Accept, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText288"), async () =>
                    {
                        if (consent.IsChecked != true) return;
                        await Request(new UpgradeGift("", gift.ReceivedGiftId, true, price.StarCount));
                        consent.IsChecked = false; consent.IsEnabled = false; Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText289");
                    });
                    Section(confirmation, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText290"));
                });
            if (Panel.Children.Count > section) { Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText291")); section = Panel.Children.Count; }
            if (gift.CanBeTransferred)
            {
                var recipient = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText292"));
                var consent = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText293") + gift.TransferStarCount + " Stars" }; Panel.Children.Add(consent);
                Action(Symbol.Send, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText294"), async () =>
                {
                    if (consent.IsChecked != true) return;
                    var chat = await Request(new SearchPublicChat(recipient.Text.Trim().TrimStart('@'))) as Chat;
                    var owner = chat?.Type is ChatTypePrivate target ? (MessageSender)new MessageSenderUser(target.UserId)
                        : chat == null ? null : new MessageSenderChat(chat.Id);
                    if (owner == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText295"));
                    await Request(new TransferGift("", gift.ReceivedGiftId, owner, gift.TransferStarCount));
                    consent.IsChecked = false; consent.IsEnabled = false; Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText296");
                });
            }
            if (Panel.Children.Count > section) Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText297"));
        }
    }

}
