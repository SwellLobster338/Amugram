using Telegram.Td.Api;

namespace Amugram.Services.Updates
{
    public class UpdatePlaybackItem
    {
        public UpdatePlaybackItem(Message currentItem)
        {
            CurrentItem = currentItem;
        }

        public Message CurrentItem { get; private set; }
    }
}
