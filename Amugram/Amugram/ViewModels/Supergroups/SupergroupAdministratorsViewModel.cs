using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.Views;
using Amugram.Views.Supergroups;

namespace Amugram.ViewModels.Supergroups
{
    public class SupergroupAdministratorsViewModel : SupergroupMembersViewModelBase
    {
        public SupergroupAdministratorsViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator, new SupergroupMembersFilterAdministrators(), null)
        {
            EventLogCommand = new RelayCommand(EventLogExecute);
            AddCommand = new RelayCommand(AddExecute);
            ParticipantDismissCommand = new RelayCommand<ChatMember>(ParticipantDismissExecute);
        }

        public RelayCommand EventLogCommand { get; }
        private void EventLogExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(ChatEventLogPage), chat.Id);
        }

        public RelayCommand AddCommand { get; }
        private void AddExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupAddAdministratorPage), chat.Id);
        }

        #region Context menu

        public RelayCommand<ChatMember> ParticipantDismissCommand { get; }
        private async void ParticipantDismissExecute(ChatMember participant)
        {
            var chat = _chat;
            if (chat == null || participant == null)
            {
                return;
            }

            if (!(participant.Status is ChatMemberStatusAdministrator administrator) || !administrator.CanBeEdited)
            {
                return;
            }

            var response = await ProtoService.SendAsync(
                new SetChatMemberStatus(
                    chat.Id,
                    participant.MemberId,
                    new ChatMemberStatusMember(0)));

            if (response is Error)
            {
                return;
            }

            participant.Status = new ChatMemberStatusMember(0);

            // Keep the administrators collection immediately in sync with the
            // successful TDLib operation.
            Members.Remove(participant);
        }

        #endregion
    }
}
