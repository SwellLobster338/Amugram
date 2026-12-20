using Telegram.Td.Api;

namespace Amugram.ViewModels.Delegates
{
    public interface ILiveLocationDelegate : IViewModelDelegate
    {
        void UpdateNewMessage(Message message);
        void UpdateMessageContent(Message message);
    }
}
