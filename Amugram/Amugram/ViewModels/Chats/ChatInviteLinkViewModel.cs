using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Chats
{
    public class ChatInviteLinkViewModel : TLViewModelBase,
        IHandle<UpdateBasicGroupFullInfo>,
        IHandle<UpdateSupergroupFullInfo>
    {
        private readonly ChatInviteLinkRequestTracker _requestTracker = new ChatInviteLinkRequestTracker();
        private bool _isActive;
        private bool _isSubscribed;
        private bool _canManageInviteLinks;
        private bool _hasPublicUsername;
        private bool _confirmCreateWhenMissing;
        private string _inviteLink;
        private string _statusMessage;
        private string _errorMessage;

        // Invite-list pagination adapted from Unigram 2738a52 (Fela Ameghino, GPL-3.0).
        private const int AdditionalLinksPageSize = 24;
        private readonly HashSet<string> _seenAdditionalLinks = new HashSet<string>(StringComparer.Ordinal);
        private long _additionalLinksGeneration;
        private int _additionalLinksOffsetDate;
        private string _additionalLinksOffsetUrl = string.Empty;
        private bool _additionalLinksVisible;
        private bool _additionalLinksLoading;
        private bool _hasMoreAdditionalLinks;
        private bool _additionalLinksFailed;

        public ChatInviteLinkViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            CopyCommand = new RelayCommand(CopyExecute, CopyCanExecute);
            CreateCommand = new RelayCommand(CreateExecute, CreateCanExecute);
            RetryCommand = new RelayCommand(RetryExecute, RetryCanExecute);
            RevokeCommand = new RelayCommand(RevokeExecute, RevokeCanExecute);
            LoadMoreAdditionalLinksCommand = new RelayCommand(LoadMoreAdditionalLinks, () => CanLoadMoreAdditionalLinks);
        }

        protected Chat _chat;
        public Chat Chat
        {
            get { return _chat; }
            private set { Set(ref _chat, value); }
        }

        public string InviteLink
        {
            get { return _inviteLink; }
            private set
            {
                if (Set(ref _inviteLink, value))
                {
                    RaisePropertyChanged(nameof(HasInviteLink));
                    RaiseCommandStates();
                }
            }
        }

        public bool HasInviteLink => !string.IsNullOrWhiteSpace(_inviteLink);

        public bool CanManageInviteLinks
        {
            get { return _canManageInviteLinks; }
            private set
            {
                if (Set(ref _canManageInviteLinks, value))
                {
                    RaisePropertyChanged(nameof(CanCreateInviteLink));
                    RaisePropertyChanged(nameof(CanRevokeInviteLink));
                    RaiseCommandStates();
                }
            }
        }

        public bool CanCreateInviteLink => _isActive && _canManageInviteLinks && !_hasPublicUsername &&
            !IsLoading && _requestTracker.Status == ChatInviteLinkRequestStatus.Empty && !HasInviteLink;

        public bool CanRevokeInviteLink => _isActive && _canManageInviteLinks && !_hasPublicUsername &&
            !IsLoading && _requestTracker.Status == ChatInviteLinkRequestStatus.Ready && HasInviteLink;

        public bool CanRetryPrimaryInviteLink => _requestTracker.Status == ChatInviteLinkRequestStatus.Error && RetryCanExecute();

        internal ChatInviteLinkRequestStatus Status => _requestTracker.Status;

        public string StatusMessage
        {
            get { return _statusMessage; }
            private set { Set(ref _statusMessage, value); }
        }

        public string ErrorMessage
        {
            get { return _errorMessage; }
            private set { Set(ref _errorMessage, value); }
        }

        public RelayCommand CopyCommand { get; }
        public RelayCommand CreateCommand { get; }
        public RelayCommand RetryCommand { get; }
        public RelayCommand RevokeCommand { get; }
        public RelayCommand LoadMoreAdditionalLinksCommand { get; }

        public ObservableCollection<AdditionalChatInviteLink> AdditionalLinks { get; } = new ObservableCollection<AdditionalChatInviteLink>();
        public bool AdditionalLinksVisible => _additionalLinksVisible;
        public bool CanLoadMoreAdditionalLinks => _additionalLinksVisible && _hasMoreAdditionalLinks && !_additionalLinksLoading;
        public string AdditionalLinksAction => _additionalLinksFailed ? Strings.Resources.Retry : LocaleService.Current.GetString("Additional.ChatInviteListLoadMore");
        public string AdditionalLinksStatus
        {
            get
            {
                if (!_additionalLinksVisible) return null;
                if (_additionalLinksLoading) return Strings.Resources.Loading;
                if (_additionalLinksFailed) return LocaleService.Current.GetString("Additional.ChatInviteListLoadFailed");
                return AdditionalLinks.Count == 0 ? LocaleService.Current.GetString("Additional.ChatInviteListEmpty") : null;
            }
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            if (!(parameter is long chatId) || chatId == 0)
            {
                ResetForInvalidRoute();
                return Task.CompletedTask;
            }

            Chat = ProtoService.GetChat(chatId);
            if (Chat == null)
            {
                ResetForInvalidRoute();
                return Task.CompletedTask;
            }

            _isActive = true;
            _confirmCreateWhenMissing = ChatInviteLinkRoutePolicy.ShouldPromptCreate(state);
            _hasPublicUsername = HasPublicUsername(Chat);
            CanManageInviteLinks = HasInviteLinkPermission(Chat);
            InviteLink = GetCachedInviteLink(Chat);
            ErrorMessage = null;

            if (!CanManageInviteLinks || _hasPublicUsername)
            {
                ApplyDeniedState();
                return Task.CompletedTask;
            }

            if (!_isSubscribed)
            {
                Aggregator.Subscribe(this);
                _isSubscribed = true;
            }

            var generation = BeginRequest(Strings.Resources.Loading);
            LoadFullInfoAsync(Chat, generation);
            ResetAdditionalLinks(true);
            LoadMoreAdditionalLinks();
            return Task.CompletedTask;
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            _isActive = false;
            _confirmCreateWhenMissing = false;
            _requestTracker.Deactivate();
            ResetAdditionalLinks(false);
            IsLoading = false;
            StatusMessage = null;
            ErrorMessage = null;
            RaisePropertyChanged(nameof(Status));
            RaisePropertyChanged(nameof(CanCreateInviteLink));
            RaisePropertyChanged(nameof(CanRevokeInviteLink));
            if (_isSubscribed)
            {
                Aggregator.Unsubscribe(this);
                _isSubscribed = false;
            }
            RaiseCommandStates();
            return Task.CompletedTask;
        }

        private void ResetAdditionalLinks(bool visible)
        {
            _additionalLinksGeneration++;
            _additionalLinksOffsetDate = 0;
            _additionalLinksOffsetUrl = string.Empty;
            _additionalLinksVisible = visible;
            _additionalLinksLoading = false;
            _additionalLinksFailed = false;
            _hasMoreAdditionalLinks = visible;
            _seenAdditionalLinks.Clear();
            AdditionalLinks.Clear();
            RaisePropertyChanged(nameof(AdditionalLinksVisible));
            RaiseAdditionalLinksState();
        }

        private async void LoadMoreAdditionalLinks()
        {
            var chat = _chat;
            if (!CanLoadMoreAdditionalLinks || chat == null) return;
            if (!HasInviteLinkPermission(chat) || HasPublicUsername(chat))
            {
                ResetAdditionalLinks(false);
                return;
            }

            var generation = _additionalLinksGeneration;
            var offsetDate = _additionalLinksOffsetDate;
            var offsetUrl = _additionalLinksOffsetUrl;
            _additionalLinksLoading = true;
            _additionalLinksFailed = false;
            RaiseAdditionalLinksState();

            try
            {
                var creatorId = ProtoService.Options.MyId;
                var response = creatorId == 0 ? null : await ProtoService.SendAsync(new GetChatInviteLinks(
                    chat.Id, creatorId, false, offsetDate, offsetUrl, AdditionalLinksPageSize));
                if (generation != _additionalLinksGeneration) return;
                if (!HasInviteLinkPermission(chat) || HasPublicUsername(chat))
                {
                    ResetAdditionalLinks(false);
                    return;
                }

                if (!(response is ChatInviteLinks page) || page.InviteLinks == null)
                {
                    _additionalLinksFailed = true;
                    return;
                }

                foreach (var link in page.InviteLinks)
                {
                    if (link == null || string.IsNullOrWhiteSpace(link.InviteLink) || !_seenAdditionalLinks.Add(link.InviteLink)) continue;

                    // Offset includes the primary link even though it has its own section.
                    _additionalLinksOffsetDate = link.Date;
                    _additionalLinksOffsetUrl = link.InviteLink;
                    if (!link.IsPrimary && !link.IsRevoked)
                    {
                        AdditionalLinks.Add(new AdditionalChatInviteLink(link));
                    }
                }

                _hasMoreAdditionalLinks = !string.Equals(offsetUrl, _additionalLinksOffsetUrl, StringComparison.Ordinal) &&
                    (page.InviteLinks.Count >= AdditionalLinksPageSize || _seenAdditionalLinks.Count < page.TotalCount);
            }
            catch
            {
                if (generation == _additionalLinksGeneration) _additionalLinksFailed = true;
            }
            finally
            {
                if (generation == _additionalLinksGeneration)
                {
                    _additionalLinksLoading = false;
                    RaiseAdditionalLinksState();
                }
            }
        }

        private void RaiseAdditionalLinksState()
        {
            RaisePropertyChanged(nameof(CanLoadMoreAdditionalLinks));
            RaisePropertyChanged(nameof(AdditionalLinksStatus));
            RaisePropertyChanged(nameof(AdditionalLinksAction));
            LoadMoreAdditionalLinksCommand.RaiseCanExecuteChanged();
        }

        public void Handle(UpdateBasicGroupFullInfo update)
        {
            var chat = _chat;
            if (!_isActive || chat == null || !(chat.Type is ChatTypeBasicGroup basic) || basic.BasicGroupId != update.BasicGroupId)
            {
                return;
            }

            var generation = _requestTracker.Generation;
            BeginOnUIThread(() => ApplyInviteLink(chat.Id, generation, update.BasicGroupFullInfo?.InviteLink?.InviteLink));
        }

        public void Handle(UpdateSupergroupFullInfo update)
        {
            var chat = _chat;
            if (!_isActive || chat == null || !(chat.Type is ChatTypeSupergroup super) || super.SupergroupId != update.SupergroupId)
            {
                return;
            }

            var generation = _requestTracker.Generation;
            BeginOnUIThread(() => ApplyInviteLink(chat.Id, generation, update.SupergroupFullInfo?.InviteLink?.InviteLink));
        }

        private async void LoadFullInfoAsync(Chat chat, long generation)
        {
            try
            {
                BaseObject result;
                if (chat.Type is ChatTypeBasicGroup basic)
                {
                    result = await ProtoService.SendAsync(new GetBasicGroupFullInfo(basic.BasicGroupId));
                    if (result is BasicGroupFullInfo fullInfo)
                    {
                        var inviteLink = fullInfo.InviteLink?.InviteLink;
                        BeginOnUIThread(() =>
                        {
                            if (ApplyInviteLink(chat.Id, generation, inviteLink) &&
                                string.IsNullOrWhiteSpace(inviteLink) && _confirmCreateWhenMissing)
                            {
                                _confirmCreateWhenMissing = false;
                                CreateExecute();
                            }
                        });
                    }
                    else if (result is Error error)
                    {
                        ApplyRequestError(chat.Id, generation, GetErrorMessage(error));
                    }
                    else
                    {
                        ApplyRequestError(chat.Id, generation, Strings.Resources.UnknownError);
                    }
                }
                else if (chat.Type is ChatTypeSupergroup super)
                {
                    result = await ProtoService.SendAsync(new GetSupergroupFullInfo(super.SupergroupId));
                    if (result is SupergroupFullInfo fullInfo)
                    {
                        var inviteLink = fullInfo.InviteLink?.InviteLink;
                        BeginOnUIThread(() =>
                        {
                            if (ApplyInviteLink(chat.Id, generation, inviteLink) &&
                                string.IsNullOrWhiteSpace(inviteLink) && _confirmCreateWhenMissing)
                            {
                                _confirmCreateWhenMissing = false;
                                CreateExecute();
                            }
                        });
                    }
                    else if (result is Error error)
                    {
                        ApplyRequestError(chat.Id, generation, GetErrorMessage(error));
                    }
                    else
                    {
                        ApplyRequestError(chat.Id, generation, Strings.Resources.UnknownError);
                    }
                }
                else
                {
                    ApplyRequestError(chat.Id, generation, Strings.Resources.AccessError);
                }
            }
            catch (Exception exception)
            {
                ApplyRequestError(chat.Id, generation, GetExceptionMessage(exception));
            }
        }

        private long BeginRequest(string statusMessage)
        {
            var generation = _requestTracker.Begin();
            IsLoading = true;
            StatusMessage = statusMessage;
            ErrorMessage = null;
            RaisePropertyChanged(nameof(Status));
            RaisePropertyChanged(nameof(CanCreateInviteLink));
            RaisePropertyChanged(nameof(CanRevokeInviteLink));
            RaiseCommandStates();
            return generation;
        }

        private bool ApplyInviteLink(long chatId, long generation, string inviteLink)
        {
            if (!_isActive || _chat == null || _chat.Id != chatId || !_requestTracker.Succeed(generation, inviteLink))
            {
                return false;
            }

            InviteLink = inviteLink;
            IsLoading = false;
            ErrorMessage = null;
            StatusMessage = string.IsNullOrWhiteSpace(inviteLink) ? Strings.Resources.CreateLink : null;
            RaisePropertyChanged(nameof(Status));
            RaisePropertyChanged(nameof(CanCreateInviteLink));
            RaisePropertyChanged(nameof(CanRevokeInviteLink));
            RaiseCommandStates();
            return true;
        }

        private void ApplyRequestError(long chatId, long generation, string message)
        {
            BeginOnUIThread(() =>
            {
                if (!_isActive || _chat == null || _chat.Id != chatId || !_requestTracker.Fail(generation, message))
                {
                    return;
                }

                IsLoading = false;
                ErrorMessage = message;
                StatusMessage = message;
                RaisePropertyChanged(nameof(Status));
                RaisePropertyChanged(nameof(CanCreateInviteLink));
                RaisePropertyChanged(nameof(CanRevokeInviteLink));
                RaiseCommandStates();
            });
        }

        private void ApplyDeniedState()
        {
            ResetAdditionalLinks(false);
            var generation = _requestTracker.Begin();
            _requestTracker.Fail(generation, Strings.Resources.AccessError);
            InviteLink = null;
            IsLoading = false;
            ErrorMessage = Strings.Resources.AccessError;
            StatusMessage = ErrorMessage;
            RaisePropertyChanged(nameof(Status));
            RaisePropertyChanged(nameof(CanCreateInviteLink));
            RaisePropertyChanged(nameof(CanRevokeInviteLink));
            RaiseCommandStates();
        }

        private void ResetForInvalidRoute()
        {
            ResetAdditionalLinks(false);
            _isActive = false;
            _confirmCreateWhenMissing = false;
            _requestTracker.Deactivate();
            Chat = null;
            InviteLink = null;
            CanManageInviteLinks = false;
            IsLoading = false;
            ErrorMessage = Strings.Resources.AccessError;
            StatusMessage = ErrorMessage;
            RaisePropertyChanged(nameof(Status));
            RaisePropertyChanged(nameof(CanCreateInviteLink));
            RaisePropertyChanged(nameof(CanRevokeInviteLink));
            if (_isSubscribed)
            {
                Aggregator.Unsubscribe(this);
                _isSubscribed = false;
            }
            RaiseCommandStates();
        }

        private void RetryExecute()
        {
            var chat = _chat;
            if (!_isActive || chat == null)
            {
                return;
            }

            CanManageInviteLinks = HasInviteLinkPermission(chat);
            if (!CanManageInviteLinks || HasPublicUsername(chat))
            {
                ApplyDeniedState();
                return;
            }

            var generation = BeginRequest(Strings.Resources.Loading);
            LoadFullInfoAsync(chat, generation);
        }

        private async void CreateExecute()
        {
            if (!CreateCanExecute())
            {
                return;
            }

            var chat = _chat;
            ContentDialogResult confirm;
            try
            {
                confirm = await MessagePopup.ShowAsync(
                    Strings.Resources.CreateLink,
                    Strings.Resources.InviteLink,
                    Strings.Resources.Create,
                    Strings.Resources.Cancel);
            }
            catch (Exception exception)
            {
                SetLocalError(GetExceptionMessage(exception));
                return;
            }

            if (confirm != ContentDialogResult.Primary || !_isActive || chat == null || _chat?.Id != chat.Id)
            {
                return;
            }

            if (!HasInviteLinkPermission(chat) || HasPublicUsername(chat) || HasInviteLink)
            {
                CanManageInviteLinks = HasInviteLinkPermission(chat);
                SetLocalError(Strings.Resources.AccessError);
                return;
            }

            CanManageInviteLinks = true;
            var generation = BeginRequest(Strings.Resources.Loading);
            try
            {
                var result = await ProtoService.SendAsync(new CreateChatInviteLink(chat.Id, string.Empty, 0, 0, false));
                if (result is ChatInviteLink inviteLink)
                {
                    ApplyInviteLink(chat.Id, generation, inviteLink.InviteLink);
                }
                else if (result is Error error)
                {
                    ApplyRequestError(chat.Id, generation, GetErrorMessage(error));
                }
                else
                {
                    ApplyRequestError(chat.Id, generation, Strings.Resources.UnknownError);
                }
            }
            catch (Exception exception)
            {
                ApplyRequestError(chat.Id, generation, GetExceptionMessage(exception));
            }
        }

        private async void RevokeExecute()
        {
            if (!RevokeCanExecute())
            {
                return;
            }

            var chat = _chat;
            var oldLink = _inviteLink;
            ContentDialogResult confirm;
            try
            {
                confirm = await MessagePopup.ShowAsync(
                    Strings.Resources.RevokeAlert,
                    Strings.Resources.RevokeLink,
                    Strings.Resources.RevokeButton,
                    Strings.Resources.Cancel);
            }
            catch (Exception exception)
            {
                SetLocalError(GetExceptionMessage(exception));
                return;
            }

            if (confirm != ContentDialogResult.Primary || !_isActive || chat == null || _chat?.Id != chat.Id ||
                !string.Equals(_inviteLink, oldLink, StringComparison.Ordinal))
            {
                return;
            }

            if (!HasInviteLinkPermission(chat) || HasPublicUsername(chat))
            {
                CanManageInviteLinks = HasInviteLinkPermission(chat);
                SetLocalError(Strings.Resources.AccessError);
                return;
            }

            CanManageInviteLinks = true;
            var generation = BeginRequest(Strings.Resources.Loading);
            try
            {
                // This API replaces the primary invite link and returns its new URL.
                var result = await ProtoService.SendAsync(new ReplacePrimaryChatInviteLink(chat.Id));
                if (result is ChatInviteLink inviteLink)
                {
                    ApplyInviteLink(chat.Id, generation, inviteLink.InviteLink);
                }
                else if (result is Error error)
                {
                    ApplyRequestError(chat.Id, generation, GetErrorMessage(error));
                }
                else
                {
                    ApplyRequestError(chat.Id, generation, Strings.Resources.UnknownError);
                }
            }
            catch (Exception exception)
            {
                ApplyRequestError(chat.Id, generation, GetExceptionMessage(exception));
            }
        }

        private async void CopyExecute()
        {
            await CopyInviteLinkAsync(_inviteLink);
        }

        public Task CopyAdditionalLinkAsync(AdditionalChatInviteLink link)
        {
            return _additionalLinksVisible && link != null && AdditionalLinks.Contains(link) &&
                HasInviteLinkPermission(_chat) && !HasPublicUsername(_chat)
                ? CopyInviteLinkAsync(link.Url)
                : Task.CompletedTask;
        }

        private async Task CopyInviteLinkAsync(string inviteLink)
        {
            if (string.IsNullOrWhiteSpace(inviteLink))
            {
                return;
            }

            var dataPackage = new DataPackage();
            dataPackage.SetText(inviteLink);
            ClipboardEx.TrySetContent(dataPackage);
            await MessagePopup.ShowAsync(Strings.Resources.LinkCopied, Strings.Resources.AppName, Strings.Resources.OK);
        }

        private bool CopyCanExecute() => !string.IsNullOrWhiteSpace(_inviteLink);
        private bool CreateCanExecute() => CanCreateInviteLink;
        private bool RevokeCanExecute() => CanRevokeInviteLink;
        private bool RetryCanExecute() => _isActive && _canManageInviteLinks && !_hasPublicUsername && !IsLoading;

        private void SetLocalError(string message)
        {
            _requestTracker.Fail(_requestTracker.Generation, message);
            IsLoading = false;
            ErrorMessage = message;
            StatusMessage = message;
            RaisePropertyChanged(nameof(Status));
            RaisePropertyChanged(nameof(CanCreateInviteLink));
            RaisePropertyChanged(nameof(CanRevokeInviteLink));
            RaiseCommandStates();
        }

        private bool HasInviteLinkPermission(Chat chat)
        {
            if (chat?.Type is ChatTypeBasicGroup basic)
            {
                return ProtoService.GetBasicGroup(basic.BasicGroupId)?.CanInviteUsers() == true;
            }
            if (chat?.Type is ChatTypeSupergroup super)
            {
                return ProtoService.GetSupergroup(super.SupergroupId)?.CanInviteUsers() == true;
            }
            return false;
        }

        private bool HasPublicUsername(Chat chat)
        {
            if (chat?.Type is ChatTypeSupergroup super)
            {
                var group = ProtoService.GetSupergroup(super.SupergroupId);
                return group != null && !string.IsNullOrWhiteSpace(group.GetActiveUsername());
            }
            return false;
        }

        private string GetCachedInviteLink(Chat chat)
        {
            if (chat?.Type is ChatTypeBasicGroup basic)
            {
                return ProtoService.GetBasicGroupFull(basic.BasicGroupId)?.InviteLink?.InviteLink;
            }
            if (chat?.Type is ChatTypeSupergroup super)
            {
                return ProtoService.GetSupergroupFull(super.SupergroupId)?.InviteLink?.InviteLink;
            }
            return null;
        }

        private static string GetErrorMessage(Error error)
        {
            return error == null || string.IsNullOrWhiteSpace(error.Message)
                ? Strings.Resources.ErrorOccurred
                : error.Message;
        }

        private static string GetExceptionMessage(Exception exception)
        {
            return exception == null || string.IsNullOrWhiteSpace(exception.Message)
                ? Strings.Resources.UnknownError
                : exception.Message;
        }

        private void RaiseCommandStates()
        {
            RaisePropertyChanged(nameof(CanRetryPrimaryInviteLink));
            CopyCommand?.RaiseCanExecuteChanged();
            CreateCommand?.RaiseCanExecuteChanged();
            RetryCommand?.RaiseCanExecuteChanged();
            RevokeCommand?.RaiseCanExecuteChanged();
        }
    }

    public sealed class AdditionalChatInviteLink
    {
        public AdditionalChatInviteLink(ChatInviteLink link)
        {
            Url = link.InviteLink;
            Title = !string.IsNullOrWhiteSpace(link.Name) ? link.Name
                : Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ? Url.Substring(8) : Url;

            var locale = LocaleService.Current;
            Uses = string.Format(locale.GetString(link.MemberLimit > 0
                ? "Additional.ChatInviteListLimitedUses" : "Additional.ChatInviteListUses"), link.MemberCount, link.MemberLimit);

            if (link.ExpirationDate > 0 && link.ExpirationDate <= DateTimeOffset.UtcNow.ToUnixTimeSeconds())
            {
                State = locale.GetString("Additional.ChatInviteListExpired");
            }
            else if (link.MemberLimit > 0 && link.MemberCount >= link.MemberLimit)
            {
                State = locale.GetString("Additional.ChatInviteListLimitReached");
            }
            else if (link.ExpirationDate > 0)
            {
                var date = DateTimeOffset.FromUnixTimeSeconds(link.ExpirationDate).ToLocalTime();
                State = string.Format(locale.GetString("Additional.ChatInviteListExpires"),
                    BindConvert.Current.ShortDate.Format(date), BindConvert.Current.ShortTime.Format(date));
            }
            else
            {
                State = locale.GetString("Additional.ChatInviteListActive");
            }

            if (link.CreatesJoinRequest)
            {
                State += " · " + locale.GetString("Additional.ChatInviteListApproval");
            }
        }

        public string Url { get; }
        public string Title { get; }
        public string Uses { get; }
        public string State { get; }
    }

    // BEGIN TESTABLE INVITE-LINK LIFECYCLE
    internal enum ChatInviteLinkRequestStatus
    {
        Idle,
        Loading,
        Ready,
        Empty,
        Error
    }

    internal sealed class ChatInviteLinkRequestTracker
    {
        private long _generation;
        private bool _isActive;

        public long Generation => _generation;
        public ChatInviteLinkRequestStatus Status { get; private set; }
        public string ErrorMessage { get; private set; }

        public long Begin()
        {
            _isActive = true;
            _generation++;
            Status = ChatInviteLinkRequestStatus.Loading;
            ErrorMessage = null;
            return _generation;
        }

        public bool IsCurrent(long generation)
        {
            return _isActive && generation == _generation;
        }

        public bool Succeed(long generation, string inviteLink)
        {
            if (!IsCurrent(generation))
            {
                return false;
            }

            Status = string.IsNullOrWhiteSpace(inviteLink)
                ? ChatInviteLinkRequestStatus.Empty
                : ChatInviteLinkRequestStatus.Ready;
            ErrorMessage = null;
            return true;
        }

        public bool Fail(long generation, string message)
        {
            if (!IsCurrent(generation))
            {
                return false;
            }

            Status = ChatInviteLinkRequestStatus.Error;
            ErrorMessage = string.IsNullOrWhiteSpace(message) ? string.Empty : message;
            return true;
        }

        public void Deactivate()
        {
            _isActive = false;
            _generation++;
            Status = ChatInviteLinkRequestStatus.Idle;
            ErrorMessage = null;
        }
    }

    internal static class ChatInviteLinkRoutePolicy
    {
        private const string ConfirmCreateWhenMissingKey = "ConfirmCreateInviteLinkWhenMissing";

        public static bool CanOpen(long chatId, bool canManage, bool hasPublicUsername)
        {
            return chatId != 0 && canManage && !hasPublicUsername;
        }

        public static IDictionary<string, object> CreateNavigationState(bool inviteLinkMissing)
        {
            var state = new Dictionary<string, object>();
            if (inviteLinkMissing)
            {
                state[ConfirmCreateWhenMissingKey] = true;
            }
            return state;
        }

        public static bool ShouldPromptCreate(IDictionary<string, object> state)
        {
            object value;
            return state != null && state.TryGetValue(ConfirmCreateWhenMissingKey, out value) && value is bool && (bool)value;
        }
    }
    // END TESTABLE INVITE-LINK LIFECYCLE
}
