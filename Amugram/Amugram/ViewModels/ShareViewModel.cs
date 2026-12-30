using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation;
using Amugram.Services;
using Amugram.Services.Factories;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels
{
    public class ShareViewModel : TLViewModelBase
    {
        private readonly IMessageFactory _messageFactory;

        public ShareViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IMessageFactory messageFactory)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _messageFactory = messageFactory;

            Items = new MvxObservableCollection<Chat>();
            SelectedItems = new MvxObservableCollection<Chat>();

            SendCommand = new RelayCommand(SendExecute, () => (IsChatSelection && AllowEmptySelection) || SelectedItems?.Count > 0);
        }

        private SearchChatsCollection _search;
        public SearchChatsCollection Search
        {
            get => _search;
            set => Set(ref _search, value);
        }

        private TopChatsCollection _topChats;
        public TopChatsCollection TopChats
        {
            get => _topChats;
            set => Set(ref _topChats, value);
        }

        public Func<Chat, bool> ChatPredicate { get; set; }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            //if (mode == NavigationMode.New)
            //{
            //    _dialogs = null;
            //}

            //var response = await ProtoService.SendAsync(new GetChats(new ChatListMain(), long.MaxValue, 0, int.MaxValue));
            var response = await ProtoService.GetChatListAsync(new ChatListMain(), 0, 200);
            if (response is Telegram.Td.Api.Chats chats)
            {
                var list = ProtoService.GetChats(chats.ChatIds);
                Items.Clear();

                if (_searchType == SearchChatsType.Post || _searchType == SearchChatsType.All)
                {
                    var myId = CacheService.Options.MyId;
                    var self = list.FirstOrDefault(x => x.Type is ChatTypePrivate privata && privata.UserId == myId);
                    if (self == null)
                    {
                        self = await ProtoService.SendAsync(new CreatePrivateChat(myId, false)) as Chat;
                    }

                    if (self != null)
                    {
                        list.Remove(self);
                        list.Insert(0, self);
                    }
                }

                foreach (var chat in list)
                {
                    if (!IsAllowedInlineSwitchChat(chat)) continue;
                    if (ChatPredicate != null && !ChatPredicate(chat)) continue;
                    if (_searchType == SearchChatsType.BasicAndSupergroups)
                    {
                        if (chat.Type is ChatTypeBasicGroup basic)
                        {
                            var basicGroup = ProtoService.GetBasicGroup(basic.BasicGroupId);
                            if (basicGroup == null)
                            {
                                continue;
                            }

                            if (basicGroup.CanInviteUsers())
                            {
                                Items.Add(chat);
                            }
                        }
                        else if (chat.Type is ChatTypeSupergroup super)
                        {
                            var supergroup = ProtoService.GetSupergroup(super.SupergroupId);
                            if (supergroup == null)
                            {
                                continue;
                            }

                            if (supergroup.CanInviteUsers())
                            {
                                Items.Add(chat);
                            }
                        }
                    }
                    else if (_searchType == SearchChatsType.PrivateAndGroups)
                    {
                        if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup supergroup && !supergroup.IsChannel)
                        {
                            Items.Add(chat);
                        }
                    }
                    else if (_searchType == SearchChatsType.Private)
                    {
                        if (chat.Type is ChatTypePrivate)
                        {
                            Items.Add(chat);
                        }
                    }
                    else if (_searchType == SearchChatsType.GroupParticipants)
                    {
                        if (IsGroupParticipantChat(chat))
                        {
                            Items.Add(chat);
                        }
                    }
                    else if (_searchType == SearchChatsType.Post)
                    {
                        if (CacheService.CanPostMessages(chat))
                        {
                            Items.Add(chat);
                        }
                    }
                    else
                    {
                        Items.Add(chat);
                    }
                }

                var pre = PreSelectedItems;
                if (pre == null)
                {
                    return;
                }

                var items = Items;
                var selectedItems = SelectedItems;

                foreach (var id in pre)
                {
                    var chat = CacheService.GetChat(id);
                    if (chat == null)
                    {
                        chat = await ProtoService.SendAsync(new GetChat(id)) as Chat;
                    }

                    if (chat == null)
                    {
                        continue;
                    }

                    selectedItems.Add(chat);

                    var index = items.IndexOf(chat);
                    if (index > -1)
                    {
                        if (index > 0)
                        {
                            items.Remove(chat);
                            items.Insert(1, chat);
                        }
                    }
                    else if (items.Count > 0)
                    {
                        items.Insert(1, chat);
                    }
                }

                if (PreSelectedItems.Count > 0 && SelectionMode == ListViewSelectionMode.Multiple)
                {
                    RaisePropertyChanged(nameof(PreSelectedItems));
                }
            }
        }

        private bool IsGroupParticipantChat(Chat chat)
        {
            if (!(chat?.Type is ChatTypePrivate privateChat) ||
                privateChat.UserId == CacheService.Options.MyId ||
                privateChat.UserId == 777000)
            {
                return false;
            }

            var user = ProtoService.GetUser(privateChat.UserId);
            return user?.Type is UserTypeRegular && !user.IsSupport;
        }

        private MvxObservableCollection<Chat> _selectedItems = new MvxObservableCollection<Chat>();
        public MvxObservableCollection<Chat> SelectedItems
        {
            get => _selectedItems;
            set
            {
                Set(ref _selectedItems, value);
                SendCommand?.RaiseCanExecuteChanged();
            }
        }

        private bool _allowEmptySelection = false;
        public bool AllowEmptySelection
        {
            get => _allowEmptySelection;
            set
            {
                Set(ref _allowEmptySelection, value);
                SendCommand?.RaiseCanExecuteChanged();
            }
        }

        private string _title = Strings.Resources.ShareSendTo;
        public string Title
        {
            get => _title;
            set => Set(ref _title, value);
        }

        private string _comment;
        public string Comment
        {
            get
            {
                return _comment;
            }
            set
            {
                Set(ref _comment, value);
            }
        }

        private IList<Message> _messages;
        public IList<Message> Messages
        {
            get => _messages;
            set => Set(ref _messages, value);
        }

        private User _inviteBot;
        public User InviteBot
        {
            get => _inviteBot;
            set => Set(ref _inviteBot, value);
        }

        private string _inviteToken;
        public string InviteToken
        {
            get => _inviteToken;
            set => Set(ref _inviteToken, value);
        }

        private InputMessageContent _inputMedia;
        public InputMessageContent InputMedia
        {
            get => _inputMedia;
            set => Set(ref _inputMedia, value);
        }

        public bool IsWithMyScore { get; set; }

        public bool IsCopyLinkEnabled
        {
            get
            {
                return _shareLink != null && DataTransferManager.IsSupported();
            }
        }

        private bool _sendAsCopy;
        public bool SendAsCopy
        {
            get => _sendAsCopy;
            set => Set(ref _sendAsCopy, value);
        }

        private bool _removeCaptions;
        public bool RemoveCaptions
        {
            get => _removeCaptions;
            set => Set(ref _removeCaptions, value);
        }

        private Uri _shareLink;
        public Uri ShareLink
        {
            get => _shareLink;
            set
            {
                Set(ref _shareLink, value);
                RaisePropertyChanged(() => IsCopyLinkEnabled);
            }
        }

        private string _shareTitle;
        public string ShareTitle
        {
            get => _shareTitle;
            set => Set(ref _shareTitle, value);
        }

        private bool _isCommentEnabled;
        public bool IsCommentEnabled
        {
            get => _isCommentEnabled;
            set => Set(ref _isCommentEnabled, value);
        }

        private bool _isSendCopyEnabled;
        public bool IsSendAsCopyEnabled
        {
            get => _isSendCopyEnabled;
            set => Set(ref _isSendCopyEnabled, value);
        }

        private SearchChatsType _searchType;
        public SearchChatsType SearchType
        {
            get => _searchType;
            set => Set(ref _searchType, value);
        }

        private InlineKeyboardButtonTypeSwitchInline _switchInline;
        public InlineKeyboardButtonTypeSwitchInline SwitchInline
        {
            get => _switchInline;
            set => _switchInline = value;
        }

        private User _switchInlineBot;
        public User SwitchInlineBot
        {
            get => _switchInlineBot;
            set => _switchInlineBot = value;
        }

        private string _switchInlineQuery;
        public string SwitchInlineQuery
        {
            get => _switchInlineQuery;
            set => _switchInlineQuery = value;
        }

        private IList<string> _switchInlineChatTypes;
        public IList<string> SwitchInlineChatTypes
        {
            get => _switchInlineChatTypes;
            set => _switchInlineChatTypes = value;
        }

        public Func<bool> SwitchInlineNavigationGuard { get; set; }

        private bool IsAllowedInlineSwitchChat(Chat chat)
        {
            if (_switchInlineBot == null || _switchInlineChatTypes == null || _switchInlineChatTypes.Count == 0) return true;
            if (chat?.Type is ChatTypePrivate peer)
            {
                if (peer.UserId == CacheService.Options.MyId) return false;
                var user = CacheService.GetUser(peer.UserId);
                if (user?.Type is UserTypeBot) return _switchInlineChatTypes.Contains("bots");
                if (user?.Type is UserTypeRegular) return _switchInlineChatTypes.Contains("users");
                return false;
            }
            if (chat?.Type is ChatTypeBasicGroup) return _switchInlineChatTypes.Contains("groups");
            if (chat?.Type is ChatTypeSupergroup supergroup)
                return _switchInlineChatTypes.Contains(supergroup.IsChannel ? "channels" : "groups");
            return false;
        }

        private DataPackageView _package;
        public DataPackageView Package
        {
            get => _package;
            set => _package = value;
        }

        public string SendMessage { get; set; }
        public bool SendMessageUrl { get; set; }

        public bool IsChatSelection { get; set; }
        public IList<long> PreSelectedItems { get; set; }

        public void Clear()
        {
            AllowEmptySelection = false;
            Package = null;
            SwitchInline = null;
            SwitchInlineBot = null;
            SwitchInlineQuery = null;
            SwitchInlineChatTypes = null;
            SwitchInlineNavigationGuard = null;
            SendMessage = null;
            SendMessageUrl = false;
            Comment = null;
            ShareLink = null;
            ShareTitle = null;
            Messages = null;
            InviteBot = null;
            InputMedia = null;
            IsWithMyScore = false;
            PreSelectedItems = null;
        }



        public MvxObservableCollection<Chat> Items { get; private set; }



        public RelayCommand SendCommand { get; }
        private bool _sending;
        private async void SendExecute()
        {
            if (_sending) return;
            _sending = true;
            try { await SendCoreAsync(); }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Share send");
                await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally { _sending = false; }
        }

        private async Task SendCoreAsync()
        {
            var chats = SelectedItems.ToList();
            var messages = _messages?.ToArray();
            var sendCopy = _sendAsCopy || _removeCaptions;
            var removeCaptions = _removeCaptions;
            var withScore = IsWithMyScore;
            var comment = _comment;
            if (chats.Count == 0 || IsChatSelection)
            {
                return;
            }

            var destinations = new Dictionary<long, MessageTopic>();
            foreach (var chat in chats)
            {
                var choice = await Amugram.Views.Popups.ForwardTopicPicker.PickAsync(ProtoService, chat);
                if (choice.Canceled) return;
                destinations[chat.Id] = choice.Topic;
            }

            if (!string.IsNullOrEmpty(comment))
            {
                var formatted = GetFormattedText(comment);

                foreach (var chat in chats)
                {
                    var response = await ProtoService.SendAsync(new SendMessage(chat.Id, destinations[chat.Id], null, Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null), null, Amugram.Common.TdExtensions.CreateLegacyInputMessageText(formatted, false, false)));
                    if (response is Error error) throw new InvalidOperationException(error.Message);
                }
            }

            if (messages != null && messages.Length > 0)
            {
                foreach (var chat in chats)
                {
                    if (withScore)
                    {
                        var response = await ProtoService.SendAsync(new SendMessage(chat.Id, destinations[chat.Id], null, Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null), null, new InputMessageForwarded(messages[0].ChatId, messages[0].Id, true, false, 0, new MessageCopyOptions(false, false, null, false))));
                        if (response is Error error) throw new InvalidOperationException(error.Message);
                    }
                    else
                    {
                        await Forwarding.SendAsync(request => ProtoService.SendAsync(request), chat.Id, destinations[chat.Id], messages,
                            Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null), sendCopy, removeCaptions);
                    }
                }

                //NavigationService.GoBack();
            }
            else if (_inputMedia != null)
            {
                foreach (var chat in chats)
                {
                    var response = await ProtoService.SendAsync(new SendMessage(chat.Id, destinations[chat.Id], null, Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null), null, _inputMedia));
                }

                //NavigationService.GoBack();
            }
            else if (_shareLink != null)
            {
                var formatted = new FormattedText(_shareLink.AbsoluteUri, new TextEntity[0]);

                foreach (var chat in chats)
                {
                    var response = await ProtoService.SendAsync(new SendMessage(chat.Id, destinations[chat.Id], null, Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null), null, Amugram.Common.TdExtensions.CreateLegacyInputMessageText(formatted, false, false)));
                }

                //NavigationService.GoBack();
            }
            else if (_inviteBot != null)
            {
                var chat = chats.FirstOrDefault();
                if (chat == null)
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new GetChatMember(chat.Id, new MessageSenderUser(_inviteBot.Id)));
                if (response is ChatMember member && member.Status is ChatMemberStatusLeft)
                {
                    await ProtoService.SendAsync(new SetChatMemberStatus(chat.Id, new MessageSenderUser(_inviteBot.Id), new ChatMemberStatusMember()));
                }

                if (_inviteToken != null)
                {
                    response = await ProtoService.SendAsync(new SendBotStartMessage(_inviteBot.Id, chat.Id, _inviteToken));

                    var service = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId("Main" + ProtoService.SessionId);
                    if (service != null)
                    {
                        service.NavigateToChat(chat, accessToken: _inviteToken);
                    }
                }
            }
            else if ((_switchInline != null || _switchInlineQuery != null) && _switchInlineBot != null)
            {
                var chat = chats.FirstOrDefault();
                if (chat == null || !IsAllowedInlineSwitchChat(chat) ||
                    (SwitchInlineNavigationGuard != null && !SwitchInlineNavigationGuard()))
                {
                    return;
                }

                var state = new Dictionary<string, object>();
                state["switch_query"] = _switchInlineQuery ?? _switchInline.Query;
                state["switch_bot"] = _switchInlineBot.Id;

                //NavigationService.GoBack();

                var service = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId("Main" + ProtoService.SessionId);
                if (service != null)
                {
                    service.NavigateToChat(chat, state: state);
                }
            }
            else if (_package != null)
            {
                var chat = chats.FirstOrDefault();
                if (chat == null)
                {
                    return;
                }

                App.DataPackages[chat.Id] = _package;

                var service = WindowContext.GetForCurrentView().NavigationServices.GetByFrameId("Main" + ProtoService.SessionId);
                if (service != null)
                {
                    service.NavigateToChat(chat);
                }
            }

            //App.InMemoryState.ForwardMessages = new List<TLMessage>(messages);
            //NavigationService.GoBackAt(0);
        }

        private FormattedText GetFormattedText(string text)
        {
            if (text == null)
            {
                return new FormattedText();
            }

            text = text.Format();
            return Client.Execute(new ParseMarkdown(new FormattedText(text, new TextEntity[0]))) as FormattedText;
        }

        #region Search

        private ListViewSelectionMode _selectionMode = ListViewSelectionMode.Multiple;
        public ListViewSelectionMode SelectionMode
        {
            get => _selectionMode;
            set => Set(ref _selectionMode, value);
        }

        #endregion
    }
}
