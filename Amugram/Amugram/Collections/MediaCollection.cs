using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;

namespace Amugram.Collections
{
    public class MediaCollection : IncrementalCollection<Message>
    {
        private readonly IProtoService _protoService;
        private readonly SearchMessagesFilter _filter;
        private readonly long _chatId;
        private readonly string _query;

        private long _lastMaxId;
        private bool _hasMore;

        private FileContext<Message> _filesMap = new FileContext<Message>();

        public MediaCollection(IProtoService protoService, long chatId, SearchMessagesFilter filter, string query = null)
        {
            _protoService = protoService;
            _chatId = chatId;
            _filter = filter;
            _query = query ?? string.Empty;
        }

        private bool _hasLoadError;
        public bool HasLoadError
        {
            get => _hasLoadError;
            private set
            {
                if (_hasLoadError == value) return;
                _hasLoadError = value;
                RaisePropertyChanged(nameof(HasLoadError));
            }
        }

        public async Task RetryAsync()
        {
            if (!HasLoadError || IsLoading) return;
            var result = await LoadDataAsync();
            Merge(result);
            HasMoreItems = _hasMore;
        }

        public override async Task<IList<Message>> LoadDataAsync()
        {
            if (IsLoading) return new Message[0];
            IsLoading = true;
            try
            {
                var response = await _protoService.SendAsync(new SearchChatMessages(_chatId, null, _query, null, _lastMaxId, 0, 50, _filter));
                IList<Message> result;
                long next;
                if (response is FoundChatMessages found)
                {
                    result = found.Messages ?? new Message[0];
                    next = found.NextFromMessageId;
                }
                else if (response is Messages messages && messages.MessagesValue != null)
                {
                    result = messages.MessagesValue;
                    next = result.Count > 0 ? result.Min(x => x.Id) : 0;
                }
                else
                {
                    throw new InvalidOperationException("SearchChatMessages failed");
                }

                if (next != 0 && next == _lastMaxId)
                    throw new InvalidOperationException("SearchChatMessages cursor did not advance");
                ProcessFiles(result);
                _lastMaxId = next;
                _hasMore = next != 0;
                HasLoadError = false;
                return result;
            }
            catch
            {
                _hasMore = false;
                HasMoreItems = false;
                HasLoadError = true;
                return new Message[0];
            }
            finally { IsLoading = false; }
        }
        protected override bool GetHasMoreItems()
        {
            return _hasMore;
        }

        protected override void InsertItem(int index, Message item)
        {
            base.InsertItem(index, item);

            var previous = index > 0 ? this[index - 1] : null;
            var next = index < Count - 1 ? this[index + 1] : null;

            UpdateSeparatorOnInsert(item, next, index);
            UpdateSeparatorOnInsert(previous, item, index - 1);
        }

        private static Message ShouldUpdateSeparatorOnInsert(Message item, Message previous, int index)
        {
            if (item != null && previous != null)
            {
                var itemDate = Utils.UnixTimestampToDateTime(item.Date);
                var previousDate = Utils.UnixTimestampToDateTime(previous.Date);
                if (previousDate.Year != itemDate.Year || previousDate.Month != itemDate.Month)
                {
                    var service = Amugram.Common.TdExtensions.CreateLegacyMessage(0, previous.SenderId, previous.ChatId, null, null, previous.IsOutgoing, false, false, false, false, true, false, false, false, false, false, false, previous.IsChannelPost, false, previous.Date, 0, null, null, 0, 0, 0, 0, 0, 0, string.Empty, 0, string.Empty, new MessageHeaderDate(), null);
                    return service;
                }
            }
            else if (item == null && previous != null)
            {
                var service = Amugram.Common.TdExtensions.CreateLegacyMessage(0, previous.SenderId, previous.ChatId, null, null, previous.IsOutgoing, false, false, false, false, true, false, false, false, false, false, false, previous.IsChannelPost, false, previous.Date, 0, null, null, 0, 0, 0, 0, 0, 0, string.Empty, 0, string.Empty, new MessageHeaderDate(), null);
                return service;
            }

            return null;
        }

        private void UpdateSeparatorOnInsert(Message item, Message previous, int index)
        {
            var service = ShouldUpdateSeparatorOnInsert(item, previous, index);
            if (service != null)
            {
                base.InsertItem(index + 1, service);
            }
        }



        private void ProcessFiles(IList<Message> messages, Message parent = null)
        {
            foreach (var message in messages)
            {
                var target = parent ?? message;
                var content = message.Content as object;
                if (content is MessageAnimation animationMessage)
                {
                    content = animationMessage.Animation;
                }
                else if (content is MessageAudio audioMessage)
                {
                    content = audioMessage.Audio;
                }
                else if (content is MessageDocument documentMessage)
                {
                    content = documentMessage.Document;
                }
                else if (content is MessageGame gameMessage)
                {
                    if (gameMessage.Game.Animation != null)
                    {
                        content = gameMessage.Game.Animation;
                    }
                    else if (gameMessage.Game.Photo != null)
                    {
                        content = gameMessage.Game.Photo;
                    }
                }
                else if (content is MessageInvoice invoiceMessage)
                {
                    content = invoiceMessage.ProductInfo?.Photo;
                }
                else if (content is MessageLocation locationMessage)
                {
                    content = locationMessage.Location;
                }
                else if (content is MessagePhoto photoMessage)
                {
                    content = photoMessage.Photo;
                }
                else if (content is MessageSticker stickerMessage)
                {
                    content = stickerMessage.Sticker;
                }
                else if (content is MessageText textMessage)
                {
                    if (textMessage.LinkPreview?.GetAnimation() != null)
                    {
                        content = textMessage.LinkPreview.GetAnimation();
                    }
                    else if (textMessage.LinkPreview?.GetAudio() != null)
                    {
                        content = textMessage.LinkPreview.GetAudio();
                    }
                    else if (textMessage.LinkPreview?.GetDocument() != null)
                    {
                        content = textMessage.LinkPreview.GetDocument();
                    }
                    else if (textMessage.LinkPreview?.GetSticker() != null)
                    {
                        content = textMessage.LinkPreview.GetSticker();
                    }
                    else if (textMessage.LinkPreview?.GetVideo() != null)
                    {
                        content = textMessage.LinkPreview.GetVideo();
                    }
                    else if (textMessage.LinkPreview?.GetVideoNote() != null)
                    {
                        content = textMessage.LinkPreview.GetVideoNote();
                    }
                    else if (textMessage.LinkPreview?.GetVoiceNote() != null)
                    {
                        content = textMessage.LinkPreview.GetVoiceNote();
                    }
                    // PHOTO SHOULD ALWAYS BE AT THE END!
                    else if (textMessage?.LinkPreview?.GetPhoto() != null)
                    {
                        content = textMessage?.LinkPreview?.GetPhoto();
                    }
                }
                else if (content is MessageVideo videoMessage)
                {
                    content = videoMessage.Video;
                }
                else if (content is MessageVideoNote videoNoteMessage)
                {
                    content = videoNoteMessage.VideoNote;
                }
                else if (content is MessageVoiceNote voiceNoteMessage)
                {
                    content = voiceNoteMessage.VoiceNote;
                }

                if (content is Animation animation)
                {
                    if (animation.Thumbnail != null)
                    {
                        _filesMap[animation.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[animation.AnimationValue.Id].Add(target);
                }
                else if (content is Audio audio)
                {
                    if (audio.AlbumCoverThumbnail != null)
                    {
                        _filesMap[audio.AlbumCoverThumbnail.File.Id].Add(target);
                    }

                    _filesMap[audio.AudioValue.Id].Add(target);
                }
                else if (content is Document document)
                {
                    if (document.Thumbnail != null)
                    {
                        _filesMap[document.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[document.DocumentValue.Id].Add(target);
                }
                else if (content is Photo photo)
                {
                    foreach (var size in photo.Sizes)
                    {
                        _filesMap[size.Photo.Id].Add(target);
                    }
                }
                else if (content is Sticker sticker)
                {
                    if (sticker.Thumbnail != null)
                    {
                        _filesMap[sticker.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[sticker.StickerValue.Id].Add(target);
                }
                else if (content is Video video)
                {
                    if (video.Thumbnail != null)
                    {
                        _filesMap[video.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[video.VideoValue.Id].Add(target);
                }
                else if (content is VideoNote videoNote)
                {
                    if (videoNote.Thumbnail != null)
                    {
                        _filesMap[videoNote.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[videoNote.Video.Id].Add(target);
                }
                else if (content is VoiceNote voiceNote)
                {
                    _filesMap[voiceNote.Voice.Id].Add(target);
                }
            }
        }

        public bool TryGetMessagesForFileId(int fileId, out IList<Message> items)
        {
            if (_filesMap.TryGetValue(fileId, out List<Message> messages))
            {
                items = messages;
                return true;
            }

            items = null;
            return false;
        }
    }

    public class GroupedMediaCollection : IncrementalCollection<DateMessageKeyedList>
    {
        private readonly IProtoService _protoService;
        private readonly SearchMessagesFilter _filter;
        private readonly long _chatId;
        private readonly string _query;

        private FileContext<Message> _filesMap = new FileContext<Message>();

        private long _lastMaxId;
        private bool _hasMore;

        public GroupedMediaCollection(IProtoService protoService, long chatId, SearchMessagesFilter filter, string query = null)
        {
            _protoService = protoService;
            _chatId = chatId;
            _filter = filter;
            _query = query ?? string.Empty;
        }

        public override async Task<IList<DateMessageKeyedList>> LoadDataAsync()
        {
            try
            {
                var response = await _protoService.SendAsync(new SearchChatMessages(_chatId, null, _query, null, _lastMaxId, 0, 50, _filter));
                IList<Message> source = null;

                if (response is FoundChatMessages found)
                {
                    source = found.Messages ?? new Message[0];
                    _lastMaxId = found.NextFromMessageId;
                    _hasMore = found.NextFromMessageId != 0;
                }
                else if (response is Messages messages)
                {
                    source = messages.MessagesValue;
                    if (source.Count > 0)
                    {
                        _lastMaxId = source.Min(x => x.Id);
                        _hasMore = true;
                    }
                    else
                    {
                        _hasMore = false;
                    }
                }

                if (source != null)
                {
                    ProcessFiles(source);

                    return source.GroupBy(x =>
                    {
                        var dateTime = Utils.UnixTimestampToDateTime(x.Date);
                        return new DateTime(dateTime.Year, dateTime.Month, 1);

                    }).Select(x => new DateMessageKeyedList(x)).ToList();
                }
            }
            catch { }

            return new DateMessageKeyedList[0];
        }

        protected override bool GetHasMoreItems()
        {
            return _hasMore;
        }

        protected override void Merge(IList<DateMessageKeyedList> result)
        {
            base.Merge(result);
        }

        private void ProcessFiles(IList<Message> messages, Message parent = null)
        {
            foreach (var message in messages)
            {
                var target = parent ?? message;
                var content = message.Content as object;
                if (content is MessageAnimation animationMessage)
                {
                    content = animationMessage.Animation;
                }
                else if (content is MessageAudio audioMessage)
                {
                    content = audioMessage.Audio;
                }
                else if (content is MessageDocument documentMessage)
                {
                    content = documentMessage.Document;
                }
                else if (content is MessageGame gameMessage)
                {
                    if (gameMessage.Game.Animation != null)
                    {
                        content = gameMessage.Game.Animation;
                    }
                    else if (gameMessage.Game.Photo != null)
                    {
                        content = gameMessage.Game.Photo;
                    }
                }
                else if (content is MessageInvoice invoiceMessage)
                {
                    content = invoiceMessage.ProductInfo?.Photo;
                }
                else if (content is MessageLocation locationMessage)
                {
                    content = locationMessage.Location;
                }
                else if (content is MessagePhoto photoMessage)
                {
                    content = photoMessage.Photo;
                }
                else if (content is MessageSticker stickerMessage)
                {
                    content = stickerMessage.Sticker;
                }
                else if (content is MessageText textMessage)
                {
                    if (textMessage.LinkPreview?.GetAnimation() != null)
                    {
                        content = textMessage.LinkPreview.GetAnimation();
                    }
                    else if (textMessage.LinkPreview?.GetAudio() != null)
                    {
                        content = textMessage.LinkPreview.GetAudio();
                    }
                    else if (textMessage.LinkPreview?.GetDocument() != null)
                    {
                        content = textMessage.LinkPreview.GetDocument();
                    }
                    else if (textMessage.LinkPreview?.GetSticker() != null)
                    {
                        content = textMessage.LinkPreview.GetSticker();
                    }
                    else if (textMessage.LinkPreview?.GetVideo() != null)
                    {
                        content = textMessage.LinkPreview.GetVideo();
                    }
                    else if (textMessage.LinkPreview?.GetVideoNote() != null)
                    {
                        content = textMessage.LinkPreview.GetVideoNote();
                    }
                    else if (textMessage.LinkPreview?.GetVoiceNote() != null)
                    {
                        content = textMessage.LinkPreview.GetVoiceNote();
                    }
                    // PHOTO SHOULD ALWAYS BE AT THE END!
                    else if (textMessage?.LinkPreview?.GetPhoto() != null)
                    {
                        content = textMessage?.LinkPreview?.GetPhoto();
                    }
                }
                else if (content is MessageVideo videoMessage)
                {
                    content = videoMessage.Video;
                }
                else if (content is MessageVideoNote videoNoteMessage)
                {
                    content = videoNoteMessage.VideoNote;
                }
                else if (content is MessageVoiceNote voiceNoteMessage)
                {
                    content = voiceNoteMessage.VoiceNote;
                }

                if (content is Animation animation)
                {
                    if (animation.Thumbnail != null)
                    {
                        _filesMap[animation.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[animation.AnimationValue.Id].Add(target);
                }
                else if (content is Audio audio)
                {
                    if (audio.AlbumCoverThumbnail != null)
                    {
                        _filesMap[audio.AlbumCoverThumbnail.File.Id].Add(target);
                    }

                    _filesMap[audio.AudioValue.Id].Add(target);
                }
                else if (content is Document document)
                {
                    if (document.Thumbnail != null)
                    {
                        _filesMap[document.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[document.DocumentValue.Id].Add(target);
                }
                else if (content is Photo photo)
                {
                    foreach (var size in photo.Sizes)
                    {
                        _filesMap[size.Photo.Id].Add(target);
                    }
                }
                else if (content is Sticker sticker)
                {
                    if (sticker.Thumbnail != null)
                    {
                        _filesMap[sticker.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[sticker.StickerValue.Id].Add(target);
                }
                else if (content is Video video)
                {
                    if (video.Thumbnail != null)
                    {
                        _filesMap[video.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[video.VideoValue.Id].Add(target);
                }
                else if (content is VideoNote videoNote)
                {
                    if (videoNote.Thumbnail != null)
                    {
                        _filesMap[videoNote.Thumbnail.File.Id].Add(target);
                    }

                    _filesMap[videoNote.Video.Id].Add(target);
                }
                else if (content is VoiceNote voiceNote)
                {
                    _filesMap[voiceNote.Voice.Id].Add(target);
                }
            }
        }

        public bool TryGetMessagesForFileId(int fileId, out IList<Message> items)
        {
            if (_filesMap.TryGetValue(fileId, out List<Message> messages))
            {
                items = messages;
                return true;
            }

            items = null;
            return false;
        }
    }

    public class DateMessageKeyedList : KeyedList<DateTime, Message> /*, IKeyIndexMapping*/
    {
        public DateMessageKeyedList(DateTime key)
            : base(key)
        {
        }

        public DateMessageKeyedList(DateTime key, IEnumerable<Message> source)
            : base(key, source)
        {
        }

        public DateMessageKeyedList(IGrouping<DateTime, Message> source)
            : base(source)
        {
        }

        public string KeyFromIndex(int index)
        {
            return this[index].Id.ToString();
        }

        public int IndexFromKey(string key)
        {
            if (int.TryParse(key, out int id))
            {
                return IndexOf(this.FirstOrDefault(x => x.Id == id));
            }

            return -1;
        }
    }
}
