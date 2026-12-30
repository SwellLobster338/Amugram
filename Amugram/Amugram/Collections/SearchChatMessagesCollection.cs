using System;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using Telegram.Td.Api;
using Amugram.Services;
using Windows.Foundation;
using Windows.UI.Xaml.Data;

namespace Amugram.Collections
{
    public class SearchChatMessagesCollection : MvxObservableCollection<Message>, ISupportIncrementalLoading, IDisposable
    {
        private readonly IProtoService _protoService;

        private readonly long _chatId;
        private readonly long _threadId;
        private readonly bool _isForumTopic;
        private readonly string _query;
        private readonly MessageSender _sender;
        private readonly long _fromMessageId;

        private readonly SearchMessagesFilter _filter;
        private bool _hasMoreItems = true;
        private volatile bool _disposed;
        private long _nextFromMessageId;

        public SearchChatMessagesCollection(IProtoService protoService, long chatId, long threadId, string query, MessageSender sender, long fromMessageId, SearchMessagesFilter filter, bool isForumTopic = false)
        {
            _protoService = protoService;

            _chatId = chatId;
            _threadId = threadId;
            _isForumTopic = isForumTopic;
            _query = query;
            _sender = sender;
            _fromMessageId = fromMessageId;
            _filter = filter;
        }



        public int TotalCount { get; private set; }

        public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
        {
            return AsyncInfo.Run(async token =>
            {
                var limit = (int)Math.Min(count, 100u);
                if (_disposed || !_hasMoreItems || limit == 0)
                {
                    return new LoadMoreItemsResult { Count = 0 };
                }

                var fromMessageId = _fromMessageId;
                // TDLib requires limit > -offset. Keep an anchored first page
                // centered even when the caller requests a smaller page.
                var offset = fromMessageId == 0 ? 0 : -((limit - 1) / 2);

                if (_nextFromMessageId != 0)
                {
                    fromMessageId = _nextFromMessageId;
                    offset = 0;
                }
                else
                {
                    var last = this.LastOrDefault();
                    if (last != null)
                    {
                        fromMessageId = last.Id;
                        offset = 0;
                    }
                }

                var response = await _protoService.SendAsync(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(_chatId, _query, _sender, fromMessageId, offset, limit, _filter, _threadId, _isForumTopic));
                token.ThrowIfCancellationRequested();
                if (_disposed)
                {
                    return new LoadMoreItemsResult { Count = 0 };
                }

                if (response is FoundChatMessages found)
                {
                    TotalCount = found.TotalCount;
                    var foundMessages = found.Messages ?? new Message[0];
                    AddRange(foundMessages);

                    _nextFromMessageId = found.NextFromMessageId;
                    _hasMoreItems = _nextFromMessageId != 0;

                    return new LoadMoreItemsResult { Count = (uint)foundMessages.Count };
                }

                if (response is Messages messages)
                {
                    TotalCount = messages.TotalCount;
                    AddRange(messages.MessagesValue);

                    _nextFromMessageId = 0;
                    _hasMoreItems = messages.MessagesValue.Count > 0 && Count < TotalCount;

                    return new LoadMoreItemsResult { Count = (uint)messages.MessagesValue.Count };
                }

                _hasMoreItems = false;
                return new LoadMoreItemsResult { Count = 0 };
            });
        }

        public bool HasMoreItems => !_disposed && _hasMoreItems;

        public new void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _hasMoreItems = false;
            _nextFromMessageId = 0;
            Clear();
            base.Dispose();
        }
    }
}
