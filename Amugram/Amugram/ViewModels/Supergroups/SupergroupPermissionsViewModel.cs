using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.Views.Supergroups;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels.Supergroups
{
    public class SupergroupPermissionsViewModel : SupergroupMembersViewModelBase
    {
        public SupergroupPermissionsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator, new SupergroupMembersFilterRestricted(), query => new SupergroupMembersFilterRestricted(query))
        {
            SendCommand = new RelayCommand(SendExecute);
            AddCommand = new RelayCommand(AddExecute);
            BannedCommand = new RelayCommand(BannedExecute);

            ParticipantDismissCommand = new RelayCommand<ChatMember>(ParticipantDismissExecute);
        }

        public override async Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            await base.OnNavigatedToAsync(parameter, mode, state);

            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            CanChangeInfo = chat.Permissions.CanChangeInfo;
            CanPinMessages = chat.Permissions.CanPinMessages;
            CanInviteUsers = chat.Permissions.CanInviteUsers;
            CanSendPolls = chat.Permissions.CanSendPolls;
            CanAddWebPagePreviews = chat.Permissions.CanAddLinkPreviews;
            CanSendOtherMessages = chat.Permissions.CanSendOtherMessages;

            _canSendAudios = chat.Permissions.CanSendAudios;
            _canSendDocuments = chat.Permissions.CanSendDocuments;
            _canSendPhotos = chat.Permissions.CanSendPhotos;
            _canSendVideos = chat.Permissions.CanSendVideos;
            _canSendVideoNotes = chat.Permissions.CanSendVideoNotes;
            _canSendVoiceNotes = chat.Permissions.CanSendVoiceNotes;
            _canReactToMessages = chat.Permissions.CanReactToMessages;
            _canEditTag = chat.Permissions.CanEditTag;
            _canCreateTopics = chat.Permissions.CanCreateTopics;

            _canSendMediaMessages =
                _canSendAudios &&
                _canSendDocuments &&
                _canSendPhotos &&
                _canSendVideos &&
                _canSendVideoNotes &&
                _canSendVoiceNotes;
            RaisePropertyChanged(() => CanSendMediaMessages);

            CanSendMessages = chat.Permissions.CanSendBasicMessages;
        }

        #region Flags

        private bool _canSendMessages;
        public bool CanSendMessages
        {
            get
            {
                return _canSendMessages;
            }
            set
            {
                Set(ref _canSendMessages, value);

                // Don't allow send media
                if (!value && _canSendMediaMessages)
                {
                    CanSendMediaMessages = false;
                }
            }
        }

        private bool _canSendAudios;
        public bool CanSendAudios { get => _canSendAudios; set => Set(ref _canSendAudios, value); }

        private bool _canSendDocuments;
        public bool CanSendDocuments { get => _canSendDocuments; set => Set(ref _canSendDocuments, value); }

        private bool _canSendPhotos;
        public bool CanSendPhotos { get => _canSendPhotos; set => Set(ref _canSendPhotos, value); }

        private bool _canSendVideos;
        public bool CanSendVideos { get => _canSendVideos; set => Set(ref _canSendVideos, value); }

        private bool _canSendVideoNotes;
        public bool CanSendVideoNotes { get => _canSendVideoNotes; set => Set(ref _canSendVideoNotes, value); }

        private bool _canSendVoiceNotes;
        public bool CanSendVoiceNotes { get => _canSendVoiceNotes; set => Set(ref _canSendVoiceNotes, value); }

        private bool _canReactToMessages;
        public bool CanReactToMessages { get => _canReactToMessages; set => Set(ref _canReactToMessages, value); }

        private bool _canEditTag;
        public bool CanEditTag { get => _canEditTag; set => Set(ref _canEditTag, value); }

        private bool _canCreateTopics;
        public bool CanCreateTopics { get => _canCreateTopics; set => Set(ref _canCreateTopics, value); }

        private bool _canSendMediaMessages;
        public bool CanSendMediaMessages
        {
            get
            {
                return _canSendMediaMessages;
            }
            set
            {
                Set(ref _canSendMediaMessages, value);

                CanSendAudios = value;
                CanSendDocuments = value;
                CanSendPhotos = value;
                CanSendVideos = value;
                CanSendVideoNotes = value;
                CanSendVoiceNotes = value;

                // Allow send messages
                if (value && !_canSendMessages)
                {
                    CanSendMessages = true;
                }

                // Don't allow send stickers
                if (!value && _canSendOtherMessages)
                {
                    CanSendOtherMessages = false;
                }

                // Don't allow embed links
                if (!value && _canAddWebPagePreviews)
                {
                    CanAddWebPagePreviews = false;
                }
            }
        }

        private bool _canSendOtherMessages;
        public bool CanSendOtherMessages
        {
            get
            {
                return _canSendOtherMessages;
            }
            set
            {
                Set(ref _canSendOtherMessages, value);

                // Allow send media
                if (value && !_canSendMediaMessages)
                {
                    CanSendMediaMessages = true;
                }
            }
        }

        private bool _canSendPolls;
        public bool CanSendPolls
        {
            get
            {
                return _canSendPolls;
            }
            set
            {
                Set(ref _canSendPolls, value);

                // Allow send media
                if (value && !_canSendMediaMessages)
                {
                    CanSendMediaMessages = true;
                }
            }
        }

        private bool _canAddWebPagePreviews;
        public bool CanAddWebPagePreviews
        {
            get
            {
                return _canAddWebPagePreviews;
            }
            set
            {
                Set(ref _canAddWebPagePreviews, value);

                if (value && !_canSendMediaMessages)
                {
                    CanSendMediaMessages = true;
                }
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
            }
        }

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
            }
        }

        #endregion

        private int _slowModeDelay;
        public int SlowModeDelay
        {
            get => _slowModeDelay;
            set => Set(ref _slowModeDelay, value);
        }

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var permissions = new ChatPermissions
            {
                CanChangeInfo = _canChangeInfo,
                CanPinMessages = _canPinMessages,
                CanInviteUsers = _canInviteUsers,
                CanAddLinkPreviews = _canAddWebPagePreviews,
                CanSendPolls = _canSendPolls,
                CanSendOtherMessages = _canSendOtherMessages,
                CanSendAudios = _canSendAudios,
                CanSendDocuments = _canSendDocuments,
                CanSendPhotos = _canSendPhotos,
                CanSendVideos = _canSendVideos,
                CanSendVideoNotes = _canSendVideoNotes,
                CanSendVoiceNotes = _canSendVoiceNotes,
                CanReactToMessages = _canReactToMessages,
                CanEditTag = _canEditTag,
                CanCreateTopics = _canCreateTopics,
                CanSendBasicMessages = _canSendMessages
            };

            var response = await ProtoService.SendAsync(new SetChatPermissions(chat.Id, permissions));
            if (response is Error error)
            {
                return;
            }

            if (chat.Type is ChatTypeBasicGroup)
            {
                if (_slowModeDelay != 0)
                {
                    chat = await ProtoService.SendAsync(new UpgradeBasicGroupChatToSupergroupChat(chat.Id)) as Chat;
                }
                else
                {
                    NavigationService.GoBack();
                    NavigationService.Frame.ForwardStack.Clear();
                    return;
                }
            }

            if (chat == null)
            {
                return;
            }

            var fullInfo = CacheService.GetSupergroupFull(chat);
            if (fullInfo == null)
            {
                return;
            }

            if (fullInfo.SlowModeDelay != _slowModeDelay)
            {
                var slowMode = await ProtoService.SendAsync(new SetChatSlowModeDelay(chat.Id, _slowModeDelay));
                if (slowMode is Error)
                {
                    return;
                }
            }

            NavigationService.GoBack();
            NavigationService.Frame.ForwardStack.Clear();
        }

        public RelayCommand AddCommand { get; }
        private void AddExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupAddRestrictedPage), chat.Id);
        }

        public RelayCommand BannedCommand { get; }
        private void BannedExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupBannedPage), chat.Id);
        }

        #region Context menu

        public RelayCommand<ChatMember> ParticipantDismissCommand { get; }
        private async void ParticipantDismissExecute(ChatMember participant)
        {
            Logs.Logger.Warning(Logs.Target.API, "Call to not implemented function ParticipantDismissExecute");
            await Task.CompletedTask;

            //if (_item == null)
            //{
            //    return;
            //}

            //if (participant.User == null)
            //{
            //    return;
            //}

            //var rights = new TLChannelBannedRights();

            //var response = await LegacyService.EditBannedAsync(_item, participant.User.ToInputUser(), rights);
            //if (response.IsSucceeded)
            //{
            //    Participants.Remove(participant);
            //}
        }

        #endregion
    }
}
