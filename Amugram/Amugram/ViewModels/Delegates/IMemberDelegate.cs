using Telegram.Td.Api;

namespace Amugram.ViewModels.Delegates
{
    public interface IMemberDelegate : IUserDelegate
    {
        void UpdateMember(Chat chat, User user, ChatMember member);
    }
}
