using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Amugram.ViewModels
{
    public class CallsViewModel : TLViewModelBase
    {
        private ItemsCollection _allCalls;
        private ItemsCollection _missedCalls;
        private ItemsCollection _items;
        private bool _showMissed;
        private readonly HashSet<TLCallGroup> _deletingCallGroups = new HashSet<TLCallGroup>();

        public CallsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Items = _allCalls = new ItemsCollection(protoService, false);

            CallDeleteCommand = new RelayCommand<TLCallGroup>(CallDeleteExecute);
        }

        public ItemsCollection Items
        {
            get => _items;
            private set => Set(ref _items, value);
        }

        public void SetMissedOnly(bool missedOnly)
        {
            _showMissed = missedOnly;
            if (missedOnly)
            {
                Items = _missedCalls ?? (_missedCalls = new ItemsCollection(ProtoService, true));
            }
            else
            {
                Items = _allCalls;
            }
        }

        public class ItemsCollection : IncrementalCollection<TLCallGroup>
        {
            private readonly IProtoService _protoService;
            private readonly bool _missedOnly;

            private string _nextOffset = string.Empty;
            private bool _hasMoreItems = true;
            private bool _loadFailed;
            private bool _loaded;

            public ItemsCollection(IProtoService protoService, bool missedOnly)
            {
                _protoService = protoService;
                _missedOnly = missedOnly;
            }

            public bool LoadFailed => _loadFailed;
            public bool IsInitialLoading => IsLoading && Count == 0 && !_loadFailed;
            public bool IsEmpty => _loaded && !_hasMoreItems && !_loadFailed && Count == 0;

            public void RemoveGroup(TLCallGroup group)
            {
                if (Remove(group)) RaisePropertyChanged(nameof(IsEmpty));
            }

            public async Task RetryAsync()
            {
                if (_loadFailed && !IsLoading) await LoadMoreItemsAsync(50);
            }

            public override async Task<IList<TLCallGroup>> LoadDataAsync()
            {
                if (IsLoading) return Array.Empty<TLCallGroup>();
                IsLoading = true;
                RaisePropertyChanged(nameof(IsInitialLoading));
                _loadFailed = false;
                RaisePropertyChanged(nameof(LoadFailed));
                RaisePropertyChanged(nameof(IsEmpty));
                try
                {
                    var page = await FetchPageAsync();
                    if (page != null)
                    {
                        _loaded = true;
                        return page;
                    }
                }
                catch (Exception ex)
                {
                    Logs.Logger.Warning(Logs.Target.API, ex.Message);
                }
                finally
                {
                    IsLoading = false;
                    RaisePropertyChanged(nameof(IsInitialLoading));
                }

                _loadFailed = true;
                RaisePropertyChanged(nameof(LoadFailed));
                return Array.Empty<TLCallGroup>();
            }

            private async Task<IList<TLCallGroup>> FetchPageAsync()
            {
                var response = await _protoService.SendAsync(new SearchCallMessages(_nextOffset, 50, _missedOnly));
                if (response is FoundMessages messages)
                {
                    List<TLCallGroup> groups = new List<TLCallGroup>();
                    List<Message> currentMessages = null;
                    Chat currentChat = null;
                    User currentPeer = null;
                    bool currentFailed = false;
                    DateTime? currentTime = null;

                    foreach (var message in messages.Messages)
                    {
                        var chat = _protoService.GetChat(message.ChatId)
                            ?? await _protoService.SendAsync(new GetChat(message.ChatId)) as Chat;
                        if (chat == null)
                        {
                            continue;
                        }

                        var call = message.Content as MessageCall;
                        if (call == null)
                        {
                            continue;
                        }

                        var peer = _protoService.GetUser(chat);
                        if (peer == null && chat.Type is ChatTypePrivate privateChat)
                            peer = await _protoService.SendAsync(new GetUser(privateChat.UserId)) as User;
                        if (peer == null)
                        {
                            continue;
                        }

                        var outgoing = message.IsOutgoing;
                        var missed = call.DiscardReason is CallDiscardReasonMissed || call.DiscardReason is CallDiscardReasonDeclined;
                        var failed = !outgoing && missed;
                        var time = BindConvert.Current.DateTime(message.Date);

                        if (currentPeer != null)
                        {
                            if (currentChat.Id == chat.Id && currentPeer.Id == peer.Id && currentFailed == failed && currentTime.Value.Date == time.Date)
                            {
                                currentMessages.Add(message);
                                continue;
                            }
                            else
                            {
                                groups.Add(new TLCallGroup(currentMessages, currentChat.Id, currentPeer, currentFailed));
                            }
                        }

                        currentChat = chat;
                        currentPeer = peer;
                        currentMessages = new List<Message> { message };
                        currentFailed = failed;
                        currentTime = time;
                    }

                    if (currentMessages?.Count > 0)
                    {
                        groups.Add(new TLCallGroup(currentMessages, currentChat.Id, currentPeer, currentFailed));
                    }

                    var next = messages.NextOffset ?? string.Empty;
                    _hasMoreItems = next.Length > 0 && next != _nextOffset;
                    _nextOffset = next;
                    return groups;
                }

                throw new InvalidOperationException("The call history request did not return messages.");
            }

            protected override void Merge(IList<TLCallGroup> result)
            {
                base.Merge(result);
                RaisePropertyChanged(nameof(IsInitialLoading));
                RaisePropertyChanged(nameof(IsEmpty));
            }

            protected override bool GetHasMoreItems()
            {
                return !_loadFailed && _hasMoreItems;
            }
        }

        #region Context menu

        public RelayCommand<TLCallGroup> CallDeleteCommand { get; }
        private async void CallDeleteExecute(TLCallGroup group)
        {
            if (group == null || !_deletingCallGroups.Add(group))
            {
                return;
            }

            try
            {
                var confirm = await MessagePopup.ShowAsync(Strings.Resources.ConfirmDeleteCallLog, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (confirm != ContentDialogResult.Primary)
                {
                    return;
                }

                var source = _allCalls != null && _allCalls.Contains(group)
                    ? _allCalls
                    : _missedCalls != null && _missedCalls.Contains(group) ? _missedCalls : null;
                var messageIds = group.Items.Select(x => x.Id).ToArray();
                if (source == null || messageIds.Length == 0 || group.Items.Any(x => x.ChatId != group.ChatId))
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new DeleteMessages(group.ChatId, messageIds, false));
                if (response is Ok)
                {
                    source.RemoveGroup(group);
                    if (source == _allCalls)
                    {
                        _missedCalls = null;
                    }
                    else
                    {
                        _allCalls = new ItemsCollection(ProtoService, false);
                    }
                    SetMissedOnly(_showMissed);
                }
                else if (response is Error error)
                {
                    Logs.Logger.Warning(Logs.Target.API, error.Message);
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
            catch (Exception ex)
            {
                Logs.Logger.Warning(Logs.Target.API, ex.Message);
                await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally
            {
                _deletingCallGroups.Remove(group);
            }
        }

        #endregion
    }

    public class TLCallGroup
    {
        public TLCallGroup(IEnumerable<Message> messages, long chatId, User peer, bool failed)
        {
            Items = new ObservableCollection<Message>(messages);
            ChatId = chatId;
            Peer = peer;
            IsFailed = failed;
        }

        public ObservableCollection<Message> Items { get; private set; }

        public User Peer { get; private set; }

        public long ChatId { get; private set; }

        public bool IsFailed { get; private set; }

        public override string ToString()
        {
            if (Items.Count > 1)
            {
                return string.Format("{0} ({1}) - {2}", Peer.GetFullName(), Items.Count, DisplayType);
            }

            return string.Format("{0} - {1}", Peer.GetFullName(), DisplayType);
        }

        private string _displayType;
        public string DisplayType
        {
            get
            {
                if (_displayType == null)
                    _displayType = GetDisplayType();

                return _displayType;
            }
        }

        public Message Message
        {
            get
            {
                return Items.FirstOrDefault();
            }
        }

        private enum TLCallDisplayType
        {
            Outgoing,
            Incoming,
            Cancelled,
            Missed
        }

        private string GetDisplayType()
        {
            if (IsFailed)
            {
                return Strings.Resources.CallMessageIncomingMissed;
            }

            var finalType = string.Empty;
            var types = new List<TLCallDisplayType>();
            foreach (var message in Items)
            {
                var call = message.Content as MessageCall;
                if (call == null)
                {
                    continue;
                }

                var outgoing = message.IsOutgoing;
                var missed = call.DiscardReason is CallDiscardReasonMissed || call.DiscardReason is CallDiscardReasonDeclined;

                var type = missed ? (outgoing ? TLCallDisplayType.Cancelled : TLCallDisplayType.Missed) : (outgoing ? TLCallDisplayType.Outgoing : TLCallDisplayType.Incoming);

                if (types.Contains(type)) { }
                else
                {
                    types.Add(type);
                }
            }

            if (types.Count > 1)
            {
                while (types.Contains(TLCallDisplayType.Cancelled))
                {
                    types.Remove(TLCallDisplayType.Cancelled);
                }
            }

            var typesArray = types.OrderBy(x => (int)x);
            foreach (var typeValue in typesArray)
            {
                var type = StringForDisplayType(typeValue);
                if (finalType.Length == 0)
                {
                    finalType = type;
                }
                else
                {
                    finalType += $", {type}";
                }
            }

            if (Items.Count == 1)
            {
                var message = Items[0];

                var call = message.Content as MessageCall;
                if (call == null)
                {
                    return string.Empty;
                }

                var missed = call.DiscardReason is CallDiscardReasonMissed || call.DiscardReason is CallDiscardReasonDeclined;

                var duration = missed || call.Duration < 1 ? null : Locale.FormatCallDuration(call.Duration);
                finalType = duration != null ? string.Format("{0} ({1})", finalType, duration) : finalType;
            }

            return finalType;
        }

        private string StringForDisplayType(TLCallDisplayType type)
        {
            switch (type)
            {
                case TLCallDisplayType.Outgoing:
                    return Strings.Resources.CallMessageOutgoing;
                case TLCallDisplayType.Incoming:
                    return Strings.Resources.CallMessageIncoming;
                case TLCallDisplayType.Cancelled:
                    return Strings.Resources.CallMessageOutgoingMissed;
                case TLCallDisplayType.Missed:
                    return Strings.Resources.CallMessageIncomingMissed;
                default:
                    return null;
            }
        }
    }
}
