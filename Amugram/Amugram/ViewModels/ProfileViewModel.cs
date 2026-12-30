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
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.ViewModels.Chats;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Supergroups;
using Amugram.ViewModels.Users;
using Amugram.Views;
using Amugram.Views.Chats;
using Amugram.Views.Popups;
using Amugram.Views.Supergroups;
using Amugram.Views.Communities;
using Amugram.Views.Users;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Amugram.ViewModels
{
    public class ProfileViewModel : TLMultipleViewModelBase,
        IDelegable<IProfileDelegate>,
        IHandle<UpdateUser>,
        IHandle<UpdateUserFullInfo>,
        IHandle<UpdateBasicGroup>,
        IHandle<UpdateBasicGroupFullInfo>,
        IHandle<UpdateSupergroup>,
        IHandle<UpdateSupergroupFullInfo>,
        IHandle<UpdateUserStatus>,
        IHandle<UpdateChatTitle>,
        IHandle<UpdateChatPhoto>,
        IHandle<UpdateChatNotificationSettings>,
        IHandle<UpdateFile>
    {
        public string LastSeen { get; internal set; }

        public IProfileDelegate Delegate { get; set; }

        private readonly IVoIPService _voipService;
        private readonly INotificationsService _notificationsService;

        private readonly ChatSharedMediaViewModel _chatSharedMediaViewModel;
        private readonly UserCommonChatsViewModel _userCommonChatsViewModel;
        private readonly SupergroupMembersViewModel _supergroupMembersVieModel;
        private int _chatGeneration;
        private int _linkedChatOpeningGeneration = -1;
        private int _reportGeneration;
        private bool _reportInProgress;

        public ProfileViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IVoIPService voipService, INotificationsService notificationsService, ChatSharedMediaViewModel chatSharedMediaViewModel, UserCommonChatsViewModel userCommonChatsViewModel, SupergroupMembersViewModel supergroupMembersViewModel)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _voipService = voipService;
            _notificationsService = notificationsService;

            _chatSharedMediaViewModel = chatSharedMediaViewModel;
            _userCommonChatsViewModel = userCommonChatsViewModel;
            _supergroupMembersVieModel = supergroupMembersViewModel;
            _supergroupMembersVieModel.IsEmbedded = true;

            SendMessageCommand = new RelayCommand(SendMessageExecute);
            SystemCallCommand = new RelayCommand(SystemCallExecute);
            BlockCommand = new RelayCommand(BlockExecute);
            UnblockCommand = new RelayCommand(UnblockExecute);
            ReportCommand = new RelayCommand(ReportExecute);
            CallCommand = new RelayCommand(CallExecute);
            CopyPhoneCommand = new RelayCommand(CopyPhoneExecute);
            CopyDescriptionCommand = new RelayCommand(CopyDescriptionExecute);
            CopyUsernameCommand = new RelayCommand(CopyUsernameExecute);
            CopyUsernameLinkCommand = new RelayCommand(CopyUsernameLinkExecute);
            AddCommand = new RelayCommand(AddExecute);
            DiscussCommand = new RelayCommand(DiscussExecute);
            EditCommand = new RelayCommand(EditExecute);
            DeleteCommand = new RelayCommand(DeleteExecute);
            ShareCommand = new RelayCommand(ShareExecute);
            SecretChatCommand = new RelayCommand(SecretChatExecute);
            SetTimerCommand = new RelayCommand(SetTimerExecute);
            IdenticonCommand = new RelayCommand(IdenticonExecute);
            MigrateCommand = new RelayCommand(MigrateExecute);
            InviteCommand = new RelayCommand(InviteExecute);
            ToggleMuteCommand = new RelayCommand(ToggleMuteExecute);
            StatisticsCommand = new RelayCommand(StatisticsExecute);
            OpenCommunityCommand = new RelayCommand(OpenCommunityExecute);
            MemberPromoteCommand = new RelayCommand<ChatMember>(MemberPromoteExecute);
            MemberRestrictCommand = new RelayCommand<ChatMember>(MemberRestrictExecute);
            MemberRemoveCommand = new RelayCommand<ChatMember>(MemberRemoveExecute);

            MembersCommand = new RelayCommand(MembersExecute);
            AdminsCommand = new RelayCommand(AdminsExecute);
            BannedCommand = new RelayCommand(BannedExecute);
            KickedCommand = new RelayCommand(KickedExecute);

            Children.Add(chatSharedMediaViewModel);
            Children.Add(userCommonChatsViewModel);
            Children.Add(supergroupMembersViewModel);
        }

        public ChatSharedMediaViewModel ChatSharedMedia => _chatSharedMediaViewModel;
        public UserCommonChatsViewModel UserCommonChats => _userCommonChatsViewModel;
        public SupergroupMembersViewModel SupergroupMembers => _supergroupMembersVieModel;

        protected Chat _chat;
        public bool IsMyProfile { get; private set; }
        public Chat Chat
        {
            get { return _chat; }
            set { Set(ref _chat, value); }
        }

        protected ObservableCollection<ChatMember> _members;
        public ObservableCollection<ChatMember> Members
        {
            get { return _members; }
            set { Set(ref _members, value); }
        }

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            ++_chatGeneration;
            var chatId = parameter is string route && route.StartsWith("current-chat:", StringComparison.Ordinal)
                ? long.Parse(route.Substring("current-chat:".Length), System.Globalization.CultureInfo.InvariantCulture)
                : (long)parameter;
            Chat = ProtoService.GetChat(chatId);
            // A profile route is keyed by a chat ID, while the self identity is a
            // user ID. They are usually numerically equal, but Saved Messages is
            // still a private chat and must be classified by its peer identity.
            // Otherwise the account's own profile can inherit the Saved Messages
            // title/photo and show actions meant for another user.
            IsMyProfile = chatId == ProtoService.Options.MyId || ProtoService.IsSavedMessages(Chat);

            var chat = _chat;
            if (chat == null)
            {
                return Task.CompletedTask;
            }

            Aggregator.Subscribe(this);
            // Updating profile tabs raises selection events synchronously. Their media model
            // must already refer to this profile before delegates change the Pivot.
            ChatSharedMedia.Chat = chat;
            Delegate?.UpdateChat(chat);

            if (chat.Type is ChatTypePrivate privata)
            {
                var item = ProtoService.GetUser(privata.UserId);
                var cache = ProtoService.GetUserFull(privata.UserId);

                Delegate?.UpdateUser(chat, item, false);

                if (cache == null)
                {
                    ProtoService.Send(new GetUserFullInfo(privata.UserId));
                }
                else
                {
                    Delegate?.UpdateUserFullInfo(chat, item, cache, false, false);
                }
            }
            else if (chat.Type is ChatTypeSecret secretType)
            {
                var secret = ProtoService.GetSecretChat(secretType.SecretChatId);
                var item = ProtoService.GetUser(secretType.UserId);
                var cache = ProtoService.GetUserFull(secretType.UserId);

                Delegate?.UpdateSecretChat(chat, secret);
                Delegate?.UpdateUser(chat, item, true);

                if (cache == null)
                {
                    ProtoService.Send(new GetUserFullInfo(secret.UserId));
                }
                else
                {
                    Delegate?.UpdateUserFullInfo(chat, item, cache, true, false);
                }
            }
            else if (chat.Type is ChatTypeBasicGroup basic)
            {
                var item = ProtoService.GetBasicGroup(basic.BasicGroupId);
                var cache = ProtoService.GetBasicGroupFull(basic.BasicGroupId);

                Delegate?.UpdateBasicGroup(chat, item);

                if (cache == null)
                {
                    ProtoService.Send(new GetBasicGroupFullInfo(basic.BasicGroupId));
                }
                else
                {
                    Delegate?.UpdateBasicGroupFullInfo(chat, item, cache);
                }
            }
            else if (chat.Type is ChatTypeSupergroup super)
            {
                var item = ProtoService.GetSupergroup(super.SupergroupId);
                var cache = ProtoService.GetSupergroupFull(super.SupergroupId);

                Delegate?.UpdateSupergroup(chat, item);

                if (cache == null)
                {
                    ProtoService.Send(new GetSupergroupFullInfo(super.SupergroupId));
                }
                else
                {
                    Delegate?.UpdateSupergroupFullInfo(chat, item, cache);
                }
            }

            // Child profile models expect a chat ID, not the route context used
            // by the profile's navigation actions.
            return base.OnNavigatedToAsync(chatId, mode, state);
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            ++_chatGeneration;
            ++_reportGeneration;
            _reportInProgress = false;
            Aggregator.Unsubscribe(this);
            return Task.CompletedTask;
        }



        public void Handle(UpdateUser update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata && privata.UserId == update.User.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateUser(chat, update.User, false));
            }
            else if (chat.Type is ChatTypeSecret secret && secret.UserId == update.User.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateUser(chat, update.User, true));
            }
        }

        public void Handle(UpdateUserFullInfo update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata && privata.UserId == update.UserId)
            {
                BeginOnUIThread(() => Delegate?.UpdateUserFullInfo(chat, ProtoService.GetUser(update.UserId), update.UserFullInfo, false, false));
            }
            else if (chat.Type is ChatTypeSecret secret && secret.UserId == update.UserId)
            {
                BeginOnUIThread(() => Delegate?.UpdateUserFullInfo(chat, ProtoService.GetUser(update.UserId), update.UserFullInfo, true, false));
            }
        }



        public void Handle(UpdateBasicGroup update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeBasicGroup basic && basic.BasicGroupId == update.BasicGroup.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateBasicGroup(chat, update.BasicGroup));
            }
        }

        public void Handle(UpdateBasicGroupFullInfo update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeBasicGroup basic && basic.BasicGroupId == update.BasicGroupId)
            {
                BeginOnUIThread(() => Delegate?.UpdateBasicGroupFullInfo(chat, ProtoService.GetBasicGroup(update.BasicGroupId), update.BasicGroupFullInfo));
            }
        }



        public void Handle(UpdateSupergroup update)
        {
            var chat = _chat;
            var generation = _chatGeneration;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.SupergroupId == update.Supergroup.Id)
            {
                BeginOnUIThread(() =>
                {
                    if (generation != _chatGeneration)
                    {
                        return;
                    }

                    var currentChat = _chat;
                    if (!(currentChat?.Type is ChatTypeSupergroup currentSupergroup)
                        || currentSupergroup.SupergroupId != update.Supergroup.Id)
                    {
                        return;
                    }

                    Delegate?.UpdateSupergroup(currentChat, update.Supergroup);
                });
            }
        }

        public void Handle(UpdateSupergroupFullInfo update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.SupergroupId == update.SupergroupId)
            {
                BeginOnUIThread(() => Delegate?.UpdateSupergroupFullInfo(chat, ProtoService.GetSupergroup(update.SupergroupId), update.SupergroupFullInfo));
            }
        }



        public void Handle(UpdateChatTitle update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatTitle(_chat));
            }
        }

        public void Handle(UpdateChatPhoto update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatPhoto(_chat));
            }
        }

        public void Handle(UpdateUserStatus update)
        {
            if (_chat?.Type is ChatTypePrivate privata && privata.UserId == update.UserId || _chat?.Type is ChatTypeSecret secret && secret.UserId == update.UserId)
            {
                BeginOnUIThread(() => Delegate?.UpdateUserStatus(_chat, ProtoService.GetUser(update.UserId)));
            }
        }

        public void Handle(UpdateChatNotificationSettings update)
        {
            if (update.ChatId == _chat?.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatNotificationSettings(_chat));
            }
        }

        public void Handle(UpdateFile update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            BeginOnUIThread(() => Delegate?.UpdateFile(update.File));
        }

        public RelayCommand SendMessageCommand { get; }
        private async void SendMessageExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.IsChannel)
            {
                await OpenLinkedChatAsync(chat, super.SupergroupId);

                // This action represents the linked discussion chat for a
                // channel. If the channel has no linked chat, there is no
                // meaningful destination; the profile hides the action too.
                return;
            }

            NavigationService.NavigateToChat(chat);
        }

        public RelayCommand StatisticsCommand { get; }
        public RelayCommand OpenCommunityCommand { get; }

        private void OpenCommunityExecute()
        {
            var fullInfo = ProtoService.GetSupergroupFull(_chat);
            if (fullInfo != null && fullInfo.CommunityId > 0)
            {
                NavigationService.Navigate(typeof(CommunityPage), fullInfo.CommunityId);
            }
        }
        private void StatisticsExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(ChatStatisticsPage), chat.Id);

            //var fullInfo = CacheService.GetSupergroupFull(chat);
            //if (fullInfo == null || !fullInfo.CanViewStatistics)
            //{
            //    return;
            //}

            //var response = await ProtoService.SendAsync(new GetChatStatisticsUrl(chat.Id, string.Empty));
            //if (response is ChatStatisticsUrl url)
            //{
            //    await Launcher.LaunchUriAsync(new Uri(url.Url));
            //}
        }

        public RelayCommand SystemCallCommand { get; }
        private void SystemCallExecute()
        {
            //var user = Item as TLUser;
            //if (user != null)
            //{
            //    if (ApiInformation.IsTypePresent("Windows.ApplicationModel.Calls.PhoneCallManager"))
            //    {
            //        PhoneCallManager.ShowPhoneCallUI($"+{user.Phone}", user.FullName);
            //    }
            //    else
            //    {
            //        // TODO
            //    }
            //}
        }

        public RelayCommand BlockCommand { get; }
        private async void BlockExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureBlockContact, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            ToggleIsBlocked(chat, true);
        }

        public RelayCommand UnblockCommand { get; }
        private async void UnblockExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureUnblockContact, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            ToggleIsBlocked(chat, false);
        }

        private void ToggleIsBlocked(Chat chat, bool blocked)
        {
            if (chat.Type is ChatTypePrivate privata)
            {
                ProtoService.Send(new SetMessageSenderBlockList(new MessageSenderUser(privata.UserId), blocked ? new BlockListMain() : null));
            }
            else if (chat.Type is ChatTypeSecret secret)
            {
                ProtoService.Send(new SetMessageSenderBlockList(new MessageSenderUser(secret.UserId), blocked ? new BlockListMain() : null));
            }
        }

        public RelayCommand ShareCommand { get; }
        private async void ShareExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
            {
                var user = ProtoService.GetUser(chat.Type is ChatTypePrivate privata ? privata.UserId : chat.Type is ChatTypeSecret secret ? secret.UserId : 0);
                if (user != null)
                {
                    await SharePopup.GetForCurrentView().ShowAsync(new InputMessageContact(new Telegram.Td.Api.Contact(user.PhoneNumber, user.FirstName, user.LastName, string.Empty, user.Id)));
                }
            }
        }

        public RelayCommand ReportCommand { get; }
        private async void ReportExecute()
        {
            var chat = _chat;
            if (_reportInProgress || chat == null || !chat.CanBeReported)
            {
                return;
            }

            _reportInProgress = true;
            var operation = ++_reportGeneration;
            var navigation = _chatGeneration;
            Func<bool> isCurrent = () => _reportInProgress
                && _reportGeneration == operation
                && _chatGeneration == navigation
                && _chat != null
                && _chat.Id == chat.Id
                && _chat.CanBeReported;

            try
            {
                var outcome = await ProfileReportProtocolRunner.RunAsync(
                    (optionId, text) => SendProfileReportRequestAsync(chat.Id, optionId, text),
                    step => SelectProfileReportOptionAsync(step, isCurrent),
                    step => RequestProfileReportTextAsync(step, isCurrent),
                    isCurrent);

                if (!isCurrent())
                {
                    return;
                }

                if (outcome.Kind == ProfileReportOutcomeKind.Completed)
                {
                    await ShowProfileReportMessageAsync(Strings.Resources.ReportChatSent, Strings.Resources.AppName, isCurrent);
                }
                else if (outcome.Kind == ProfileReportOutcomeKind.Failed)
                {
                    Logs.Logger.Warning(Logs.Target.API, "Profile report request failed: " + outcome.Message);
                    await ShowProfileReportMessageAsync(Strings.Resources.ErrorOccurred, Strings.Resources.ReportChat, isCurrent);
                }
                else if (outcome.Kind == ProfileReportOutcomeKind.MessagesRequired)
                {
                    Logs.Logger.Warning(Logs.Target.API, "Profile report requires selecting messages; no report was submitted.");
                    await ShowProfileReportMessageAsync(LocaleService.Current.GetString("ReportChatMessagesRequired"), Strings.Resources.ReportChat, isCurrent);
                }
            }
            catch (Exception ex)
            {
                Logs.Logger.Error(Logs.Target.API, "Report chat failed: " + ex.GetType().Name);
                if (isCurrent())
                {
                    await ShowProfileReportMessageAsync(Strings.Resources.ErrorOccurred, Strings.Resources.ReportChat, isCurrent);
                }
            }
            finally
            {
                if (_reportGeneration == operation)
                {
                    _reportInProgress = false;
                }
            }
        }

        private async Task<ProfileReportFlowStep> SendProfileReportRequestAsync(long chatId, byte[] optionId, string text)
        {
            var response = await ProtoService.SendAsync(new ReportChat(chatId, optionId ?? new byte[0], new long[0], text ?? string.Empty));
            if (response is ReportChatResultOptionRequired options)
            {
                var choices = (options.Options ?? new ReportOption[0])
                    .Where(x => x != null && x.Id != null && x.Id.Count > 0)
                    .Select(x => new ProfileReportOption(x.Id.ToArray(), x.Text ?? string.Empty))
                    .ToList();
                return ProfileReportFlowStep.OptionsRequired(options.Title, choices);
            }
            if (response is ReportChatResultTextRequired textRequired)
            {
                return ProfileReportFlowStep.TextRequired(textRequired.OptionId?.ToArray(), textRequired.IsOptional);
            }
            if (response is ReportChatResultOk)
            {
                return ProfileReportFlowStep.Success();
            }
            if (response is ReportChatResultMessagesRequired)
            {
                return ProfileReportFlowStep.SelectMessages();
            }
            if (response is Error error)
            {
                return ProfileReportFlowStep.Error("TDLib error code " + error.Code);
            }

            return ProfileReportFlowStep.Error(Strings.Resources.ErrorOccurred);
        }

        private async Task<ProfileReportOptionChoice> SelectProfileReportOptionAsync(ProfileReportFlowStep step, Func<bool> isCurrent)
        {
            var options = step.Options;
            if (options == null || options.Count == 0)
            {
                return null;
            }

            var items = options.Select(x => new SelectRadioItem(x, x.Text, false)).ToArray();
            var dialog = new SelectRadioPopup(true, items)
            {
                Title = string.IsNullOrWhiteSpace(step.Title) ? Strings.Resources.ReportChat : step.Title,
                PrimaryButtonText = Strings.Resources.OK,
                SecondaryButtonText = Strings.Resources.Cancel
            };
            var result = await dialog.ShowQueuedAsync(isCurrent);
            if (result != ContentDialogResult.Primary || !(dialog.SelectedIndex is ProfileReportOption selected))
            {
                return null;
            }

            return new ProfileReportOptionChoice(true, selected.Id);
        }

        private async Task<ProfileReportTextChoice> RequestProfileReportTextAsync(ProfileReportFlowStep step, Func<bool> isCurrent)
        {
            var input = new TextBox
            {
                PlaceholderText = Strings.Resources.ReportChatDescription,
                TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap,
                AcceptsReturn = true,
                MaxLength = 1024,
                MinHeight = 88,
                VerticalAlignment = Windows.UI.Xaml.VerticalAlignment.Stretch
            };
            var dialog = new ContentDialog
            {
                Style = Application.Current.Resources["ModernContentDialogStyle"] as Style,
                Title = Strings.Resources.ReportChat,
                Content = input,
                PrimaryButtonText = Strings.Resources.OK,
                SecondaryButtonText = Strings.Resources.Cancel,
                IsPrimaryButtonEnabled = step.IsOptional
            };
            input.TextChanged += (sender, args) =>
            {
                if (!step.IsOptional)
                {
                    dialog.IsPrimaryButtonEnabled = !string.IsNullOrWhiteSpace(input.Text);
                }
            };
            dialog.PrimaryButtonClick += (sender, args) =>
            {
                if (!step.IsOptional && string.IsNullOrWhiteSpace(input.Text))
                {
                    args.Cancel = true;
                }
            };

            var result = await dialog.ShowQueuedAsync(isCurrent);
            return new ProfileReportTextChoice(result == ContentDialogResult.Primary, input.Text);
        }

        private static async Task ShowProfileReportMessageAsync(string message, string title, Func<bool> isCurrent)
        {
            try
            {
                var dialog = new MessagePopup
                {
                    Title = title,
                    Message = message,
                    PrimaryButtonText = Strings.Resources.OK
                };
                await dialog.ShowQueuedAsync(isCurrent);
            }
            catch (Exception ex)
            {
                Logs.Logger.Error(Logs.Target.API, "Could not show profile report result: " + ex.GetType().Name);
            }
        }

        public RelayCommand CopyPhoneCommand { get; }
        private void CopyPhoneExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var user = CacheService.GetUser(chat);
            if (user == null)
            {
                return;
            }

            var dataPackage = new DataPackage();
            dataPackage.SetText($"+{user.PhoneNumber}");
            ClipboardEx.TrySetContent(dataPackage);
        }

        public RelayCommand CopyDescriptionCommand { get; }
        private void CopyDescriptionExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super)
            {
                var supergroup = CacheService.GetSupergroupFull(super.SupergroupId);
                if (supergroup == null)
                {
                    return;
                }

                var dataPackage = new DataPackage();
                dataPackage.SetText(supergroup.Description);
                ClipboardEx.TrySetContent(dataPackage);
            }
            else
            {
                var user = CacheService.GetUserFull(chat);
                if (user == null)
                {
                    return;
                }

                var dataPackage = new DataPackage();
                dataPackage.SetText(user.Bio.Text);
                ClipboardEx.TrySetContent(dataPackage);
            }
        }

        public RelayCommand CopyUsernameCommand { get; }
        private void CopyUsernameExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super)
            {
                var supergroup = CacheService.GetSupergroup(super.SupergroupId);
                if (supergroup == null)
                {
                    return;
                }

                var dataPackage = new DataPackage();
                dataPackage.SetText($"@{supergroup.GetActiveUsername()}");
                ClipboardEx.TrySetContent(dataPackage);
            }
            else
            {
                var user = CacheService.GetUser(chat);
                if (user == null)
                {
                    return;
                }

                var dataPackage = new DataPackage();
                dataPackage.SetText($"@{user.GetActiveUsername()}");
                ClipboardEx.TrySetContent(dataPackage);
            }
        }

        public RelayCommand CopyUsernameLinkCommand { get; }
        private void CopyUsernameLinkExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super)
            {
                var supergroup = CacheService.GetSupergroup(super.SupergroupId);
                if (supergroup == null)
                {
                    return;
                }

                var dataPackage = new DataPackage();
                dataPackage.SetText(MeUrlPrefixConverter.Convert(CacheService, supergroup.GetActiveUsername()));
                ClipboardEx.TrySetContent(dataPackage);
            }
            else
            {
                var user = CacheService.GetUser(chat);
                if (user == null)
                {
                    return;
                }

                var dataPackage = new DataPackage();
                dataPackage.SetText(MeUrlPrefixConverter.Convert(CacheService, user.GetActiveUsername()));
                ClipboardEx.TrySetContent(dataPackage);
            }
        }

        public RelayCommand SecretChatCommand { get; }
        private async void SecretChatExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureSecretChat, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate privata)
            {
                var response = await ProtoService.SendAsync(new CreateNewSecretChat(privata.UserId));
                if (response is Chat result)
                {
                    NavigationService.NavigateToChat(result);
                }
            }
        }

        public RelayCommand IdenticonCommand { get; }
        private void IdenticonExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(IdenticonPage), chat.Id);
        }

        public RelayCommand MigrateCommand { get; }
        private async void MigrateExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var confirm = await MessagePopup.ShowAsync(Strings.Resources.ConvertGroupInfo2 + "\n\n" + Strings.Resources.ConvertGroupInfo3, Strings.Resources.ConvertGroup, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            var warning = await MessagePopup.ShowAsync(Strings.Resources.ConvertGroupAlert, Strings.Resources.ConvertGroupAlertWarning, Strings.Resources.OK, Strings.Resources.Cancel);
            if (warning != ContentDialogResult.Primary)
            {
                return;
            }

            var response = await ProtoService.SendAsync(new UpgradeBasicGroupChatToSupergroupChat(chat.Id));
            if (response is Chat upgraded)
            {
                NavigationService.NavigateToChat(upgraded);
                NavigationService.RemoveSkip(1);
            }
        }

        public RelayCommand InviteCommand { get; }
        private async void InviteExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
            {
                var user = ProtoService.GetUser(chat);
                if (user == null)
                {
                    return;
                }

                await SharePopup.GetForCurrentView().ShowAsync(user);
            }
            else
            {
                var selected = await SharePopup.PickChatAsync(Strings.Resources.SelectContact);
                var user = CacheService.GetUser(selected);

                if (user == null)
                {
                    return;
                }

                var confirm = await MessagePopup.ShowAsync(string.Format(Strings.Resources.AddToTheGroup, user.GetFullName()), Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (confirm != ContentDialogResult.Primary)
                {
                    return;
                }

                var response = await ProtoService.SendAsync(new AddChatMember(chat.Id, user.Id, (int)CacheService.Options.ForwardedMessageCountMax));
                if (response is Error error)
                {

                }
            }
        }

        public RelayCommand ToggleMuteCommand { get; }
        private void ToggleMuteExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            _notificationsService.SetMuteFor(chat, CacheService.GetNotificationSettingsMuteFor(chat) > 0 ? 0 : 632053052);
        }

        #region Call

        public RelayCommand CallCommand { get; }
        private async void CallExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var user = CacheService.GetUser(chat);
            if (user == null)
            {
                return;
            }

            var full = CacheService.GetUserFull(chat);
            if (full == null || !full.CanBeCalled)
            {
                return;
            }

            var call = _voipService.ActiveCall;
            if (call != null)
            {
                var callUser = CacheService.GetUser(call.UserId);
                if (callUser != null && callUser.Id != user.Id)
                {
                    var confirm = await MessagePopup.ShowAsync(string.Format(Strings.Resources.VoipOngoingAlert, callUser.GetFullName(), user.GetFullName()), Strings.Resources.VoipOngoingAlertTitle, Strings.Resources.OK, Strings.Resources.Cancel);
                    if (confirm == ContentDialogResult.Primary)
                    {

                    }
                }
                else
                {
                    _voipService.Show();
                }

                return;
            }

            var fullInfo = CacheService.GetUserFull(user.Id);
            if (fullInfo != null && fullInfo.HasPrivateCalls)
            {
                await MessagePopup.ShowAsync(string.Format(Strings.Resources.CallNotAvailable, user.GetFullName()), Strings.Resources.VoipFailed, Strings.Resources.OK);
                return;
            }

            if (!await _voipService.EnsureMicrophonePermissionAsync())
            {
                return;
            }

            var response = await ProtoService.SendAsync(new CreateCall(user.Id, CallProtocolFactory.CreateModern(), false));
            if (response is Error error)
            {
                if (error.Code == 400 && error.Message.Equals("PARTICIPANT_VERSION_OUTDATED"))
                {
                    await MessagePopup.ShowAsync(string.Format(Strings.Resources.VoipPeerOutdated, user.GetFullName()), Strings.Resources.AppName, Strings.Resources.OK);
                }
                else if (error.Code == 400 && error.Message.Equals("USER_PRIVACY_RESTRICTED"))
                {
                    await MessagePopup.ShowAsync(string.Format(Strings.Resources.CallNotAvailable, user.GetFullName()), Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
        }

        #endregion

        public RelayCommand AddCommand { get; }
        private async void AddExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var user = CacheService.GetUser(chat);
            if (user == null)
            {
                return;
            }

            var fullInfo = CacheService.GetUserFull(chat);
            if (fullInfo == null)
            {
                return;
            }

            var dialog = new EditUserNamePopup(user.FirstName, user.LastName, fullInfo.NeedPhoneNumberPrivacyException);

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary)
            {
                ProtoService.Send(new AddContact(user.Id, new Telegram.Td.Api.ImportedContact { PhoneNumber = user.PhoneNumber, FirstName = dialog.FirstName, LastName = dialog.LastName, Note = null },
                    fullInfo.NeedPhoneNumberPrivacyException ? dialog.SharePhoneNumber : true));
            }
        }

        public RelayCommand EditCommand { get; }
        private void EditExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate own && own.UserId == ProtoService.Options.MyId)
            {
                NavigationService.Navigate(typeof(Amugram.Views.Desktop.DesktopSettingsProfilePage));
                return;
            }

            if (chat.Type is ChatTypeSupergroup || chat.Type is ChatTypeBasicGroup)
            {
                NavigationService.Navigate(typeof(SupergroupEditPage), chat.Id);
            }
            else if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
            {
                AddExecute();
            }
        }

        public RelayCommand DiscussCommand { get; }
        private async void DiscussExecute()
        {
            var chat = _chat;
            if (chat?.Type is ChatTypeSupergroup super && super.IsChannel)
                await OpenLinkedChatAsync(chat, super.SupergroupId);
        }

        private async Task OpenLinkedChatAsync(Chat chat, long supergroupId)
        {
            var generation = _chatGeneration;
            if (_linkedChatOpeningGeneration == generation) return;
            _linkedChatOpeningGeneration = generation;
            try
            {
                var fullInfo = CacheService.GetSupergroupFull(chat);
                if (fullInfo == null)
                    fullInfo = await ProtoService.SendAsync(new GetSupergroupFullInfo(supergroupId)) as SupergroupFullInfo;

                // A late response must never open a discussion over another profile.
                if (generation != _chatGeneration || _chat?.Id != chat.Id ||
                    fullInfo == null || fullInfo.LinkedChatId == 0) return;

                NavigationService.NavigateToChat(fullInfo.LinkedChatId);
            }
            catch (Exception)
            {
                if (generation == _chatGeneration && _chat?.Id == chat.Id)
                    await MessagePopup.ShowAsync(Strings.Resources.UnknownError, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally
            {
                if (_linkedChatOpeningGeneration == generation)
                    _linkedChatOpeningGeneration = -1;
            }
        }

        public RelayCommand DeleteCommand { get; }
        private async void DeleteExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var message = Strings.Resources.AreYouSureDeleteAndExit;
            if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
            {
                message = Strings.Resources.AreYouSureDeleteContact;
            }
            else if (chat.Type is ChatTypeSupergroup super)
            {
                message = super.IsChannel ? Strings.Resources.ChannelLeaveAlert : Strings.Resources.MegaLeaveAlert;
            }

            var confirm = await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            if (confirm == ContentDialogResult.Primary)
            {
                if (chat.Type is ChatTypePrivate privata)
                {
                    ProtoService.Send(new RemoveContacts(new[] { privata.UserId }));
                }
                else if (chat.Type is ChatTypeSecret secret)
                {
                    ProtoService.Send(new RemoveContacts(new[] { secret.UserId }));
                }
                else
                {
                    if (chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup)
                    {
                        await ProtoService.SendAsync(new LeaveChat(chat.Id));
                    }

                    ProtoService.Send(new DeleteChatHistory(chat.Id, true, false));
                }
            }

            //var user = _item as TLUser;
            //if (user == null)
            //{
            //    return;
            //}

            //var confirm = await MessagePopup.ShowAsync(Strings.Resources.AreYouSureDeleteContact, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
            //if (confirm != ContentDialogResult.Primary)
            //{
            //    return;
            //}

            //var response = await LegacyService.DeleteContactAsync(user.ToInputUser());
            //if (response.IsSucceeded)
            //{
            //    // TODO: delete from synced contacts

            //    Aggregator.Publish(new TLUpdateContactLink
            //    {
            //        UserId = response.Result.User.Id,
            //        MyLink = response.Result.MyLink,
            //        ForeignLink = response.Result.ForeignLink
            //    });

            //    user.RaisePropertyChanged(() => user.HasFirstName);
            //    user.RaisePropertyChanged(() => user.HasLastName);
            //    user.RaisePropertyChanged(() => user.FirstName);
            //    user.RaisePropertyChanged(() => user.LastName);
            //    user.RaisePropertyChanged(() => user.FullName);
            //    user.RaisePropertyChanged(() => user.DisplayName);

            //    user.RaisePropertyChanged(() => user.HasPhone);
            //    user.RaisePropertyChanged(() => user.Phone);

            //    RaisePropertyChanged(() => IsEditEnabled);
            //    RaisePropertyChanged(() => IsAddEnabled);

            //    var dialog = CacheService.GetDialog(_item.ToPeer());
            //    if (dialog != null)
            //    {
            //        dialog.RaisePropertyChanged(() => dialog.With);
            //    }
            //}
        }

        #region Set timer

        public RelayCommand SetTimerCommand { get; }
        private async void SetTimerExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var secretChat = CacheService.GetSecretChat(chat);
            if (secretChat == null)
            {
                return;
            }

            var dialog = new ChatTtlPopup(chat.Type is ChatTypeSecret);
            dialog.Value = chat.MessageAutoDeleteTime;

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            ProtoService.Send(new SetChatMessageAutoDeleteTime(chat.Id, dialog.Value));
        }

        #endregion

        #region Supergroup

        public RelayCommand AdminsCommand { get; }
        private void AdminsExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupAdministratorsPage), chat.Id);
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

        public RelayCommand KickedCommand { get; }
        private void KickedExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupPermissionsPage), chat.Id);
        }

        public RelayCommand MembersCommand { get; }
        private void MembersExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupMembersPage), chat.Id);
        }

        public virtual ChatMemberCollection CreateMembers(long supergroupId)
        {
            return new ChatMemberCollection(ProtoService, supergroupId, new SupergroupMembersFilterRecent());
        }

        public void Find(string query)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup supergroup)
            {
                Search = new ChatMemberCollection(ProtoService, supergroup.SupergroupId, new SupergroupMembersFilterSearch(query));
            }
            else if (chat.Type is ChatTypeBasicGroup basicGroup)
            {
                Search = new ChatMemberCollection(ProtoService, chat.Id, query, new ChatMembersFilterMembers());
            }
        }

        private ChatMemberCollection _search;
        public ChatMemberCollection Search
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

        #endregion

        #region Context menu

        public RelayCommand<ChatMember> MemberPromoteCommand { get; }
        private void MemberPromoteExecute(ChatMember member)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupEditAdministratorPage), state: NavigationState.GetChatMember(chat.Id, member.MemberId));
        }

        public RelayCommand<ChatMember> MemberRestrictCommand { get; }
        private void MemberRestrictExecute(ChatMember member)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupEditRestrictedPage), state: NavigationState.GetChatMember(chat.Id, member.MemberId));
        }

        public RelayCommand<ChatMember> MemberRemoveCommand { get; }
        private async void MemberRemoveExecute(ChatMember member)
        {
            var chat = _chat;
            if (chat == null || _members == null)
            {
                return;
            }

            var index = _members.IndexOf(member);

            _members.Remove(member);

            var response = await ProtoService.SendAsync(new SetChatMemberStatus(chat.Id, member.MemberId, new ChatMemberStatusBanned()));
            if (response is Error)
            {
                _members.Insert(index, member);
            }
        }

        #endregion



        public void OpenPersonalChat(Chat chat)
        {
            if (chat != null) NavigationService.NavigateToChat(chat);
        }

        private int _profileLinkNavigationVersion;

        public async void OpenUsername(string username)
        {
            if (string.IsNullOrWhiteSpace(username)) return;
            var version = ++_profileLinkNavigationVersion;
            var response = await ProtoService.SendAsync(new SearchPublicChat(username));
            if (version != _profileLinkNavigationVersion) return;
            if (response is Chat chat)
            {
                if (chat.Type is ChatTypePrivate privata)
                {
                    var user = ProtoService.GetUser(privata.UserId);
                    if (user?.Type is UserTypeBot)
                    {
                        NavigationService.NavigateToChat(chat);
                    }
                    else
                    {
                        NavigationService.Navigate(typeof(ProfilePage), chat.Id);
                    }
                }
                else
                {
                    NavigationService.NavigateToChat(chat);
                }
            }
        }

        public async void OpenUser(long userId)
        {
            if (userId == 0) return;
            var version = ++_profileLinkNavigationVersion;
            var response = await ProtoService.SendAsync(new CreatePrivateChat(userId, false));
            if (version != _profileLinkNavigationVersion) return;
            if (response is Chat chat)
            {
                var user = ProtoService.GetUser(userId);
                if (user?.Type is UserTypeBot)
                {
                    NavigationService.NavigateToChat(chat);
                }
                else
                {
                    NavigationService.Navigate(typeof(ProfilePage), chat.Id);
                }
            }
        }

        public async void OpenUrl(string url, bool untrust)
        {
            if (MessageHelper.TryCreateUri(url, out Uri uri))
            {
                if (MessageHelper.IsTelegramUrl(uri))
                {
                    MessageHelper.OpenTelegramUrl(ProtoService, NavigationService, uri, Chat?.Id ?? 0L);
                }
                else
                {
                    //if (message?.Media is TLMessageMediaWebPage webpageMedia)
                    //{
                    //    if (webpageMedia.LinkPreview is TLWebPage LinkPreview && LinkPreview.HasCachedPage && LinkPreview.Url.Equals(navigation))
                    //    {
                    //        var service = WindowWrapper.Current().NavigationServices.GetByFrameId("Main");
                    //        if (service != null)
                    //        {
                    //            service.Navigate(typeof(InstantPage), webpageMedia);
                    //            return;
                    //        }
                    //    }
                    //}

                    if (untrust)
                    {
                        var confirm = await MessagePopup.ShowAsync(string.Format(Strings.Resources.OpenUrlAlert, url), Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                        if (confirm != ContentDialogResult.Primary)
                        {
                            return;
                        }
                    }

                    try
                    {
                        await Windows.System.Launcher.LaunchUriAsync(uri);
                    }
                    catch { }
                }
            }
        }
    }

    public class ChatMemberCollection : IncrementalCollection<ChatMember>
    {
        private readonly IProtoService _protoService;
        private readonly long _chatId;
        private readonly ChatMembersFilter _filter2;
        private readonly string _query;

        private readonly long _supergroupId;
        private readonly SupergroupMembersFilter _filter;

        private bool _hasMore;

        public ChatMemberCollection(IProtoService protoService, long chatId, string query, ChatMembersFilter filter)
        {
            _protoService = protoService;
            _chatId = chatId;
            _filter2 = filter;
            _query = query;
            _hasMore = true;
        }

        public ChatMemberCollection(IProtoService protoService, long supergroupId, SupergroupMembersFilter filter)
        {
            _protoService = protoService;
            _supergroupId = supergroupId;
            _filter = filter;
            _hasMore = true;
        }

        public override async Task<IList<ChatMember>> LoadDataAsync()
        {
            if (_chatId != 0)
            {
                var response = await _protoService.SendAsync(new SearchChatMembers(_chatId, _query, 200, _filter2));
                if (response is ChatMembers members)
                {
                    _hasMore = false;

                    if (_filter2 == null || _filter2 is ChatMembersFilterMembers)
                    {
                        return members.Members.OrderBy(x => x, new ChatMemberComparer(_protoService, true)).ToArray();
                    }

                    return members.Members;
                }
            }
            else
            {
                var response = await _protoService.SendAsync(new GetSupergroupMembers(_supergroupId, _filter, Count, 200));
                if (response is ChatMembers members)
                {
                    if (members.Members.Count < 200)
                    {
                        _hasMore = false;
                    }

                    if ((_filter == null || _filter is SupergroupMembersFilterRecent) && Count == 0 && members.TotalCount <= 200)
                    {
                        return members.Members.OrderBy(x => x, new ChatMemberComparer(_protoService, true)).ToArray();
                    }

                    return members.Members;
                }
            }

            return new ChatMember[0];
        }

        protected override bool GetHasMoreItems()
        {
            return _hasMore;
        }
    }

    public class ChatMemberGroupedCollection : IncrementalCollection<object>
    {
        private readonly IProtoService _protoService;
        private readonly long _chatId;
        private readonly string _query;

        private readonly long _supergroupId;
        private SupergroupMembersFilter _filter;
        private int _offset;

        private bool _group;

        private bool _hasMore;

        public ChatMemberGroupedCollection(IProtoService protoService, long chatId, string query, bool group)
        {
            _protoService = protoService;
            _chatId = chatId;
            _query = query;
            _hasMore = true;
            _group = group;
        }

        public ChatMemberGroupedCollection(IProtoService protoService, long supergroupId, bool group)
        {
            _protoService = protoService;
            _supergroupId = supergroupId;
            _filter = group ? new SupergroupMembersFilterContacts() : null;
            _hasMore = true;
            _group = group;
        }

        public override async Task<IList<object>> LoadDataAsync()
        {
            if (_chatId != 0)
            {
                var response = await _protoService.SendAsync(new SearchChatMembers(_chatId, _query, 200, null));
                if (response is ChatMembers members)
                {
                    _hasMore = false;

                    return members.Members.OrderBy(x => x, new ChatMemberComparer(_protoService, true)).ToArray();
                }
            }
            else
            {
                if (_group)
                {

                    var response = await _protoService.SendAsync(new GetSupergroupMembers(_supergroupId, _filter, _offset, 200));
                    if (response is ChatMembers members)
                    {

                        List<ChatMember> items;
                        if ((_filter == null || _filter is SupergroupMembersFilterRecent) && _offset == 0 && members.TotalCount <= 200)
                        {
                            items = members.Members.OrderBy(x => x, new ChatMemberComparer(_protoService, true)).ToList();
                        }
                        else
                        {
                            items = members.Members.ToList();
                        }

                        for (int i = 0; i < items.Count; i++)
                        {
                            var already = this.OfType<ChatMember>().FirstOrDefault(x => x.MemberId.IsEqual(items[i].MemberId));
                            if (already != null)
                            {
                                items.RemoveAt(i);
                                i--;
                            }
                        }

                        string title = null;
                        if (_offset == 0)
                        {
                            switch (_filter)
                            {
                                case SupergroupMembersFilterContacts contacts:
                                    title = Strings.Resources.GroupContacts;
                                    break;
                                case SupergroupMembersFilterBots bots:
                                    title = Strings.Resources.ChannelBots;
                                    break;
                                case SupergroupMembersFilterAdministrators administrators:
                                    title = Strings.Resources.ChannelAdministrators;
                                    break;
                                case SupergroupMembersFilterRecent recent:
                                    title = Strings.Resources.ChannelOtherMembers;
                                    break;
                            }
                        }



                        _offset += members.Members.Count;

                        if (members.Members.Count < 200)
                        {
                            switch (_filter)
                            {
                                case SupergroupMembersFilterContacts contacts:
                                    _filter = new SupergroupMembersFilterBots();
                                    _offset = 0;
                                    break;
                                case SupergroupMembersFilterBots bots:
                                    _filter = new SupergroupMembersFilterAdministrators();
                                    _offset = 0;
                                    break;
                                case SupergroupMembersFilterAdministrators administrators:
                                    _filter = new SupergroupMembersFilterRecent();
                                    _offset = 0;
                                    break;
                                case SupergroupMembersFilterRecent recent:
                                    _hasMore = false;
                                    break;
                            }
                        }

                        if (title != null && items.Count > 0)
                        {
                            return new object[] { title }.Union(items).ToArray();
                        }
                        else
                        {
                            return items.Cast<object>().ToArray();
                        }
                    }
                }
                else
                {
                    var response = await _protoService.SendAsync(new GetSupergroupMembers(_supergroupId, _filter, Count, 200));
                    if (response is ChatMembers members)
                    {
                        if (members.Members.Count < 200)
                        {
                            _hasMore = false;
                        }

                        if ((_filter == null || _filter is SupergroupMembersFilterRecent) && Count == 0 && members.TotalCount <= 200)
                        {
                            return members.Members.OrderBy(x => x, new ChatMemberComparer(_protoService, true)).ToArray();
                        }

                        return members.Members.Cast<object>().ToArray();
                    }
                }
            }

            return new ChatMember[0];
        }

        protected override bool GetHasMoreItems()
        {
            return _hasMore;
        }
    }

    public class ChatMemberComparer : IComparer<ChatMember>
    {
        private readonly IProtoService _protoService;
        private readonly bool _epoch;

        public ChatMemberComparer(IProtoService protoService, bool epoch)
        {
            _protoService = protoService;
            _epoch = epoch;
        }

        public int Compare(ChatMember x, ChatMember y)
        {
            _protoService.TryGetUser(x.MemberId, out User xUser);
            _protoService.TryGetUser(y.MemberId, out User yUser);

            if (xUser == null || yUser == null)
            {
                return -1;
            }

            if (_epoch)
            {
                var epoch = LastSeenConverter.GetIndex(yUser).CompareTo(LastSeenConverter.GetIndex(xUser));
                if (epoch == 0)
                {
                    var fullName = xUser.FirstName.CompareTo(yUser.FirstName);
                    if (fullName == 0)
                    {
                        return yUser.Id.CompareTo(xUser.Id);
                    }

                    return fullName;
                }

                return epoch;
            }
            else
            {
                var fullName = xUser.FirstName.CompareTo(yUser.FirstName);
                if (fullName == 0)
                {
                    return yUser.Id.CompareTo(xUser.Id);
                }

                return fullName;
            }
        }
    }

    // BEGIN PROFILE REPORT FLOW TESTABLE CONTRACT
    // The TDLib report endpoint is a user-confirmed multi-step protocol. Keep
    // orchestration independent from XAML and network so it can be exercised
    // with an in-memory mock without sending a real report.
    internal enum ProfileReportStepKind
    {
        Options,
        Text,
        Completed,
        MessagesRequired,
        Failed
    }

    internal enum ProfileReportOutcomeKind
    {
        Completed,
        Cancelled,
        MessagesRequired,
        Failed
    }

    internal sealed class ProfileReportOption
    {
        public ProfileReportOption(byte[] id, string text)
        {
            Id = id;
            Text = text ?? string.Empty;
        }

        public byte[] Id { get; private set; }
        public string Text { get; private set; }
    }

    internal sealed class ProfileReportFlowStep
    {
        private ProfileReportFlowStep(ProfileReportStepKind kind)
        {
            Kind = kind;
        }

        public ProfileReportStepKind Kind { get; private set; }
        public string Title { get; private set; }
        public IList<ProfileReportOption> Options { get; private set; }
        public byte[] OptionId { get; private set; }
        public bool IsOptional { get; private set; }
        public string Message { get; private set; }

        public static ProfileReportFlowStep OptionsRequired(string title, IList<ProfileReportOption> options)
        {
            return new ProfileReportFlowStep(ProfileReportStepKind.Options) { Title = title, Options = options };
        }

        public static ProfileReportFlowStep TextRequired(byte[] optionId, bool isOptional)
        {
            return new ProfileReportFlowStep(ProfileReportStepKind.Text) { OptionId = optionId, IsOptional = isOptional };
        }

        public static ProfileReportFlowStep Success()
        {
            return new ProfileReportFlowStep(ProfileReportStepKind.Completed);
        }

        public static ProfileReportFlowStep SelectMessages()
        {
            return new ProfileReportFlowStep(ProfileReportStepKind.MessagesRequired);
        }

        public static ProfileReportFlowStep Error(string message)
        {
            return new ProfileReportFlowStep(ProfileReportStepKind.Failed) { Message = message };
        }
    }

    internal sealed class ProfileReportOptionChoice
    {
        public ProfileReportOptionChoice(bool confirmed, byte[] optionId)
        {
            Confirmed = confirmed;
            OptionId = optionId;
        }

        public bool Confirmed { get; private set; }
        public byte[] OptionId { get; private set; }
    }

    internal sealed class ProfileReportTextChoice
    {
        public ProfileReportTextChoice(bool confirmed, string text)
        {
            Confirmed = confirmed;
            Text = text ?? string.Empty;
        }

        public bool Confirmed { get; private set; }
        public string Text { get; private set; }
    }

    internal sealed class ProfileReportOutcome
    {
        public ProfileReportOutcome(ProfileReportOutcomeKind kind, string message = null)
        {
            Kind = kind;
            Message = message;
        }

        public ProfileReportOutcomeKind Kind { get; private set; }
        public string Message { get; private set; }
    }

    internal static class ProfileReportProtocolRunner
    {
        public static async Task<ProfileReportOutcome> RunAsync(
            Func<byte[], string, Task<ProfileReportFlowStep>> sendAsync,
            Func<ProfileReportFlowStep, Task<ProfileReportOptionChoice>> chooseOptionAsync,
            Func<ProfileReportFlowStep, Task<ProfileReportTextChoice>> enterTextAsync,
            Func<bool> isCurrent)
        {
            if (sendAsync == null || chooseOptionAsync == null || enterTextAsync == null || isCurrent == null)
            {
                return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, "Invalid report flow.");
            }

            var optionId = new byte[0];
            var text = string.Empty;
            for (var index = 0; index < 8; index++)
            {
                if (!isCurrent())
                {
                    return new ProfileReportOutcome(ProfileReportOutcomeKind.Cancelled);
                }

                ProfileReportFlowStep step;
                try
                {
                    step = await sendAsync(optionId, text);
                }
                catch (Exception ex)
                {
                    return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, ex.GetType().Name);
                }

                if (!isCurrent())
                {
                    return new ProfileReportOutcome(ProfileReportOutcomeKind.Cancelled);
                }
                if (step == null)
                {
                    return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, "TDLib returned no report result.");
                }

                if (step.Kind == ProfileReportStepKind.Completed)
                {
                    return new ProfileReportOutcome(ProfileReportOutcomeKind.Completed);
                }
                if (step.Kind == ProfileReportStepKind.MessagesRequired)
                {
                    return new ProfileReportOutcome(ProfileReportOutcomeKind.MessagesRequired);
                }
                if (step.Kind == ProfileReportStepKind.Failed)
                {
                    return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, step.Message);
                }
                if (step.Kind == ProfileReportStepKind.Options)
                {
                    if (step.Options == null || step.Options.Count == 0)
                    {
                        return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, "TDLib returned no report options.");
                    }

                    var choice = await chooseOptionAsync(step);
                    if (!isCurrent())
                    {
                        return new ProfileReportOutcome(ProfileReportOutcomeKind.Cancelled);
                    }
                    if (choice == null || !choice.Confirmed)
                    {
                        return new ProfileReportOutcome(ProfileReportOutcomeKind.Cancelled);
                    }
                    if (choice.OptionId == null || choice.OptionId.Length == 0)
                    {
                        return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, "The selected report option has no identifier.");
                    }

                    optionId = choice.OptionId;
                    text = string.Empty;
                    continue;
                }
                if (step.Kind == ProfileReportStepKind.Text)
                {
                    if (step.OptionId == null || step.OptionId.Length == 0)
                    {
                        return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, "TDLib requested text without a report option.");
                    }

                    var choice = await enterTextAsync(step);
                    if (!isCurrent())
                    {
                        return new ProfileReportOutcome(ProfileReportOutcomeKind.Cancelled);
                    }
                    if (choice == null || !choice.Confirmed || (!step.IsOptional && string.IsNullOrWhiteSpace(choice.Text)))
                    {
                        return new ProfileReportOutcome(ProfileReportOutcomeKind.Cancelled);
                    }

                    optionId = step.OptionId;
                    text = choice.Text ?? string.Empty;
                    continue;
                }

                return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, "Unsupported TDLib report response.");
            }

            return new ProfileReportOutcome(ProfileReportOutcomeKind.Failed, "The report flow exceeded its step limit.");
        }
    }
    // END PROFILE REPORT FLOW TESTABLE CONTRACT
}
