using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.Foundation;
using Windows.UI.Xaml.Data;

namespace Amugram.Collections
{
    public class SearchChatsCollection : ObservableCollection<KeyedList<string, object>>, ISupportIncrementalLoading
    {
        private readonly IProtoService _protoService;
        private readonly string _query;
        private readonly ChatList _chatList;
        private readonly SearchChatsType _type;
        private readonly IList<string> _inlineSwitchChatTypes;
        private readonly Func<Chat, bool> _chatPredicate;

        private readonly HashSet<long> _chats = new HashSet<long>();
        private readonly HashSet<long> _remoteChats = new HashSet<long>();
        private readonly List<long> _users = new List<long>();

        private IList<ISearchChatsFilter> _internal;
        private MvxObservableCollection<ISearchChatsFilter> _filters;
        private SearchMessagesChatType _messagesChatType;
        private int _messagesSearchVersion;
        private bool _dateRangesLoaded;

        private KeyedList<string, object> _local;
        private KeyedList<string, object> _remote;
        private KeyedList<string, object> _messages;

        public MvxObservableCollection<ISearchChatsFilter> Filters => _filters;

        public bool IsFiltered => _filters.Count > 0;
        public bool HasChatFilter => _internal?.Any(x => x is SearchChatsFilterChat) ?? false;

        public KeyedList<string, object> Local => _local;
        public KeyedList<string, object> Remote => _remote;
        public KeyedList<string, object> Messages => _messages;

        public SearchChatsCollection(IProtoService protoService, string query, IList<ISearchChatsFilter> filters/*, ChatList chatList = null*/, SearchChatsType type = SearchChatsType.All, SearchMessagesChatType messagesChatType = SearchMessagesChatType.All, IList<string> inlineSwitchChatTypes = null, Func<Chat, bool> chatPredicate = null)
        {
            _protoService = protoService;
            _query = query;
            //_chatList = chatList;
            _chatList = null;
            _type = type;
            _inlineSwitchChatTypes = inlineSwitchChatTypes;
            _chatPredicate = chatPredicate;
            _messagesChatType = messagesChatType;

            // Each search owns its filters while asynchronous phases are running.
            _internal = filters?.ToList();
            _filters = new MvxObservableCollection<ISearchChatsFilter>();

            _local = new KeyedList<string, object>(null as string);
            var hasSearch = !string.IsNullOrEmpty(query) || filters?.Count > 0;
            _remote = new KeyedList<string, object>(string.IsNullOrEmpty(query) ? null : Strings.Resources.GlobalSearch);
            _messages = new KeyedList<string, object>(hasSearch ? Strings.Resources.SearchMessages : null);

            Add(_local);
            Add(_remote);
            Add(_messages);
        }

        public string Query => _query;

        private bool IsAllowedInlineSwitchChat(Chat chat)
        {
            if (_inlineSwitchChatTypes == null || _inlineSwitchChatTypes.Count == 0) return true;
            if (chat == null) return false;

            if (chat.Type is ChatTypePrivate peer)
            {
                if (peer.UserId == _protoService.Options.MyId) return false;
                var user = _protoService.GetUser(peer.UserId);
                if (user?.Type is UserTypeBot) return _inlineSwitchChatTypes.Contains("bots");
                if (user?.Type is UserTypeRegular) return _inlineSwitchChatTypes.Contains("users");
                return false;
            }
            if (chat.Type is ChatTypeBasicGroup) return _inlineSwitchChatTypes.Contains("groups");
            if (chat.Type is ChatTypeSupergroup supergroup)
                return _inlineSwitchChatTypes.Contains(supergroup.IsChannel ? "channels" : "groups");
            return false;
        }

        private bool IsAllowedInlineSwitchUser(User user)
        {
            if (_inlineSwitchChatTypes == null || _inlineSwitchChatTypes.Count == 0) return true;
            if (user.Id == _protoService.Options.MyId) return false;
            if (user.Type is UserTypeBot) return _inlineSwitchChatTypes.Contains("bots");
            return _inlineSwitchChatTypes.Contains("users");
        }

        public async Task ReloadMessagesAsync(SearchMessagesChatType chatType)
        {
            _messagesChatType = chatType;
            _messagesSearchVersion++;
            _messages.Clear();
            await LoadMoreItemsAsync(4);
        }

        public void RemoveRecentChat(long chatId)
        {
            if (!string.IsNullOrEmpty(_query)) return;
            foreach (var result in _local.OfType<SearchResult>().Where(x => x.Chat?.Id == chatId).ToList())
                _local.Remove(result);
            _chats.Remove(chatId);
        }

        public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint phase)
        {
            return AsyncInfo.Run(async token =>
            {
                try
                {
                // If the query string is empty we want to load recent chats only
                var empty = string.IsNullOrEmpty(_query);
                if (empty && phase > 0 && (_internal == null || _internal.IsEmpty()))
                {
                    _filters.ReplaceWith(new[]
                    {
                        new SearchChatsFilterContent(new SearchMessagesFilterPhotoAndVideo()),
                        new SearchChatsFilterContent(new SearchMessagesFilterAnimation()),
                        new SearchChatsFilterContent(new SearchMessagesFilterVideoNote()),
                        new SearchChatsFilterContent(new SearchMessagesFilterVoiceAndVideoNote()),
                        new SearchChatsFilterContent(new SearchMessagesFilterDocument()),
                        new SearchChatsFilterContent(new SearchMessagesFilterUrl()),
                        new SearchChatsFilterContent(new SearchMessagesFilterAudio()),
                        new SearchChatsFilterContent(new SearchMessagesFilterVoiceNote())
                    });

                    return new LoadMoreItemsResult();
                }

                bool IsFiltered(Chat chat)
                {
                    if (!IsAllowedInlineSwitchChat(chat)) return true;
                    if (_chatPredicate != null && !_chatPredicate(chat)) return true;
                    if (_type == SearchChatsType.Post && !_protoService.CanPostMessages(chat))
                    {
                        return true;
                    }
                    else if (_type == SearchChatsType.BasicAndSupergroups)
                    {
                        if (chat.Type is ChatTypeBasicGroup basic)
                            return _protoService.GetBasicGroup(basic.BasicGroupId)?.CanInviteUsers() != true;
                        if (chat.Type is ChatTypeSupergroup super)
                            return _protoService.GetSupergroup(super.SupergroupId)?.CanInviteUsers() != true;
                        return true;
                    }
                    else if (_type == SearchChatsType.PrivateAndGroups)
                    {
                        return !(chat.Type is ChatTypePrivate || chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup supergroup && !supergroup.IsChannel);
                    }
                    else if (_type == SearchChatsType.Private)
                    {
                        return !(chat.Type is ChatTypePrivate);
                    }
                    else if (_type == SearchChatsType.GroupParticipants)
                    {
                        if (!(chat.Type is ChatTypePrivate privateChat) ||
                            privateChat.UserId == _protoService.Options.MyId ||
                            privateChat.UserId == 777000)
                        {
                            return true;
                        }

                        var user = _protoService.GetUser(privateChat.UserId);
                        return !(user?.Type is UserTypeRegular) || user.IsSupport;
                    }

                    return false;
                }

                var hasRanges = _internal?.Any(x => x is SearchChatsFilterDateRange) ?? false;
                var hasContent = _internal?.Any(x => x is SearchChatsFilterContent) ?? false;
                var hasChat = _internal?.Any(x => x is SearchChatsFilterChat) ?? false;

                if (phase == 0 && (!hasChat || (hasContent && !hasChat && !empty)))
                {
                    if (_type != SearchChatsType.BasicAndSupergroups &&
                        _type != SearchChatsType.GroupParticipants &&
                        _query.Length > 0 &&
                        Strings.Resources.SavedMessages.StartsWith(_query, StringComparison.OrdinalIgnoreCase))
                    {
                        var savedMessages = await _protoService.SendAsync(new CreatePrivateChat(_protoService.Options.MyId, false));
                        if (savedMessages is Chat chat && !IsFiltered(chat) && _chats.Add(chat.Id))
                        {
                            if (!hasContent)
                            {
                                _local.Add(new SearchResult(chat, _query, false));
                            }

                            _filters.Add(new SearchChatsFilterChat(_protoService, chat));
                        }
                    }

                    var response = await _protoService.SendAsync(new SearchChats(_query, null, 100));
                    if (response is Chats chats)
                    {
                        foreach (var id in chats.ChatIds)
                        {
                            var chat = _protoService.GetChat(id);
                            if (chat != null)
                            {
                                if (IsFiltered(chat))
                                {
                                    continue;
                                }

                                if (chat.Type is ChatTypePrivate privata)
                                {
                                    if (_users.Contains(privata.UserId))
                                    {
                                        continue;
                                    }

                                    _users.Add(privata.UserId);
                                }

                                if (!_chats.Add(id))
                                {
                                    continue;
                                }

                                if (!hasContent)
                                {
                                    _local.Add(new SearchResult(chat, _query, false));
                                }

                                _filters.Add(new SearchChatsFilterChat(_protoService, chat));
                            }
                        }
                    }
                }
                else if (phase == 1 && !hasChat && !hasContent && _type != SearchChatsType.BasicAndSupergroups)
                {
                    var response = await _protoService.SendAsync(new SearchContacts(_query, 100));
                    if (response is Users users)
                    {
                        foreach (var id in users.UserIds)
                        {
                            if (_users.Contains(id))
                            {
                                continue;
                            }

                            var user = _protoService.GetUser(id);
                            if (user != null)
                            {
                                if (!IsAllowedInlineSwitchUser(user))
                                {
                                    continue;
                                }

                                if (_type == SearchChatsType.GroupParticipants &&
                                    (id == _protoService.Options.MyId ||
                                     id == 777000 ||
                                     !(user.Type is UserTypeRegular) ||
                                     user.IsSupport))
                                {
                                    continue;
                                }

                                _users.Add(id);
                                _local.Add(new SearchResult(user, _query, false));
                            }
                        }
                    }
                }
                else if (phase == 2 && (!hasChat || (hasContent && !hasChat && !empty)))
                {
                    var response = await _protoService.SendAsync(new SearchChatsOnServer(_query, null, 100));
                    if (response is Chats chats && _local != null)
                    {
                        foreach (var id in chats.ChatIds)
                        {
                            var chat = _protoService.GetChat(id);
                            if (chat != null)
                            {
                                if (IsFiltered(chat))
                                {
                                    continue;
                                }

                                if (!_chats.Add(id))
                                {
                                    continue;
                                }

                                if (chat.Type is ChatTypePrivate privata && _users.Contains(privata.UserId))
                                {
                                    continue;
                                }


                                if (!hasContent)
                                {
                                    _local.Add(new SearchResult(chat, _query, false));
                                }

                                _filters.Add(new SearchChatsFilterChat(_protoService, chat));
                            }
                        }
                    }
                }
                else if (phase == 3 &&
                    !hasChat &&
                    !hasContent &&
                    _type != SearchChatsType.GroupParticipants)
                {
                    var response = await _protoService.SendAsync(new SearchPublicChats(_query, null));
                    if (response is Chats chats)
                    {
                        foreach (var id in chats.ChatIds)
                        {
                            var chat = _protoService.GetChat(id);
                            if (chat != null)
                            {
                                if (IsFiltered(chat))
                                {
                                    continue;
                                }

                                // Public search can overlap local/server results and
                                // repeated incremental requests. Keep one remote row
                                // per chat and do not duplicate any local result.
                                if (_chats.Contains(id) || !_remoteChats.Add(id))
                                {
                                    continue;
                                }

                                _remote.Add(new SearchResult(chat, _query, true));
                            }
                        }
                    }
                }
                else if (phase == 4)
                {
                    hasRanges = _dateRangesLoaded ? hasRanges : LoadDateRanges(_query);

                    if (!hasContent && !hasRanges && _filters.IsEmpty())
                    {
                        _filters.ReplaceWith(new[]
                        {
                            new SearchChatsFilterContent(new SearchMessagesFilterPhotoAndVideo()),
                            new SearchChatsFilterContent(new SearchMessagesFilterAnimation()),
                            new SearchChatsFilterContent(new SearchMessagesFilterVideoNote()),
                            new SearchChatsFilterContent(new SearchMessagesFilterVoiceAndVideoNote()),
                            new SearchChatsFilterContent(new SearchMessagesFilterDocument()),
                            new SearchChatsFilterContent(new SearchMessagesFilterUrl()),
                            new SearchChatsFilterContent(new SearchMessagesFilterAudio()),
                            new SearchChatsFilterContent(new SearchMessagesFilterVoiceNote())
                        });
                    }

                    var filters = _internal ?? new List<ISearchChatsFilter>();
                    var content = filters.FirstOrDefault(x => x is SearchChatsFilterContent) as SearchChatsFilterContent;
                    var range = filters.FirstOrDefault(x => x is SearchChatsFilterDateRange) as SearchChatsFilterDateRange;
                    var chat = filters.FirstOrDefault(x => x is SearchChatsFilterChat) as SearchChatsFilterChat;

                    var minDate = range?.StartDate ?? 0;
                    var maxDate = range?.EndDate ?? 0;

                    Function function;
                    SearchMessagesChatTypeFilter chatTypeFilter = null;
                    switch (_messagesChatType)
                    {
                        case SearchMessagesChatType.Private:
                            chatTypeFilter = new SearchMessagesChatTypeFilterPrivate();
                            break;
                        case SearchMessagesChatType.Group:
                            chatTypeFilter = new SearchMessagesChatTypeFilterGroup();
                            break;
                        case SearchMessagesChatType.Channel:
                            chatTypeFilter = new SearchMessagesChatTypeFilterChannel();
                            break;
                    }

                    var searchVersion = _messagesSearchVersion;
                    if (chat != null)
                    {
                        function = Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(chat.Id, _query, null, 0, 0, 100, content?.Filter, 0);
                    }
                    else
                    {
                        function = new SearchMessages(_chatList, _query, string.Empty, 100, content?.Filter, chatTypeFilter, minDate, maxDate);
                    }

                    var response = await _protoService.SendAsync(function);
                    if (searchVersion != _messagesSearchVersion)
                    {
                        return new LoadMoreItemsResult();
                    }

                    IEnumerable<Message> messages = null;
                    if (response is FoundMessages foundMessages)
                    {
                        messages = foundMessages.Messages;
                    }
                    else if (response is Messages legacyMessages)
                    {
                        messages = legacyMessages.MessagesValue;
                    }

                    if (messages != null)
                    {
                        foreach (var message in messages)
                        {
                            _messages.Add(message);
                        }
                    }
                }

                    return new LoadMoreItemsResult();
                }
                catch
                {
                    return new LoadMoreItemsResult();
                }
            });
        }

        private bool LoadDateRanges(String str)
        {
            if (_dateRangesLoaded)
            {
                return _internal?.Any(x => x is SearchChatsFilterDateRange) ?? false;
            }

            _dateRangesLoaded = true;
            if (_internal?.Any(x => x is SearchChatsFilterDateRange) == true)
            {
                return true;
            }

            var ranges = DateTimeParser.Parse(str);

            foreach (var range in ranges)
            {
                _filters.Add(new SearchChatsFilterDateRange(range));
            }

            return ranges.Count > 0;
        }

        public bool HasMoreItems => false;
    }

    public enum SearchMessagesChatType
    {
        All,
        Private,
        Group,
        Channel
    }

    public interface ISearchChatsFilter
    {
        string Text { get; }
        string Glyph { get; }
    }

    public class SearchChatsFilterContent : ISearchChatsFilter
    {
        private SearchMessagesFilter _filter;

        public SearchChatsFilterContent(SearchMessagesFilter filter)
        {
            _filter = filter;
        }

        public SearchMessagesFilter Filter => _filter;

        public string Text
        {
            get
            {
                switch (_filter)
                {
                    case SearchMessagesFilterPhotoAndVideo photoAndVideo:
                        return Strings.Resources.SharedMediaTab2;
                    case SearchMessagesFilterAnimation animation:
                        return Strings.Resources.SharedGIFsTab2;
                    case SearchMessagesFilterVideoNote videoNote:
                        return Strings.Resources.AccDescrVideoMessage;
                    case SearchMessagesFilterVoiceAndVideoNote voiceAndVideoNote:
                        return LocaleService.Current.GetString("SearchFilterVoiceAndVideoNotes");
                    case SearchMessagesFilterDocument document:
                        return Strings.Resources.SharedFilesTab2;
                    case SearchMessagesFilterUrl url:
                        return Strings.Resources.SharedLinksTab2;
                    case SearchMessagesFilterAudio audio:
                        return Strings.Resources.SharedMusicTab2;
                    case SearchMessagesFilterVoiceNote voiceNote:
                        return Strings.Resources.SharedVoiceTab2;
                    default:
                        return null;
                }
            }
        }

        public string Glyph
        {
            get
            {
                switch (_filter)
                {
                    case SearchMessagesFilterPhotoAndVideo photoAndVideo:
                        return Icons.Photo;
                    case SearchMessagesFilterAnimation animation:
                        return Icons.Animation;
                    case SearchMessagesFilterVideoNote videoNote:
                    case SearchMessagesFilterVoiceAndVideoNote voiceAndVideoNote:
                        return "\uE612";
                    case SearchMessagesFilterDocument document:
                        return Icons.Document;
                    case SearchMessagesFilterUrl url:
                        return Icons.Link;
                    case SearchMessagesFilterAudio audio:
                        return Icons.Music;
                    case SearchMessagesFilterVoiceNote voiceNote:
                        return Icons.Microphone;
                    default:
                        return null;
                }
            }
        }
    }

    public class SearchChatsFilterChat : ISearchChatsFilter
    {
        private readonly IProtoService _protoService;
        private readonly Chat _chat;

        public SearchChatsFilterChat(IProtoService protoService, Chat chat)
        {
            _protoService = protoService;
            _chat = chat;
        }

        public long Id => _chat.Id;

        public string Text => _protoService.GetTitle(_chat);

        public string Glyph
        {
            get
            {
                switch (_chat.Type)
                {
                    case ChatTypePrivate privata:
                        return Icons.Contact;
                    case ChatTypeBasicGroup basicGroup:
                        return Icons.BasicGroup;
                    case ChatTypeSupergroup supergroup:
                        return supergroup.IsChannel ? Icons.Channel : Icons.Group;
                    default:
                        return null;
                }
            }
        }
    }

    public class SearchChatsFilterDateRange : ISearchChatsFilter
    {
        private readonly DateRange _range;

        public SearchChatsFilterDateRange(DateRange range)
        {
            _range = range;
        }

        public int EndDate => _range.EndDate;
        public int StartDate => _range.StartDate;

        public string Text
        {
            get
            {
                var start = Utils.UnixTimestampToDateTime(_range.StartDate);
                var end = Utils.UnixTimestampToDateTime(_range.EndDate);

                if (start.DayOfYear == end.DayOfYear)
                {
                    return BindConvert.Current.DayMonthFullYear.Format(start);
                }
                else if (start.Month == end.Month)
                {
                    return BindConvert.Current.MonthAbbreviatedYear.Format(start);
                }

                return start.Year.ToString();
            }
        }

        public string Glyph => "\uE787";
    }

    public enum SearchChatsType
    {
        All,
        Post,
        Private,
        PrivateAndGroups,
        BasicAndSupergroups,
        GroupParticipants
    }
}
