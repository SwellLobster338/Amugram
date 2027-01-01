using System;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class GiftMarketPopup : ProfileMediaGrid
    {
        private readonly MessageSender _recipient;
        private long _giftId;
        private string _offset = "";
        private int _generation;
        private readonly ComboBox _order = new ComboBox { Items = { Amugram.Services.LocaleService.Current.GetString("Additional.BackportText168"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText169"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText170") }, SelectedIndex = 0 };
        public GiftMarketPopup(IProtoService service, MessageSender recipient) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText171"), true, true)
        {
            _recipient = recipient;
            _order.Style = Application.Current.Resources["PlainComboBoxStyle"] as Style;
            Panel.Children.Add(new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText172"), TextWrapping = TextWrapping.Wrap });
            Panel.Children.Add(_order);
            _order.SelectionChanged += async (s, e) => { if (_giftId != 0) await ResetAsync(); };
        }
        private async Task ResetAsync()
        {
            ++_generation; _offset = ""; End = false; Tiles.Clear();
            while (Loading && !IsClosed) await Task.Delay(30);
            if (!IsClosed) await LoadMoreSafelyAsync();
        }
        protected override async Task LoadMoreAsync()
        {
            var generation = _generation;
            if (_giftId == 0)
            {
                var result = await Request(new GetAvailableGifts()) as AvailableGifts;
                if (IsClosed || generation != _generation) return;
                foreach (var item in result?.Gifts ?? new AvailableGift[0])
                    if (item.Gift?.UpgradeVariantCount > 0 || item.Gift?.AuctionInfo != null)
                        Tiles.Add(Tile(item, item.Gift.Sticker, item.Title ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173"), item.Gift.AuctionInfo == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText174") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText175")));
                End = true; return;
            }
            GiftForResaleOrder order = _order.SelectedIndex == 1 ? (GiftForResaleOrder)new GiftForResaleOrderPriceChangeDate() : _order.SelectedIndex == 2 ? new GiftForResaleOrderNumber() : (GiftForResaleOrder)new GiftForResaleOrderPrice();
            var page = await Request(new SearchGiftsForResale(
                new long[] { _giftId }, string.Empty, order, false, false, true, false, false,
                new UpgradedGiftAttributeId[0], _offset, 30)) as GiftsForResale;
            if (IsClosed || generation != _generation) return;
            if (page == null) throw new InvalidOperationException(Strings.Resources.UnknownError);
            foreach (var item in page.Gifts)
                if (!Tiles.Any(x => (x.Item as GiftForResale)?.Gift?.Name == item.Gift?.Name))
                    Tiles.Add(Tile(item, item.Gift?.Model?.Sticker, item.Gift?.Title + " #" + item.Gift?.Number, "★ " + item.Gift?.ResaleParameters?.StarCount));
            End = string.IsNullOrEmpty(page.NextOffset) || _offset == page.NextOffset; _offset = page.NextOffset ?? "";
            if (Tiles.Count == 0) Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText176");
        }
        internal static ProfileMediaTile Tile(object item, Sticker sticker, string title, string badge)
        {
            var thumb = sticker?.Thumbnail;
            return new ProfileMediaTile { Item = item, Title = title, Badge = badge, File = thumb?.File ?? sticker?.StickerValue,
                Webp = thumb != null ? thumb.Format is ThumbnailFormatWebp : sticker?.Format is StickerFormatWebp,
                Lottie = thumb == null && sticker?.Format is StickerFormatTgs };
        }
        protected override async Task OpenAsync(ProfileMediaTile tile)
        {
            if (tile.Item is AvailableGift collection)
            {
                if (collection.Gift.AuctionInfo != null) await new GiftAuctionPopup(Service, collection.Gift, _recipient).ShowQueuedAsync();
                else { _giftId = collection.Gift.Id; await ResetAsync(); }
            }
            else if (tile.Item is GiftForResale resale) await new GiftResalePopup(Service, resale.Gift, _recipient).ShowQueuedAsync();
        }
        public override bool TryGoBack()
        {
            if (_giftId == 0) return false;
            _giftId = 0; var reset = ResetAsync(); return true;
        }
    }

    public sealed class GiftResalePopup : ModernFeaturePopup
    {
        private readonly UpgradedGift _gift;
        private readonly MessageSender _recipient;
        private readonly TextBox _note;
        private readonly CheckBox _private = new CheckBox { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText177") };
        private bool _sent;
        public GiftResalePopup(IProtoService service, UpgradedGift gift, MessageSender recipient) : base(service, gift.Title + " #" + gift.Number)
        {
            _gift = gift; _recipient = recipient;
            var section = Panel.Children.Count;
            Panel.Children.Add(new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText178") + gift.Model?.Name + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText179") + gift.Symbol?.Name + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText180") + gift.Backdrop?.Name + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText181") + gift.ResaleParameters?.StarCount, TextWrapping = TextWrapping.Wrap });
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText182")); section = Panel.Children.Count;
            _note = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText143"), "", true); _note.MaxLength = 128; Panel.Children.Add(_private);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText183"));
            Primary(Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText184"), BuyAsync, Symbol.Shop), Symbol.Shop);
        }
        private async Task BuyAsync()
        {
            if (_sent || IsClosed) return;
            var fresh = await Request(new GetUpgradedGift(_gift.Name)) as UpgradedGift;
            var price = fresh?.ResaleParameters;
            if (IsClosed) return;
            if (fresh == null || price == null || price.GramOnly || price.StarCount <= 0) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText185"));
            var name = _recipient is MessageSenderUser user ? Service.GetUser(user.UserId)?.GetFullName() : _recipient is MessageSenderChat chat ? Service.GetChat(chat.ChatId)?.Title : "";
            if (await MessagePopup.ShowAsync(fresh.Title + " #" + fresh.Number + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText186") + name + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText187") + price.StarCount, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText188"), Strings.Resources.OK, Strings.Resources.Cancel) != ContentDialogResult.Primary || IsClosed) return;
            var result = await Request(new SendResoldGift(fresh.Name, _recipient, new GiftResalePriceStar(price.StarCount), ModernMessageHelper.Text(_note.Text), _private.IsChecked == true));
            if (result is GiftResaleResultPriceIncreased) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText189"));
            if (!(result is GiftResaleResultOk)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText190"));
            _sent = true; Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText191");
        }
    }

    public sealed class GiftAuctionPopup : ModernFeaturePopup
    {
        private readonly Gift _gift;
        private readonly MessageSender _recipient;
        private readonly TextBox _bid;
        private readonly TextBlock _state = new TextBlock { TextWrapping = TextWrapping.Wrap };
        public GiftAuctionPopup(IProtoService service, Gift gift, MessageSender recipient) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText192"))
        {
            _gift = gift; _recipient = recipient;
            var section = Panel.Children.Count; Panel.Children.Add(_state);
            Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText193"), RefreshAsync, Symbol.Refresh);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText175")); section = Panel.Children.Count;
            _bid = Field(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText194"));
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText195"));
            if (recipient is MessageSenderUser) Primary(Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText196"), BidAsync, Symbol.Accept), Symbol.Accept);
            Opened += async (s, e) => { try { await RefreshAsync(); } catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; } };
        }
        private async Task BidAsync()
            {
                var state = (await Request(new GetGiftAuctionState(_gift.AuctionInfo.Id)) as GiftAuctionState)?.State as AuctionStateActive;
                if (IsClosed) return;
                if (state == null || !long.TryParse(_bid.Text, out long value) || value < state.MinBid || value <= 0 || (state.UserBid != null && value < state.UserBid.NextBidStarCount)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText197"));
                var owner = state.UserBid?.OwnerId ?? _recipient;
                var name = owner is MessageSenderUser user ? Service.GetUser(user.UserId)?.GetFullName() : owner is MessageSenderChat chat ? Service.GetChat(chat.ChatId)?.Title : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText198");
                if (await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText199") + value + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText186") + name + (state.UserBid == null ? "" : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText200")), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText201"), Strings.Resources.OK, Strings.Resources.Cancel) != ContentDialogResult.Primary || IsClosed) return;
                await Request(state.UserBid == null ? (Function)new PlaceGiftAuctionBid(_gift.Id, value, ((MessageSenderUser)_recipient).UserId, ModernMessageHelper.Text(""), false) : new IncreaseGiftAuctionBid(_gift.Id, value));
                await RefreshAsync();
            }
        private async Task RefreshAsync()
        {
            var result = await Request(new GetGiftAuctionState(_gift.AuctionInfo.Id)) as GiftAuctionState;
            if (IsClosed) return;
            _state.Text = result?.State is AuctionStateActive active ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText202") + active.CurrentRoundNumber + "/" + active.TotalRoundCount + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText203") + active.MinBid + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText204") + active.LeftItemCount + (active.UserBid == null ? "" : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText205") + active.UserBid.StarCount + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText206") + active.UserBid.NextBidStarCount)
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText207");
        }
    }

    public sealed class GiftCraftPopup : ModernFeaturePopup
    {
        private readonly long _regularId;
        private readonly System.Collections.Generic.List<ReceivedGift> _selected = new System.Collections.Generic.List<ReceivedGift>();
        private readonly System.Collections.Generic.HashSet<string> _loaded = new System.Collections.Generic.HashSet<string>();
        private string _offset = "";
        private bool _end, _sent;
        private readonly StackPanel _choices = new Amugram.Controls.MobileStackPanel { ItemSpacing = 4 };
        public GiftCraftPopup(IProtoService service, long regularId) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText208"))
        {
            _regularId = regularId;
            var section = Panel.Children.Count;
            Panel.Children.Add(new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText209"), TextWrapping = TextWrapping.Wrap });
            Action(Symbol.Refresh, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText210"), LoadAsync);
            Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText211"));
            section = Panel.Children.Count;
            Panel.Children.Add(_choices); Section(section, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText212"));
            Primary(Action(Symbol.Accept, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText213"), CraftAsync), Symbol.Accept);
        }
        private async Task CraftAsync()
            {
                if (_sent || _selected.Count < 1 || _selected.Count > 4) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText214"));
                var gifts = _selected.ToArray();
                foreach (var selected in gifts)
                {
                    var fresh = await Request(new GetReceivedGift(selected.ReceivedGiftId)) as ReceivedGift;
                    if (!(fresh?.Gift is SentGiftUpgraded upgraded) || upgraded.Gift.RegularGiftId != _regularId || fresh.CraftDate <= 0 || fresh.CraftDate > DateTimeOffset.UtcNow.ToUnixTimeSeconds() || fresh.WasRefunded) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText215"));
                    if (selected == gifts[0] && !string.IsNullOrEmpty(upgraded.Gift.GiftAddress)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText216"));
                }
                if (gifts[0].Gift is SentGiftUpgraded first && !string.IsNullOrEmpty(first.Gift.GiftAddress)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText216"));
                if (IsClosed || await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText217") + string.Join("\n", gifts.Select(x => ((SentGiftUpgraded)x.Gift).Gift.Title + " #" + ((SentGiftUpgraded)x.Gift).Gift.Number)), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText218"), Strings.Resources.OK, Strings.Resources.Cancel) != ContentDialogResult.Primary || IsClosed) return;
                var result = await Request(new CraftGift(gifts.Select(x => x.ReceivedGiftId).ToArray()));
                if (result is CraftGiftResultTooEarly) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText219"));
                if (result is CraftGiftResultInvalidGift) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText220"));
                if (!(result is CraftGiftResultSuccess) && !(result is CraftGiftResultFail)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText221"));
                _sent = true; Status.Text = result is CraftGiftResultSuccess ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText222") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText223");
            }
        private async Task LoadAsync()
        {
            if (_end) return;
            var page = await Request(new GetGiftsForCrafting(_regularId, _offset, 40)) as GiftsForCrafting;
            if (IsClosed || page == null) return;
            foreach (var gift in page.Gifts)
            {
                if (!(gift.Gift is SentGiftUpgraded upgraded) || !_loaded.Add(gift.ReceivedGiftId)) continue;
                var choice = new CheckBox { Content = upgraded.Gift.Title + " #" + upgraded.Gift.Number + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText224") + (upgraded.Gift.CraftProbabilityPerMille / 10.0).ToString("0.#") + "%", MinHeight = 48 };
                choice.Checked += (s, e) => { if (_selected.Count >= 4) choice.IsChecked = false; else _selected.Add(gift); };
                choice.Unchecked += (s, e) => _selected.Remove(gift); _choices.Children.Add(choice);
            }
            _end = string.IsNullOrEmpty(page.NextOffset) || _offset == page.NextOffset; _offset = page.NextOffset ?? "";
            if (_loaded.Count == 0) Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText225");
        }
    }
}
