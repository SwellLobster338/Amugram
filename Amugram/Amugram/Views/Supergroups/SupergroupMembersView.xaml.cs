using System;
using System.ComponentModel;
using System.Reactive.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Supergroups;
using Amugram.Views.Chats;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Supergroups
{
    public sealed partial class SupergroupMembersView : HostedUserControl, IProfileTab, IBasicAndSupergroupDelegate, INavigablePage, ISearchablePage
    {
        public SupergroupMembersViewModel ViewModel => DataContext as SupergroupMembersViewModel;

        public SupergroupMembersView()
        {
            InitializeComponent();

            var observable = Observable.FromEventPattern<TextChangedEventArgs>(SearchField, "TextChanged");
            var throttled = observable.Throttle(TimeSpan.FromMilliseconds(Constants.TypingTimeout)).ObserveOnDispatcher().Subscribe(x =>
            {
                if (string.IsNullOrWhiteSpace(SearchField.Text))
                {
                    ViewModel.Search?.Clear();
                }
                else
                {
                    ViewModel.Find(SearchField.Text);
                }
            });
        }

        public void Search()
        {
            Search_Click(null, null);
        }

        public int Index { get => 0; }
        public string Text { get => Strings.Resources.ChannelMembers; }

        public ListViewBase GetSelector()
        {
            return ScrollingHost;
        }

        public ScrollViewer GetScrollViewer()
        {
            return ScrollingHost.GetScrollViewer();
        }

        private bool _isLocked;

        private bool _isEmbedded;
        public bool IsEmbedded
        {
            get => _isEmbedded;
            set
            {
                Update(value, _isLocked);
            }
        }

        public void Update(bool embedded, bool locked)
        {
            _isEmbedded = embedded;
            _isLocked = locked;

            Header.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible;
            ScrollingHost.EdgeToEdge = embedded;
            ListHeader.Visibility = embedded ? Visibility.Collapsed : Visibility.Visible;
            ScrollingHost.Padding = new Thickness(0, embedded ? 12 : embedded ? 12 + 16 : 16, 0, 0);
            ScrollingHost.ItemsPanelCornerRadius = new CornerRadius(embedded ? 0 : 8, embedded ? 0 : 8, 8, 8);
            //ListHeader.Height = embedded && !locked ? 12 : embedded ? 12 + 16 : 16;

            if (embedded)
            {
                Footer.Visibility = Visibility.Collapsed;
            }
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
        {
            if (ContentPanel.Visibility == Visibility.Collapsed)
            {
                SearchField.Text = string.Empty;
                Search_LostFocus(null, null);
                args.Handled = true;
            }
        }

        private async void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is ChatMember member)
            {
                ViewModel.NavigationService.NavigateToSender(member.MemberId);
            }
        }

        #region Context menu

        private void Member_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var member = element.Tag as ChatMember;

            var chat = ViewModel.Chat;
            if (chat == null || member == null)
            {
                return;
            }

            ChatMemberStatus status = null;
            if (chat.Type is ChatTypeBasicGroup basic)
            {
                status = ViewModel.ProtoService.GetBasicGroup(basic.BasicGroupId)?.Status;
            }
            else if (chat.Type is ChatTypeSupergroup super)
            {
                status = ViewModel.ProtoService.GetSupergroup(super.SupergroupId)?.Status;
            }

            if (status == null)
            {
                return;
            }

            if (chat.Type is ChatTypeSupergroup)
            {
                flyout.CreateFlyoutItem(MemberPromote_Loaded, ViewModel.MemberPromoteCommand, chat.Type, status, member, Strings.Resources.SetAsAdmin, new FontIcon { Glyph = "\uE734" });
                flyout.CreateFlyoutItem(MemberRestrict_Loaded, ViewModel.MemberRestrictCommand, chat.Type, status, member, Strings.Resources.KickFromSupergroup, new FontIcon { Glyph = "\uE72E" });
            }

            if (CanEditMemberTag(status, member))
            {
                var tagItem = new MenuFlyoutItem
                {
                    Text = "Изменить тег",
                    Icon = new FontIcon { Glyph = "\uE8EC" }
                };
                tagItem.Click += async (s, e) => await EditMemberTagAsync(member);
                flyout.Items.Add(tagItem);
            }

            flyout.CreateFlyoutItem(MemberRemove_Loaded, ViewModel.MemberRemoveCommand, chat.Type, status, member, Strings.Resources.KickFromGroup, new FontIcon { Glyph = "\uF140" });

            args.ShowAt(flyout, element);
        }

        private bool MemberPromote_Loaded(ChatType chatType, ChatMemberStatus status, ChatMember member)
        {
            if (member.Status is ChatMemberStatusCreator || member.Status is ChatMemberStatusAdministrator)
            {
                return false;
            }

            if (member.MemberId.IsUser(ViewModel.CacheService.Options.MyId))
            {
                return false;
            }

            return status is ChatMemberStatusCreator || status is ChatMemberStatusAdministrator administrator && administrator.Rights.CanPromoteMembers;
        }

        private bool MemberRestrict_Loaded(ChatType chatType, ChatMemberStatus status, ChatMember member)
        {
            if (member.Status is ChatMemberStatusCreator || member.Status is ChatMemberStatusRestricted || member.Status is ChatMemberStatusAdministrator admin && !admin.CanBeEdited)
            {
                return false;
            }

            if (member.MemberId.IsUser(ViewModel.CacheService.Options.MyId))
            {
                return false;
            }

            if (chatType is ChatTypeSupergroup supergroup && supergroup.IsChannel)
            {
                return false;
            }

            return status is ChatMemberStatusCreator || status is ChatMemberStatusAdministrator administrator && administrator.Rights.CanRestrictMembers;
        }

        private bool MemberRemove_Loaded(ChatType chatType, ChatMemberStatus status, ChatMember member)
        {
            if (member.Status is ChatMemberStatusCreator || member.Status is ChatMemberStatusAdministrator admin && !admin.CanBeEdited)
            {
                return false;
            }

            if (member.MemberId.IsUser(ViewModel.CacheService.Options.MyId))
            {
                return false;
            }

            if (chatType is ChatTypeBasicGroup && status is ChatMemberStatusAdministrator)
            {
                return member.InviterUserId == ViewModel.CacheService.Options.MyId;
            }

            return status is ChatMemberStatusCreator || status is ChatMemberStatusAdministrator administrator && administrator.Rights.CanRestrictMembers;
        }

        private bool CanEditMemberTag(ChatMemberStatus myStatus, ChatMember member)
        {
            if (!(member?.MemberId is MessageSenderUser user))
            {
                return false;
            }

            if (user.UserId == ViewModel.CacheService.Options.MyId)
            {
                return true;
            }

            if (myStatus is ChatMemberStatusCreator)
            {
                return true;
            }

            return myStatus is ChatMemberStatusAdministrator administrator
                && administrator.Rights != null
                && administrator.Rights.CanManageTags;
        }

        private async System.Threading.Tasks.Task EditMemberTagAsync(ChatMember member)
        {
            var chat = ViewModel.Chat;
            if (chat == null || !(member?.MemberId is MessageSenderUser user))
            {
                return;
            }

            var field = new TextBox
            {
                Text = member.Tag ?? string.Empty,
                MaxLength = 16,
                PlaceholderText = "Тег участника",
                Margin = new Thickness(0, 8, 0, 0)
            };

            var dialog = new ContentDialog
            {
                Title = "Тег участника",
                Content = field,
                PrimaryButtonText = Strings.Resources.OK,
                CloseButtonText = Strings.Resources.Cancel,
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync();
            if (result != ContentDialogResult.Primary)
            {
                return;
            }

            var tag = (field.Text ?? string.Empty).Trim();
            if (tag.Length > 16)
            {
                tag = tag.Substring(0, 16);
            }

            var response = await ViewModel.ProtoService.SendAsync(
                new SetChatMemberTag(chat.Id, user.UserId, tag));

            if (response is Ok)
            {
                member.Tag = tag;

                // Rebind the current source so the visible row updates immediately.
                var currentSource = ScrollingHost.ItemsSource;
                ScrollingHost.ItemsSource = null;
                ScrollingHost.ItemsSource = currentSource;
            }
        }

        #endregion

        #region Recycle

        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new ListViewItem();
                args.ItemContainer.Style = sender.ItemContainerStyle;
                args.ItemContainer.ContextRequested += Member_ContextRequested;
            }

            args.ItemContainer.ContentTemplate = sender.ItemTemplateSelector.SelectTemplate(args.Item, args.ItemContainer);
            args.IsContainerPrepared = true;
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as Grid;

            var member = args.Item as ChatMember;
            if (member == null)
            {
                return;
            }

            args.ItemContainer.Tag = args.Item;
            content.Tag = args.Item;

            var user = ViewModel.ProtoService.GetMessageSender(member.MemberId) as User;
            if (user == null)
            {
                return;
            }

            if (args.Phase == 0)
            {
                var title = content.Children[1] as RichTextBlock;
                CustomEmojiInlineHelper.UpdateNameStatus(ViewModel.ProtoService, user, title, user.GetFullName(), 17);
            }
            else if (args.Phase == 1)
            {
                var subtitle = content.Children[2] as TextBlock;
                var tagLabel = content.Children[3] as TextBlock;

                subtitle.Text = _isEmbedded
                    ? LastSeenConverter.GetLabel(user, false)
                    : ChannelParticipantToTypeConverter.Convert(ViewModel.ProtoService, member);

                if (tagLabel != null)
                {
                    var tag = member.Tag;
                    var isAdmin = member.Status is ChatMemberStatusAdministrator;
                    var isOwner = member.Status is ChatMemberStatusCreator;

                    if (string.IsNullOrEmpty(tag))
                    {
                        if (isOwner)
                        {
                            tag = Strings.Resources.ChannelCreator;
                        }
                        else if (isAdmin)
                        {
                            tag = Strings.Resources.ChannelAdmin;
                        }
                    }

                    tagLabel.Text = tag ?? string.Empty;
                    tagLabel.Foreground = isOwner
                        ? new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0xAF, 0x52, 0xDE))
                        : isAdmin
                            ? new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x34, 0xC7, 0x59))
                            : new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x8E, 0x8E, 0x93));
                }
            }
            else if (args.Phase == 2)
            {
                var photo = content.Children[0] as ProfilePicture;
                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);
            }

            if (args.Phase < 2)
            {
                args.RegisterUpdateCallback(OnContainerContentChanging);
            }

            args.Handled = true;
        }

        #endregion

        private void Search_Click(object sender, RoutedEventArgs e)
        {
            MainHeader.Visibility = Visibility.Collapsed;
            SearchField.Visibility = Visibility.Visible;

            SearchField.Focus(FocusState.Keyboard);
        }

        private void Search_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(SearchField.Text))
            {
                MainHeader.Visibility = Visibility.Visible;
                SearchField.Visibility = Visibility.Collapsed;

                Focus(FocusState.Programmatic);
            }
        }

        private void Search_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (string.IsNullOrEmpty(SearchField.Text))
            {
                ContentPanel.Visibility = Visibility.Visible;
            }
            else
            {
                ContentPanel.Visibility = Visibility.Collapsed;
            }
        }

        #region Delegate

        public void UpdateSupergroup(Chat chat, Supergroup group)
        {
            Title.Text = group.IsChannel ? Strings.Resources.ChannelSubscribers : Strings.Resources.ChannelMembers;

            AddNew.Content = group.IsChannel ? Strings.Resources.AddSubscriber : Strings.Resources.AddMember;
            AddNewPanel.Visibility = group.CanInviteUsers() ? Visibility.Visible : Visibility.Collapsed;

            Footer.Visibility = group.IsChannel ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateBasicGroup(Chat chat, BasicGroup group)
        {
            Title.Text = Strings.Resources.ChannelMembers;

            AddNew.Content = Strings.Resources.AddMember;
            AddNewPanel.Visibility = group.CanInviteUsers() ? Visibility.Visible : Visibility.Collapsed;

            Footer.Visibility = Visibility.Collapsed;
        }

        public void UpdateSupergroupFullInfo(Chat chat, Supergroup group, SupergroupFullInfo fullInfo) { }
        public void UpdateBasicGroupFullInfo(Chat chat, BasicGroup group, BasicGroupFullInfo fullInfo) { }
        public void UpdateChat(Chat chat) { }
        public void UpdateChatTitle(Chat chat) { }
        public void UpdateChatPhoto(Chat chat) { }

        #endregion
    }
}
