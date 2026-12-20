using System;
using Telegram.Td.Api;
using Amugram.Services;

namespace Amugram.Common.Chats
{
    public class OutputChatActionManager
    {
        private readonly IProtoService _protoService;
        private readonly Chat _chat;
        private readonly double _delay;

        private long _threadId;
        private bool _isForumTopic;

        private DateTime? _lastTypingTime;

        public OutputChatActionManager(IProtoService protoService, Chat chat, long threadId = 0, bool isForumTopic = false, double delay = 5.0)
        {
            _chat = chat;
            _threadId = threadId;
            _isForumTopic = isForumTopic;
            _delay = delay;
            _protoService = protoService;
        }

        public void SetThreadId(long threadId)
        {
            _threadId = threadId;
        }

        public void SetTyping(ChatAction action)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.IsChannel || chat.Type is ChatTypePrivate privata && privata.UserId == _protoService.Options.MyId)
            {
                return;
            }

            if (_lastTypingTime.HasValue && _lastTypingTime.Value.AddSeconds(_delay) > DateTime.Now)
            {
                return;
            }

            _lastTypingTime = DateTime.Now;
            _protoService.Send(new SendChatAction(chat.Id, Amugram.Common.TdExtensions.CreateLegacyTopic(_threadId, _isForumTopic), string.Empty, action));
        }

        public void CancelTyping()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.IsChannel)
            {
                return;
            }

            _lastTypingTime = null;
            _protoService.Send(new SendChatAction(chat.Id, Amugram.Common.TdExtensions.CreateLegacyTopic(_threadId, _isForumTopic), string.Empty, new ChatActionCancel()));
        }
    }
}
