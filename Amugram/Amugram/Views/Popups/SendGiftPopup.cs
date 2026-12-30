using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Popups
{
    // One virtualized catalog and an inline confirmation view; no nested frame navigation.
    public sealed class SendGiftPopup : ProfileMediaGrid
    {
        private readonly long _chatId;
        private readonly MessageSender _recipient;
        private readonly TextBlock _balance = new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText300"), HorizontalAlignment = HorizontalAlignment.Right };
        private readonly Grid _premium = new Grid { Visibility = Visibility.Collapsed };
        private readonly TextBlock _premiumTitle = new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText301"), FontSize = 22, Visibility = Visibility.Collapsed };
        private readonly UIElement _catalogView;
        private IList<AvailableGift> _available;
        private string _mode = "all", _offset = "";
        private int _generation;
        private bool _decorated, _details, _sending, _sent;
        private ProfileMediaTile _chosen;
        private TextBox _note;
        private ToggleSwitch _anonymous;
        private Button _send;
        private TextBlock _sendStatus;

        public SendGiftPopup(IProtoService service, long chatId) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText302"), true, true)
        {
            _chatId = chatId;
            var chat = service.GetChat(chatId);
            _recipient = chat?.Type is ChatTypePrivate user ? (MessageSender)new MessageSenderUser(user.UserId) : new MessageSenderChat(chatId);
            _catalogView = Content;
            Panel.Children.Clear();
            var header = new Grid(); header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); header.ColumnDefinitions.Add(new ColumnDefinition());
            header.Children.Add(new Image { Source = chat == null ? null : PlaceholderHelper.GetChat(service, chat, 64), Width = 64, Height = 64, Margin = new Thickness(0, 0, 12, 0) });
            var recipientName = new TextBlock { Text = chat?.Title ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText303"), FontSize = 22, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(recipientName, 1); header.Children.Add(recipientName);
            Panel.Children.Add(header); Panel.Children.Add(_balance);
            Panel.Children.Add(_premiumTitle); Panel.Children.Add(_premium);
            Panel.Children.Add(new TextBlock { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText304"), FontSize = 22 });
            var filters = new StackPanel { Orientation = Orientation.Horizontal };
            var group = Guid.NewGuid().ToString();
            foreach (var entry in new[] { new[] { "all", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText145") }, new[] { "limited", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText305") }, new[] { "mine", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText306") } })
            {
                var mode = entry[0];
                var button = new RadioButton { Content = entry[1], GroupName = group, MinHeight = 44, Margin = new Thickness(0, 0, 8, 0), IsChecked = mode == "all" };
                button.Checked += async (s, e) => await FilterAsync(mode);
                filters.Children.Add(button);
            }
            Panel.Children.Add(new ScrollViewer { Content = filters, HorizontalScrollMode = ScrollMode.Enabled, VerticalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled }); Panel.Children.Add(Status);
            Action(Symbol.Shop, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText307"), async () => await new GiftMarketPopup(Service, _recipient).ShowQueuedAsync());
            Opened += async (s, e) =>
            {
                await LoadBalanceAsync();
                if (_decorated || IsClosed || !(_recipient is MessageSenderUser)) return;
                _decorated = true;
                try
                {
                    var choices = await Request(new GetPremiumGiftPaymentOptions()) as PremiumGiftPaymentOptions;
                    if (IsClosed || choices == null) return;
                    var options = choices.Options.Where(x => x.StarCount > 0).GroupBy(x => x.MonthCount).Select(x => x.First()).OrderBy(x => x.MonthCount).Take(3).ToList();
                    for (var i = 0; i < options.Count; i++)
                    {
                        var option = options[i];
                        _premium.ColumnDefinitions.Add(new ColumnDefinition());
                        var tile = MakeTile(option, option.Sticker, option.MonthCount + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText308"), "★ " + option.StarCount);
                        var image = new Image { Height = 72, Stretch = Stretch.Uniform };
                        var body = new StackPanel(); body.Children.Add(image);
                        body.Children.Add(new TextBlock { Text = option.MonthCount + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText309"), FontSize = 16, TextAlignment = TextAlignment.Center });
                        body.Children.Add(new TextBlock { Text = "★ " + option.StarCount, TextAlignment = TextAlignment.Center });
                        if (option.DiscountPercentage > 0) body.Children.Add(new TextBlock { Text = "−" + option.DiscountPercentage + "%", TextAlignment = TextAlignment.Center });
                        var card = new Button { Content = body, MinHeight = 140, Padding = new Thickness(6), Margin = new Thickness(2), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Stretch, Background = Application.Current.Resources["PageSubHeaderBackgroundBrush"] as Brush };
                        card.Click += async (sender, args) => await OpenAsync(tile);
                        Grid.SetColumn(card, i); _premium.Children.Add(card);
                        _ = FillPreviewAsync(image, tile);
                    }
                    _premium.Visibility = _premiumTitle.Visibility = options.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                }
                catch { _decorated = false; } // Catalog gifts remain available if Premium options fail.
            };
        }

        private async Task FillPreviewAsync(Image image, ProfileMediaTile tile)
        {
            try { if (tile.File != null) { var preview = await ReadPreviewAsync(tile); if (!IsClosed) image.Source = preview; } } catch { }
        }
        private async Task LoadBalanceAsync()
        {
            try
            {
                var result = await Request(new GetStarTransactions(new MessageSenderUser(Service.Options.MyId), "", null, "", 1)) as StarTransactions;
                if (!IsClosed) _balance.Text = result?.StarAmount == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText310") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText311") + result.StarAmount.StarCount;
            }
            catch { if (!IsClosed) _balance.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText310"); }
        }
        private async Task FilterAsync(string mode)
        {
            if (_mode == mode) return;
            _mode = mode; ++_generation; _offset = ""; Tiles.Clear(); End = false;
            while (Loading && !IsClosed) await Task.Delay(30);
            if (!IsClosed) await LoadMoreSafelyAsync();
        }
        protected override async Task LoadMoreAsync()
        {
            var generation = _generation;
            if (_mode == "mine")
            {
                var page = await Request(new GetReceivedGifts("", new MessageSenderUser(Service.Options.MyId), 0, false, false, false, false, false, false, false, false, false, _offset, 40)) as ReceivedGifts;
                if (IsClosed || generation != _generation) return;
                if (page == null) throw new InvalidOperationException(Strings.Resources.UnknownError);
                foreach (var gift in page.Gifts.Where(x => x.CanBeTransferred && !string.IsNullOrEmpty(x.ReceivedGiftId)))
                {
                    if (Tiles.Any(x => (x.Item as ReceivedGift)?.ReceivedGiftId == gift.ReceivedGiftId)) continue;
                    var sticker = gift.Gift is SentGiftUpgraded upgraded ? upgraded.Gift?.Model?.Sticker : (gift.Gift as SentGiftRegular)?.Gift?.Sticker;
                    Tiles.Add(MakeTile(gift, sticker, gift.Gift is SentGiftUpgraded unique ? unique.Gift.Title + " #" + unique.Gift.Number : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173"), gift.TransferStarCount == 0 ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText312") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText313") + gift.TransferStarCount));
                }
                End = string.IsNullOrEmpty(page.NextOffset) || page.NextOffset == _offset; _offset = page.NextOffset ?? "";
                return;
            }
            if (_available == null) _available = (await Request(new GetAvailableGifts()) as AvailableGifts)?.Gifts;
            if (IsClosed || generation != _generation) return;
            foreach (var entry in _available ?? new List<AvailableGift>())
            {
                if (entry.Gift == null || entry.Gift.OverallLimits?.RemainingCount == 0 || entry.Gift.UserLimits?.RemainingCount == 0) continue;
                if (_mode == "limited" && entry.Gift.OverallLimits == null) continue;
                Tiles.Add(MakeTile(entry, entry.Gift.Sticker, entry.Title ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173"), "★ " + entry.Gift.StarCount));
            }
            End = true;
        }
        private static ProfileMediaTile MakeTile(object item, Sticker sticker, string title, string badge)
        {
            var thumbnail = sticker?.Thumbnail;
            return new ProfileMediaTile { Item = item, Title = title, Badge = badge, File = thumbnail?.File ?? sticker?.StickerValue,
                Webp = thumbnail != null ? thumbnail.Format is ThumbnailFormatWebp : sticker?.Format is StickerFormatWebp,
                Lottie = thumbnail == null && sticker?.Format is StickerFormatTgs };
        }
        protected override async Task OpenAsync(ProfileMediaTile tile)
        {
            if (_details || IsClosed) return;
            _chosen = tile; _details = true; _sent = false;
            var body = new Amugram.Controls.MobileStackPanel { Margin = new Thickness(16), ItemSpacing = 16 };
            var back = new Amugram.Controls.BadgeButton { Content = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText314"), Glyph = "\uE72B", Style = (Style)Application.Current.Resources["TextGlyphButtonStyle"] };
            back.Click += (s, e) => TryGoBack(); body.Children.Add(back);
            var preview = new Image { Source = tile.Preview, Height = 180, Stretch = Stretch.Uniform }; body.Children.Add(preview);
            body.Children.Add(new TextBlock { Text = tile.Title, FontSize = 24, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center });
            body.Children.Add(new TextBlock { Text = tile.Badge, FontSize = 20, TextAlignment = TextAlignment.Center });
            _note = new TextBox { Header = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText315"), MaxLength = 300, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 88 };
            _anonymous = new ToggleSwitch { Header = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText316") };
            if (!(tile.Item is ReceivedGift)) body.Children.Add(_note);
            if (tile.Item is AvailableGift) body.Children.Add(_anonymous);
            _sendStatus = new TextBlock { TextWrapping = TextWrapping.Wrap }; body.Children.Add(_sendStatus);
            _send = new Button { Content = ActionContent((tile.Item is ReceivedGift ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText317") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText318")) + tile.Badge, Symbol.Send), Style = (Style)Application.Current.Resources["AccentButtonStyle"], MinHeight = 48, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
            _send.Click += async (s, e) => await SendAsync(); body.Children.Add(_send);
            Content = null; Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            if (preview.Source == null) await FillPreviewAsync(preview, tile);
        }
        public override bool TryGoBack()
        {
            if (!_details) return false;
            if (_sending) return true;
            _details = false; _chosen = null; Content = null; Content = _catalogView;
            Tiles.Clear(); _offset = ""; End = false; _ = LoadMoreSafelyAsync();
            _ = LoadBalanceAsync(); return true;
        }
        private async Task SendAsync()
        {
            if (_sending || _sent || !_details || IsClosed) return;
            _sending = true; _send.IsEnabled = false; _sendStatus.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText319");
            try
            {
                Function request; long price;
                if (_chosen.Item is AvailableGift selected)
                {
                    _available = (await Request(new GetAvailableGifts()) as AvailableGifts)?.Gifts;
                    var fresh = _available?.FirstOrDefault(x => x.Gift.Id == selected.Gift.Id)?.Gift;
                    if (fresh == null || fresh.OverallLimits?.RemainingCount == 0 || fresh.UserLimits?.RemainingCount == 0) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText320"));
                    price = fresh.StarCount;
                    if (price != selected.Gift.StarCount) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText321"));
                    request = new SendGift(fresh.Id, _recipient, ModernMessageHelper.Text(_note.Text), _anonymous.IsOn, false);
                }
                else if (_chosen.Item is PremiumGiftPaymentOption premium)
                {
                    var fresh = (await Request(new GetPremiumGiftPaymentOptions()) as PremiumGiftPaymentOptions)?.Options.FirstOrDefault(x => x.MonthCount == premium.MonthCount && x.StarCount == premium.StarCount);
                    if (fresh == null || fresh.StarCount <= 0) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText322"));
                    price = fresh.StarCount;
                    request = new GiftPremiumWithStars(((MessageSenderUser)_recipient).UserId, price, fresh.MonthCount, ModernMessageHelper.Text(_note.Text));
                }
                else
                {
                    var owned = (ReceivedGift)_chosen.Item;
                    var fresh = await Request(new GetReceivedGift(owned.ReceivedGiftId)) as ReceivedGift;
                    if (fresh?.CanBeTransferred != true || fresh.TransferStarCount != owned.TransferStarCount) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText323"));
                    price = fresh.TransferStarCount; request = new TransferGift("", fresh.ReceivedGiftId, _recipient, price);
                }
                if (IsClosed || !_details) return;
                if (price < 0) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText324"));
                var confirmed = await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText325") + (Service.GetChat(_chatId)?.Title ?? "") + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText187") + price, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText326"), Strings.Resources.OK, Strings.Resources.Cancel);
                if (confirmed != ContentDialogResult.Primary || IsClosed || !_details) return;
                _sendStatus.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText327"); await Request(request);
                _sent = true; if (!IsClosed) _sendStatus.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText328");
                _available = null;
            }
            catch (Exception ex) { if (!IsClosed) _sendStatus.Text = ex.Message; }
            finally { _sending = false; if (!IsClosed) _send.IsEnabled = !_sent; }
        }
    }
}
