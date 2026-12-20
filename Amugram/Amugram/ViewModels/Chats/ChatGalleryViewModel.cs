using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels.Gallery;

namespace Amugram.ViewModels.Chats
{
    public class ChatGalleryViewModel : GalleryViewModelBase
    {
        private readonly DisposableMutex _loadMoreLock = new DisposableMutex();

        private readonly long _chatId;
        private readonly long _threadId;

        private readonly SearchMessagesFilter _filter;

        private readonly bool _isMirrored;

        private readonly MvxObservableCollection<GalleryContent> _group;

        public ChatGalleryViewModel(IProtoService protoService, IEventAggregator aggregator, long chatId, long threadId, Message selected, bool mirrored = false)
            : base(protoService, aggregator)
        {
            _isMirrored = mirrored;

            _group = new MvxObservableCollection<GalleryContent>();

            _chatId = chatId;
            _threadId = threadId;

            if (selected.Content is MessageAnimation)
            {
                _filter = new SearchMessagesFilterAnimation();
            }
            else
            {
                _filter = new SearchMessagesFilterPhotoAndVideo();
            }

            //if (selected.Media is TLMessageMediaPhoto photoMedia || selected.IsVideo())
            //{
            //    Items = new MvxObservableCollection<GalleryItem> { new GalleryLegacyMessageItem(selected) };
            //    SelectedItem = Items[0];
            //    FirstItem = Items[0];
            //}
            //else
            //{
            //    Items = new MvxObservableCollection<GalleryItem>();
            //}

            //Initialize(selected.Id);

            Items = new MvxObservableCollection<GalleryContent> { new GalleryMessage(protoService, selected) };
            SelectedItem = Items[0];
            FirstItem = Items[0];

            Initialize(selected.Id);
        }

        private bool TryGetSearchResult(BaseObject response, out int totalCount, out IList<Message> items)
        {
            if (response is FoundChatMessages found)
            {
                totalCount = found.TotalCount;
                items = found.Messages ?? new Message[0];
                return true;
            }

            // Compatibility with older generated TDLib bindings.
            if (response is Messages legacy)
            {
                totalCount = legacy.TotalCount;
                items = legacy.MessagesValue ?? new List<Message>();
                return true;
            }

            totalCount = 0;
            items = new List<Message>();
            return false;
        }

        private async void Initialize(long fromMessageId)
        {
            using (await _loadMoreLock.WaitAsync())
            {
                var limit = 20;
                var offset = -limit / 2;

                var response = await ProtoService.SendAsync(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(_chatId, string.Empty, null, fromMessageId, offset, limit, _filter, _threadId));
                if (TryGetSearchResult(response, out int totalCount, out IList<Message> messages))
                {
                    TotalItems = totalCount;

                    foreach (var message in messages.Where(x => x != null && x.Id < fromMessageId).OrderByDescending(x => x.Id))
                    {
                        if (message.Content is MessagePhoto || message.Content is MessageVideo || message.Content is MessageAnimation)
                        {
                            Items.Put(!_isMirrored, new GalleryMessage(ProtoService, message));
                        }
                        else
                        {
                            TotalItems--;
                        }
                    }

                    foreach (var message in messages.Where(x => x != null && x.Id > fromMessageId).OrderBy(x => x.Id))
                    {
                        if (message.Content is MessagePhoto || message.Content is MessageVideo || message.Content is MessageAnimation)
                        {
                            Items.Put(_isMirrored, new GalleryMessage(ProtoService, message));
                        }
                        else
                        {
                            TotalItems--;
                        }
                    }

                    OnSelectedItemChanged(_selectedItem);
                }
            }
        }

        protected override async void LoadPrevious()
        {
            using (await _loadMoreLock.WaitAsync())
            {
                var item = Items.FirstOrDefault() as GalleryMessage;
                if (item == null)
                {
                    return;
                }

                var fromMessageId = item.Id;

                var limit = 21;
                var offset = _isMirrored ? -limit + 1 : 0;

                var response = await ProtoService.SendAsync(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(_chatId, string.Empty, null, fromMessageId, offset, limit, _filter, _threadId));
                if (TryGetSearchResult(response, out int totalCount, out IList<Message> messages))
                {
                    TotalItems = totalCount;

                    foreach (var message in _isMirrored ? messages.Where(x => x != null && x.Id > fromMessageId).OrderBy(x => x.Id) : messages.Where(x => x != null && x.Id < fromMessageId).OrderByDescending(x => x.Id))
                    {
                        if (message.Content is MessagePhoto || message.Content is MessageVideo || message.Content is MessageAnimation)
                        {
                            Items.Insert(0, new GalleryMessage(ProtoService, message));
                        }
                        else
                        {
                            TotalItems--;
                        }
                    }

                    OnSelectedItemChanged(_selectedItem);
                }
            }
        }

        protected override async void LoadNext()
        {
            using (await _loadMoreLock.WaitAsync())
            {
                var item = Items.LastOrDefault() as GalleryMessage;
                if (item == null)
                {
                    return;
                }

                var fromMessageId = item.Id;

                var limit = 21;
                var offset = _isMirrored ? 0 : -limit + 1;

                var response = await ProtoService.SendAsync(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(_chatId, string.Empty, null, fromMessageId, offset, limit, _filter, _threadId));
                if (TryGetSearchResult(response, out int totalCount, out IList<Message> messages))
                {
                    TotalItems = totalCount;

                    foreach (var message in _isMirrored ? messages.Where(x => x != null && x.Id < fromMessageId).OrderByDescending(x => x.Id) : messages.Where(x => x != null && x.Id > fromMessageId).OrderBy(x => x.Id))
                    {
                        if (message.Content is MessagePhoto || message.Content is MessageVideo || message.Content is MessageAnimation)
                        {
                            Items.Add(new GalleryMessage(ProtoService, message));
                        }
                        else
                        {
                            TotalItems--;
                        }
                    }

                    OnSelectedItemChanged(_selectedItem);
                }
            }
        }

        public override int Position => _isMirrored ? base.Position : TotalItems - (Items.Count - base.Position);

        public override MvxObservableCollection<GalleryContent> Group => _group;
    }
}
