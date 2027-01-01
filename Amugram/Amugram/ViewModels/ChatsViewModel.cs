using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.Views.Folders;
using Amugram.Views.Popups;
using Windows.Foundation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;

namespace Amugram.ViewModels
{
    public class ChatsViewModel : TLViewModelBase, IDelegable<IChatsDelegate>, IChatListDelegate
    {
        private readonly INotificationsService _notificationsService;

        private readonly Dictionary<long, bool> _deletedChats = new Dictionary<long, bool>();

        public IChatsDelegate Delegate { get; set; }

        public ChatsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, INotificationsService notificationsService, ChatList chatList)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _notificationsService = notificationsService;

            // The authorized main list already has a canonical TDLib cache.
            // Bind that prefix synchronously so the first frame does not wait
            // for the incremental-loading dispatcher round trip.
            Items = new ItemsCollection(protoService, aggregator, this, chatList, chatList is ChatListMain);

            SearchFilters = new MvxObservableCollection<ISearchChatsFilter>();

            ChatPinCommand = new RelayCommand<Chat>(ChatPinExecute);
            ChatArchiveCommand = new RelayCommand<Chat>(ChatArchiveExecute);
            ChatMarkCommand = new RelayCommand<Chat>(ChatMarkExecute);
            ChatNotifyCommand = new RelayCommand<Chat>(ChatNotifyExecute);
            ChatDeleteCommand = new RelayCommand<Chat>(ChatDeleteExecute);
            ChatClearCommand = new RelayCommand<Chat>(ChatClearExecute);
            ChatSelectCommand = new RelayCommand<Chat>(ChatSelectExecute);

            ChatsMarkCommand = new RelayCommand(ChatsMarkExecute);
            ChatsNotifyCommand = new RelayCommand(ChatsNotifyExecute);
            ChatsArchiveCommand = new RelayCommand(ChatsArchiveExecute);
            ChatsDeleteCommand = new RelayCommand(ChatsDeleteExecute);
            ChatsClearCommand = new RelayCommand(ChatsClearExecute);

            FolderAddCommand = new RelayCommand<(int, Chat)>(FolderAddExecute);
            FolderRemoveCommand = new RelayCommand<(int, Chat)>(FolderRemoveExecute);
            FolderCreateCommand = new RelayCommand<Chat>(FolderCreateExecute);

            ClearRecentChatsCommand = new RelayCommand(ClearRecentChatsExecute);

            TopChatDeleteCommand = new RelayCommand<Chat>(TopChatDeleteExecute);

#if MOCKUP
            Items.AddRange(protoService.GetChats(null));
#endif

            SelectedItems = new MvxObservableCollection<Chat>();
        }

        #region Selection

        private long? _selectedItem;
        public long? SelectedItem
        {
            get { return _selectedItem; }
            set { Set(ref _selectedItem, value); }
        }

        private MvxObservableCollection<Chat> _selectedItems;
        public MvxObservableCollection<Chat> SelectedItems
        {
            get { return _selectedItems; }
            set { Set(ref _selectedItems, value); }
        }

        private ListViewSelectionMode _selectionMode = ListViewSelectionMode.None;
        public ListViewSelectionMode SelectionMode
        {
            get { return _selectionMode; }
            set { Set(ref _selectionMode, value); }
        }

        public int SelectedCount => _selectedItems.Count;

        public void SetSelectionMode(bool enabled)
        {
            Delegate?.SetSelectionMode(enabled);
        }

        public void SetSelectedItem(Chat chat)
        {
            if (SelectionMode != ListViewSelectionMode.Multiple)
            {
                Delegate?.Navigate(chat);
                //ChatsList.SelectedItem = chat;
            }
        }

        public void SetSelectedItems(IList<Chat> chats)
        {
            //if (ViewModel.Chats.SelectionMode == ListViewSelectionMode.Multiple)
            //{
            //    foreach (var item in chats)
            //    {
            //        if (!ChatsList.SelectedItems.Contains(item))
            //        {
            //            ChatsList.SelectedItems.Add(item);
            //        }
            //    }

            //    foreach (Chat item in ChatsList.SelectedItems)
            //    {
            //        if (!chats.Contains(item))
            //        {
            //            ChatsList.SelectedItems.Remove(item);
            //        }
            //    }
            //}
        }

        public void AddSelectedItem(Chat chat)
        {
            SelectedItems.Add(chat);
        }

        public void RemoveSelectedItem(Chat chat)
        {
            SelectedItems.Remove(chat);
        }

        public bool IsItemSelected(Chat chat)
        {
            return SelectedItems.Contains(chat);
        }

        #endregion

        public ItemsCollection Items { get; private set; }

        public bool IsLastSliceLoaded { get; set; }

        private SearchChatsCollection _search;
        public SearchChatsCollection Search
        {
            get
            {
                return _search;
            }
            set
            {
                Set(ref _search, value);
            }
        }

        private SearchMessagesChatType _searchMessagesChatType;
        public SearchMessagesChatType SearchMessagesChatType
        {
            get => _searchMessagesChatType;
            set => Set(ref _searchMessagesChatType, value);
        }

        public MvxObservableCollection<ISearchChatsFilter> SearchFilters { get; private set; }

        private TopChatsCollection _topChats;
        public TopChatsCollection TopChats
        {
            get
            {
                return _topChats;
            }
            set
            {
                Set(ref _topChats, value);
            }
        }

        #region Pin

        public RelayCommand<Chat> ChatPinCommand { get; }
        private void ChatPinExecute(Chat chat)
        {
            var position = chat.GetPosition(Items.ChatList);
            if (position == null)
            {
                return;
            }

            ProtoService.Send(new ToggleChatIsPinned(Items.ChatList, chat.Id, !position.IsPinned));
        }

        #endregion

        #region Archive

        public RelayCommand<Chat> ChatArchiveCommand { get; }
        private void ChatArchiveExecute(Chat chat)
        {
            var archived = chat.Positions.Any(x => x.List is ChatListArchive);
            if (archived)
            {
                ProtoService.Send(new AddChatToList(chat.Id, new ChatListMain()));
                return;
            }
            else
            {
                ProtoService.Send(new AddChatToList(chat.Id, new ChatListArchive()));
            }

            Delegate?.ShowChatsUndo(new[] { chat }, UndoType.Archive, items =>
            {
                var undo = items.FirstOrDefault();
                if (undo == null)
                {
                    return;
                }

                ProtoService.Send(new AddChatToList(chat.Id, new ChatListMain()));
            });
        }

        #endregion

        #region Multiple Archive

        public RelayCommand ChatsArchiveCommand { get; }
        private void ChatsArchiveExecute()
        {
            var chats = SelectedItems.ToList();

            foreach (var chat in chats)
            {
                ProtoService.Send(new AddChatToList(chat.Id, new ChatListArchive()));
            }

            Delegate?.ShowChatsUndo(chats, UndoType.Archive, items =>
            {
                foreach (var undo in items)
                {
                    ProtoService.Send(new AddChatToList(undo.Id, new ChatListMain()));
                }
            });

            Delegate?.SetSelectionMode(false);
            SelectedItems.Clear();
        }

        #endregion

        #region Mark

        public RelayCommand<Chat> ChatMarkCommand { get; }
        private void ChatMarkExecute(Chat chat)
        {
            if (chat.UnreadCount > 0)
            {
                ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacyViewMessages(chat.Id, 0, new[] { chat.LastMessage.Id }, true));

                if (chat.UnreadMentionCount > 0)
                {
                    ProtoService.Send(new ReadAllChatMentions(chat.Id));
                }
            }
            else
            {
                ProtoService.Send(new ToggleChatIsMarkedAsUnread(chat.Id, !chat.IsMarkedAsUnread));
            }
        }

        #endregion

        #region Multiple Mark

        public RelayCommand ChatsMarkCommand { get; }
        private void ChatsMarkExecute()
        {
            var chats = SelectedItems.ToList();
            var unread = chats.Any(x => x.IsUnread());
            foreach (var chat in chats)
            {
                if (unread)
                {
                    if (chat.UnreadCount > 0)
                    {
                        ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacyViewMessages(chat.Id, 0, new[] { chat.LastMessage.Id }, true));
                    }
                    else if (chat.IsMarkedAsUnread)
                    {
                        ProtoService.Send(new ToggleChatIsMarkedAsUnread(chat.Id, false));
                    }

                    if (chat.UnreadMentionCount > 0)
                    {
                        ProtoService.Send(new ReadAllChatMentions(chat.Id));
                    }
                }
                else if (chat.UnreadCount == 0 && !chat.IsMarkedAsUnread)
                {
                    ProtoService.Send(new ToggleChatIsMarkedAsUnread(chat.Id, true));
                }
            }

            Delegate?.SetSelectionMode(false);
            SelectedItems.Clear();
        }

        #endregion

        #region Notify

        public RelayCommand<Chat> ChatNotifyCommand { get; }
        private void ChatNotifyExecute(Chat chat)
        {
            _notificationsService.SetMuteFor(chat, CacheService.GetNotificationSettingsMuteFor(chat) > 0 ? 0 : 632053052);
        }

        #endregion

        #region Multiple Notify

        public RelayCommand ChatsNotifyCommand { get; }
        private void ChatsNotifyExecute()
        {
            var chats = SelectedItems.ToList();
            var muted = chats.Any(x => CacheService.GetNotificationSettingsMuteFor(x) > 0);

            foreach (var chat in chats)
            {
                if (chat.Type is ChatTypePrivate privata && privata.UserId == CacheService.Options.MyId)
                {
                    continue;
                }

                _notificationsService.SetMuteFor(chat, muted ? 0 : 632053052);
            }

            Delegate?.SetSelectionMode(false);
            SelectedItems.Clear();
        }

        #endregion

        #region Delete

        public RelayCommand<Chat> ChatDeleteCommand { get; }
        private async void ChatDeleteExecute(Chat chat)
        {
            var updated = await ProtoService.SendAsync(new GetChat(chat.Id)) as Chat ?? chat;
            var dialog = new DeleteChatPopup(ProtoService, updated, Items.ChatList, false);

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary)
            {
                var check = dialog.IsChecked == true;

                _deletedChats[chat.Id] = true;
                Items.Handle(chat.Id, 0);

                Delegate?.ShowChatsUndo(new[] { chat }, UndoType.Delete, items =>
                {
                    var undo = items.FirstOrDefault();
                    if (undo == null)
                    {
                        return;
                    }

                    _deletedChats.Remove(undo.Id);
                    Items.Handle(undo.Id, undo.Positions);
                }, async items =>
                {
                    var delete = items.FirstOrDefault();
                    if (delete == null)
                    {
                        return;
                    }

                    if (delete.Type is ChatTypeSecret secret)
                    {
                        await ProtoService.SendAsync(new CloseSecretChat(secret.SecretChatId));
                    }
                    else if (delete.Type is ChatTypeBasicGroup || delete.Type is ChatTypeSupergroup)
                    {
                        await ProtoService.SendAsync(new LeaveChat(delete.Id));
                    }

                    var user = CacheService.GetUser(delete);
                    if (user != null && user.Type is UserTypeRegular)
                    {
                        ProtoService.Send(new DeleteChatHistory(delete.Id, true, check));
                    }
                    else
                    {
                        if (delete.Type is ChatTypePrivate privata && check)
                        {
                            await ProtoService.SendAsync(new SetMessageSenderBlockList(new MessageSenderUser(privata.UserId), new BlockListMain()));
                        }

                        ProtoService.Send(new DeleteChatHistory(delete.Id, true, false));
                    }
                });
            }
        }

        #endregion

        #region Multiple Delete

        public RelayCommand ChatsDeleteCommand { get; }
        private async void ChatsDeleteExecute()
        {
            var chats = SelectedItems.ToList();

            var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureDeleteFewChats, Locale.Declension("ChatsSelected", chats.Count), Strings.Resources.Delete, Strings.Resources.Cancel);
            if (confirm == ContentDialogResult.Primary)
            {
                foreach (var chat in chats)
                {
                    _deletedChats[chat.Id] = true;
                    Items.Handle(chat.Id, 0);
                }

                Delegate?.ShowChatsUndo(chats, UndoType.Delete, items =>
                {
                    foreach (var undo in items)
                    {
                        _deletedChats.Remove(undo.Id);
                        Items.Handle(undo.Id, undo.Positions);
                    }
                }, async items =>
                {
                    foreach (var delete in items)
                    {
                        if (delete.Type is ChatTypeSecret secret)
                        {
                            await ProtoService.SendAsync(new CloseSecretChat(secret.SecretChatId));
                        }
                        else if (delete.Type is ChatTypeBasicGroup || delete.Type is ChatTypeSupergroup)
                        {
                            await ProtoService.SendAsync(new LeaveChat(delete.Id));
                        }

                        ProtoService.Send(new DeleteChatHistory(delete.Id, true, false));
                    }
                });
            }

            Delegate?.SetSelectionMode(false);
            SelectedItems.Clear();
        }

        #endregion

        #region Clear

        public RelayCommand<Chat> ChatClearCommand { get; }
        private async void ChatClearExecute(Chat chat)
        {
            var updated = await ProtoService.SendAsync(new GetChat(chat.Id)) as Chat ?? chat;
            var dialog = new DeleteChatPopup(ProtoService, updated, Items.ChatList, true);

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary)
            {
                Delegate?.ShowChatsUndo(new[] { chat }, UndoType.Clear, items =>
                {
                    var undo = items.FirstOrDefault();
                    if (undo == null)
                    {
                        return;
                    }

                    _deletedChats.Remove(undo.Id);
                    Items.Handle(undo.Id, undo.Positions);
                }, items =>
                {
                    foreach (var delete in items)
                    {
                        ProtoService.Send(new DeleteChatHistory(delete.Id, false, dialog.IsChecked));
                    }
                });
            }
        }

        #endregion

        #region Multiple Clear

        public RelayCommand ChatsClearCommand { get; }
        private async void ChatsClearExecute()
        {
            var chats = SelectedItems.ToList();

            var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureClearHistoryFewChats, Locale.Declension("ChatsSelected", chats.Count), Strings.Resources.ClearHistory, Strings.Resources.Cancel);
            if (confirm == ContentDialogResult.Primary)
            {
                Delegate?.ShowChatsUndo(chats, UndoType.Clear, items =>
                {
                    foreach (var undo in items)
                    {
                        _deletedChats.Remove(undo.Id);
                        Items.Handle(undo.Id, undo.Positions);
                    }
                }, items =>
                {
                    var clear = items.FirstOrDefault();
                    if (clear == null)
                    {
                        return;
                    }

                    ProtoService.Send(new DeleteChatHistory(clear.Id, false, false));
                });
            }

            Delegate?.SetSelectionMode(false);
            SelectedItems.Clear();
        }

        #endregion

        #region Select

        public RelayCommand<Chat> ChatSelectCommand { get; }
        private void ChatSelectExecute(Chat chat)
        {
            SelectedItems.ReplaceWith(new[] { chat });
            SelectionMode = ListViewSelectionMode.Multiple;

            //Delegate?.SetSelectedItems(_selectedItems);
        }

        #endregion

        #region Commands

        public RelayCommand ClearRecentChatsCommand { get; }
        private async void ClearRecentChatsExecute()
        {
            var confirm = await MessagePopup.ShowAsync(Strings.Resources.ClearSearch, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            ProtoService.Send(new ClearRecentlyFoundChats());

            var items = Search;
            if (items != null && string.IsNullOrEmpty(items.Query))
            {
                items.Clear();
            }
        }

        public RelayCommand<Chat> TopChatDeleteCommand { get; }
        private async void TopChatDeleteExecute(Chat chat)
        {
            if (chat == null)
            {
                return;
            }

            var confirm = await MessagePopup.ShowAsync(string.Format(Strings.Resources.ChatHintsDelete, CacheService.GetTitle(chat)), Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            ProtoService.Send(new RemoveTopChat(new TopChatCategoryUsers(), chat.Id));
            TopChats?.Remove(chat);
        }

        #endregion

        #region Folder add

        public RelayCommand<(int, Chat)> FolderAddCommand { get; }
        private async void FolderAddExecute((int ChatFilterId, Chat Chat) data)
        {
            var filter = await ProtoService.SendAsync(new GetChatFolder(data.ChatFilterId)) as ChatFolder;
            if (filter == null)
            {
                return;
            }

            var total = filter.IncludedChatIds.Count + filter.PinnedChatIds.Count + 1;
            if (total > 99)
            {
                await MessagePopup.ShowAsync(Strings.Resources.FilterAddToAlertFullText, Strings.Resources.FilterAddToAlertFullTitle, Strings.Resources.OK);
                return;
            }

            if (filter.IncludedChatIds.Contains(data.Chat.Id))
            {
                // Warn user about chat being already in the folder?
                return;
            }

            filter.ExcludedChatIds.Remove(data.Chat.Id);
            filter.IncludedChatIds.Add(data.Chat.Id);

            ProtoService.Send(new EditChatFolder(data.ChatFilterId, filter));
        }

        #endregion

        #region Folder remove

        public RelayCommand<(int, Chat)> FolderRemoveCommand { get; }
        private async void FolderRemoveExecute((int ChatFilterId, Chat Chat) data)
        {
            var filter = await ProtoService.SendAsync(new GetChatFolder(data.ChatFilterId)) as ChatFolder;
            if (filter == null)
            {
                return;
            }

            var total = filter.ExcludedChatIds.Count + 1;
            if (total > 99)
            {
                await MessagePopup.ShowAsync(Strings.Resources.FilterRemoveFromAlertFullText, Strings.Resources.AppName, Strings.Resources.OK);
                return;
            }

            if (filter.ExcludedChatIds.Contains(data.Chat.Id))
            {
                // Warn user about chat being already in the folder?
                return;
            }

            filter.IncludedChatIds.Remove(data.Chat.Id);
            filter.ExcludedChatIds.Add(data.Chat.Id);

            ProtoService.Send(new EditChatFolder(data.ChatFilterId, filter));
        }

        #endregion

        #region Folder create

        public RelayCommand<Chat> FolderCreateCommand { get; }
        private void FolderCreateExecute(Chat chat)
        {
            NavigationService.Navigate(typeof(FolderPage), state: new NavigationState { { "included_chat_id", chat.Id } });
        }

        #endregion

        private readonly Dictionary<int, ItemsCollection> _folderItems = new Dictionary<int, ItemsCollection>();

        private static int FolderKey(ChatList list) => list is ChatListFolder folder ? folder.ChatFolderId : list is ChatListArchive ? int.MinValue + 1 : int.MinValue;

        public ItemsCollection GetFolderItems(ChatList list)
        {
            _folderItems[FolderKey(Items.ChatList)] = Items;
            var key = FolderKey(list);
            if (!_folderItems.TryGetValue(key, out var items))
            {
                items = new ItemsCollection(ProtoService, Aggregator, this, list, true);
                _folderItems[key] = items;
            }
            return items;
        }

        public void PruneFolderItems(IEnumerable<ChatList> lists)
        {
            var keys = new HashSet<int>(lists.Select(FolderKey));
            keys.Add(FolderKey(Items.ChatList));
            foreach (var key in _folderItems.Keys.Where(x => !keys.Contains(x)).ToList())
            {
                Aggregator.Unsubscribe(_folderItems[key]);
                _folderItems.Remove(key);
            }
        }

        public void ReleaseFolderItems()
        {
            foreach (var items in _folderItems.Values.Distinct()) Aggregator.Unsubscribe(items);
            _folderItems.Clear();
            Aggregator.Unsubscribe(Items);
        }

        public void SetFilter(ChatList chatList)
        {
            Items = GetFolderItems(chatList);
            RaisePropertyChanged(() => Items);
        }

        public class ItemsCollection : ObservableCollection<Chat>, ISupportIncrementalLoading,
            IHandle<UpdateNewChat>,
            IHandle<UpdateChatAddedToList>,
            IHandle<UpdateChatRemovedFromList>,
            IHandle<UpdateChatDraftMessage>,
            IHandle<UpdateChatLastMessage>,
            IHandle<UpdateChatPosition>,
            IHandle<UpdateAuthorizationState>,
            IHandle<UpdateConnectionState>
        {
            private readonly IProtoService _protoService;
            private readonly IEventAggregator _aggregator;

            private readonly DisposableMutex _loadMoreLock = new DisposableMutex();

            private readonly ChatsViewModel _viewModel;

            private readonly ChatList _chatList;

            private bool _hasMoreItems = true;
            private bool _didInitialSnapshot;

            // updateChatAddedToList can arrive before updateNewChat/current cache hydration.
            // Remember membership until the Chat object exists instead of losing the update.
            private readonly HashSet<long> _pendingAddedToList = new HashSet<long>();

            private long _internalChatId = 0;
            private long _internalOrder = long.MaxValue;

            private long _lastChatId;
            private long _lastOrder;

            private readonly object _pendingPositionUpdatesLock = new object();
            private readonly Dictionary<long, PendingChatPositionUpdate> _pendingPositionUpdates = new Dictionary<long, PendingChatPositionUpdate>();
            private bool _positionUpdateFlushScheduled;

            private sealed class PendingChatPositionUpdate
            {
                public Chat Chat;
                public long Order;
                public bool LastMessage;
            }

            private bool _loadRequested;
            private bool _startupInitialLoadDeferred;

            public ChatList ChatList => _chatList;

            public ItemsCollection(IProtoService protoService, IEventAggregator aggregator, ChatsViewModel viewModel, ChatList chatList, bool showCached = false)
            {
                _protoService = protoService;
                _aggregator = aggregator;

                _viewModel = viewModel;

                _chatList = chatList;
                _loadRequested = chatList is ChatListMain;
                // Populate before the new ItemsSource is attached: folder switching
                // must not present an empty collection while TDLib completes LoadChats.
                if (showCached && _protoService is ProtoService cached)
                {
                    foreach (var id in cached.PeekChatList(chatList, 20).ChatIds)
                    {
                        var chat = _protoService.GetChat(id);
                        if (chat != null && chat.GetOrder(chatList) != 0) Items.Add(chat);
                    }
                }

#if MOCKUP
                _hasMoreItems = false;
#endif

                // Subscribe before the first LoadChats/GetChats request. TDLib sends
                // newly loaded dialogs primarily through UpdateNewChat; subscribing
                // afterwards loses the initial burst and leaves the old UI empty.
                _aggregator.Subscribe(this);

                // Do not issue LoadChats before TDLib is authorized. On a cold/warm
                // W10M start the view model can be constructed while ClientService is
                // still transitioning to Ready; the old fire-and-forget request then
                // faults before L: is ever touched and no later request is guaranteed.
                // Subscribe first, then either start now or let the Ready update do it.
                if (_loadRequested && (_protoService.GetAuthorizationState() is AuthorizationStateReady ||
                    _protoService.GetConnectionState() is ConnectionStateReady))
                {
                    // A cached prefix can already render the first row. Avoid
                    // racing its initial layout with a redundant TDLib request.
                    if (showCached && Count > 0)
                        _startupInitialLoadDeferred = true;
                    else
                        _ = LoadMoreItemsCoreAsync();
                }
            }

            public void ReleaseStartupInitialLoad()
            {
                if (!_startupInitialLoadDeferred) return;
                _startupInitialLoadDeferred = false;
                if (!_didInitialSnapshot && (_protoService.GetAuthorizationState() is AuthorizationStateReady ||
                    _protoService.GetConnectionState() is ConnectionStateReady))
                {
                    _ = LoadMoreItemsCoreAsync(initialOnly: true);
                }
            }

            protected override void OnCollectionChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
            {
                base.OnCollectionChanged(e);

                if (_protoService is ProtoService proto)
                {
                    proto.SetDiagnosticUiChatCount(Count);
                }
            }

            public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)
            {
                _loadRequested = true;
                return AsyncInfo.Run(token => LoadMoreItemsCoreAsync(token));
            }

            private async Task<LoadMoreItemsResult> LoadMoreItemsCoreAsync(CancellationToken cancellationToken = default(CancellationToken), bool initialOnly = false)
            {
                // Ready/connection events and AsyncInfo can enter from TDLib workers.
                // Dispatch the whole operation so collection reads, mutations and
                // selection callbacks remain on the UI thread after every await.
                cancellationToken.ThrowIfCancellationRequested();
                var dispatcher = _viewModel.Dispatcher ?? Amugram.Navigation.WindowContext.Default()?.Dispatcher;
                if (dispatcher == null)
                {
                    // A background-only session has no chat UI yet. Leave the initial
                    // snapshot pending for the next foreground/incremental request.
                    return new LoadMoreItemsResult { Count = 0 };
                }

                try
                {
                    var result = new LoadMoreItemsResult { Count = 0 };
                    await dispatcher.DispatchAsync((Func<Task>)(async () =>
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        result = await LoadMoreItemsOnUIThreadAsync(cancellationToken, initialOnly);
                    }));
                    return result;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Failure(ex, "Chats.LoadMoreItems");
                    return new LoadMoreItemsResult { Count = 0 };
                }
            }

            private async Task<LoadMoreItemsResult> LoadMoreItemsOnUIThreadAsync(CancellationToken cancellationToken = default(CancellationToken), bool initialOnly = false)
            {
                using (await _loadMoreLock.WaitAsync(cancellationToken))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    // Incremental loading may have completed before the first
                    // rendered row. Do not accidentally request the next page.
                    if (initialOnly && _didInitialSnapshot)
                        return new LoadMoreItemsResult { Count = 0 };

                    // Bootstrap once from the beginning in a larger chunk. Afterwards
                    // incremental loading continues from the currently visible count.
                    var initial = !_didInitialSnapshot;
                    var offset = initial ? 0 : Count;
                    var limit = 20;

                    Telegram.Td.Api.Chats chats;
                    try
                    {
                        chats = await _protoService.GetChatListAsync(_chatList, offset, limit);
                        cancellationToken.ThrowIfCancellationRequested();
                    }
                    catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        // A startup race must not permanently poison this collection.
                        // Keep _didInitialSnapshot false so Ready/connection updates can retry.
                        System.Diagnostics.Debug.WriteLine("Initial chat list load failed: " + ex);
                        return new LoadMoreItemsResult { Count = 0 };
                    }

                    if (chats != null)
                    {
                        if (initial && (chats.ChatIds.Count > 0 || chats.TotalCount == -1))
                        {
                            _didInitialSnapshot = true;
                        }

                        // Snapshot IDs are ordered, but live updates may already
                        // have inserted some of them. Index existing IDs once
                        // rather than scanning the collection for every row.
                        var existingIds = new HashSet<long>(this.Select(item => item.Id));
                        foreach (var id in chats.ChatIds)
                        {
                            // Chat-list ids come only from the canonical position cache,
                            // which is populated together with the Chat by UpdateNewChat.
                            var chat = _protoService.GetChat(id);

                            if (chat == null || existingIds.Contains(chat.Id))
                            {
                                continue;
                            }

                            var order = chat.GetOrder(_chatList);
                            if (order != 0)
                            {
                                _internalChatId = chat.Id;
                                _internalOrder = order;

                                // The normal snapshot follows the current tail.
                                // Preserve the full ordering path for live updates
                                // that arrived out of order or share an order.
                                var tail = Count > 0 ? this[Count - 1] : null;
                                var tailOrder = tail?.GetOrder(_chatList) ?? 0;
                                var followsTail = tail == null || order < tailOrder
                                    || (order == tailOrder && chat.Id < tail.Id);
                                var next = followsTail ? Count : NextIndexOf(chat, order);
                                if (next >= 0)
                                {
                                    Insert(Math.Min(Count, next), chat);
                                }
                                else
                                {
                                    // The snapshot itself is ordered. If legacy position
                                    // bookkeeping can't place it yet, keep snapshot order.
                                    Add(chat);
                                }

                                existingIds.Add(chat.Id);
                                _lastChatId = chat.Id;
                                _lastOrder = order;
                            }
                            // order == 0 means that the chat is not currently in this
                            // list. UpdateChatPosition will insert it if it joins later.
                        }

                        // Live rows may already have populated the snapshot while
                        // TDLib was responding. Refresh the paging boundary even when
                        // every snapshot id was a duplicate.
                        if (Count > 0)
                        {
                            _lastChatId = this[Count - 1].Id;
                            _lastOrder = this[Count - 1].GetOrder(_chatList);
                        }

                        // TotalCount == -1 is the local service's "full list reached"
                        // marker. New TDLib updates are still handled even after paging ends.
                        _hasMoreItems = chats.TotalCount != -1;

                        _viewModel.Delegate?.SetSelectedItems(_viewModel.SelectedItems);

                        return new LoadMoreItemsResult { Count = (uint)chats.ChatIds.Count };
                    }

                    return new LoadMoreItemsResult { Count = 0 };
                }
            }

            public bool HasMoreItems => _hasMoreItems;

            #region Handle

            public void Handle(UpdateAuthorizationState update)
            {
                if (_loadRequested && update.AuthorizationState is AuthorizationStateReady && !_didInitialSnapshot)
                {
                    _ = LoadMoreItemsCoreAsync();
                }
            }

            public void Handle(UpdateConnectionState update)
            {
                // Recovery path for warm resumes. AuthorizationStateReady can happen
                // before this collection is created, but ConnectionStateReady is also
                // emitted when TDLib finishes reconnecting. If the first LoadChats raced
                // startup and produced no canonical rows, retry from offset 0 here.
                if (_loadRequested && update.State is ConnectionStateReady && !_didInitialSnapshot)
                {
                    _ = LoadMoreItemsCoreAsync();
                }
            }

            public void Handle(UpdateNewChat update)
            {
                var chat = update.Chat;
                if (chat == null)
                {
                    return;
                }

                var pendingMembership = false;
                lock (_pendingAddedToList)
                {
                    pendingMembership = _pendingAddedToList.Contains(chat.Id);
                }

                var order = chat.GetOrder(_chatList);
                if (pendingMembership)
                {
                    _hasMoreItems = true;
                    AddMembershipChat(chat);
                }
                else if (order != 0)
                {
                    _hasMoreItems = true;
                    Handle(chat, order, false);
                }
            }

            public void Handle(UpdateChatAddedToList update)
            {
                if (!update.ChatList.ListEquals(_chatList))
                {
                    return;
                }

                lock (_pendingAddedToList)
                {
                    _pendingAddedToList.Add(update.ChatId);
                }

                var chat = _protoService.GetChat(update.ChatId);
                if (chat != null)
                {
                    AddMembershipChat(chat);
                }
                else
                {
                    _ = HydrateMembershipChatAsync(update.ChatId);
                }
            }

            private async Task HydrateMembershipChatAsync(long chatId)
            {
                var chat = await _protoService.SendAsync(new GetChat(chatId)) as Chat;
                if (chat == null)
                {
                    return;
                }

                lock (_pendingAddedToList)
                {
                    if (!_pendingAddedToList.Contains(chatId))
                    {
                        return;
                    }
                }

                AddMembershipChat(chat);
            }

            private void AddMembershipChat(Chat chat)
            {
                _viewModel.BeginOnUIThread(() =>
                {
                    lock (_pendingAddedToList)
                    {
                        _pendingAddedToList.Remove(chat.Id);
                    }

                    var order = chat.GetOrder(_chatList);
                    // Membership has no sort position. Wait for the position update,
                    // and use the same loaded-window rules as all other chat updates.
                    if (order != 0) Handle(chat, order, false);
                });
            }

            public void Handle(UpdateChatRemovedFromList update)
            {
                if (!update.ChatList.ListEquals(_chatList))
                {
                    return;
                }

                CancelPendingChatPositionUpdate(update.ChatId);

                lock (_pendingAddedToList)
                {
                    _pendingAddedToList.Remove(update.ChatId);
                }

                _viewModel.BeginOnUIThread(() =>
                {
                    var chat = this.FirstOrDefault(x => x.Id == update.ChatId);
                    if (chat != null)
                    {
                        Remove(chat);
                    }
                });
            }

            public void Handle(UpdateChatPosition update)
            {
                if (update.Position.List.ListEquals(_chatList))
                {
                    Handle(update.ChatId, update.Position.Order);
                }
            }

            public void Handle(UpdateChatLastMessage update)
            {
                Handle(update.ChatId, update.Positions, true);
            }

            public void Handle(UpdateChatDraftMessage update)
            {
                Handle(update.ChatId, update.Positions, true);
            }

            public void Handle(long chatId, IList<ChatPosition> positions, bool lastMessage = false)
            {
                var chat = GetChat(chatId);
                if (chat == null)
                {
                    return;
                }

                var order = chat.GetOrder(_chatList);
                Handle(chat, order, lastMessage);
            }

            public void Handle(long chatId, long order)
            {
                var chat = GetChat(chatId);
                if (chat != null)
                {
                    Handle(chat, order, false);
                }
            }

            private void Handle(Chat chat, long order, bool lastMessage)
            {
                if (chat == null)
                {
                    return;
                }

                if (_viewModel._deletedChats.ContainsKey(chat.Id))
                {
                    if (order == 0)
                    {
                        _viewModel._deletedChats.Remove(chat.Id);
                    }
                    else
                    {
                        return;
                    }
                }

                //var chat = GetChat(chatId);
                if (chat != null /*&& _chatList.ListEquals(chat.ChatList)*/)
                {
                    if (order != 0)
                    {
                    }

                    QueueChatPositionUpdate(chat, order, lastMessage);
                }
            }

            private void QueueChatPositionUpdate(Chat chat, long order, bool lastMessage)
            {
                var scheduleFlush = false;
                lock (_pendingPositionUpdatesLock)
                {
                    MergePendingChatPositionUpdate(_pendingPositionUpdates, chat, order, lastMessage);
                    if (!_positionUpdateFlushScheduled)
                    {
                        _positionUpdateFlushScheduled = true;
                        scheduleFlush = true;
                    }
                }

                if (scheduleFlush)
                {
                    // Chat-position bursts can arrive while the first chat-list
                    // frame is still being laid out. Let input and rendering
                    // work run first, then apply the coalesced latest state.
                    // Removals still cancel their queued entry before this flush.
                    var dispatcher = _viewModel.Dispatcher ?? Amugram.Navigation.WindowContext.Default()?.Dispatcher;
                    if (dispatcher != null)
                    {
                        dispatcher.Dispatch(FlushPendingChatPositionUpdates, Windows.UI.Core.CoreDispatcherPriority.Low);
                    }
                    else
                    {
                        _viewModel.BeginOnUIThread(FlushPendingChatPositionUpdates);
                    }
                }
            }

            private static void MergePendingChatPositionUpdate(Dictionary<long, PendingChatPositionUpdate> pending, Chat chat, long order, bool lastMessage)
            {
                if (pending.TryGetValue(chat.Id, out var queued))
                {
                    queued.Chat = chat;
                    queued.Order = order;
                    queued.LastMessage |= lastMessage;
                    return;
                }

                pending.Add(chat.Id, new PendingChatPositionUpdate
                {
                    Chat = chat,
                    Order = order,
                    LastMessage = lastMessage
                });
            }

            private void FlushPendingChatPositionUpdates()
            {
                PendingChatPositionUpdate[] pending;
                lock (_pendingPositionUpdatesLock)
                {
                    if (_pendingPositionUpdates.Count == 0)
                    {
                        _positionUpdateFlushScheduled = false;
                        return;
                    }

                    pending = _pendingPositionUpdates.Values.ToArray();
                    _pendingPositionUpdates.Clear();
                    _positionUpdateFlushScheduled = false;
                }

                foreach (var update in pending)
                {
                    ApplyChatPositionUpdate(update.Chat, update.Order, update.LastMessage);
                }
            }

            private void CancelPendingChatPositionUpdate(long chatId)
            {
                lock (_pendingPositionUpdatesLock)
                {
                    _pendingPositionUpdates.Remove(chatId);
                }
            }

            private void ApplyChatPositionUpdate(Chat chat, long order, bool lastMessage)
            {
                if (!_didInitialSnapshot || (Count < 20 && _hasMoreItems))
                {
                    // A network request can take minutes. Display arriving rows
                    // immediately in order, bounded to the first page.
                    var previous = IndexOf(chat);
                    var target = order == 0 ? -2 : NextIndexOf(chat, order);
                    if (previous >= 0 && (target == -1 || (target == Count && previous == Count - 1)))
                    {
                        if (lastMessage) _viewModel.Delegate?.UpdateChatLastMessage(chat);
                        return;
                    }
                    Remove(chat);
                    if (order != 0)
                    {
                        var next = NextIndexOf(chat, order);
                        if (next < 20) Insert(Math.Min(Count, Math.Max(0, next)), chat);
                        while (Count > 20) RemoveAt(Count - 1);
                        if (_didInitialSnapshot && Count > 0)
                        {
                            _lastChatId = this[Count - 1].Id;
                            _lastOrder = this[Count - 1].GetOrder(_chatList);
                        }
                    }
                    return;
                }
                UpdateChatOrder(chat, order, lastMessage);
            }

            private void UpdateChatOrder(Chat chat, long order, bool lastMessage)
            {
                if (order > _lastOrder || (order == _lastOrder && chat.Id >= _lastChatId))
                {
                    {
                        var next = NextIndexOf(chat, order);
                        if (next == Count && IndexOf(chat) == Count - 1)
                        {
                            if (lastMessage) _viewModel.Delegate?.UpdateChatLastMessage(chat);
                            return;
                        }
                        if (next >= 0)
                        {
                            Remove(chat);
                            Insert(Math.Min(Count, next), chat);

                            if (chat.Id == _viewModel._selectedItem)
                            {
                                _viewModel.Delegate?.SetSelectedItem(chat);
                            }
                            if (_viewModel.SelectedItems.Contains(chat))
                            {
                                _viewModel.Delegate?.SetSelectedItems(_viewModel._selectedItems);
                            }
                        }
                        else if (lastMessage)
                        {
                            _viewModel.Delegate?.UpdateChatLastMessage(chat);
                        }
                    }
                }
                else
                {
                    {
                        Remove(chat);
                    }

                    if (chat.Id == _viewModel._selectedItem)
                    {
                        _viewModel.Delegate?.SetSelectedItem(chat);
                    }
                    if (_viewModel.SelectedItems.Contains(chat))
                    {
                        _viewModel.SelectedItems.Remove(chat);
                        _viewModel.Delegate?.SetSelectedItems(_viewModel._selectedItems);
                    }

                    if (!_hasMoreItems)
                    {
                        _ = LoadMoreItemsCoreAsync();
                    }
                }
            }

            private int NextIndexOf(Chat chat, long order)
            {
                var prev = -1;
                var next = 0;

                for (int i = 0; i < Count; i++)
                {
                    var item = this[i];
                    if (item.Id == chat.Id)
                    {
                        prev = i;
                        continue;
                    }

                    var itemOrder = item.GetOrder(_chatList);

                    if (order > itemOrder || order == itemOrder && chat.Id >= item.Id)
                    {
                        return next == prev ? -1 : next;
                    }

                    next++;
                }

                return Count;
            }

            private Chat GetChat(long chatId)
            {
                //if (_viewModels.ContainsKey(chatId))
                //{
                //    return _viewModels[chatId];
                //}
                //else
                //{
                //    var chat = ProtoService.GetChat(chatId);
                //    var item = _viewModels[chatId] = new ChatViewModel(ProtoService, chat);

                //    return item;
                //}

                return _protoService.GetChat(chatId);
            }

            #endregion
        }
    }

    public class SearchResult
    {
        public Chat Chat { get; set; }
        public User User { get; set; }

        public string Query { get; set; }

        public bool IsPublic { get; set; }

        public SearchResult(Chat chat, string query, bool pub)
        {
            Chat = chat;
            Query = query;
            IsPublic = pub;
        }

        public SearchResult(User user, string query, bool pub)
        {
            User = user;
            Query = query;
            IsPublic = pub;
        }
    }
}

namespace Telegram.Td.Api
{
    [Flags]
    public enum ChatListFilterFlags
    {
        IncludeContacts,
        IncludeNonContacts,
        IncludeGroups,
        IncludeChannels,
        IncludeBots,
        ExcludeMuted,
        ExcludeRead,
        ExcludeArchived
    }
}
