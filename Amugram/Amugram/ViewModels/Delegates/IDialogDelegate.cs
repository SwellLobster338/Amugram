using System.Collections.Generic;
using Telegram.Td.Api;
using Amugram.Controls.Chats;
using Amugram.ViewModels.Chats;
using Windows.UI.Xaml;

namespace Amugram.ViewModels.Delegates
{
    public interface IDialogDelegate : IProfileDelegate
    {
        void UpdateChatActions(Chat chat, IDictionary<MessageSender, ChatAction> actions);

        void UpdateChatPermissions(Chat chat);
        void UpdateChatActionBar(Chat chat);
        void UpdateChatHasScheduledMessages(Chat chat);
        void UpdateChatReplyMarkup(Chat chat, MessageViewModel message);
        void UpdateChatUnreadMentionCount(Chat chat, int unreadMentionCount);
        void UpdateChatDefaultDisableNotification(Chat chat, bool defaultDisableNotification);
        void UpdateChatOnlineMemberCount(Chat chat, int count);
        void UpdateChatVideoChat(Chat chat, VideoChat videoChat);
        void UpdateGroupCall(Chat chat, GroupCall groupCall);
        void UpdateGroupCallParticipant(Chat chat, int groupCallId, GroupCallParticipant participant);

        void UpdatePinnedMessage();
        void UpdatePinnedMessage(Chat chat, bool known);
        void UpdateCallbackQueryAnswer(Chat chat, MessageViewModel answer);

        void UpdateComposerHeader(Chat chat, MessageComposerHeader header);
        void UpdateSearchMask(Chat chat, ChatSearchViewModel search);

        void UpdateAutocomplete(Chat chat, IAutocompleteCollection collection);



        void PlayMessage(MessageViewModel message, FrameworkElement target);

        void ViewVisibleMessages(bool intermediate);


        void HideStickers();
    }
}
