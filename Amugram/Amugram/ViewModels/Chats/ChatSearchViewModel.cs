using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.ViewModels.Chats
{
    public class ChatSearchViewModel : TLViewModelBase, IDisposable
    {
        private readonly DialogViewModel _dialog;
        private readonly DisposableMutex _loadMoreLock;
        private SearchChatMessagesCollection _pendingSearchItems;
        private int _searchGeneration;
        private bool _disposed;

        public ChatSearchViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, DialogViewModel viewModel)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _dialog = viewModel;
            _loadMoreLock = new DisposableMutex();

            NextCommand = new RelayCommand(NextExecute, NextCanExecute);
            PreviousCommand = new RelayCommand(PreviousExecute, PreviousCanExecute);
        }

        public DialogViewModel Dialog
        {
            get
            {
                return _dialog;
            }
        }

        private ICollection _autocomplete;
        public ICollection Autocomplete
        {
            get { return _autocomplete; }
            set { Set(ref _autocomplete, value); }
        }

        #region Filters

        private string _query;
        public string Query
        {
            get { return _query; }
            set { Set(ref _query, value); }
        }

        private DateTimeOffset? _date;
        public DateTimeOffset? Date
        {
            get { return _date; }
            set { Set(ref _date, value); }
        }

        private MessageSender _from;
        public MessageSender From
        {
            get { return _from; }
            set { Set(ref _from, value); }
        }

        public bool IsFromEnabled
        {
            get
            {
                var chat = Dialog.Chat;
                if (chat == null)
                {
                    return false;
                }

                if (chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup supergroup && !supergroup.IsChannel)
                {
                    return true;
                }

                return false;
            }
        }

        private SearchMessagesFilter _filter;
        public SearchMessagesFilter Filter
        {
            get { return _filter; }
            set { Set(ref _filter, value); }
        }

        public ICollection Filters
        {
            get
            {
                var filters = new List<ChatSearchMediaFilter>
                {
                    new ChatSearchMediaFilter(new SearchMessagesFilterPhoto(), "\uEB9F", Strings.Resources.AutoDownloadPhotos),
                    new ChatSearchMediaFilter(new SearchMessagesFilterVideo(), "\uE768", Strings.Resources.AutoDownloadVideos),
                    new ChatSearchMediaFilter(new SearchMessagesFilterDocument(), "\uE160", Strings.Resources.AutoDownloadFiles),
                    new ChatSearchMediaFilter(new SearchMessagesFilterUrl(), "\uE71B", Strings.Resources.SharedLinks),
                    new ChatSearchMediaFilter(new SearchMessagesFilterAudio(), "\uE8D6", Strings.Resources.SharedAudioFiles),
                    new ChatSearchMediaFilter(new SearchMessagesFilterVoiceNote(), "\uE720", Strings.Resources.AudioAutodownload),
                    new ChatSearchMediaFilter(new SearchMessagesFilterVideoNote(), "\uE612", Strings.Resources.VideoMessagesAutodownload),
                    new ChatSearchMediaFilter(new SearchMessagesFilterAnimation(), "\uF4A9", Strings.Resources.AccDescrGIFs),
                    new ChatSearchMediaFilter(new SearchMessagesFilterPhotoAndVideo(), "\uE8B9", LocaleService.Current.GetString("SearchFilterPhotosAndVideos")),
                    new ChatSearchMediaFilter(new SearchMessagesFilterVoiceAndVideoNote(), "\uE612", LocaleService.Current.GetString("SearchFilterVoiceAndVideoNotes"))
                };

                var chat = Dialog?.Chat;
                if (chat?.Type is ChatTypeBasicGroup || chat?.Type is ChatTypeSupergroup)
                {
                    filters.Add(new ChatSearchMediaFilter(new SearchMessagesFilterChatPhoto(), "\uE91B", LocaleService.Current.GetString("SearchFilterChatPhotos")));
                }

                if (IsFromEnabled)
                {
                    filters.Add(new ChatSearchMediaFilter(new SearchMessagesFilterMention(), "@", LocaleService.Current.GetString("SearchFilterMentions")));
                    filters.Add(new ChatSearchMediaFilter(new SearchMessagesFilterUnreadMention(), "\uE8EC", LocaleService.Current.GetString("SearchFilterUnreadMentions")));
                }

                return filters;
            }
        }

        #endregion

        #region Results

        public int SelectedIndex
        {
            get
            {
                if (Items == null || SelectedItem == null)
                {
                    return 0;
                }

                var index = Items.IndexOf(SelectedItem);
                //if (index == Items.Count - 1)
                //{
                //    LoadNext();
                //}
                //if (index == 0)
                //{
                //    LoadPrevious();
                //}

                return index;
            }
        }

        protected Message _selectedItem;
        public Message SelectedItem
        {
            get
            {
                return _selectedItem;
            }
            set
            {
                Set(ref _selectedItem, value);
                NextCommand.RaiseCanExecuteChanged();
                PreviousCommand.RaiseCanExecuteChanged();
                RaisePropertyChanged(() => SelectedIndex);
            }
        }

        protected SearchChatMessagesCollection _items;
        public SearchChatMessagesCollection Items
        {
            get
            {
                return _items;
            }
            set
            {
                Set(ref _items, value);
            }
        }

        #endregion

        public async void Search(string query, MessageSender from, SearchMessagesFilter filter)
        {
            if (_disposed)
            {
                return;
            }

            var searchGeneration = ++_searchGeneration;

            bool FromEquals(MessageSender x, MessageSender y)
            {
                if (x is MessageSenderUser userX && y is MessageSenderUser userY)
                {
                    return userX.UserId == userY.UserId;
                }
                else if (x is MessageSenderChat chatX && y is MessageSenderChat chatY)
                {
                    return chatX.ChatId == chatY.ChatId;
                }

                return x == null && y == null;
            }

            if (Dialog.Type == DialogType.EventLog)
            {
                await Dialog.LoadEventLogSliceAsync(query);
            }
            else if (string.Equals(_query, query) && FromEquals(_from, from) && _filter?.GetType() == filter?.GetType() && PreviousCanExecute())
            {
                PreviousExecute();
            }
            else
            {
                From = from;
                Filter = filter;
                Query = query;

                DisposeSearchItems();

                var chat = _dialog.Chat;
                if (chat == null)
                {
                    return;
                }

                Items = null;
                SelectedItem = null;

                if (string.IsNullOrEmpty(query) && from == null && filter == null)
                {
                    return;
                }

                var fromMessageId = 0L;

                var field = _dialog.ListField;
                if (field != null)
                {
                    var panel = field.ItemsPanelRoot as ItemsStackPanel;
                    if (panel != null && panel.LastVisibleIndex >= 0 && panel.LastVisibleIndex < _dialog.Items.Count && _dialog.Items.Count > 0)
                    {
                        fromMessageId = _dialog.Items[panel.LastVisibleIndex].Id;
                    }
                }

                var collection = new SearchChatMessagesCollection(ProtoService, chat.Id, _dialog.ThreadId, query, from, fromMessageId, filter, _dialog.IsForumTopic);
                _pendingSearchItems = collection;
                StartupDiagnostics.Trace("chat.search.request queryLength=" + (query?.Length ?? 0)
                    + " anchored=" + (fromMessageId != 0)
                    + " filter=" + (filter == null ? "none" : filter.GetType().Name));

                uint resultCount;
                try
                {
                    // Display the first matches sooner on low-memory devices.
                    var result = await collection.LoadMoreItemsAsync(30);
                    resultCount = result.Count;
                }
                catch (Exception error)
                {
                    if (!IsCurrentSearch(searchGeneration))
                    {
                        StartupDiagnostics.Trace("chat.search.result discarded=stale errorType=" + error.GetType().Name);
                        collection.Dispose();
                        return;
                    }

                    StartupDiagnostics.Trace("chat.search.error type=" + error.GetType().Name);
                    if (_pendingSearchItems == collection)
                    {
                        _pendingSearchItems = null;
                    }

                    collection.Dispose();
                    Items = null;
                    SelectedItem = null;
                    return;
                }

                if (!IsCurrentSearch(searchGeneration))
                {
                    StartupDiagnostics.Trace("chat.search.result discarded=stale errorType=none");
                    collection.Dispose();
                    return;
                }

                if (_pendingSearchItems == collection)
                {
                    _pendingSearchItems = null;
                }

                StartupDiagnostics.Trace("chat.search.response count=" + resultCount
                    + " total=" + collection.TotalCount
                    + " hasMore=" + collection.HasMoreItems);
                if (resultCount > 0)
                {
                    var target = collection.FirstOrDefault();

                    if (fromMessageId != 0)
                    {
                        var closest = collection.Aggregate((x, y) => Math.Abs(x.Id - fromMessageId) < Math.Abs(y.Id - fromMessageId) ? x : y);
                        if (closest != null)
                        {
                            target = closest;
                        }
                    }

                    Items = collection;
                    SelectedItem = target;

                    if (!IsCurrentSearch(searchGeneration))
                    {
                        return;
                    }

                    await Dialog.LoadMessageSliceAsync(null, target.Id);
                }
                else
                {
                    Items = collection;
                    SelectedItem = null;
                }
            }
        }

        public RelayCommand NextCommand { get; }
        private async void NextExecute()
        {
            var items = Items;
            if (_disposed || items == null || SelectedIndex <= 0)
            {
                return;
            }

            SelectedItem = items[SelectedIndex - 1];

            if (_selectedItem != null)
            {
                await Dialog.LoadMessageSliceAsync(null, _selectedItem.Id);
            }
        }

        private bool NextCanExecute()
        {
            if (Items == null)
            {
                return false;
            }

            return SelectedIndex > 0;
        }

        public RelayCommand PreviousCommand { get; }
        private async void PreviousExecute()
        {
            var items = Items;
            if (_disposed || items == null || SelectedIndex >= items.TotalCount)
            {
                return;
            }

            Message target;
            using (await _loadMoreLock.WaitAsync())
            {
                if (_disposed || Items != items)
                {
                    return;
                }

                if (SelectedIndex >= items.Count - 1)
                {
                    try
                    {
                        var result = await items.LoadMoreItemsAsync(100);
                        if (result.Count < 1)
                        {
                            return;
                        }
                    }
                    catch (Exception error)
                    {
                        StartupDiagnostics.Trace("chat.search.pagination.error type=" + error.GetType().Name);
                        return;
                    }
                }
                if (_disposed || Items != items || SelectedIndex + 1 >= items.Count)
                {
                    return;
                }

                target = items[SelectedIndex + 1];
                SelectedItem = target;
            }

            if (!_disposed && Items == items && SelectedItem == target && target != null)
            {
                await Dialog.LoadMessageSliceAsync(null, target.Id);
            }
        }

        private bool PreviousCanExecute()
        {
            if (Items == null)
            {
                return false;
            }

            return SelectedIndex < Items.TotalCount - 1;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            var hasPendingRequest = _pendingSearchItems != null;
            _disposed = true;
            _searchGeneration++;
            DisposeSearchItems();
            if (hasPendingRequest)
            {
                StartupDiagnostics.Trace("chat.search.close pending=true");
            }
            Autocomplete = null;
            Query = null;
            From = null;
            Items = null;
            SelectedItem = null;
        }

        private bool IsCurrentSearch(int generation)
        {
            return !_disposed && generation == _searchGeneration;
        }

        private void DisposeSearchItems()
        {
            var pending = _pendingSearchItems;
            _pendingSearchItems = null;
            pending?.Dispose();

            var items = Items;
            Items = null;
            items?.Dispose();
        }
    }

    public class ChatSearchMediaFilter
    {
        public SearchMessagesFilter Filter { get; private set; }
        public string Glyph { get; private set; }
        public string Text { get; private set; }

        public ChatSearchMediaFilter(SearchMessagesFilter filter, string glyph, string text)
        {
            Filter = filter;
            Glyph = glyph;
            Text = text;
        }
    }
}
