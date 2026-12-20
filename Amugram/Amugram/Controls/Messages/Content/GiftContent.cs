using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Amugram.Views.Popups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls.Messages.Content
{
    public sealed class GiftContent : Amugram.Controls.MobileStackPanel, IContentWithFile
    {
        public MessageViewModel Message { get; private set; }
        private MessageViewModel _sticker;
        private IContentWithFile _content;
        public GiftContent(MessageViewModel message) { MaxWidth = 260; ItemSpacing = 6; Margin = new Thickness(10); UpdateMessage(message); }
        public bool IsValid(MessageContent content, bool primary) => content is MessageGift || content is MessageUpgradedGift;
        public void UpdateMessage(MessageViewModel message)
        {
            Message = message; Children.Clear(); _content = null;
            var gift = message.Content as MessageGift;
            var upgraded = message.Content as MessageUpgradedGift;
            var sticker = gift?.Gift?.Sticker ?? upgraded?.Gift?.Model?.Sticker;
            if (sticker != null)
            {
                _sticker = new MessageViewModel(message.ProtoService, message.PlaybackService, message.Delegate,
                    new Message { Id = message.Id, ChatId = message.ChatId, Content = new MessageSticker { Sticker = sticker } });
                FrameworkElement preview = sticker.IsAnimatedCompat() ? (FrameworkElement)new AnimatedStickerContent(_sticker)
                    : sticker.IsVideoStickerCompat() ? (FrameworkElement)new VideoStickerContent(_sticker) : new StickerContent(_sticker);
                preview.MaxWidth = 180; preview.MaxHeight = 180; Children.Add(preview); _content = preview as IContentWithFile;
            }
            Children.Add(new TextBlock { Text = ModernMessageHelper.Summary(message.Content), TextWrapping = TextWrapping.Wrap, FontWeight = Windows.UI.Text.FontWeights.SemiBold });
            Children.Add(new TextBlock { Text = gift?.Text?.Text ?? upgraded?.Text?.Text ?? "", TextWrapping = TextWrapping.Wrap });
            var id = gift?.ReceivedGiftId ?? upgraded?.ReceivedGiftId;
            if (!string.IsNullOrEmpty(id))
            {
                var details = new Button { Content = "Подробнее" };
                details.Click += async (s, e) =>
                {
                    details.IsEnabled = false;
                    try
                    {
                        var result = await message.ProtoService.SendAsync(new GetReceivedGift(id));
                        if (result is Error error) throw new System.InvalidOperationException(error.Message);
                        var received = result as ReceivedGift;
                        var receiver = gift?.ReceiverId ?? upgraded?.ReceiverId;
                        var own = receiver is MessageSenderUser owner && owner.UserId == message.ProtoService.Options.MyId;
                        if (received != null) await new ReceivedGiftPopup(message.ProtoService, received, 0, own).ShowQueuedAsync();
                    }
                    catch (System.Exception ex) { Children.Add(new TextBlock { Text = ex.Message, TextWrapping = TextWrapping.Wrap }); }
                    finally { details.IsEnabled = true; }
                };
                Children.Add(details);
            }
        }
        public void UpdateFile(MessageViewModel message, File file) => _content?.UpdateFile(_sticker, file);
        public void UpdateMessageContentOpened(MessageViewModel message) => _content?.UpdateMessageContentOpened(_sticker);
    }
}
