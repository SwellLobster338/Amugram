using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Unigram.Common;

namespace Unigram.Services
{
    public partial class ProtoService
    {
        private readonly NewDictionary<int, SortedSet<OrderedChat>> _chatList = new NewDictionary<int, SortedSet<OrderedChat>>();
        private readonly DefaultDictionary<int, bool> _haveFullChatList = new DefaultDictionary<int, bool>();
        private readonly HashSet<int> _loadingChatLists = new HashSet<int>();

        private void SetChatPositions(Chat chat, IList<ChatPosition> positions)
        {
            Monitor.Enter(_chatList);
            try
            {
                foreach (var position in chat.Positions)
                {
                    var list = _chatList[position.List.ToId()];
                    list.Remove(new OrderedChat(chat.Id, position));
                }

                chat.Positions = positions;

                foreach (var position in chat.Positions)
                {
                    // order == 0 means that the chat is not in this list.
                    // Keeping zero-order entries was making the legacy cache disagree
                    // with TDLib and could leave invisible/stale rows in the UI.
                    if (position.Order != 0)
                    {
                        var list = _chatList[position.List.ToId()];
                        list.Add(new OrderedChat(chat.Id, position));
                    }
                }
            }
            finally
            {
                Monitor.Exit(_chatList);
            }
        }

        public Task<Chats> GetChatListAsync(ChatList chatList, int offset, int limit)
        {
            return GetChatListAsyncImpl(chatList, offset, limit, false);
        }

        private async Task<Chats> GetChatListAsyncImpl(ChatList chatList, int offset, int limit, bool reentrancy)
        {
            if (offset < 0)
            {
                offset = 0;
            }

            if (limit <= 0)
            {
                return new Chats(0, new long[0]);
            }

            var requestedLong = (long)offset + limit;
            var requestedCount = requestedLong > int.MaxValue ? int.MaxValue : (int)requestedLong;
            var listId = GetIdFromChatList(chatList);

            int missing;
            bool haveFullList;
            bool hasKnownSlice;
            bool startBackgroundLoad = false;
            Chats knownSlice = null;

            Monitor.Enter(_chatList);
            try
            {
                var sorted = _chatList[listId];
                haveFullList = _haveFullChatList[listId];
                missing = requestedCount > sorted.Count && !haveFullList
                    ? requestedCount - sorted.Count
                    : 0;

                hasKnownSlice = sorted.Count > offset;
                if (hasKnownSlice || haveFullList)
                {
                    knownSlice = SliceKnownChats(sorted, offset, limit, haveFullList, requestedCount);
                }

                // Showing already-known rows must not suppress the request for the rest.
                // pass27 returned here as soon as one cached row existed, which is why L:
                // could stay '-' while the list filled only from unrelated incoming updates.
                if (missing > 0 && !reentrancy && !_loadingChatLists.Contains(listId))
                {
                    _loadingChatLists.Add(listId);
                    startBackgroundLoad = hasKnownSlice;
                }
            }
            finally
            {
                Monitor.Exit(_chatList);
            }

            if (startBackgroundLoad)
            {
                var toLoad = Math.Min(missing, 100);
                _diagLoadChats = $"Req{toLoad}";
                Send(new LoadChats(chatList, toLoad), loadResponse => CompleteChatListLoad(listId, loadResponse));
                return knownSlice;
            }

            if (knownSlice != null)
            {
                return knownSlice;
            }

            if (missing <= 0 || reentrancy)
            {
                return new Chats(haveFullList ? -1 : 0, new long[0]);
            }

            var loadCount = Math.Min(missing, 100);
            BaseObject response;
            try
            {
                _diagLoadChats = $"Req{loadCount}";
                response = await _client.SendAsync(new LoadChats(chatList, loadCount));
            }
            finally
            {
                Monitor.Enter(_chatList);
                try
                {
                    _loadingChatLists.Remove(listId);
                }
                finally
                {
                    Monitor.Exit(_chatList);
                }
            }

            ApplyLoadChatsResult(listId, response);

            // Loaded chats arrive through updates; read the canonical ordered cache again.
            return await GetChatListAsyncImpl(chatList, offset, limit, true);
        }

        private void CompleteChatListLoad(int listId, BaseObject response)
        {
            Monitor.Enter(_chatList);
            try
            {
                _loadingChatLists.Remove(listId);
            }
            finally
            {
                Monitor.Exit(_chatList);
            }

            ApplyLoadChatsResult(listId, response);
        }

        private void ApplyLoadChatsResult(int listId, BaseObject response)
        {
            if (response is Error error)
            {
                _diagLoadChats = $"E{error.Code}";
                if (error.Code == 404)
                {
                    Monitor.Enter(_chatList);
                    try
                    {
                        _haveFullChatList[listId] = true;
                    }
                    finally
                    {
                        Monitor.Exit(_chatList);
                    }
                }
                else
                {
                    _diagLastError = $"LoadChats {error.Code}: {error.Message}";
                    System.Diagnostics.Debug.WriteLine($"TDLib LoadChats failed: {error.Code} {error.Message}");
                }
            }
            else if (response is Ok)
            {
                _diagLoadChats = "Ok";
            }
            else
            {
                _diagLoadChats = response?.GetType().Name ?? "null";
            }
        }

        private Chats SliceKnownChats(SortedSet<OrderedChat> sorted, int offset, int limit, bool haveFullList, int requestedCount)
        {
            var available = Math.Max(0, sorted.Count - offset);
            var take = Math.Min(limit, available);
            var result = new long[take];
            var index = 0;
            var pos = 0;

            foreach (var item in sorted)
            {
                if (index >= offset && pos < result.Length)
                {
                    result[pos++] = item.ChatId;
                }

                index++;
                if (pos >= result.Length)
                {
                    break;
                }
            }

            var exhausted = haveFullList && requestedCount >= sorted.Count;
            return new Chats(exhausted ? -1 : 0, result);
        }

        private struct OrderedChat : IComparable<OrderedChat>
        {
            public readonly long ChatId;
            public readonly ChatPosition Position;

            public OrderedChat(long chatId, ChatPosition position)
            {
                ChatId = chatId;
                Position = position;
            }

            public int CompareTo(OrderedChat o)
            {
                if (Position.Order != o.Position.Order)
                {
                    return o.Position.Order < Position.Order ? -1 : 1;
                }

                if (ChatId != o.ChatId)
                {
                    return o.ChatId < ChatId ? -1 : 1;
                }

                return 0;
            }

            public override bool Equals(object obj)
            {
                OrderedChat o = (OrderedChat)obj;
                return ChatId == o.ChatId && Position.Order == o.Position.Order;
            }

            public override int GetHashCode()
            {
                return ChatId.GetHashCode() ^
                    Position.Order.GetHashCode();
            }
        }
    }

    class NewDictionary<TKey, TValue> : Dictionary<TKey, TValue> where TValue: new()
    {
        public new TValue this[TKey key]
        {
            get
            {
                if (TryGetValue(key, out TValue value))
                {
                    return value;
                }

                value = new TValue();
                base[key] = value;

                return value;
            }
            set
            {
                base[key] = value;
            }
        }
    }

    class DefaultDictionary<TKey, TValue> : Dictionary<TKey, TValue>
    {
        public new TValue this[TKey key]
        {
            get
            {
                if (TryGetValue(key, out TValue value))
                {
                    return value;
                }

                value = default;
                base[key] = value;

                return value;
            }
            set
            {
                base[key] = value;
            }
        }
    }
}
