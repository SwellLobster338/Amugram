using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;

namespace Amugram.Services
{
    public partial class ProtoService
    {
        private readonly NewDictionary<int, SortedSet<OrderedChat>> _chatList = new NewDictionary<int, SortedSet<OrderedChat>>();
        private readonly Dictionary<long, List<OrderedChat>> _recordedChatPositions = new Dictionary<long, List<OrderedChat>>();
        private readonly DefaultDictionary<int, bool> _haveFullChatList = new DefaultDictionary<int, bool>();
        private readonly HashSet<int> _initializedChatLists = new HashSet<int>();
        private readonly Dictionary<int, int> _loadedChatListCounts = new Dictionary<int, int>();
        private readonly Dictionary<int, TaskCompletionSource<BaseObject>> _loadingChatLists = new Dictionary<int, TaskCompletionSource<BaseObject>>();

        private void SetChatPositions(Chat chat, IList<ChatPosition> positions)
        {
            Monitor.Enter(_chatList);
            try
            {
                // The old position belongs to the index, not to the mutable Chat.
                // Rehydrating a Chat or mutating a ChatPosition must not strand rows.
                if (_recordedChatPositions.TryGetValue(chat.Id, out var indexed))
                {
                    int i = 0;
                    bool unchanged = true;
                    foreach (var position in positions)
                    {
                        if (position.Order == 0) continue;
                        if (i >= indexed.Count || indexed[i].Order != position.Order ||
                            indexed[i].ListId != position.List.ToId())
                        {
                            unchanged = false;
                            break;
                        }
                        i++;
                    }
                    if (unchanged && i == indexed.Count)
                    {
                        // Metadata such as pin/source can still change. Keep the
                        // latest TDLib positions without removing and reinserting
                        // identical entries in every sorted chat index.
                        chat.Positions = positions;
                        return;
                    }
                }
                if (_recordedChatPositions.TryGetValue(chat.Id, out var previous))
                    foreach (var item in previous) _chatList[item.ListId].Remove(item);

                chat.Positions = positions;
                var recorded = new List<OrderedChat>(positions.Count);
                foreach (var position in positions)
                {
                    if (position.Order == 0) continue;
                    var item = new OrderedChat(chat.Id, position);
                    _chatList[item.ListId].Add(item);
                    recorded.Add(item);
                }
                if (recorded.Count == 0) _recordedChatPositions.Remove(chat.Id);
                else _recordedChatPositions[chat.Id] = recorded;
            }
            finally
            {
                Monitor.Exit(_chatList);
            }
        }

        public Chats PeekChatList(ChatList chatList, int limit)
        {
            lock (_chatList)
            {
                var id = GetIdFromChatList(chatList);
                return SliceKnownChats(_chatList[id], 0, limit, _haveFullChatList[id], limit);
            }
        }

        public bool IsChatListLoaded(ChatList chatList)
        {
            lock (_chatList)
            {
                var id = GetIdFromChatList(chatList);
                return _initializedChatLists.Contains(id) || _haveFullChatList[id];
            }
        }

        public bool IsChatListLoading(ChatList chatList)
        {
            lock (_chatList)
            {
                return _loadingChatLists.ContainsKey(GetIdFromChatList(chatList));
            }
        }

        public Task<Chats> GetChatListAsync(ChatList chatList, int offset, int limit)
        {
            return GetChatListAsyncImpl(chatList, offset, limit, false);
        }

        private Task WarmMainChatListAsync()
        {
            // Warm only the first row. The visible chat collection fills the
            // remaining page after its first-row render gate. Loading the tail
            // here competes with cold XAML layout and duplicates that request.
            return GetChatListAsync(new ChatListMain(), 0, 1);
        }

        private async Task<Chats> GetChatListAsyncImpl(ChatList chatList, int offset, int limit, bool reentrancy, bool retryShared = true)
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
            bool initialized;
            bool ownsLoad = false;
            int coveredBefore;
            TaskCompletionSource<BaseObject> pendingLoad = null;
            Chats knownSlice = null;

            Monitor.Enter(_chatList);
            try
            {
                var sorted = _chatList[listId];
                haveFullList = _haveFullChatList[listId];
                // Cached chats can arrive from unrelated updates before LoadChats.
                // Their count does not establish that the ordered prefix is loaded.
                initialized = _initializedChatLists.Contains(listId) || haveFullList;
                var loadedCount = _loadedChatListCounts.TryGetValue(listId, out var loaded) ? loaded : 0;
                coveredBefore = initialized ? Math.Max(sorted.Count, loadedCount) : 0;
                // LoadChats may return Ok before all UpdateNewChat positions have
                // reached this cache. Count the successful request as covered so
                // another caller cannot immediately issue the same load and get
                // TDLib's 404 for a list it has already started loading.
                missing = haveFullList ? 0 : initialized
                    ? Math.Max(0, requestedCount - Math.Max(sorted.Count, loadedCount))
                    : requestedCount;

                hasKnownSlice = sorted.Count > offset;
                if (hasKnownSlice || haveFullList)
                {
                    knownSlice = SliceKnownChats(sorted, offset, limit, haveFullList, requestedCount);
                }

                // All consumers of an empty list share the same TDLib request.
                if (missing > 0 && !reentrancy && !_loadingChatLists.TryGetValue(listId, out pendingLoad))
                {
                    pendingLoad = new TaskCompletionSource<BaseObject>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _loadingChatLists.Add(listId, pendingLoad);
                    ownsLoad = true;
                }
            }
            finally
            {
                Monitor.Exit(_chatList);
            }

            if (ownsLoad)
            {
                var count = Math.Min(missing, 100);
                if (knownSlice != null)
                {
                    // A cached prefix is already enough to render the first
                    // screen. Start its tail fill away from the XAML dispatcher
                    // so TDLib request setup and completion cannot compete with
                    // the first chat row.
                    _ = Task.Run(() => LoadChatListAsync(chatList, listId, count, coveredBefore, pendingLoad));
                }
                else
                {
                    _ = LoadChatListAsync(chatList, listId, count, coveredBefore, pendingLoad);
                }
            }

            // Cached rows can be shown while the shared request fills the rest.
            // If this request joined the one-row warmup, ensure the larger
            // requested page is still filled after that smaller request ends.
            if (knownSlice != null)
            {
                if (!ownsLoad && pendingLoad != null && retryShared)
                    _ = ContinueChatListLoadAsync(pendingLoad.Task, chatList, offset, limit);
                return knownSlice;
            }
            if (pendingLoad == null)
                return new Chats(haveFullList ? -1 : 0, new long[0]);

            var result = await pendingLoad.Task;
            // A larger request can join the initial one-chat warmup. Give it
            // one chance to issue its own bounded load after that request.
            // Never retry failures or repeatedly drain an unbounded page.
            if (!ownsLoad && retryShared && result is Ok)
                return await GetChatListAsyncImpl(chatList, offset, limit, false, false);
            return await GetChatListAsyncImpl(chatList, offset, limit, true);
        }

        private async Task ContinueChatListLoadAsync(Task<BaseObject> pending, ChatList chatList, int offset, int limit)
        {
            try
            {
                if (await pending.ConfigureAwait(false) is Ok)
                    await GetChatListAsyncImpl(chatList, offset, limit, false).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Chat list continuation");
            }
        }

        private async Task LoadChatListAsync(ChatList chatList, int listId, int count, int coveredBefore, TaskCompletionSource<BaseObject> pendingLoad)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var started = System.Diagnostics.Stopwatch.StartNew();
            var diagnosticInstance = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this);
            StartupDiagnostics.Stage($"Chats.load.begin:session={_session}:instance={diagnosticInstance}:list={listId}:count={count}");
#endif
            BaseObject response;
            try
            {
                _diagLoadChats = $"Req{count}";
                response = await _client.SendAsync(new LoadChats(chatList, count)).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                response = new Error(500, ex.Message);
            }

            try
            {
                if (response is Ok)
                {
                    lock (_chatList)
                    {
                        _initializedChatLists.Add(listId);
                        var loadedCount = _loadedChatListCounts.TryGetValue(listId, out var previous) ? previous : 0;
                        _loadedChatListCounts[listId] = Math.Max(loadedCount, (int)Math.Min(int.MaxValue, (long)coveredBefore + count));
                    }
                }
                ApplyLoadChatsResult(listId, response);
            }
            finally
            {
                lock (_chatList)
                {
                    if (_loadingChatLists.TryGetValue(listId, out var current) && ReferenceEquals(current, pendingLoad))
                        _loadingChatLists.Remove(listId);
                }
#if DEBUG || AMUGRAM_DIAGNOSTICS
                var result = response is Error error
                    ? $"Error:{error.Code}:{error.Message?.Replace('\r', ' ').Replace('\n', ' ')}"
                    : response?.GetType().Name;
                StartupDiagnostics.Stage($"Chats.load.end:session={_session}:instance={diagnosticInstance}:list={listId}:ms={started.ElapsedMilliseconds}:result={result}");
#endif
                pendingLoad.TrySetResult(response);
            }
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
            public readonly long Order;
            public readonly int ListId;

            public OrderedChat(long chatId, ChatPosition position)
            {
                ChatId = chatId;
                Order = position.Order;
                ListId = position.List.ToId();
            }

            public int CompareTo(OrderedChat o)
            {
                if (Order != o.Order)
                {
                    return o.Order < Order ? -1 : 1;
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
                return ChatId == o.ChatId && Order == o.Order;
            }

            public override int GetHashCode()
            {
                return ChatId.GetHashCode() ^
                    Order.GetHashCode();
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
