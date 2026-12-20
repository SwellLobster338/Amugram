using Telegram.Td.Api;

namespace Amugram.ViewModels.Delegates
{
    public interface IProfileDelegate : IChatDelegate, IUserDelegate, ISupergroupDelegate, IBasicGroupDelegate, IFileDelegate
    {
        void UpdateSecretChat(Chat chat, SecretChat secretChat);

        void UpdateChatNotificationSettings(Chat chat);
    }
}
