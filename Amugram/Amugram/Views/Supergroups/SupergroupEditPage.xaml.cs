using System;
using System.Linq;
using System.Reactive.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Entities;
using Amugram.ViewModels.Chats;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Supergroups;
using Amugram.Views.Chats;
using Amugram.Views.Popups;
using Amugram.Services;
using Windows.Foundation.Metadata;
using Windows.Media.Capture;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Views.Supergroups
{
    public sealed partial class SupergroupEditPage : HostedPage, ISupergroupEditDelegate
    {
        public SupergroupEditViewModel ViewModel => DataContext as SupergroupEditViewModel;

        public SupergroupEditPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SupergroupEditViewModel, ISupergroupEditDelegate>(this);
        }

        private void Photo_Click(object sender, RoutedEventArgs e)
        {
            var flyout = FlyoutBase.GetAttachedFlyout(sender as FrameworkElement);
            if (flyout == null)
            {
                return;
            }

            DeletePhoto.Visibility = DeletePhotoSeparator.Visibility = ViewModel.Chat.Photo != null
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (ApiInfo.CanUseFlyoutShowOptions)
            {
                flyout.ShowAt(sender as FrameworkElement, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft });
            }
            else
            {
                flyout.ShowAt(sender as FrameworkElement);
            }
        }

        private async void EditPhoto_Click(object sender, RoutedEventArgs e)
        {
            try
            { 
                var picker = new FileOpenPicker();
                picker.ViewMode = PickerViewMode.Thumbnail;
                picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
                picker.FileTypeFilter.AddRange(Constants.MediaTypes);

                var media = await picker.PickSingleMediaAsync();
                if (media != null)
                {
                    var dialog = new EditMediaPopup(media, ImageCropperMask.Ellipse);

                    var confirm = await dialog.ShowAsync();
                    if (confirm == ContentDialogResult.Primary)
                    {
                        ViewModel.EditPhotoCommand.Execute(media);
                    }
                }
            }
            catch { }
        }

        private async void EditCamera_Click(object sender, RoutedEventArgs e)
        {
            var capture = new CameraCaptureUI();
            capture.PhotoSettings.AllowCropping = false;
            capture.PhotoSettings.Format = CameraCaptureUIPhotoFormat.Jpeg;
            capture.PhotoSettings.MaxResolution = CameraCaptureUIMaxPhotoResolution.HighestAvailable;

            var file = await capture.CaptureFileAsync(CameraCaptureUIMode.Photo);
            if (file != null)
            {
                var media = await StorageMedia.CreateAsync(file);
                var dialog = new EditMediaPopup(media, ImageCropperMask.Ellipse);

                var confirm = await dialog.ShowAsync();
                if (confirm == ContentDialogResult.Primary)
                {
                    ViewModel.EditPhotoCommand.Execute(media);
                }
            }
        }

        private void ManageInviteLink_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel?.Chat;
            if (chat == null)
            {
                return;
            }

            var canManage = false;
            var hasPublicUsername = false;
            string inviteLink = null;

            if (chat.Type is ChatTypeBasicGroup basicType)
            {
                var group = ViewModel.ProtoService.GetBasicGroup(basicType.BasicGroupId);
                canManage = group != null && group.CanInviteUsers();
                var fullInfo = ViewModel.ProtoService.GetBasicGroupFull(basicType.BasicGroupId);
                inviteLink = fullInfo?.InviteLink?.InviteLink;
            }
            else if (chat.Type is ChatTypeSupergroup superType)
            {
                var group = ViewModel.ProtoService.GetSupergroup(superType.SupergroupId);
                canManage = group != null && group.CanInviteUsers();
                hasPublicUsername = group != null && !string.IsNullOrWhiteSpace(group.GetActiveUsername());
                var fullInfo = ViewModel.ProtoService.GetSupergroupFull(superType.SupergroupId);
                inviteLink = fullInfo?.InviteLink?.InviteLink;
            }

            if (!ChatInviteLinkRoutePolicy.CanOpen(chat.Id, canManage, hasPublicUsername))
            {
                return;
            }

            var state = ChatInviteLinkRoutePolicy.CreateNavigationState(string.IsNullOrWhiteSpace(inviteLink));
            ViewModel.NavigationService.Navigate(typeof(ChatInviteLinkPage), chat.Id, state);
        }

        #region Binding

        private string ConvertHistory(bool available)
        {
            return available ? Strings.Resources.ChatHistoryVisible : Strings.Resources.ChatHistoryHidden;
        }

        #endregion

        #region Delegate

        public void UpdateChat(Chat chat)
        {
            //UpdateChatTitle(chat);
            UpdateChatPhoto(chat);
            WelcomeMessages.Badge = ViewModel.HasWelcomeMessages
                ? LocaleService.Current.GetString("WelcomeMessagesOn")
                : null;
        }

        public void UpdateChatTitle(Chat chat)
        {
            Title.Text = ViewModel.ProtoService.GetTitle(chat);
        }

        public void UpdateChatPhoto(Chat chat)
        {
            Photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 64);
        }

        public void UpdateSupergroup(Chat chat, Supergroup group)
        {
            Title.PlaceholderText = group.IsChannel ? Strings.Resources.EnterChannelName : Strings.Resources.GroupName;

            Delete.Content = group.IsChannel ? Strings.Resources.ChannelDelete : Strings.Resources.DeleteMega;
            DeletePanel.Footer = group.IsChannel ? Strings.Resources.ChannelDeleteInfo : Strings.Resources.MegaDeleteInfo;

            Members.Content = group.IsChannel ? Strings.Resources.ChannelSubscribers : Strings.Resources.ChannelMembers;

            ViewModel.Title = chat.Title;
            ViewModel.IsSignatures = group.SignMessages;


            Photo.IsEnabled = group.CanChangeInfo();
            Title.IsReadOnly = !group.CanChangeInfo();
            About.IsReadOnly = !group.CanChangeInfo();

            ChatType.Content = group.IsChannel ? Strings.Resources.ChannelType : Strings.Resources.GroupType;
            ChatType.Badge = group.GetActiveUsername().Length > 0
                ? group.IsChannel ? Strings.Resources.TypePublic : Strings.Resources.TypePublicGroup
                : group.IsChannel ? Strings.Resources.TypePrivate : Strings.Resources.TypePrivateGroup;
            ChatType.Visibility = Visibility.Collapsed;

            ChatHistory.Badge = null;
            ChatHistory.Visibility = group.CanChangeInfo() && string.IsNullOrEmpty(group.GetActiveUsername()) && !group.IsChannel ? Visibility.Visible : Visibility.Collapsed;

            var canManageInviteLinks = group.CanInviteUsers();
            var hasPublicUsername = !string.IsNullOrWhiteSpace(group.GetActiveUsername());
            InviteLinkPanel.Visibility = canManageInviteLinks ? Visibility.Visible : Visibility.Collapsed;
            ManageInviteLink.Visibility = canManageInviteLinks && !hasPublicUsername ? Visibility.Visible : Visibility.Collapsed;
            ChannelSignMessagesPanel.Visibility = group.CanChangeInfo() && group.IsChannel ? Visibility.Visible : Visibility.Collapsed;
            GroupStickersPanel.Visibility = Visibility.Collapsed;

            ChatLinked.Visibility = group.IsChannel ? Visibility.Visible : group.HasLinkedChat ? Visibility.Visible : Visibility.Collapsed;
            ChatLinked.Content = group.IsChannel ? Strings.Resources.Discussion : Strings.Resources.LinkedChannel;
            ChatLinked.Badge = group.HasLinkedChat ? string.Empty : Strings.Resources.DiscussionInfo;

            CommunityPanel.Visibility = group.Status is ChatMemberStatusCreator
                ? Visibility.Visible
                : Visibility.Collapsed;
            WelcomeMessagesPanel.Visibility = ViewModel.CanManageWelcomeMessages
                ? Visibility.Visible
                : Visibility.Collapsed;

            Permissions.Badge = string.Format("{0}/{1}", chat.Permissions.Count(), chat.Permissions.Total());
            Permissions.Visibility = group.IsChannel || !group.CanRestrictMembers() ? Visibility.Collapsed : Visibility.Visible;
            Blacklist.Visibility = group.IsChannel ? Visibility.Visible : Visibility.Collapsed;
            EventLog.Visibility = group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator
                ? Visibility.Visible
                : Visibility.Collapsed;

            DeletePanel.Visibility = group.Status is ChatMemberStatusCreator ? Visibility.Visible : Visibility.Collapsed;

            ChatBasicPanel.Visibility = ChatType.Visibility == Visibility.Visible
                || ChatHistory.Visibility == Visibility.Visible
                || ChatLinked.Visibility == Visibility.Visible
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        public void UpdateSupergroupFullInfo(Chat chat, Supergroup group, SupergroupFullInfo fullInfo)
        {
            ViewModel.CommunityId = fullInfo.CommunityId;
            var community = fullInfo.CommunityId > 0
                ? ViewModel.ProtoService.GetCommunity(fullInfo.CommunityId)
                : null;
            if (fullInfo.CommunityId > 0)
            {
                CommunityPanel.Visibility = Visibility.Visible;
                CommunityButton.Content = community?.Name ?? LocaleService.Current.GetString("CommunityOpen");
                CommunityButton.Badge = LocaleService.Current.GetString("CommunityTitle");
            }
            else if (group.Status is ChatMemberStatusCreator)
            {
                CommunityPanel.Visibility = Visibility.Visible;
                CommunityButton.Content = LocaleService.Current.GetString("CommunityCreate");
                CommunityButton.Badge = null;
            }
            else
            {
                CommunityPanel.Visibility = Visibility.Collapsed;
                CommunityButton.Badge = null;
            }

            GroupStickersPanel.Visibility = fullInfo.CanSetStickerSet ? Visibility.Visible : Visibility.Collapsed;


            ViewModel.About = fullInfo.Description;
            ViewModel.IsAllHistoryAvailable = fullInfo.IsAllHistoryAvailable;

            ChatType.Visibility = true ? Visibility.Visible : Visibility.Collapsed;
            ChatHistory.Badge = fullInfo.IsAllHistoryAvailable ? Strings.Resources.ChatHistoryVisible : Strings.Resources.ChatHistoryHidden;

            var linkedChat = ViewModel.CacheService.GetChat(fullInfo.LinkedChatId);
            if (linkedChat != null)
            {
                ChatLinked.Badge = linkedChat.Title;
            }
            else
            {
                ChatLinked.Badge = Strings.Resources.DiscussionInfo;
            }

            Admins.Badge = fullInfo.AdministratorCount;
            Members.Badge = fullInfo.MemberCount;
            Blacklist.Badge = fullInfo.BannedCount;

            if (group.CanInviteUsers())
            {
                if (string.IsNullOrEmpty(group.GetActiveUsername()))
                {
                    InviteLink.Text = fullInfo.InviteLink?.InviteLink ?? string.Empty;
                    InviteLinkPanel.Visibility = Visibility.Visible;
                    ManageInviteLink.Visibility = Visibility.Visible;
                }
                else
                {
                    InviteLink.Text = MeUrlPrefixConverter.Convert(ViewModel.CacheService, group.GetActiveUsername());
                    InviteLinkPanel.Visibility = Visibility.Visible;
                    ManageInviteLink.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                InviteLinkPanel.Visibility = Visibility.Collapsed;
                ManageInviteLink.Visibility = Visibility.Collapsed;
            }

            ChatBasicPanel.Visibility = ChatType.Visibility == Visibility.Visible
                || ChatHistory.Visibility == Visibility.Visible
                || ChatLinked.Visibility == Visibility.Visible
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            if (fullInfo.StickerSetId == 0 || !fullInfo.CanSetStickerSet)
            {
                return;
            }

            ViewModel.ProtoService.Send(new GetStickerSet(fullInfo.StickerSetId), result =>
            {
                this.BeginOnUIThread(() =>
                {
                    if (result is StickerSet set && ViewModel.Chat?.Id == chat.Id)
                    {
                        GroupStickers.Badge = set.Title;
                    }
                });
            });
        }



        public void UpdateBasicGroup(Chat chat, BasicGroup group)
        {
            Title.PlaceholderText = Strings.Resources.GroupName;

            Delete.Content = Strings.Resources.DeleteMega;
            DeletePanel.Footer = Strings.Resources.MegaDeleteInfo;

            Members.Content = Strings.Resources.ChannelMembers;

            ViewModel.Title = chat.Title;
            ViewModel.IsSignatures = false;
            ViewModel.IsAllHistoryAvailable = false;


            //Photo.IsEnabled = group.CanChangeInfo();
            //Title.IsReadOnly = !group.CanChangeInfo();
            //About.IsReadOnly = !group.CanChangeInfo();

            ChatType.Content = Strings.Resources.GroupType;
            ChatType.Badge = Strings.Resources.TypePrivateGroup;
            ChatType.Visibility = group.Status is ChatMemberStatusCreator ? Visibility.Visible : Visibility.Collapsed;

            ChatHistory.Badge = Strings.Resources.ChatHistoryHidden;
            ChatHistory.Visibility = group.Status is ChatMemberStatusCreator ? Visibility.Visible : Visibility.Collapsed;

            var canManageInviteLinks = group.CanInviteUsers();
            InviteLinkPanel.Visibility = canManageInviteLinks ? Visibility.Visible : Visibility.Collapsed;
            ManageInviteLink.Visibility = canManageInviteLinks ? Visibility.Visible : Visibility.Collapsed;
            ChatLinked.Visibility = Visibility.Collapsed;
            ChannelSignMessagesPanel.Visibility = Visibility.Collapsed;
            GroupStickersPanel.Visibility = Visibility.Collapsed;

            Permissions.Badge = string.Format("{0}/{1}", chat.Permissions.Count(), chat.Permissions.Total());
            Permissions.Visibility = group.Status is ChatMemberStatusCreator ? Visibility.Visible : Visibility.Collapsed;
            Blacklist.Visibility = Visibility.Collapsed;
            EventLog.Visibility = Visibility.Collapsed;

            DeletePanel.Visibility = group.Status is ChatMemberStatusCreator ? Visibility.Visible : Visibility.Collapsed;

            ChatBasicPanel.Visibility = ChatType.Visibility == Visibility.Visible
                || ChatHistory.Visibility == Visibility.Visible
                || ChatLinked.Visibility == Visibility.Visible
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        public void UpdateBasicGroupFullInfo(Chat chat, BasicGroup group, BasicGroupFullInfo fullInfo)
        {
            GroupStickersPanel.Visibility = Visibility.Collapsed;

            Admins.Badge = fullInfo.Members.Count(x => x.Status is ChatMemberStatusCreator || x.Status is ChatMemberStatusAdministrator);
            Members.Badge = fullInfo.Members.Count;
            Blacklist.Badge = 0;

            if (group.CanInviteUsers())
            {
                InviteLink.Text = fullInfo.InviteLink?.InviteLink ?? string.Empty;
                InviteLinkPanel.Visibility = Visibility.Visible;
                ManageInviteLink.Visibility = Visibility.Visible;
            }
            else
            {
                InviteLinkPanel.Visibility = Visibility.Collapsed;
                ManageInviteLink.Visibility = Visibility.Collapsed;
            }

            ChatBasicPanel.Visibility = ChatType.Visibility == Visibility.Visible
                || ChatHistory.Visibility == Visibility.Visible
                || ChatLinked.Visibility == Visibility.Visible
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        #endregion
    }
}
