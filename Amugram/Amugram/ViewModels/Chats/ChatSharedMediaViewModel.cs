using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Gallery;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Gallery;
using Amugram.Views;
using Amugram.Views.Popups;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Chats
{
    public class ChatSharedMediaViewModel : TLViewModelBase, IMessageDelegate, IDelegable<IFileDelegate>, IHandle<UpdateFile>, IHandle<UpdateDeleteMessages>
    {
        public IFileDelegate Delegate { get; set; }

        private readonly IPlaybackService _playbackService;

        public ChatSharedMediaViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IPlaybackService playbackService)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _playbackService = playbackService;

            MessagesForwardCommand = new RelayCommand(MessagesForwardExecute, MessagesForwardCanExecute);
            MessagesDeleteCommand = new RelayCommand(MessagesDeleteExecute, MessagesDeleteCanExecute);
            MessageViewCommand = new RelayCommand<Message>(MessageViewExecute);
            MessageSaveCommand = new RelayCommand<Message>(MessageSaveExecute);
            MessageDeleteCommand = new RelayCommand<Message>(MessageDeleteExecute);
            MessageForwardCommand = new RelayCommand<Message>(MessageForwardExecute);
            MessageSelectCommand = new RelayCommand<Message>(MessageSelectExecute);
        }

        public IPlaybackService PlaybackService => _playbackService;

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            // This ViewModel handles both file progress and message deletion updates.
            // It was unsubscribed on navigation away but never subscribed on entry.
            Aggregator.Subscribe(this);

            // ProfileViewModel also passes its navigation context to child models.
            // A profile opened from a chat uses "current-chat:<id>".
            long chatId;
            if (parameter is long id)
            {
                chatId = id;
            }
            else if (parameter is string route && route.StartsWith("current-chat:", StringComparison.Ordinal)
                && long.TryParse(route.Substring("current-chat:".Length), NumberStyles.Integer, CultureInfo.InvariantCulture, out var routeId))
            {
                chatId = routeId;
            }
            else
            {
                Aggregator.Unsubscribe(this);
                Chat = null;
                return Task.CompletedTask;
            }

            if (state != null && state.TryGet("selectedIndex", out int selectedIndex))
            {
                SelectedIndex = selectedIndex;
            }

            //Peer = (TLInputPeerBase)parameter;
            //With = Peer is TLInputPeerUser ? (ITLDialogWith)CacheService.GetUser(Peer.ToPeer().Id) : CacheService.GetChat(Peer.ToPeer().Id);

            Chat = ProtoService.GetChat(chatId);
            return Task.CompletedTask;
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            Aggregator.Unsubscribe(this);
            return Task.CompletedTask;
        }

        public void Handle(UpdateFile update)
        {
            BeginOnUIThread(() => Delegate?.UpdateFile(update.File));
        }

        public void Handle(UpdateDeleteMessages update)
        {
            if (update == null || update.FromCache || update.ChatId != _chat?.Id
                || update.MessageIds == null || update.MessageIds.Count == 0)
            {
                return;
            }

            var table = update.MessageIds.ToImmutableHashSet();
            if (table.Count == 0)
            {
                return;
            }

            var chatId = update.ChatId;
            BeginOnUIThread(() =>
            {
                // Do not apply a queued update after this ViewModel has moved to another chat.
                if (_chat?.Id != chatId)
                {
                    return;
                }

                UpdateDeleteMessages(Media, chatId, table);
                UpdateDeleteMessages(Files, chatId, table);
                UpdateDeleteMessages(Links, chatId, table);
                UpdateDeleteMessages(Music, chatId, table);
                UpdateDeleteMessages(Voice, chatId, table);
                UpdateDeleteMessages(Polls, chatId, table);
            });
        }

        private static void UpdateDeleteMessages(IList<Message> target, long chatId, ImmutableHashSet<long> table)
        {
            if (target == null || table == null || table.Count == 0)
            {
                return;
            }

            for (int i = 0; i < target.Count; i++)
            {
                var message = target[i];
                if (message != null && message.ChatId == chatId && table.Contains(message.Id))
                {
                    target.RemoveAt(i);
                    i--;
                }
            }
        }

        private Chat _chat;
        private int _hashtagSearchRequestId;
        private string _pollQuery;
        public Chat Chat
        {
            get { return _chat; }
            set
            {
                var changed = _chat?.Id != value?.Id;
                if (changed)
                {
                    // This model is reused by profile pages. Never keep a collection
                    // belonging to the previous chat when the profile changes.
                    Media = null;
                    Files = null;
                    Links = null;
                    Music = null;
                    Voice = null;
                    Polls = null;
                    _pollQuery = null;
                }

                Set(ref _chat, value);
                if (changed)
                {
                    RaisePropertyChanged(() => Media);
                    RaisePropertyChanged(() => Files);
                    RaisePropertyChanged(() => Links);
                    RaisePropertyChanged(() => Music);
                    RaisePropertyChanged(() => Voice);
                    RaisePropertyChanged(() => Polls);
                    if (value != null) Find(new SearchMessagesFilterPhotoAndVideo(), null);
                }
            }
        }

        private int _selectedIndex;
        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set { Set(ref _selectedIndex, value); }
        }

        public MediaCollection Media { get; private set; }
        public MediaCollection Files { get; private set; }
        public MediaCollection Links { get; private set; }
        public MediaCollection Music { get; private set; }
        public MediaCollection Voice { get; private set; }
        public MediaCollection Polls { get; private set; }

        private static async void StartMediaLoad(MediaCollection media)
        {
            // A grouped CollectionViewSource does not reliably request its first
            // page while its source is empty on Windows Mobile.
            if (media == null || media.IsLoading || media.Count != 0) return;
            try { await media.LoadMoreItemsAsync(50); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }
        public void Find(SearchMessagesFilter filter, string query)
        {
            var chat = Chat;
            if (chat == null) return;
            switch (filter)
            {
                case SearchMessagesFilterPhotoAndVideo photoAndVideo:
                    Media = new MediaCollection(ProtoService, chat.Id, photoAndVideo, query);
                    StartMediaLoad(Media);
                    RaisePropertyChanged(() => Media);
                    break;
                case SearchMessagesFilterDocument document:
                    Files = new MediaCollection(ProtoService, chat.Id, document, query);
                    StartMediaLoad(Files);
                    RaisePropertyChanged(() => Files);
                    break;
                case SearchMessagesFilterUrl url:
                    Links = new MediaCollection(ProtoService, chat.Id, url, query);
                    StartMediaLoad(Links);
                    RaisePropertyChanged(() => Links);
                    break;
                case SearchMessagesFilterAudio audio:
                    Music = new MediaCollection(ProtoService, chat.Id, audio, query);
                    StartMediaLoad(Music);
                    RaisePropertyChanged(() => Music);
                    break;
                case SearchMessagesFilterVoiceNote voiceNote:
                    Voice = new MediaCollection(ProtoService, chat.Id, voiceNote, query);
                    StartMediaLoad(Voice);
                    RaisePropertyChanged(() => Voice);
                    break;
                case SearchMessagesFilterPoll poll:
                    var pollQuery = query ?? string.Empty;
                    if (Polls == null || _pollQuery != pollQuery)
                    {
                        _pollQuery = pollQuery;
                        Polls = new MediaCollection(ProtoService, chat.Id, poll, pollQuery);
                        StartMediaLoad(Polls);
                        RaisePropertyChanged(() => Polls);
                    }
                    break;
            }
        }

        private ListViewSelectionMode _selectionMode = ListViewSelectionMode.None;
        public ListViewSelectionMode SelectionMode
        {
            get
            {
                return _selectionMode;
            }
            set
            {
                Set(ref _selectionMode, value);
            }
        }

        private List<Message> _selectedItems = new List<Message>();
        public List<Message> SelectedItems
        {
            get
            {
                return _selectedItems;
            }
            set
            {
                Set(ref _selectedItems, value);
                MessagesForwardCommand.RaiseCanExecuteChanged();
                MessagesDeleteCommand.RaiseCanExecuteChanged();
            }
        }

        #region View

        public RelayCommand<Message> MessageViewCommand { get; }
        private void MessageViewExecute(Message message)
        {
            var chat = _chat;
            if (chat == null || message == null || message.Id == 0 || message.ChatId != chat.Id)
            {
                return;
            }

            var thread = message.Content is MessagePoll ? message.GetMessageThreadIdCompat() : 0;
            NavigationService.NavigateToChat(chat, message: message.Id, thread: thread != 0 ? (long?)thread : null);
        }

        #endregion

        #region Save

        private bool _savingMedia;
        public RelayCommand<Message> MessageSaveCommand { get; }
        private async void MessageSaveExecute(Message message)
        {
            if (message == null || _savingMedia) return;
            _savingMedia = true;
            try
            {
                var result = message.GetFileAndName(true);
                var file = result.File;
                if (file?.Local?.IsDownloadingCompleted != true) return;

                var cached = await ProtoService.GetFileAsync(file);
                if (cached == null) return;

                var fileName = result.FileName;
                if (string.IsNullOrEmpty(fileName))
                    fileName = System.IO.Path.GetFileName(file.Local.Path);

                var clean = ProtoService.Execute(new CleanFileName(fileName));
                if (clean is Text text && !string.IsNullOrEmpty(text.TextValue))
                    fileName = text.TextValue;

                var extension = System.IO.Path.GetExtension(fileName);
                if (string.IsNullOrEmpty(extension)) extension = ".dat";

                var picker = new FileSavePicker();
                picker.FileTypeChoices.Add($"{extension.TrimStart('.').ToUpper()} File", new[] { extension });
                picker.SuggestedStartLocation = PickerLocationId.Downloads;
                picker.SuggestedFileName = fileName;

                var picked = await picker.PickSaveFileAsync();
                if (picked != null) await cached.CopyAndReplaceAsync(picked);
            }
            catch (Exception)
            {
                await MessagePopup.ShowAsync(Strings.Resources.UnknownError, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally { _savingMedia = false; }
        }
        #endregion

        #region Delete

        public RelayCommand<Message> MessageDeleteCommand { get; }
        private void MessageDeleteExecute(Message message)
        {
            if (message == null)
            {
                return;
            }

            var chat = ProtoService.GetChat(message.ChatId);
            if (chat == null)
            {
                return;
            }

            //if (message != null && message.Media is TLMessageMediaGroup groupMedia)
            //{
            //    ExpandSelection(new[] { message });
            //    MessagesDeleteExecute();
            //    return;
            //}

            MessagesDelete(chat, new[] { message });
        }

        private async void MessagesDelete(Chat chat, IList<Message> messages)
        {
            var first = messages.FirstOrDefault();
            if (first == null)
            {
                return;
            }

            var response = await ProtoService.SendAsync(new GetMessages(chat.Id, messages.Select(x => x.Id).ToArray()));
            if (response is Messages updated)
            {
                for (int i = 0; i < updated.MessagesValue.Count; i++)
                {
                    if (updated.MessagesValue[i] != null)
                    {
                        messages[i] = updated.MessagesValue[i];
                    }
                    else
                    {
                        messages.RemoveAt(i);
                        updated.MessagesValue.RemoveAt(i);

                        i--;
                    }
                }
            }
            
            var sameUser = messages.All(x => x.SenderId.IsEqual(first.SenderId));
            var dialog = new DeleteMessagesPopup(CacheService, messages.Where(x => x != null).ToArray());

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            SelectionMode = ListViewSelectionMode.None;

            if (dialog.DeleteAll && sameUser)
            {
                ProtoService.Send(new DeleteChatMessagesBySender(chat.Id, first.SenderId));
            }
            else
            {
                ProtoService.Send(new DeleteMessages(chat.Id, messages.Select(x => x.Id).ToList(), dialog.Revoke));
            }

            if (dialog.BanUser && sameUser)
            {
                ProtoService.Send(new SetChatMemberStatus(chat.Id, first.SenderId, new ChatMemberStatusBanned()));
            }

            if (dialog.ReportSpam && sameUser && chat.Type is ChatTypeSupergroup supertype)
            {
                ProtoService.Send(new ReportSupergroupSpam(supertype.SupergroupId, messages.Select(x => x.Id).ToList()));
            }
        }

        #endregion

        #region Forward

        public RelayCommand<Message> MessageForwardCommand { get; }
        private async void MessageForwardExecute(Message message)
        {
            SelectionMode = ListViewSelectionMode.None;
            await SharePopup.GetForCurrentView().ShowAsync(message);
        }

        #endregion

        #region Multiple Delete

        public RelayCommand MessagesDeleteCommand { get; }
        private void MessagesDeleteExecute()
        {
            var messages = new List<Message>(SelectedItems);

            var first = messages.FirstOrDefault();
            if (first == null)
            {
                return;
            }

            var chat = ProtoService.GetChat(first.ChatId);
            if (chat == null)
            {
                return;
            }

            MessagesDelete(chat, messages);
        }

        private bool MessagesDeleteCanExecute()
        {
            return SelectedItems.Count > 0 && SelectedItems.All(x => x.CanBeDeletedForAllUsersCompat() || x.CanBeDeletedOnlyForSelfCompat());
        }

        #endregion

        #region Multiple Forward

        public RelayCommand MessagesForwardCommand { get; }
        private async void MessagesForwardExecute()
        {
            var messages = SelectedItems.Where(x => x.CanBeForwardedCompat()).OrderBy(x => x.Id).ToList();
            if (messages.Count > 0)
            {
                SelectionMode = ListViewSelectionMode.None;
                await SharePopup.GetForCurrentView().ShowAsync(messages);
            }
        }

        private bool MessagesForwardCanExecute()
        {
            return SelectedItems.Count > 0 && SelectedItems.All(x => x.CanBeForwardedCompat());
        }

        #endregion

        #region Select

        public RelayCommand<Message> MessageSelectCommand { get; }
        private void MessageSelectExecute(Message message)
        {
            SelectionMode = ListViewSelectionMode.Multiple;

            SelectedItems = new List<Message> { message };
            RaisePropertyChanged("SelectedItems");
        }

        #endregion

        #region Unselect

        public RelayCommand MessagesUnselectCommand { get; }
        private void MessagesUnselectExecute()
        {
            SelectionMode = ListViewSelectionMode.None;
        }

        #endregion

        #region Delegate

        public bool CanBeDownloaded(MessageViewModel message)
        {
            var file = message?.Get()?.GetFile();
            return file != null && file.Local.CanBeDownloaded &&
                !file.Local.IsDownloadingActive && !file.Local.IsDownloadingCompleted;
        }

        public void DownloadFile(MessageViewModel message, Telegram.Td.Api.File file)
        {
            if (file != null && file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                ProtoService.DownloadFile(file.Id, 1);
            }
        }

        public void ReplyToMessage(MessageViewModel message)
        {
            // This page has no composer. Return to the message so the user can
            // reply in the normal chat UI instead of silently losing the action.
            OpenMessageInChat(message);
        }

        public void OpenReply(MessageViewModel message)
        {
            if (message == null || message.ReplyToMessageId == 0)
            {
                return;
            }

            var chatId = message.ReplyInChatId != 0 ? message.ReplyInChatId : message.ChatId;
            NavigationService.NavigateToChat(chatId, message.ReplyToMessageId);
        }

        public async void OpenFile(File file)
        {
            if (file?.Local?.IsDownloadingCompleted == true)
            {
                try
                {
                    var temp = await ProtoService.GetFileAsync(file);
                    if (temp != null)
                    {
                        await Windows.System.Launcher.LaunchFileAsync(temp);
                    }
                }
                catch { }
            }
        }

        public void OpenWebPage(LinkPreview LinkPreview)
        {
            if (LinkPreview == null || string.IsNullOrWhiteSpace(LinkPreview.Url))
            {
                return;
            }

            if (LinkPreview.InstantViewVersion != 0)
            {
                NavigationService.NavigateToInstant(LinkPreview.Url);
                return;
            }

            OpenUrl(LinkPreview.Url, true);
        }

        public void OpenSticker(Sticker sticker)
        {
            if (sticker != null && sticker.SetId > 0)
            {
                _ = StickerSetPopup.GetForCurrentView().ShowAsync(sticker.SetId);
            }
        }

        public void OpenLocation(Location location, string title)
        {
            if (location == null || double.IsNaN(location.Latitude) || double.IsNaN(location.Longitude) ||
                Math.Abs(location.Latitude) > 90 || Math.Abs(location.Longitude) > 180)
            {
                return;
            }

            var fallback = new Uri(string.Format(CultureInfo.InvariantCulture,
                "https://www.google.com/maps/search/?api=1&query={0},{1}", location.Latitude, location.Longitude));
            var options = new Windows.System.LauncherOptions { FallbackUri = fallback };
            var mapUri = title == null
                ? new Uri(string.Format(CultureInfo.InvariantCulture, "bingmaps:?collection=point.{0}_{1}", location.Latitude, location.Longitude))
                : new Uri(string.Format(CultureInfo.InvariantCulture, "bingmaps:?collection=point.{0}_{1}_{2}", location.Latitude, location.Longitude, WebUtility.UrlEncode(title)));
            _ = Windows.System.Launcher.LaunchUriAsync(mapUri, options);
        }

        public void OpenLiveLocation(MessageViewModel message)
        {
            if (message != null)
            {
                NavigationService.Navigate(typeof(LiveLocationPage), message.ChatId);
            }
        }

        public void OpenInlineButton(MessageViewModel message, InlineKeyboardButton button)
        {
            if (button?.Type is InlineKeyboardButtonTypeUrl url)
            {
                OpenUrl(url.Url, true);
                return;
            }

            // Callback/login/web-app buttons need the active chat's reply
            // markup handler. Open the source message there instead of running
            // a partial or unconfirmed bot action from the media view.
            OpenMessageInChat(message);
        }

        public async void OpenMedia(MessageViewModel message, FrameworkElement target)
        {
            if (message == null)
            {
                return;
            }

            if (message.Content is MessageVideoNote || message.Content is MessageVoiceNote || message.Content is MessageAudio)
            {
                PlayMessage(message);
                return;
            }

            GalleryViewModelBase viewModel = null;
            var linkPreview = (message.Content as MessageText)?.LinkPreview;
            if (linkPreview != null && linkPreview.IsInstantGallery())
            {
                try
                {
                    viewModel = await InstantGalleryViewModel.CreateAsync(ProtoService, Aggregator, message, linkPreview);
                    if (viewModel.Items == null || viewModel.Items.Count == 0)
                    {
                        viewModel = null;
                    }
                }
                catch
                {
                    viewModel = null;
                }
            }

            var item = message.Get();
            if (viewModel == null && item != null &&
                (item.Content is MessagePhoto || item.Content is MessageVideo || item.Content is MessageAnimation) &&
                !item.IsSecret())
            {
                viewModel = new ChatGalleryViewModel(ProtoService, Aggregator, item.ChatId, 0, item);
            }
            else if (viewModel == null && item != null)
            {
                viewModel = new SingleGalleryViewModel(ProtoService, Aggregator, new GalleryMessage(ProtoService, item));
            }

            if (viewModel != null)
            {
                var gallery = GalleryView.GetForCurrentView();
                if (target == null)
                {
                    await gallery.ShowAsync(viewModel);
                }
                else
                {
                    await gallery.ShowAsync(viewModel, () => target);
                }
            }
        }

        public void PlayMessage(MessageViewModel message)
        {
            var item = message?.Get();
            if (item == null)
            {
                return;
            }

            var content = item.Content;
            if ((content is MessageVoiceNote voiceNote && !voiceNote.IsListened ||
                 content is MessageVideoNote videoNote && !videoNote.IsViewed) && !item.IsOutgoing)
            {
                ProtoService.Send(new OpenMessageContent(item.ChatId, item.Id));
            }

            if (content is MessageAudio || content is MessageVoiceNote || content is MessageVideoNote ||
                content is MessageText text && text.LinkPreview?.GetAudio() != null)
            {
                PlaybackService.Enqueue(item);
            }
            else
            {
                OpenMessageInChat(message);
            }
        }

        public void OpenUsername(string username)
        {
            if (!string.IsNullOrWhiteSpace(username))
            {
                ResolveUsernameAsync(username.TrimStart('@'));
            }
        }

        public void OpenHashtag(string hashtag)
        {
            var requestId = System.Threading.Interlocked.Increment(ref _hashtagSearchRequestId);
            var chat = _chat;
            var navigation = NavigationService;
            if (chat == null || navigation == null || string.IsNullOrWhiteSpace(hashtag))
            {
                return;
            }

            var initialContent = navigation.Content;
            navigation.NavigateToChat(chat);
            SearchHashtagWhenReadyAsync(navigation, initialContent, chat.Id, hashtag, requestId);
        }

        public void OpenBankCardNumber(string number)
        {
            // Card-number details are not exposed by the shipped TDLib API.
            // Keep the source chat available so the user can act in context.
            OpenCurrentChat();
        }

        public void OpenUser(long userId)
        {
            if (userId > 0)
            {
                OpenUserAsync(userId);
            }
        }

        public void OpenChat(long chatId, bool profile = false)
        {
            var chat = ProtoService.GetChat(chatId);
            if (chat == null)
            {
                return;
            }

            if (profile)
            {
                NavigationService.Navigate(typeof(ProfilePage), chat.Id);
            }
            else
            {
                NavigationService.NavigateToChat(chat);
            }
        }

        public void OpenChat(long chatId, long messageId)
        {
            if (chatId != 0 && messageId != 0)
            {
                NavigationService.NavigateToChat(chatId, messageId);
            }
        }

        public void OpenViaBot(long viaBotUserId)
        {
            OpenUser(viaBotUserId);
        }

        public void OpenUrl(string url, bool untrust)
        {
            if (!MessageHelper.TryCreateUri(url, out Uri uri))
            {
                return;
            }

            if (MessageHelper.IsTelegramUrl(uri))
            {
                MessageHelper.OpenTelegramUrl(ProtoService, NavigationService, uri, Chat?.Id ?? 0L);
                return;
            }

            OpenExternalUrlAsync(uri, url, untrust);
        }

        public void SendBotCommand(string command)
        {
            OpenCurrentChat();
        }

        public void Call(MessageViewModel message, bool video)
        {
            // Calls are initiated from the chat/profile UI, not from shared
            // media. Return to the source message without starting a call.
            OpenMessageInChat(message);
        }

        public void VotePoll(MessageViewModel message, IList<PollOption> options)
        {
            MessageViewExecute(message?.Get());
        }

        public string GetAdminTitle(MessageViewModel message)
        {
            return string.IsNullOrWhiteSpace(message?.AuthorSignature) ? null : message.AuthorSignature;
        }

        public void OpenThread(MessageViewModel message)
        {
            if (message != null)
            {
                OpenThreadAsync(message);
            }
        }

        public void Call(MessageViewModel message)
        {
            OpenMessageInChat(message);
        }

        private void OpenMessageInChat(MessageViewModel message)
        {
            if (message != null)
            {
                NavigationService.NavigateToChat(message.ChatId, message.Id);
            }
            else
            {
                OpenCurrentChat();
            }
        }

        private void OpenCurrentChat()
        {
            var chat = _chat;
            if (chat != null)
            {
                NavigationService.NavigateToChat(chat);
            }
        }

        private async void SearchHashtagWhenReadyAsync(Amugram.Navigation.Services.INavigationService navigation, object initialContent, long chatId, string hashtag, int requestId)
        {
            // NavigateToChat may reuse a cached ChatPage or create one whose view model
            // still needs to finish loading the chat. Wait for the matching live dialog
            // before using its existing, current-chat-scoped search implementation.
            for (var attempt = 0; attempt < 200; attempt++)
            {
                if (requestId != System.Threading.Volatile.Read(ref _hashtagSearchRequestId))
                {
                    return;
                }

                if (navigation == null)
                {
                    return;
                }

                var content = navigation.Content;
                var page = content as ChatPage;
                var isTargetChat = page != null && navigation.CurrentPageType == typeof(ChatPage) &&
                    navigation.CurrentPageParam is long && (long)navigation.CurrentPageParam == chatId;

                if (isTargetChat)
                {
                    var dialog = page.ViewModel;
                    if (dialog != null && dialog.Chat != null && dialog.Chat.Id == chatId)
                    {
                        dialog.OpenHashtag(hashtag);
                        return;
                    }
                }
                else if (initialContent != null && !ReferenceEquals(content, initialContent))
                {
                    // The user left or closed the source route before the requested chat
                    // became active. Do not start a search in a different conversation.
                    return;
                }

                await Task.Delay(50);
            }
        }

        private async void ResolveUsernameAsync(string username)
        {
            var response = await ProtoService.SendAsync(new SearchPublicChat(username));
            if (response is Chat chat)
            {
                NavigateToResolvedChat(chat);
            }
            else
            {
                await MessagePopup.ShowAsync(Strings.Resources.NoUsernameFound, Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        private async void OpenUserAsync(long userId)
        {
            var response = await ProtoService.SendAsync(new CreatePrivateChat(userId, false));
            if (response is Chat chat)
            {
                NavigateToResolvedChat(chat);
            }
        }

        private void NavigateToResolvedChat(Chat chat)
        {
            if (chat?.Type is ChatTypePrivate privateChat && !(ProtoService.GetUser(privateChat.UserId)?.Type is UserTypeBot))
            {
                NavigationService.Navigate(typeof(ProfilePage), chat.Id);
            }
            else if (chat != null)
            {
                NavigationService.NavigateToChat(chat);
            }
        }

        private async void OpenExternalUrlAsync(Uri uri, string originalUrl, bool untrust)
        {
            if (untrust)
            {
                var confirm = await MessagePopup.ShowAsync(
                    string.Format(Strings.Resources.OpenUrlAlert, originalUrl),
                    Strings.Resources.AppName,
                    Strings.Resources.OK,
                    Strings.Resources.Cancel);
                if (confirm != ContentDialogResult.Primary)
                {
                    return;
                }
            }

            try
            {
                await Windows.System.Launcher.LaunchUriAsync(uri);
            }
            catch
            {
                // The system may not have a handler for this URI scheme.
            }
        }

        private async void OpenThreadAsync(MessageViewModel message)
        {
            var response = await ProtoService.SendAsync(new GetMessageThread(message.ChatId, message.Id));
            if (response is MessageThreadInfo)
            {
                NavigationService.NavigateToThread(message.ChatId, message.Id);
            }
        }

        #endregion
    }
}
