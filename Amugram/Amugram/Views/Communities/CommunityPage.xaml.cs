using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.ViewModels.Communities;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.Communities
{
    public sealed partial class CommunityPage : HostedPage
    {
        private readonly Dictionary<long, int> _pendingChats = new Dictionary<long, int>();
        private int _pageGeneration;
        private long _pageCommunityId;

        public CommunityViewModel ViewModel => DataContext as CommunityViewModel;

        public CommunityPage()
        {
            InitializeComponent();
            DataContext = TLContainer.Current.Resolve<CommunityViewModel>();
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            _pageGeneration++;
            _pageCommunityId = e.Parameter is long communityId ? communityId : 0;
            _pendingChats.Clear();
            base.OnNavigatedTo(e);
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _pageGeneration++;
            _pageCommunityId = 0;
            _pendingChats.Clear();
            base.OnNavigatedFrom(e);
        }

        private bool ConvertReadOnly(bool canRename)
        {
            return !canRename;
        }

        private Visibility ConvertVisibility(bool visible)
        {
            return visible ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility ConvertVisibility(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;
        }

        private Visibility ConvertReadOnlyVisibility(bool canRename, Community community)
        {
            return !canRename && community != null ? Visibility.Visible : Visibility.Collapsed;
        }

        private Visibility ConvertRoleVisibility(Community community)
        {
            return ConvertVisibility(ConvertCommunityRole(community));
        }

        private Visibility ConvertListVisibility(bool isLoading, string error)
        {
            return isLoading || !string.IsNullOrWhiteSpace(error) ? Visibility.Collapsed : Visibility.Visible;
        }

        private string ConvertCommunityRole(Community community)
        {
            if (community == null || !community.HaveAccess)
            {
                return string.Empty;
            }

            if (community.Status is CommunityMemberStatusCreator)
            {
                return Strings.Resources.ChannelCreator;
            }

            if (community.Status is CommunityMemberStatusAdministrator)
            {
                return Strings.Resources.ChannelAdmin;
            }

            if (community.Status is CommunityMemberStatusMember)
            {
                return Strings.Resources.ChannelMembers;
            }

            if (community.Status is CommunityMemberStatusBanned)
            {
                return Strings.Resources.ChannelBlacklist;
            }

            return LocaleService.Current.GetString("CommunityTitle");
        }

        private Visibility ConvertAdminSummaryVisibility(Community community, CommunityFullInfo fullInfo)
        {
            if (fullInfo == null || community == null || !community.HaveAccess)
            {
                return Visibility.Collapsed;
            }

            if (community.Status is CommunityMemberStatusCreator)
            {
                return Visibility.Visible;
            }

            var administrator = community.Status as CommunityMemberStatusAdministrator;
            return administrator?.Rights?.CanManageCommunity == true
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private string ConvertAdminCount(CommunityFullInfo fullInfo)
        {
            return fullInfo == null ? string.Empty : fullInfo.AdministratorCount.ToString("N0");
        }

        private string ConvertChatCount(CommunityFullInfo fullInfo)
        {
            return fullInfo?.Chats == null ? string.Empty : fullInfo.Chats.Count.ToString("N0");
        }

        private void ChatsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            var communityChat = e.ClickedItem as CommunityChat;
            if (communityChat != null)
            {
                ViewModel?.OpenChat(communityChat.ChatId);
            }
        }

        private void ChatsList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var root = args.ItemContainer.ContentTemplateRoot as FrameworkElement;
            var viewModel = ViewModel;
            if (root == null || viewModel == null)
            {
                return;
            }

            var photo = root.FindName("ChatPhoto") as ProfilePicture;
            var title = root.FindName("ChatTitle") as TextBlock;
            var subtitle = root.FindName("ChatSubtitle") as TextBlock;

            if (args.InRecycleQueue)
            {
                photo?.SetChat(viewModel.ProtoService, null, 40);
                if (title != null) title.Text = string.Empty;
                if (subtitle != null) subtitle.Text = string.Empty;
                args.ItemContainer.Tag = null;
                return;
            }

            var item = args.Item as CommunityChat;
            if (item == null)
            {
                return;
            }

            args.ItemContainer.Tag = item;
            var chat = viewModel.ProtoService.GetChat(item.ChatId);
            if (chat != null)
            {
                UpdateRow(root, item, chat);
                return;
            }

            if (photo != null) photo.SetChat(ViewModel.ProtoService, null, 40);
            if (title != null) title.Text = LocaleService.Current.GetString("CommunityChatLoading");
            if (subtitle != null) subtitle.Text = item.IsHidden
                ? LocaleService.Current.GetString("CommunityHiddenFromMembers")
                : string.Empty;

            if (!_pendingChats.ContainsKey(item.ChatId))
            {
                var generation = _pageGeneration;
                var communityId = viewModel.CommunityId;
                _pendingChats[item.ChatId] = generation;
                _ = LoadChatAsync(item.ChatId, communityId, generation);
            }
        }

        private async Task LoadChatAsync(long chatId, long communityId, int generation)
        {
            Chat chat = null;
            var failed = false;

            try
            {
                var response = await ViewModel.ProtoService.SendAsync(new GetChat(chatId));
                chat = response as Chat;
                failed = chat == null;
            }
            catch
            {
                failed = true;
            }

            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                int pendingGeneration;
                if (!_pendingChats.TryGetValue(chatId, out pendingGeneration) || pendingGeneration != generation)
                {
                    return;
                }

                _pendingChats.Remove(chatId);
                var viewModel = ViewModel;
                if (generation != _pageGeneration || communityId != _pageCommunityId
                    || viewModel == null || viewModel.CommunityId != communityId)
                {
                    return;
                }

                var item = FindCurrentChat(chatId);
                if (item == null)
                {
                    return;
                }

                var container = ChatsList.ContainerFromItem(item) as SelectorItem;
                if (container == null || !ReferenceEquals(container.Content, item))
                {
                    return;
                }

                var root = container.ContentTemplateRoot as FrameworkElement;
                if (root == null)
                {
                    return;
                }

                if (chat != null)
                {
                    UpdateRow(root, item, chat);
                }
                else if (failed)
                {
                    var subtitle = root.FindName("ChatSubtitle") as TextBlock;
                    if (subtitle != null)
                    {
                        subtitle.Text = LocaleService.Current.GetString("CommunityChatUnavailable");
                    }
                }
            });
        }

        private CommunityChat FindCurrentChat(long chatId)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
            {
                return null;
            }

            foreach (var chat in viewModel.Chats)
            {
                if (chat?.ChatId == chatId)
                {
                    return chat;
                }
            }

            return null;
        }

        private void UpdateRow(FrameworkElement root, CommunityChat communityChat, Chat chat)
        {
            var photo = root.FindName("ChatPhoto") as ProfilePicture;
            var title = root.FindName("ChatTitle") as TextBlock;
            var subtitle = root.FindName("ChatSubtitle") as TextBlock;

            var viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            photo?.SetChat(viewModel.ProtoService, chat, 40);
            if (title != null)
            {
                title.Text = chat.Title ?? string.Empty;
            }

            if (subtitle != null)
            {
                subtitle.Text = communityChat.IsHidden
                    ? LocaleService.Current.GetString("CommunityHiddenFromMembers")
                    : GetChatType(chat);
            }
        }

        private string GetChatType(Chat chat)
        {
            if (chat.Type is ChatTypeSupergroup supergroup)
            {
                return LocaleService.Current.GetString(supergroup.IsChannel
                    ? "CommunityChatChannel"
                    : "CommunityChatGroup");
            }

            if (chat.Type is ChatTypePrivate privateChat)
            {
                var user = ViewModel.ProtoService.GetUser(privateChat.UserId);
                if (user?.Type is UserTypeBot)
                {
                    return LocaleService.Current.GetString("CommunityChatBot");
                }
            }

            return LocaleService.Current.GetString("CommunityChat");
        }
    }
}
