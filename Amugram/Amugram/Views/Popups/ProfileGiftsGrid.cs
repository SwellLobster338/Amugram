using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Popups
{
    public sealed class ProfileGiftsGrid : ProfileMediaGrid
    {
        private readonly long _chatId;
        private readonly List<ReceivedGift> _gifts = new List<ReceivedGift>();
        private string _offset = string.Empty;
        public ProfileGiftsGrid(IProtoService service, long chatId) : base(service, Amugram.Services.LocaleService.Current.GetString("Additional.BackportText231"), true)
        {
            _chatId = chatId;
        }
        protected override async Task LoadMoreAsync()
        {
            var owner = Service.GetChat(_chatId)?.Type is ChatTypePrivate user
                ? (MessageSender)new MessageSenderUser(user.UserId) : new MessageSenderChat(_chatId);
            var page = await Request(new GetReceivedGifts("", owner, 0, false, false, false, false, false, false, false, false, false, _offset, 40)) as ReceivedGifts;
            if (IsClosed) return;
            if (page == null) throw new System.InvalidOperationException(Strings.Resources.UnknownError);
            foreach (var gift in page.Gifts)
            {
                if (!ProfileGiftHelper.Add(_gifts, gift)) continue;
                var sticker = gift.Gift is SentGiftRegular regular ? regular.Gift?.Sticker
                    : gift.Gift is SentGiftUpgraded upgraded ? upgraded.Gift?.Model?.Sticker : null;
                var thumb = sticker?.Thumbnail;
                ImageSource avatar = null;
                if (gift.SenderId is MessageSenderUser sender && Service.GetUser(sender.UserId) is User person)
                    avatar = PlaceholderHelper.GetUser(Service, person, 24);
                else if (gift.SenderId is MessageSenderChat senderChat && Service.GetChat(senderChat.ChatId) is Chat chat)
                    avatar = PlaceholderHelper.GetChat(Service, chat, 24);
                Tiles.Add(new ProfileMediaTile
                {
                    Item = gift, Avatar = avatar,
                    Title = gift.Gift is SentGiftUpgraded unique ? unique.Gift.Title + " #" + unique.Gift.Number : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText173"),
                    Badge = gift.IsPinned ? "📌" : string.Empty,
                    File = thumb?.File ?? sticker?.StickerValue,
                    Webp = thumb != null ? thumb.Format is ThumbnailFormatWebp : sticker?.Format is StickerFormatWebp,
                    Lottie = thumb == null && sticker?.Format is StickerFormatTgs
                });
            }
            End = string.IsNullOrEmpty(page.NextOffset) || page.NextOffset == _offset;
            _offset = page.NextOffset ?? string.Empty;
        }
        protected override Task OpenAsync(ProfileMediaTile tile)
        {
            return new ReceivedGiftPopup(Service, (ReceivedGift)tile.Item, _chatId).ShowQueuedAsync();
        }
    }
}
