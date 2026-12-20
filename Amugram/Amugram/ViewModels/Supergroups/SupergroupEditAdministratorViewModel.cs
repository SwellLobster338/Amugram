using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.Views;
using Amugram.Views.Settings;
using Amugram.Views.Supergroups;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Supergroups
{
    public class SupergroupEditAdministratorViewModel : TLViewModelBase, IDelegable<IMemberDelegate>
    {
        public IMemberDelegate Delegate { get; set; }

        public SupergroupEditAdministratorViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            ProfileCommand = new RelayCommand(ProfileExecute);
            SendCommand = new RelayCommand(SendExecute);
            TransferCommand = new RelayCommand(TransferExecute);
            DismissCommand = new RelayCommand(DismissExecute);
        }

        private Chat _chat;
        public Chat Chat
        {
            get
            {
                return _chat;
            }
            set
            {
                Set(ref _chat, value);
            }
        }

        private ChatMember _member;
        public ChatMember Member
        {
            get
            {
                return _member;
            }
            set
            {
                Set(ref _member, value);
            }
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            state.TryGet("chatId", out long chatId);
            state.TryGet("senderUserId", out long userId);

            Chat = ProtoService.GetChat(chatId);

            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var response = await ProtoService.SendAsync(new GetChatMember(chat.Id, new MessageSenderUser(userId)));
            if (response is ChatMember member)
            {
                var item = ProtoService.GetUser(userId);
                var cache = ProtoService.GetUserFull(userId);

                Delegate?.UpdateMember(chat, item, member);
                Delegate?.UpdateUser(chat, item, false);

                if (cache == null)
                {
                    ProtoService.Send(new GetUserFullInfo(userId));
                }
                else
                {
                    Delegate?.UpdateUserFullInfo(chat, item, cache, false, false);
                }

                Member = member;

                if (member.Status is ChatMemberStatusAdministrator administrator)
                {
                    CanChangeInfo = administrator.Rights.CanChangeInfo;
                    CanDeleteMessages = administrator.Rights.CanDeleteMessages;
                    CanEditMessages = administrator.Rights.CanEditMessages;
                    CanInviteUsers = administrator.Rights.CanInviteUsers;
                    CanPinMessages = administrator.Rights.CanPinMessages;
                    CanPostMessages = administrator.Rights.CanPostMessages;
                    CanPromoteMembers = administrator.Rights.CanPromoteMembers;
                    CanRestrictMembers = administrator.Rights.CanRestrictMembers;
                    CanManageTopics = administrator.Rights.CanManageTopics;
                    CanManageVideoChats = administrator.Rights.CanManageVideoChats;
                    CanPostStories = administrator.Rights.CanPostStories;
                    CanEditStories = administrator.Rights.CanEditStories;
                    CanDeleteStories = administrator.Rights.CanDeleteStories;
                    CanManageDirectMessages = administrator.Rights.CanManageDirectMessages;
                    CanManageTags = administrator.Rights.CanManageTags;
                    CanSendWelcomeMessages = administrator.Rights.CanSendWelcomeMessages;
                    IsAnonymous = administrator.Rights.IsAnonymous;

                    MemberTag = member.Tag ?? string.Empty;
                }
                else
                {
                    CanChangeInfo = true;
                    CanDeleteMessages = true;
                    CanEditMessages = true;
                    CanInviteUsers = true;
                    CanPinMessages = true;
                    CanPostMessages = true;
                    CanPromoteMembers = member.Status is ChatMemberStatusCreator;
                    CanRestrictMembers = true;

                    if (member.Status is ChatMemberStatusCreator creator)
                    {
                        IsAnonymous = creator.IsAnonymous;

                        MemberTag = member.Tag ?? string.Empty;
                    }
                    else
                    {
                        IsAnonymous = false;

                        MemberTag = member.Tag ?? string.Empty;
                    }
                }
            }
        }

        private bool _isAdminAlready = true;
        public bool IsAdminAlready
        {
            get
            {
                return _isAdminAlready;
            }
            set
            {
                Set(ref _isAdminAlready, value);
            }
        }

        public bool CanTransferOwnership
        {
            get
            {
                var chat = _chat;
                if (chat == null)
                {
                    return false;
                }

                var supergroup = CacheService.GetSupergroup(chat);
                if (supergroup == null)
                {
                    return false;
                }

                return _canChangeInfo &&
                    _canDeleteMessages &&
                    _canInviteUsers &&
                    _canPromoteMembers &&
                    (supergroup.IsChannel ? _canEditMessages : true) &&
                    (supergroup.IsChannel ? true : _canPinMessages) &&
                    (supergroup.IsChannel ? _canPostMessages : true) &&
                    (supergroup.IsChannel ? true : _canRestrictMembers);
            }
        }

        #region Flags

        private bool _canChangeInfo;
        public bool CanChangeInfo
        {
            get
            {
                return _canChangeInfo;
            }
            set
            {
                Set(ref _canChangeInfo, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        private bool _canPostMessages;
        public bool CanPostMessages
        {
            get
            {
                return _canPostMessages;
            }
            set
            {
                Set(ref _canPostMessages, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        private bool _canEditMessages;
        public bool CanEditMessages
        {
            get
            {
                return _canEditMessages;
            }
            set
            {
                Set(ref _canEditMessages, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        private bool _canDeleteMessages;
        public bool CanDeleteMessages
        {
            get
            {
                return _canDeleteMessages;
            }
            set
            {
                Set(ref _canDeleteMessages, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        private bool _canRestrictMembers;
        public bool CanRestrictMembers
        {
            get
            {
                return _canRestrictMembers;
            }
            set
            {
                Set(ref _canRestrictMembers, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        private bool _canInviteUsers;
        public bool CanInviteUsers
        {
            get
            {
                return _canInviteUsers;
            }
            set
            {
                Set(ref _canInviteUsers, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        private bool _canPinMessages;
        public bool CanPinMessages
        {
            get
            {
                return _canPinMessages;
            }
            set
            {
                Set(ref _canPinMessages, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        private bool _isAnonymous;
        public bool IsAnonymous
        {
            get
            {
                return _isAnonymous;
            }
            set
            {
                Set(ref _isAnonymous, value);
                // Is Anonymous isn't needed for transfer ownership.
            }
        }

        private bool _canPromoteMembers;
        public bool CanPromoteMembers
        {
            get
            {
                return _canPromoteMembers;
            }
            set
            {
                Set(ref _canPromoteMembers, value);
                RaisePropertyChanged(() => CanTransferOwnership);
            }
        }

        #endregion

        private string _memberTag;
        public string MemberTag
        {
            get => _memberTag;
            set => Set(ref _memberTag, value);
        }

        private bool _canManageTopics;
        public bool CanManageTopics
        {
            get => _canManageTopics;
            set => Set(ref _canManageTopics, value);
        }

        private bool _canManageVideoChats;
        public bool CanManageVideoChats
        {
            get => _canManageVideoChats;
            set => Set(ref _canManageVideoChats, value);
        }

        private bool _canPostStories;
        public bool CanPostStories
        {
            get => _canPostStories;
            set => Set(ref _canPostStories, value);
        }

        private bool _canEditStories;
        public bool CanEditStories
        {
            get => _canEditStories;
            set => Set(ref _canEditStories, value);
        }

        private bool _canDeleteStories;
        public bool CanDeleteStories
        {
            get => _canDeleteStories;
            set => Set(ref _canDeleteStories, value);
        }

        private bool _canManageDirectMessages;
        public bool CanManageDirectMessages
        {
            get => _canManageDirectMessages;
            set => Set(ref _canManageDirectMessages, value);
        }

        private bool _canManageTags;
        public bool CanManageTags
        {
            get => _canManageTags;
            set => Set(ref _canManageTags, value);
        }

        private bool _canSendWelcomeMessages;
        public bool CanSendWelcomeMessages
        {
            get => _canSendWelcomeMessages;
            set => Set(ref _canSendWelcomeMessages, value);
        }

        public RelayCommand ProfileCommand { get; }
        private void ProfileExecute()
        {
            var member = _member;
            if (member == null)
            {
                return;
            }

            NavigationService.NavigateToSender(member.MemberId);
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var member = _member;
            if (member == null)
            {
                return;
            }

            var channel = chat.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel;

            ChatMemberStatus status;
            if (member.Status is ChatMemberStatusCreator creator)
            {
                status = new ChatMemberStatusCreator(channel ? false : _isAnonymous, creator.IsMember);
            }
            else
            {
                status = new ChatMemberStatusAdministrator(
                    true,
                    new ChatAdministratorRights(
                        true,
                        _canChangeInfo,
                        channel ? _canPostMessages : false,
                        channel ? _canEditMessages : false,
                        _canDeleteMessages,
                        _canInviteUsers,
                        channel ? false : _canRestrictMembers,
                        channel ? false : _canPinMessages,
                        _canManageTopics,
                        _canPromoteMembers,
                        _canManageVideoChats,
                        _canPostStories,
                        _canEditStories,
                        _canDeleteStories,
                        _canManageDirectMessages,
                        _canManageTags,
                        _canSendWelcomeMessages,
                        channel ? false : _isAnonymous));
            }

            var response = await ProtoService.SendAsync(new SetChatMemberStatus(chat.Id, member.MemberId, status));
            if (response is Ok)
            {
                if (member.MemberId is MessageSenderUser tagUser)
                {
                    var tag = (_memberTag ?? string.Empty).Trim();
                    if (tag.Length > 16)
                    {
                        tag = tag.Substring(0, 16);
                    }

                    await ProtoService.SendAsync(new SetChatMemberTag(chat.Id, tagUser.UserId, tag));
                    member.Tag = tag;
                }

                NavigationService.RemoveLastIf(typeof(SupergroupAddAdministratorPage));
                NavigationService.GoBack();
                NavigationService.Frame.ForwardStack.Clear();
            }
            else
            {
                // TODO: ...
            }
        }

        public RelayCommand TransferCommand { get; }
        private async void TransferExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var supergroup = CacheService.GetSupergroup(chat);
            if (supergroup == null)
            {
                return;
            }

            var member = _member;
            if (member == null)
            {
                return;
            }

            var user = CacheService.GetMessageSender(member.MemberId) as User;
            if (user == null)
            {
                return;
            }

            var canTransfer = await ProtoService.SendAsync(new CanTransferOwnership());
            if (canTransfer is CanTransferOwnershipResultPasswordNeeded || canTransfer is CanTransferOwnershipResultPasswordTooFresh || canTransfer is CanTransferOwnershipResultSessionTooFresh)
            {
                var primary = Strings.Resources.OK;

                var builder = new StringBuilder();
                builder.AppendFormat(supergroup.IsChannel ? Strings.Resources.EditChannelAdminTransferAlertText : Strings.Resources.EditAdminTransferAlertText, user.FirstName);
                builder.AppendLine();
                builder.AppendLine($"• {Strings.Resources.EditAdminTransferAlertText1}");
                builder.AppendLine($"• {Strings.Resources.EditAdminTransferAlertText2}");

                if (canTransfer is CanTransferOwnershipResultPasswordNeeded)
                {
                    primary = Strings.Resources.EditAdminTransferSetPassword;
                }
                else
                {
                    builder.AppendLine();
                    builder.AppendLine(Strings.Resources.EditAdminTransferAlertText3);
                }

                var confirm = await MessagePopup.ShowAsync(builder.ToString(), Strings.Resources.EditAdminTransferAlertTitle, primary, Strings.Resources.Cancel);
                if (confirm == Windows.UI.Xaml.Controls.ContentDialogResult.Primary && canTransfer is CanTransferOwnershipResultPasswordNeeded)
                {
                    NavigationService.Navigate(typeof(SettingsPasswordPage));
                }
            }
            else if (canTransfer is CanTransferOwnershipResultOk)
            {
                var confirm = await MessagePopup.ShowAsync(Strings.Resources.EditAdminTransferReadyAlertText, supergroup.IsChannel ? Strings.Resources.EditAdminChannelTransfer : Strings.Resources.EditAdminGroupTransfer, Strings.Resources.EditAdminTransferChangeOwner, Strings.Resources.Cancel);
                if (confirm != Windows.UI.Xaml.Controls.ContentDialogResult.Primary)
                {
                    return;
                }

                var input = new InputDialog();
                input.Title = "YOLO";
                input.Header = "Yolo";
                input.PlaceholderText = "Yolo";
                input.PrimaryButtonText = Strings.Resources.OK;
                input.SecondaryButtonText = Strings.Resources.Cancel;

                var result = await input.ShowQueuedAsync();
                if (result != Windows.UI.Xaml.Controls.ContentDialogResult.Primary)
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new TransferChatOwnership(chat.Id, user.Id, input.Text));
                if (response is Ok)
                {

                }
            }
        }

        public RelayCommand DismissCommand { get; }
        private async void DismissExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var member = _member;
            if (member == null)
            {
                return;
            }

            var response = await ProtoService.SendAsync(new SetChatMemberStatus(chat.Id, member.MemberId, new ChatMemberStatusMember()));
            if (response is Ok)
            {
                NavigationService.RemoveLastIf(typeof(SupergroupAddAdministratorPage));
                NavigationService.GoBack();
                NavigationService.Frame.ForwardStack.Clear();
            }
            else
            {
                // TODO: ...
            }
        }
    }
}
