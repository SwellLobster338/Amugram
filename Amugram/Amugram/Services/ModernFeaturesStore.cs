using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using Telegram.Td.Api;

namespace Amugram.Services
{
    // One store per TDLib session; updates arrive on the TDLib receive thread.
    public sealed class ModernFeaturesStore
    {
        public ConcurrentDictionary<long, ChatActiveStories> Stories { get; } = new ConcurrentDictionary<long, ChatActiveStories>();
        public ConcurrentDictionary<Tuple<long, long>, DirectMessagesChatTopic> DirectTopics { get; } = new ConcurrentDictionary<Tuple<long, long>, DirectMessagesChatTopic>();
        public ConcurrentDictionary<int, QuickReplyShortcut> QuickReplies { get; } = new ConcurrentDictionary<int, QuickReplyShortcut>();
        private int[] _quickReplyOrder = new int[0];
        private int _quickReplyOrderLoaded;
        public int[] QuickReplyOrder => (int[])Volatile.Read(ref _quickReplyOrder).Clone();
        public bool IsQuickReplyOrderLoaded => Volatile.Read(ref _quickReplyOrderLoaded) != 0;
        public ConcurrentDictionary<int, System.Collections.Generic.IList<QuickReplyMessage>> QuickReplyMessages { get; } = new ConcurrentDictionary<int, System.Collections.Generic.IList<QuickReplyMessage>>();
        public event EventHandler Changed;

        public void Update(BaseObject update)
        {
            switch (update)
            {
                case UpdateChatActiveStories stories:
                    Stories[stories.ActiveStories.ChatId] = stories.ActiveStories;
                    break;
                case UpdateDirectMessagesChatTopic direct:
                    DirectTopics[Tuple.Create(direct.Topic.ChatId, direct.Topic.Id)] = direct.Topic;
                    break;
                case UpdateQuickReplyShortcut quick:
                    QuickReplies[quick.Shortcut.Id] = quick.Shortcut;
                    break;
                case UpdateQuickReplyShortcuts ordered:
                    Volatile.Write(ref _quickReplyOrder, ordered.ShortcutIds.ToArray());
                    Volatile.Write(ref _quickReplyOrderLoaded, 1);
                    break;
                case UpdateQuickReplyShortcutDeleted deleted:
                    QuickReplies.TryRemove(deleted.ShortcutId, out _);
                    QuickReplyMessages.TryRemove(deleted.ShortcutId, out _);
                    break;
                case UpdateQuickReplyShortcutMessages messages:
                    QuickReplyMessages[messages.ShortcutId] = messages.Messages;
                    break;
                case UpdateAuthorizationState authorization when authorization.AuthorizationState is AuthorizationStateClosed
                    || authorization.AuthorizationState is AuthorizationStateLoggingOut:
                    Stories.Clear(); DirectTopics.Clear(); QuickReplies.Clear(); QuickReplyMessages.Clear();
                    Volatile.Write(ref _quickReplyOrder, new int[0]);
                    Volatile.Write(ref _quickReplyOrderLoaded, 0);
                    break;
                default:
                    return;
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
