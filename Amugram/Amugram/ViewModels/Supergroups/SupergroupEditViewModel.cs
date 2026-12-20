using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.Views.Popups;
using Amugram.Views.Communities;
using Amugram.Views.Supergroups;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.Storage;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;
using static Amugram.Services.GenerationService;

namespace Amugram.ViewModels.Supergroups
{
    public class SupergroupEditViewModel : TLViewModelBase,
        IDelegable<ISupergroupEditDelegate>,
        IHandle<UpdateFile>,
        IHandle<UpdateChatPhoto>,
        IHandle<UpdateSupergroup>,
        IHandle<UpdateSupergroupFullInfo>,
        IHandle<UpdateBasicGroup>,
        IHandle<UpdateBasicGroupFullInfo>,
        IHandle<UpdateChatHasWelcomeMessages>
    {
        public ISupergroupEditDelegate Delegate { get; set; }

        public SupergroupEditViewModel(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            EditTypeCommand = new RelayCommand(EditTypeExecute);
            EditHistoryCommand = new RelayCommand(EditHistoryExecute);
            EditLinkedChatCommand = new RelayCommand(EditLinkedChatExecute);
            EditStickerSetCommand = new RelayCommand(EditStickerSetExecute);
            EditPhotoCommand = new RelayCommand<StorageMedia>(EditPhotoExecute);
            DeletePhotoCommand = new RelayCommand(DeletePhotoExecute);
            CommunityCommand = new RelayCommand(CommunityExecute);

            RevokeCommand = new RelayCommand(RevokeExecute);
            DeleteCommand = new RelayCommand(DeleteExecute);

            SendCommand = new RelayCommand(SendExecute);

            MembersCommand = new RelayCommand(MembersExecute);
            AdminsCommand = new RelayCommand(AdminsExecute);
            BannedCommand = new RelayCommand(BannedExecute);
            KickedCommand = new RelayCommand(KickedExecute);
            EventLogCommand = new RelayCommand(EventLogExecute);
            WelcomeMessagesCommand = new RelayCommand(WelcomeMessagesExecute);
        }

        protected Chat _chat;
        public Chat Chat
        {
            get { return _chat; }
            set
            {
                if (Set(ref _chat, value))
                {
                    HasWelcomeMessages = value?.HasWelcomeMessages == true;
                    RaisePropertyChanged(nameof(CanManageWelcomeMessages));
                }
            }
        }

        private bool _hasWelcomeMessages;
        public bool HasWelcomeMessages
        {
            get { return _hasWelcomeMessages; }
            private set { Set(ref _hasWelcomeMessages, value); }
        }

        public bool CanManageWelcomeMessages
        {
            get
            {
                var supergroup = _chat?.Type as ChatTypeSupergroup;
                if (supergroup == null)
                {
                    return false;
                }

                var group = ProtoService.GetSupergroup(supergroup.SupergroupId);
                if (group?.Status is ChatMemberStatusCreator)
                {
                    return true;
                }

                var administrator = group?.Status as ChatMemberStatusAdministrator;
                return administrator?.Rights?.CanSendWelcomeMessages == true;
            }
        }

        private string _title;
        public string Title
        {
            get { return _title; }
            set { Set(ref _title, value); }
        }

        private string _about;
        public string About
        {
            get { return _about; }
            set { Set(ref _about, value); }
        }

        private bool _isSignatures;
        public bool IsSignatures
        {
            get { return _isSignatures; }
            set { Set(ref _isSignatures, value); }
        }

        private bool _isAllHistoryAvailable;
        public bool IsAllHistoryAvailable
        {
            get { return _isAllHistoryAvailable; }
            set { Set(ref _isAllHistoryAvailable, value); }
        }

        private long _communityId;
        public long CommunityId
        {
            get { return _communityId; }
            set { Set(ref _communityId, value); }
        }

        #region Initialize

        public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        {
            var chatId = (long)parameter;

            Chat = ProtoService.GetChat(chatId);

            var chat = _chat;
            if (chat == null)
            {
                return Task.CompletedTask;
            }

            Aggregator.Subscribe(this);
            Delegate?.UpdateChat(chat);

            if (chat.Type is ChatTypeSupergroup super)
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

            return Task.CompletedTask;
        }

        public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)
        {
            Aggregator.Unsubscribe(this);
            return Task.CompletedTask;
        }

        public void Handle(UpdateFile update)
        {
            var chat = _chat;
            if (chat?.Photo == null)
            {
                return;
            }

            if (update.File.Local.IsDownloadingCompleted && chat.Photo.UpdateFile(update.File))
            {
                BeginOnUIThread(() => Delegate?.UpdateChatPhoto(chat));
            }
        }

        public void Handle(UpdateChatPhoto update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Id == update.ChatId)
            {
                BeginOnUIThread(() => Delegate?.UpdateChatPhoto(chat));
            }
        }

        public void Handle(UpdateSupergroup update)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup super && super.SupergroupId == update.Supergroup.Id)
            {
                BeginOnUIThread(() => Delegate?.UpdateSupergroup(chat, update.Supergroup));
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

        public void Handle(UpdateChatHasWelcomeMessages update)
        {
            var chat = _chat;
            if (chat == null || chat.Id != update.ChatId)
            {
                return;
            }

            BeginOnUIThread(() =>
            {
                HasWelcomeMessages = update.HasWelcomeMessages;
                Delegate?.UpdateChat(chat);
            });
        }

        #endregion

        public RelayCommand SendCommand { get; }
        private async void SendExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var about = _about.Format();
            var title = _title.Trim();
            string oldAbout = null;
            Supergroup supergroup = null;
            SupergroupFullInfo fullInfo = null;

            if (chat.Type is ChatTypeSupergroup)
            {
                var item = ProtoService.GetSupergroup(chat);
                var cache = ProtoService.GetSupergroupFull(chat);

                if (item == null || cache == null)
                {
                    return;
                }

                oldAbout = cache.Description;
                supergroup = item;
                fullInfo = cache;

                if (item.IsChannel && _isSignatures != item.SignMessages)
                {
                    var response = await ProtoService.SendAsync(new ToggleSupergroupSignMessages(item.Id, _isSignatures, false));
                    if (response is Error)
                    {
                        // TODO:
                    }
                }
            }
            else if (chat.Type is ChatTypeBasicGroup basicGroup)
            {
                var item = ProtoService.GetBasicGroup(basicGroup.BasicGroupId);
                var cache = ProtoService.GetBasicGroupFull(basicGroup.BasicGroupId);

                oldAbout = cache.Description;
            }

            if (!string.Equals(title, chat.Title))
            {
                var response = await ProtoService.SendAsync(new SetChatTitle(chat.Id, title));
                if (response is Error)
                {
                    // TODO:
                }
            }

            if (!string.Equals(about, oldAbout))
            {
                var response = await ProtoService.SendAsync(new SetChatDescription(chat.Id, about));
                if (response is Error)
                {
                    // TODO:
                }
            }

            if (_isAllHistoryAvailable && chat.Type is ChatTypeBasicGroup)
            {
                var response = await ProtoService.SendAsync(new UpgradeBasicGroupChatToSupergroupChat(chat.Id));
                if (response is Chat result && result.Type is ChatTypeSupergroup super)
                {
                    chat = result;
                    supergroup = await ProtoService.SendAsync(new GetSupergroup(super.SupergroupId)) as Supergroup;
                    fullInfo = await ProtoService.SendAsync(new GetSupergroupFullInfo(super.SupergroupId)) as SupergroupFullInfo;
                }
                else if (response is Error)
                {
                    // TODO:
                }
            }

            if (supergroup != null && fullInfo != null && _isAllHistoryAvailable != fullInfo.IsAllHistoryAvailable)
            {
                var response = await ProtoService.SendAsync(new ToggleSupergroupIsAllHistoryAvailable(supergroup.Id, _isAllHistoryAvailable));
                if (response is Error)
                {
                    // TODO:
                }
            }

            NavigationService.GoBack();
        }

        public RelayCommand<StorageMedia> EditPhotoCommand { get; }
        private async void EditPhotoExecute(StorageMedia file)
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            if (file is StorageVideo media)
            {
                var props = await media.File.Properties.GetVideoPropertiesAsync();

                var duration = media.EditState.TrimStopTime - media.EditState.TrimStartTime;
                var seconds = duration.TotalSeconds;

                var conversion = new VideoConversion();
                conversion.Mute = true;
                conversion.TrimStartTime = media.EditState.TrimStartTime;
                conversion.TrimStopTime = media.EditState.TrimStartTime + TimeSpan.FromSeconds(Math.Min(seconds, 9.9));
                conversion.Transcode = true;
                conversion.Transform = true;
                //conversion.Rotation = file.EditState.Rotation;
                conversion.OutputSize = new Size(640, 640);
                //conversion.Mirror = transform.Mirror;
                conversion.CropRectangle = new Rect(
                    media.EditState.Rectangle.X * props.Width,
                    media.EditState.Rectangle.Y * props.Height,
                    media.EditState.Rectangle.Width * props.Width,
                    media.EditState.Rectangle.Height * props.Height);

                var rectangle = conversion.CropRectangle;
                rectangle.Width = Math.Min(conversion.CropRectangle.Width, conversion.CropRectangle.Height);
                rectangle.Height = rectangle.Width;

                conversion.CropRectangle = rectangle;

                var generated = await media.File.ToGeneratedAsync(ConversionType.Transcode, JsonConvert.SerializeObject(conversion));
                var response = await ProtoService.SendAsync(new SetChatPhoto(chat.Id, new InputChatPhotoAnimation(generated, 0)));
            }
            else if (file is StoragePhoto photo)
            {
                var generated = await photo.File.ToGeneratedAsync(ConversionType.Compress, JsonConvert.SerializeObject(photo.EditState));
                var response = await ProtoService.SendAsync(new SetChatPhoto(chat.Id, new InputChatPhotoStatic(generated)));
            }
        }

        public RelayCommand DeletePhotoCommand { get; }
        private async void DeletePhotoExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var response = await ProtoService.SendAsync(new SetChatPhoto(chat.Id, null));
            if (response is Error)
            {
                // TODO:
            }
        }

        public RelayCommand EditTypeCommand { get; }
        private void EditTypeExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupEditTypePage), chat.Id);
        }

        public RelayCommand EditHistoryCommand { get; }
        private async void EditHistoryExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var initialValue = false;

            if (chat.Type is ChatTypeSupergroup)
            {
                var supergroup = CacheService.GetSupergroup(chat);
                if (supergroup == null)
                {
                    return;
                }

                var full = CacheService.GetSupergroupFull(chat);
                if (full == null)
                {
                    return;
                }

                initialValue = full.IsAllHistoryAvailable;
            }

            var items = new[]
            {
                new SelectRadioItem(true, Strings.Resources.ChatHistoryVisible, initialValue) { Footer = Strings.Resources.ChatHistoryVisibleInfo },
                new SelectRadioItem(false, Strings.Resources.ChatHistoryHidden, !initialValue) { Footer = Strings.Resources.ChatHistoryHiddenInfo }
            };

            var dialog = new SelectRadioPopup(items);
            dialog.Title = Strings.Resources.ChatHistory;
            dialog.PrimaryButtonText = Strings.Resources.OK;
            dialog.SecondaryButtonText = Strings.Resources.Cancel;

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm == ContentDialogResult.Primary && dialog.SelectedIndex is bool index)
            {
                IsAllHistoryAvailable = index;
            }
        }

        public RelayCommand EditStickerSetCommand { get; }
        private void EditStickerSetExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(SupergroupEditStickerSetPage), chat.Id);
        }

        public RelayCommand EditLinkedChatCommand { get; }
        private void EditLinkedChatExecute()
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

            NavigationService.Navigate(typeof(SupergroupEditLinkedChatPage), chat.Id);
        }

        public RelayCommand CommunityCommand { get; }
        private bool _creatingCommunity;

        private async void CommunityExecute()
        {
            var chat = _chat;
            if (chat == null || !(chat.Type is ChatTypeSupergroup))
            {
                return;
            }

            if (CommunityId > 0)
            {
                NavigationService.Navigate(typeof(CommunityPage), CommunityId);
                return;
            }

            var group = ProtoService.GetSupergroup(chat);
            if (!(group?.Status is ChatMemberStatusCreator))
            {
                return;
            }

            if (_creatingCommunity)
            {
                return;
            }

            _creatingCommunity = true;
            try
            {
                await CreateCommunityAsync(chat);
            }
            finally
            {
                _creatingCommunity = false;
            }
        }

        public RelayCommand WelcomeMessagesCommand { get; }

        private async void WelcomeMessagesExecute()
        {
            var chat = _chat;
            if (chat == null || !CanManageWelcomeMessages)
            {
                return;
            }

            var popup = new WelcomeMessagesPopup(ProtoService, Aggregator, chat);
            await popup.ShowQueuedAsync(NavigationService);
        }

        private async Task CreateCommunityAsync(Chat chat)
        {
            var name = new TextBox
            {
                MaxLength = 128,
                PlaceholderText = LocaleService.Current.GetString("CommunityNamePlaceholder"),
                Header = LocaleService.Current.GetString("CommunityNamePlaceholder")
            };
            var hidden = new ToggleSwitch
            {
                Header = LocaleService.Current.GetString("CommunityHideInitialChat"),
                IsOn = false
            };
            var info = new TextBlock
            {
                Text = LocaleService.Current.GetString("CommunityHideInitialChatInfo"),
                TextWrapping = TextWrapping.Wrap,
                FontSize = 12
            };
            var validation = new TextBlock
            {
                Text = LocaleService.Current.GetString("CommunityNameRequired"),
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed
            };
            var content = new StackPanel();
            content.Children.Add(name);
            content.Children.Add(hidden);
            content.Children.Add(info);
            content.Children.Add(validation);

            var dialog = new ContentDialog
            {
                Title = LocaleService.Current.GetString("CommunityCreateTitle"),
                Content = content,
                PrimaryButtonText = LocaleService.Current.GetString("Create"),
                SecondaryButtonText = LocaleService.Current.GetString("Cancel"),
                DefaultButton = ContentDialogButton.Primary
            };
            dialog.PrimaryButtonClick += (sender, args) =>
            {
                if (string.IsNullOrWhiteSpace(name.Text))
                {
                    args.Cancel = true;
                    validation.Visibility = Visibility.Visible;
                    name.Focus(FocusState.Programmatic);
                }
            };

            var confirm = await dialog.ShowAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(name.Text))
            {
                return;
            }

            try
            {
                var response = await ProtoService.SendAsync(new CreateCommunity(name.Text.Trim(), chat.Id, hidden.IsOn));
                if (response is CommunityId communityId)
                {
                    CommunityId = communityId.Id;
                    NavigationService.Navigate(typeof(CommunityPage), communityId.Id);
                }
                else if (response is Error error)
                {
                    await MessagePopup.ShowAsync(error.Message, LocaleService.Current.GetString("AppName"),
                        LocaleService.Current.GetString("OK"));
                }
                else
                {
                    await MessagePopup.ShowAsync(LocaleService.Current.GetString("CommunityCreateError"),
                        LocaleService.Current.GetString("AppName"), LocaleService.Current.GetString("OK"));
                }
            }
            catch (Exception exception)
            {
                await MessagePopup.ShowAsync(exception.Message, LocaleService.Current.GetString("AppName"),
                    LocaleService.Current.GetString("OK"));
            }
        }

        public RelayCommand RevokeCommand { get; }
        private async void RevokeExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var confirm = await MessagePopup.ShowAsync(Strings.Resources.RevokeAlert, Strings.Resources.RevokeLink, Strings.Resources.RevokeButton, Strings.Resources.Cancel);
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            //ProtoService.Send(new GenerateChatInviteLink(chat.Id));
        }

        public RelayCommand DeleteCommand { get; }
        private async void DeleteExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            var updated = await ProtoService.SendAsync(new GetChat(chat.Id)) as Chat ?? chat;
            var dialog = new DeleteChatPopup(ProtoService, updated, null, false, true);

            var confirm = await dialog.ShowQueuedAsync();
            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            Function function;
            if (chat.Type is ChatTypeSupergroup)
            {
                function = new DeleteChat(chat.Id);
            }
            else
            {
                await ProtoService.SendAsync(new LeaveChat(chat.Id));
                function = new DeleteChatHistory(chat.Id, true, false);
            }

            var response = await ProtoService.SendAsync(function);
            if (response is Ok)
            {
                NavigationService.RemovePeerFromStack(chat.Id);
            }
            else if (response is Error error)
            {
                // TODO: ...
            }
        }

        #region Navigation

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

        public RelayCommand EventLogCommand { get; }
        private void EventLogExecute()
        {
            var chat = _chat;
            if (chat == null)
            {
                return;
            }

            NavigationService.Navigate(typeof(Amugram.Views.ChatEventLogPage), chat.Id);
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

        #endregion
    }
}
