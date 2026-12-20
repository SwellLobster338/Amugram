using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Converters;
using Amugram.Navigation.Services;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Supergroups;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;

namespace Amugram.Views.Supergroups
{
    public sealed partial class SupergroupAdministratorsPage : HostedPage, IBasicAndSupergroupDelegate
    {
        public SupergroupAdministratorsViewModel ViewModel => DataContext as SupergroupAdministratorsViewModel;

        public SupergroupAdministratorsPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<SupergroupAdministratorsViewModel, ISupergroupDelegate>(this);
        }

        private void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            var member = e.ClickedItem as ChatMember;
            if (member == null)
            {
                return;
            }

            ViewModel.NavigationService.Navigate(typeof(SupergroupEditAdministratorPage), state: NavigationState.GetChatMember(chat.Id, member.MemberId));
        }

        #region Context menu

        private void Member_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var container = sender as ListViewItem;
            var member = container?.Tag as ChatMember;
            if (member == null)
            {
                return;
            }

            if (!(member.Status is ChatMemberStatusAdministrator administrator) || !administrator.CanBeEdited)
            {
                return;
            }

            var flyout = new MenuFlyout();

            var edit = new MenuFlyoutItem
            {
                Text = Strings.Resources.EditAdmin,
                Icon = new FontIcon { Glyph = "\uE70F" }
            };
            edit.Click += (s, e) =>
            {
                var chat = ViewModel.Chat;
                if (chat != null)
                {
                    ViewModel.NavigationService.Navigate(
                        typeof(SupergroupEditAdministratorPage),
                        state: NavigationState.GetChatMember(chat.Id, member.MemberId));
                }
            };
            flyout.Items.Add(edit);

            var dismiss = new MenuFlyoutItem
            {
                Text = "Снять администратора",
                Icon = new FontIcon { Glyph = "\uE74D" },
                Command = ViewModel.ParticipantDismissCommand,
                CommandParameter = member
            };
            flyout.Items.Add(dismiss);

            flyout.ShowAt(container);
            args.Handled = true;
        }

        #endregion

        #region Recycle

        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new ListViewItem();
                args.ItemContainer.Style = sender.ItemContainerStyle;
                args.ItemContainer.ContentTemplate = sender.ItemTemplate;
                args.ItemContainer.ContextRequested += Member_ContextRequested;
            }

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
                subtitle.Text = ChannelParticipantToTypeConverter.Convert(ViewModel.ProtoService, member);

                var tagLabel = content.Children[3] as TextBlock;
                if (tagLabel != null)
                {
                    var isOwner = member.Status is ChatMemberStatusCreator;
                    var tag = member.Tag;

                    if (string.IsNullOrEmpty(tag))
                    {
                        tag = isOwner
                            ? Strings.Resources.ChannelCreator
                            : Strings.Resources.ChannelAdmin;
                    }

                    tagLabel.Text = tag ?? string.Empty;
                    tagLabel.Foreground = isOwner
                        ? new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0xAF, 0x52, 0xDE))
                        : new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x34, 0xC7, 0x59));
                }
            }
            else if (args.Phase == 2)
            {
                var photo = content.Children[0] as ProfilePicture;
                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 40);
            }

            if (args.Phase < 2)
            {
                args.RegisterUpdateCallback(OnContainerContentChanging);
            }

            args.Handled = true;
        }

        #endregion

        #region Binding

        public void UpdateChat(Chat chat) { }
        public void UpdateChatTitle(Chat chat) { }
        public void UpdateChatPhoto(Chat chat) { }

        public void UpdateSupergroup(Chat chat, Supergroup group)
        {
            AddNew.Visibility = group.CanPromoteMembers() ? Visibility.Visible : Visibility.Collapsed;
            Footer.Visibility = group.CanPromoteMembers() ? Visibility.Visible : Visibility.Collapsed;
            Footer.Text = group.IsChannel ? Strings.Resources.ChannelAdminsInfo : Strings.Resources.MegaAdminsInfo;

            HeaderPanel.Visibility = AddNew.Visibility;
        }

        public void UpdateSupergroupFullInfo(Chat chat, Supergroup group, SupergroupFullInfo fullInfo) { }

        public void UpdateBasicGroup(Chat chat, BasicGroup group)
        {
            AddNew.Visibility = group.CanPromoteMembers() ? Visibility.Visible : Visibility.Collapsed;
            Footer.Visibility = group.CanPromoteMembers() ? Visibility.Visible : Visibility.Collapsed;
            Footer.Text = Strings.Resources.MegaAdminsInfo;

            HeaderPanel.Visibility = AddNew.Visibility;
        }

        public void UpdateBasicGroupFullInfo(Chat chat, BasicGroup group, BasicGroupFullInfo fullInfo) { }

        #endregion

    }
}
