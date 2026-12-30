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
using Amugram.Views.Popups;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Folders
{
    public class FolderViewModel : TLViewModelBase
    {
        private int _folderGeneration;

        public FolderViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            Include = new MvxObservableCollection<ChatFilterElement>();
            Exclude = new MvxObservableCollection<ChatFilterElement>();

            Include.CollectionChanged += OnCollectionChanged;
            Exclude.CollectionChanged += OnCollectionChanged;

            RemoveIncludeCommand = new RelayCommand<ChatFilterElement>(RemoveIncludeExecute);
            RemoveExcludeCommand = new RelayCommand<ChatFilterElement>(RemoveExcludeExecute);

            AddIncludeCommand = new RelayCommand(AddIncludeExecute);
            AddExcludeCommand = new RelayCommand(AddExcludeExecute);

            SendCommand = new RelayCommand(SendExecute, SendCanExecute);
        }

        private void OnCollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            SendCommand.RaiseCanExecuteChanged();
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            var generation = ++_folderGeneration;
            Id = null;
            Filter = null;
            InviteLinks.Clear();
            InviteLinksStatus = null;
            InviteLinksBusy = false;
            CanRetryInviteLinks = false;

            ChatFolder filter = null;

            if (parameter is int id)
            {
                var response = await ProtoService.SendAsync(new GetChatFolder(id));
                if (generation != _folderGeneration) return;
                if (response is ChatFolder result)
                {
                    Id = id;
                    Filter = result;
                    filter = result;
                }
                else
                {
                    // TODO
                }
            }
            else
            {
                Id = null;
                Filter = null;
                filter = new ChatFolder();
                filter.PinnedChatIds = new List<long>();
                filter.IncludedChatIds = new List<long>();
                filter.ExcludedChatIds = new List<long>();
            }

            if (filter == null)
            {
                return;
            }

            if (state != null && state.TryGet("included_chat_id", out long includedChatId))
            {
                filter.IncludedChatIds.Add(includedChatId);
            }

            _pinnedChatIds = filter.PinnedChatIds;

            _iconPicked = !string.IsNullOrEmpty(filter.Icon?.Name);

            Title = filter.Name?.Text?.Text ?? string.Empty;
            Icon = Icons.ParseFilter(filter);

            Include.Clear();
            Exclude.Clear();

            if (filter.IncludeContacts) Include.Add(new FilterFlag { Flag = ChatListFilterFlags.IncludeContacts });
            if (filter.IncludeNonContacts) Include.Add(new FilterFlag { Flag = ChatListFilterFlags.IncludeNonContacts });
            if (filter.IncludeGroups) Include.Add(new FilterFlag { Flag = ChatListFilterFlags.IncludeGroups });
            if (filter.IncludeChannels) Include.Add(new FilterFlag { Flag = ChatListFilterFlags.IncludeChannels });
            if (filter.IncludeBots) Include.Add(new FilterFlag { Flag = ChatListFilterFlags.IncludeBots });

            if (filter.ExcludeMuted) Exclude.Add(new FilterFlag { Flag = ChatListFilterFlags.ExcludeMuted });
            if (filter.ExcludeRead) Exclude.Add(new FilterFlag { Flag = ChatListFilterFlags.ExcludeRead });
            if (filter.ExcludeArchived) Exclude.Add(new FilterFlag { Flag = ChatListFilterFlags.ExcludeArchived });

            foreach (var chatId in filter.PinnedChatIds.Union(filter.IncludedChatIds))
            {
                var chat = CacheService.GetChat(chatId);
                if (chat == null)
                {
                    continue;
                }

                Include.Add(new FilterChat { Chat = chat });
            }

            foreach (var chatId in filter.ExcludedChatIds)
            {
                var chat = CacheService.GetChat(chatId);
                if (chat == null)
                {
                    continue;
                }

                Exclude.Add(new FilterChat { Chat = chat });
            }

            UpdateIcon();

            if (LoadInviteLinksOnNavigation && Id.HasValue)
            {
                await LoadInviteLinksAsync();
            }
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            ++_folderGeneration;
            return base.OnNavigatedFromAsync(pageState, suspending);
        }

        private int? _id;
        public int? Id
        {
            get => _id;
            private set
            {
                if (Set(ref _id, value)) RaisePropertyChanged(() => HasSavedFolder);
            }
        }

        public bool HasSavedFolder => Id.HasValue;

        // Folder invite actions adapted from Unigram v13.4, GPL-3.0.
        public ObservableCollection<ChatFolderInviteLink> InviteLinks { get; } = new ObservableCollection<ChatFolderInviteLink>();
        internal bool LoadInviteLinksOnNavigation { get; set; }
        public int FolderGeneration => _folderGeneration;

        private bool _inviteLinksBusy;
        public bool InviteLinksBusy
        {
            get => _inviteLinksBusy;
            private set
            {
                if (Set(ref _inviteLinksBusy, value)) SendCommand.RaiseCanExecuteChanged();
            }
        }

        private bool _canRetryInviteLinks;
        public bool CanRetryInviteLinks
        {
            get => _canRetryInviteLinks;
            private set => Set(ref _canRetryInviteLinks, value);
        }

        private string _inviteLinksStatus;
        public string InviteLinksStatus
        {
            get => _inviteLinksStatus;
            private set => Set(ref _inviteLinksStatus, value);
        }

        private static string FolderLinkText(string key) => LocaleService.Current.GetString("Additional.FolderInvite" + key);

        internal async Task LoadInviteLinksAsync()
        {
            if (!(Id is int id) || InviteLinksBusy) return;
            if (Filter?.IsShareable != true)
            {
                InviteLinksStatus = FolderLinkText("Empty");
                return;
            }

            await RunInviteLinkRequestAsync(new GetChatFolderInviteLinks(id), response =>
            {
                if (!(response is ChatFolderInviteLinks links)) return false;
                InviteLinks.Clear();
                foreach (var link in links.InviteLinks ?? Array.Empty<ChatFolderInviteLink>())
                {
                    if (!string.IsNullOrEmpty(link?.InviteLink)) InviteLinks.Add(link);
                }
                UpdateInviteLinksStatus();
                return true;
            }, true);
        }

        internal async Task<IReadOnlyList<Chat>> GetInviteCandidatesAsync()
        {
            if (!(Id is int id) || InviteLinksBusy) return null;
            if (Filter == null || Filter.IncludeContacts || Filter.IncludeNonContacts || Filter.IncludeGroups ||
                Filter.IncludeChannels || Filter.IncludeBots || Filter.ExcludeMuted || Filter.ExcludeRead ||
                Filter.ExcludeArchived || Filter.ExcludedChatIds?.Count > 0)
            {
                InviteLinksStatus = FolderLinkText("Rules");
                return null;
            }

            IReadOnlyList<Chat> candidates = null;
            await RunInviteLinkRequestAsync(new GetChatsForChatFolderInviteLink(id), response =>
            {
                if (!(response is Telegram.Td.Api.Chats eligible)) return false;
                // A basic group would be converted to a supergroup by this TDLib call's create counterpart.
                candidates = (eligible.ChatIds ?? Array.Empty<long>()).Distinct().Select(chatId => CacheService.GetChat(chatId))
                    .Where(chat => chat != null && !(chat.Type is ChatTypeBasicGroup)).ToList();
                if (candidates.Count == 0) InviteLinksStatus = FolderLinkText("NoEligibleChats");
                else UpdateInviteLinksStatus();
                return true;
            });
            return candidates;
        }

        internal async Task CreateInviteLinkAsync(string name, IList<long> chatIds)
        {
            if (!(Id is int id) || InviteLinksBusy || chatIds.Count == 0) return;
            await RunInviteLinkRequestAsync(new CreateChatFolderInviteLink(id, name, chatIds), response =>
            {
                if (!(response is ChatFolderInviteLink link) || string.IsNullOrEmpty(link.InviteLink)) return false;
                Filter.IsShareable = true;
                InviteLinks.Insert(0, link);
                UpdateInviteLinksStatus();
                return true;
            });
        }

        internal async Task DeleteInviteLinkAsync(ChatFolderInviteLink link)
        {
            if (!(Id is int id) || InviteLinksBusy || !InviteLinks.Contains(link)) return;
            await RunInviteLinkRequestAsync(new DeleteChatFolderInviteLink(id, link.InviteLink), response =>
            {
                if (!(response is Ok)) return false;
                InviteLinks.Remove(link);
                UpdateInviteLinksStatus();
                return true;
            });
        }

        internal async Task RenameInviteLinkAsync(ChatFolderInviteLink link, string name)
        {
            if (!(Id is int id) || InviteLinksBusy || !InviteLinks.Contains(link) || link.ChatIds == null || link.ChatIds.Count == 0) return;
            if (string.Equals(name, link.Name, StringComparison.Ordinal)) return;

            await RunInviteLinkRequestAsync(new EditChatFolderInviteLink(id, link.InviteLink, name, link.ChatIds), response =>
            {
                if (!(response is ChatFolderInviteLink updated)) return false;
                var index = InviteLinks.IndexOf(link);
                if (index >= 0) InviteLinks[index] = updated;
                UpdateInviteLinksStatus();
                return true;
            });
        }

        internal async Task UpdateInviteLinkChatsAsync(ChatFolderInviteLink link, IList<long> chatIds)
        {
            if (!(Id is int id) || InviteLinksBusy || !InviteLinks.Contains(link) || chatIds == null || chatIds.Count == 0) return;
            var selected = chatIds.Distinct().ToList();
            if (link.ChatIds != null && new HashSet<long>(link.ChatIds).SetEquals(selected)) return;

            await RunInviteLinkRequestAsync(new EditChatFolderInviteLink(id, link.InviteLink, link.Name ?? string.Empty, selected), response =>
            {
                if (!(response is ChatFolderInviteLink updated)) return false;
                var index = InviteLinks.IndexOf(link);
                if (index >= 0) InviteLinks[index] = updated;
                UpdateInviteLinksStatus();
                return true;
            });
        }

        private void UpdateInviteLinksStatus()
        {
            InviteLinksStatus = InviteLinks.Count == 0 ? FolderLinkText("Empty") : null;
        }

        private async Task RunInviteLinkRequestAsync(Function request, Func<BaseObject, bool> apply, bool canRetry = false)
        {
            var generation = _folderGeneration;
            InviteLinksBusy = true;
            CanRetryInviteLinks = false;
            InviteLinksStatus = Strings.Resources.Loading;
            try
            {
                var response = await ProtoService.SendAsync(request);
                if (generation != _folderGeneration || apply(response)) return;
                InviteLinksStatus = response is Error error && !string.IsNullOrWhiteSpace(error.Message)
                    ? error.Message : Strings.Resources.ErrorOccurred;
                CanRetryInviteLinks = canRetry;
            }
            catch (Exception)
            {
                if (generation != _folderGeneration) return;
                InviteLinksStatus = Strings.Resources.ErrorOccurred;
                CanRetryInviteLinks = canRetry;
            }
            finally
            {
                if (generation == _folderGeneration) InviteLinksBusy = false;
            }
        }

        private ChatFolder _filter;
        public ChatFolder Filter
        {
            get => _filter;
            set => Set(ref _filter, value);
        }

        private string _title = string.Empty;
        public string Title
        {
            get => _title;
            set
            {
                Set(ref _title, value);
                SendCommand.RaiseCanExecuteChanged();
            }
        }

        private bool _iconPicked;

        private ChatFilterIcon _icon;
        public ChatFilterIcon Icon
        {
            get => _icon;
            private set => Set(ref _icon, value);
        }

        public void SetIcon(ChatFilterIcon icon)
        {
            _iconPicked = true;
            Icon = icon;
        }

        private void UpdateIcon()
        {
            if (_iconPicked)
            {
                return;
            }

            Icon = Icons.ParseFilter(GetFilter());
        }

        private IList<long> _pinnedChatIds;

        public MvxObservableCollection<ChatFilterElement> Include { get; private set; }
        public MvxObservableCollection<ChatFilterElement> Exclude { get; private set; }



        public RelayCommand AddIncludeCommand { get; }
        private async void AddIncludeExecute()
        {
            await AddIncludeAsync();
            UpdateIcon();
        }

        public async Task AddIncludeAsync()
        {
            var result = await SharePopup.AddExecute(true, Include.ToList());
            if (result != null)
            {
                foreach (var item in result.OfType<FilterChat>())
                {
                    var already = Exclude.OfType<FilterChat>().FirstOrDefault(x => x.Chat.Id == item.Chat.Id);
                    if (already != null)
                    {
                        Exclude.Remove(already);
                    }
                }

                var flags = result.OfType<FilterFlag>().Cast<ChatFilterElement>();
                var chats = result.OfType<FilterChat>().OrderBy(x =>
                {
                    var index = _pinnedChatIds.IndexOf(x.Chat.Id);
                    if (index != -1)
                    {
                        return index;
                    }

                    return int.MaxValue;
                });

                Include.ReplaceWith(flags.Union(chats));
            }
        }

        public RelayCommand AddExcludeCommand { get; }
        private async void AddExcludeExecute()
        {
            await AddExcludeAsync();
            UpdateIcon();
        }

        public async Task AddExcludeAsync()
        {
            var result = await SharePopup.AddExecute(false, Exclude.ToList());
            if (result != null)
            {
                foreach (var item in result.OfType<FilterChat>())
                {
                    var already = Include.OfType<FilterChat>().FirstOrDefault(x => x.Chat.Id == item.Chat.Id);
                    if (already != null)
                    {
                        Include.Remove(already);
                    }
                }

                Exclude.ReplaceWith(result);
            }
        }

        public RelayCommand<ChatFilterElement> RemoveIncludeCommand { get; }
        private void RemoveIncludeExecute(ChatFilterElement chat)
        {
            Include.Remove(chat);
            UpdateIcon();
        }

        public RelayCommand<ChatFilterElement> RemoveExcludeCommand { get; }
        private void RemoveExcludeExecute(ChatFilterElement chat)
        {
            Exclude.Remove(chat);
            UpdateIcon();
        }

        public RelayCommand SendCommand { get; }
        private bool _savingFolder;
        private async void SendExecute()
        {
            if (_savingFolder || !SendCanExecute()) return;
            _savingFolder = true;
            try
            {
                var response = await SendAsync();
                if (response is ChatFolderInfo)
                    NavigationService.GoBack();
                else if (response is Error error)
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (System.Exception)
            {
                await MessagePopup.ShowAsync(Strings.Resources.UnknownError, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally
            {
                _savingFolder = false;
            }
        }

        public Task<BaseObject> SendAsync()
        {
            Function function;
            if (Id is int id)
            {
                function = new EditChatFolder(id, GetFilter());
            }
            else
            {
                function = new CreateChatFolder(GetFilter());
            }

            return ProtoService.SendAsync(function);
        }

        private bool SendCanExecute()
        {
            return !InviteLinksBusy && !string.IsNullOrEmpty(Title) && Include.Count > 0;
        }

        private ChatFolder GetFilter()
        {
            var filter = new ChatFolder();
            filter.IsShareable = Filter?.IsShareable == true;
            filter.Name = new ChatFolderName(new FormattedText(Title ?? string.Empty, new TextEntity[0]), false);
            filter.Icon = _iconPicked ? new ChatFolderIcon(Enum.GetName(typeof(ChatFilterIcon), Icon)) : null;
            filter.PinnedChatIds = new List<long>();
            filter.IncludedChatIds = new List<long>();
            filter.ExcludedChatIds = new List<long>();

            foreach (var item in Include)
            {
                if (item is FilterFlag flag)
                {
                    switch (flag.Flag)
                    {
                        case ChatListFilterFlags.IncludeContacts:
                            filter.IncludeContacts = true;
                            break;
                        case ChatListFilterFlags.IncludeNonContacts:
                            filter.IncludeNonContacts = true;
                            break;
                        case ChatListFilterFlags.IncludeGroups:
                            filter.IncludeGroups = true;
                            break;
                        case ChatListFilterFlags.IncludeChannels:
                            filter.IncludeChannels = true;
                            break;
                        case ChatListFilterFlags.IncludeBots:
                            filter.IncludeBots = true;
                            break;
                    }
                }
                else if (item is FilterChat chat)
                {
                    if (_pinnedChatIds.Contains(chat.Chat.Id))
                    {
                        filter.PinnedChatIds.Add(chat.Chat.Id);
                    }
                    else
                    {
                        filter.IncludedChatIds.Add(chat.Chat.Id);
                    }
                }
            }

            foreach (var item in Exclude)
            {
                if (item is FilterFlag flag)
                {
                    switch (flag.Flag)
                    {
                        case ChatListFilterFlags.ExcludeMuted:
                            filter.ExcludeMuted = true;
                            break;
                        case ChatListFilterFlags.ExcludeRead:
                            filter.ExcludeRead = true;
                            break;
                        case ChatListFilterFlags.ExcludeArchived:
                            filter.ExcludeArchived = true;
                            break;
                    }
                }
                else if (item is FilterChat chat)
                {
                    filter.ExcludedChatIds.Add(chat.Chat.Id);
                }
            }

            return filter;
        }
    }

    public class ChatFilterElement
    {
    }

    public class FilterFlag : ChatFilterElement
    {
        public ChatListFilterFlags Flag { get; set; }
    }

    public class FilterChat : ChatFilterElement
    {
        public Chat Chat { get; set; }
    }
}
