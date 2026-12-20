using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Messages;
using Amugram.Navigation.Services;
using Amugram.Services;
using Windows.System;
using Windows.UI.Input;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class ForumTopicsPage : HostedPage
    {
        private readonly IProtoService _protoService;
        private long _chatId;
        private bool _loading;
        private bool _canManageTopics;
        private CancellationTokenSource _searchDebounce;

        public ObservableCollection<ForumTopicItem> Topics { get; } = new ObservableCollection<ForumTopicItem>();

        public ForumTopicsPage()
        {
            InitializeComponent();
            _protoService = TLContainer.Current.Resolve<IProtoService>();
            NavigationCacheMode = NavigationCacheMode.Disabled;
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            if (e.Parameter is long id)
            {
                _chatId = id;
            }
            else if (!long.TryParse(e.Parameter?.ToString(), out _chatId))
            {
                return;
            }

            var chat = _protoService.GetChat(_chatId);
            if (chat == null)
            {
                chat = await _protoService.SendAsync(new GetChat(_chatId)) as Chat;
            }

            TopicHeader.Text = chat == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText475") : chat.Title + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText476");

            // TDLib allows creating topics either through the ordinary-member
            // can_create_topics permission or through the administrator
            // can_manage_topics right. Do not show a dead + button otherwise.
            _canManageTopics = await CanManageTopicsAsync(chat);
            var canCreateTopics = _canManageTopics ||
                (chat?.Permissions != null && chat.Permissions.CanCreateTopics);
            CreateTopicButton.Visibility = canCreateTopics
                ? Visibility.Visible
                : Visibility.Collapsed;
            CreateTopicColumn.Width = canCreateTopics
                ? new GridLength(48)
                : new GridLength(0);

            await LoadTopicsAsync(string.Empty);
        }

        private async Task<bool> CanManageTopicsAsync(Chat chat)
        {
            if (!(chat?.Type is ChatTypeSupergroup supergroupType))
            {
                return false;
            }

            var supergroup = _protoService.GetSupergroup(supergroupType.SupergroupId);
            if (supergroup == null)
            {
                supergroup = await _protoService.SendAsync(
                    new GetSupergroup(supergroupType.SupergroupId)) as Supergroup;
            }

            if (supergroup?.Status is ChatMemberStatusCreator)
            {
                return true;
            }

            return supergroup?.Status is ChatMemberStatusAdministrator administrator
                && administrator.Rights != null
                && administrator.Rights.CanManageTopics;
        }

        private async Task LoadTopicsAsync(string query)
        {
            if (_loading || _chatId == 0)
            {
                return;
            }

            _loading = true;
            LoadingRing.IsActive = true;
            EmptyPanel.Visibility = Visibility.Collapsed;

            try
            {
                var result = new List<ForumTopicItem>();
                var seen = new HashSet<long>();

                int offsetDate = 0;
                long offsetMessageId = 0;
                int offsetForumTopicId = 0;

                for (int page = 0; page < 12; page++)
                {
                    var response = await _protoService.SendAsync(
                        new GetForumTopics(_chatId, query ?? string.Empty, offsetDate, offsetMessageId, offsetForumTopicId, 100));

                    if (!(response is ForumTopics topics) || topics.Topics == null || topics.Topics.Count == 0)
                    {
                        break;
                    }

                    foreach (var topic in topics.Topics)
                    {
                        var id = topic?.Info.GetForumTopicIdCompat() ?? 0;
                        if (id != 0 && seen.Add(id))
                        {
                            result.Add(new ForumTopicItem(_protoService, topic));
                        }
                    }

                    var nextDate = topics.NextOffsetDate;
                    var nextMessageId = topics.NextOffsetMessageId;
                    var nextForumTopicId = topics.NextOffsetForumTopicId;

                    if ((nextDate == 0 && nextMessageId == 0 && nextForumTopicId == 0) ||
                        (nextDate == offsetDate && nextMessageId == offsetMessageId && nextForumTopicId == offsetForumTopicId))
                    {
                        break;
                    }

                    offsetDate = nextDate;
                    offsetMessageId = nextMessageId;
                    offsetForumTopicId = nextForumTopicId;
                }

                Topics.Clear();
                foreach (var item in result)
                {
                    Topics.Add(item);
                }

                EmptyPanel.Visibility = Topics.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            finally
            {
                LoadingRing.IsActive = false;
                _loading = false;
            }
        }

        private async void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchDebounce?.Cancel();
            var debounce = _searchDebounce = new CancellationTokenSource();
            var query = SearchBox.Text ?? string.Empty;

            try
            {
                await Task.Delay(300, debounce.Token);
            }
            catch (TaskCanceledException)
            {
                return;
            }

            if (!debounce.IsCancellationRequested)
            {
                await LoadTopicsAsync(query);
            }
        }

        private void TopicCustomEmoji_Loaded(object sender, RoutedEventArgs e)
        {
            if (!(sender is ContentControl host) ||
                !(host.DataContext is ForumTopicItem item) ||
                item.CustomEmojiId == 0)
            {
                return;
            }

            var placeholder = CustomEmojiInlineHelper.CreatePlaceholder(string.Empty, 26);
            host.Content = placeholder;

            var targets = new Dictionary<long, List<ContentControl>>
            {
                [item.CustomEmojiId] = new List<ContentControl> { placeholder }
            };

            CustomEmojiInlineHelper.LoadAsync(_protoService, targets, 26);
        }

        private void Topic_Holding(object sender, HoldingRoutedEventArgs e)
        {
            if (e.HoldingState != HoldingState.Started ||
                !(sender is FrameworkElement element) ||
                !(element.DataContext is ForumTopicItem item))
            {
                return;
            }

            e.Handled = true;
            ShowTopicMenu(element, item);
        }

        private void Topic_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            if (!(sender is FrameworkElement element) ||
                !(element.DataContext is ForumTopicItem item))
            {
                return;
            }

            e.Handled = true;
            ShowTopicMenu(element, item);
        }

        private void ShowTopicMenu(FrameworkElement target, ForumTopicItem item)
        {
            var menu = new MenuFlyout();

            if (item.UnreadCount > 0 || item.UnreadMentionCount > 0 || item.UnreadReactionCount > 0)
            {
                var markRead = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText477") };
                markRead.Click += async (s, e) => await MarkTopicReadAsync(item);
                menu.Items.Add(markRead);
            }

            if (_canManageTopics)
            {
                var pin = new MenuFlyoutItem { Text = item.IsPinned ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText478") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText479") };
                pin.Click += async (s, e) => await ToggleTopicPinnedAsync(item);
                menu.Items.Add(pin);

                var close = new MenuFlyoutItem { Text = item.IsClosed ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText480") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText481") };
                close.Click += async (s, e) => await ToggleTopicClosedAsync(item);
                menu.Items.Add(close);

                menu.Items.Add(new MenuFlyoutSeparator());

                var delete = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText482") };
                delete.Click += async (s, e) => await DeleteTopicAsync(item);
                menu.Items.Add(delete);
            }

            if (menu.Items.Count > 0)
            {
                menu.ShowAt(target);
            }
        }

        private async Task MarkTopicReadAsync(ForumTopicItem item)
        {
            if (item.LastMessageId != 0)
            {
                await _protoService.SendAsync(
                    new ViewMessages(_chatId, new[] { item.LastMessageId }, null, true));
            }

            if (item.UnreadMentionCount > 0)
            {
                await _protoService.SendAsync(
                    new ReadAllForumTopicMentions(_chatId, unchecked((int)item.MessageThreadId)));
            }

            if (item.UnreadReactionCount > 0)
            {
                await _protoService.SendAsync(
                    new ReadAllForumTopicReactions(_chatId, unchecked((int)item.MessageThreadId)));
            }

            await LoadTopicsAsync(SearchBox.Text);
        }

        private async Task ToggleTopicPinnedAsync(ForumTopicItem item)
        {
            var response = await _protoService.SendAsync(
                new ToggleForumTopicIsPinned(_chatId, unchecked((int)item.MessageThreadId), !item.IsPinned));

            if (!(response is Error))
            {
                await LoadTopicsAsync(SearchBox.Text);
            }
        }

        private async Task ToggleTopicClosedAsync(ForumTopicItem item)
        {
            var response = await _protoService.SendAsync(
                new ToggleForumTopicIsClosed(_chatId, unchecked((int)item.MessageThreadId), !item.IsClosed));

            if (!(response is Error))
            {
                await LoadTopicsAsync(SearchBox.Text);
            }
        }

        private async Task DeleteTopicAsync(ForumTopicItem item)
        {
            var confirm = await new ContentDialog
            {
                Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText483"),
                Content = item.Name,
                PrimaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText484"),
                CloseButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText485"),
                DefaultButton = ContentDialogButton.Close
            }.ShowAsync();

            if (confirm != ContentDialogResult.Primary)
            {
                return;
            }

            var response = await _protoService.SendAsync(
                new DeleteForumTopic(_chatId, unchecked((int)item.MessageThreadId)));

            if (!(response is Error))
            {
                await LoadTopicsAsync(SearchBox.Text);
            }
        }

        private void TopicsList_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (!(e.ClickedItem is ForumTopicItem item) || item.MessageThreadId == 0 || _chatId == 0)
            {
                return;
            }

            // Forum topics are already ordered by TDLib. Opening directly by
            // chatId + forumTopicId avoids the legacy NavigateToChat path trying
            // to restore LastMessageId before the forum thread has hydrated.
            var navigation = NavigationService.GetForFrame(Frame) as TLNavigationService;
            navigation?.Navigate(typeof(ChatThreadPage), $"{_chatId};{item.MessageThreadId}");
        }

        private async void CreateTopic_Click(object sender, RoutedEventArgs e)
        {
            var input = new TextBox
            {
                PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText486"),
                MaxLength = 128
            };

            var dialog = new ContentDialog
            {
                Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText487"),
                Content = input,
                PrimaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText255"),
                CloseButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText485"),
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync();
            var name = input.Text?.Trim();

            if (result != ContentDialogResult.Primary || string.IsNullOrEmpty(name))
            {
                return;
            }

            var response = await _protoService.SendAsync(
                new CreateForumTopic(_chatId, name, false, new ForumTopicIcon(0x6FB9F0, 0)));

            if (response is Error error)
            {
                await new ContentDialog
                {
                    Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText488"),
                    Content = error.Message,
                    CloseButtonText = "OK"
                }.ShowAsync();
                return;
            }

            SearchBox.Text = string.Empty;
            await LoadTopicsAsync(string.Empty);
        }
    }

    public sealed class ForumTopicItem
    {
        private readonly IProtoService _protoService;

        public ForumTopic Topic { get; }

        public ForumTopicItem(IProtoService protoService, ForumTopic topic)
        {
            _protoService = protoService;
            Topic = topic;
            var iconColor = ToColor(topic?.Info?.Icon?.Color ?? 0x6FB9F0);
            IconBrush = new SolidColorBrush(iconColor);
            IconBackgroundBrush = new SolidColorBrush(Color.FromArgb(
                34, iconColor.R, iconColor.G, iconColor.B));
        }

        public long MessageThreadId => Topic?.Info.GetForumTopicIdCompat() ?? 0;
        public long LastMessageId => Topic?.LastMessage?.Id ?? 0;
        public string Name => Topic?.Info?.Name ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText489");

        public string Initial
        {
            get
            {
                var name = Name.Trim();
                return name.Length == 0 ? "#" : name.Substring(0, 1).ToUpperInvariant();
            }
        }

        public Brush IconBrush { get; }
        public Brush IconBackgroundBrush { get; }

        public long CustomEmojiId => Topic?.Info?.Icon?.CustomEmojiId ?? 0;
        public bool IsGeneral => Topic?.Info?.IsGeneral == true;

        public Visibility CustomEmojiVisibility =>
            CustomEmojiId != 0 ? Visibility.Visible : Visibility.Collapsed;

        public Visibility GeneralIconVisibility =>
            CustomEmojiId == 0 && IsGeneral
                ? Visibility.Visible
                : Visibility.Collapsed;

        public Visibility DefaultIconVisibility =>
            CustomEmojiId == 0 && !IsGeneral
                ? Visibility.Visible
                : Visibility.Collapsed;

        public bool IsPinned => Topic?.IsPinned == true;
        public bool IsClosed => Topic?.Info?.IsClosed == true;
        public int UnreadCount => Topic?.UnreadCount ?? 0;
        public int UnreadMentionCount => Topic?.UnreadMentionCount ?? 0;
        public int UnreadReactionCount => Topic?.UnreadReactionCount ?? 0;

        public string AttentionText =>
            UnreadMentionCount > 0 ? "@" :
            UnreadReactionCount > 0 ? "♥" : string.Empty;

        public Visibility AttentionVisibility =>
            (UnreadMentionCount > 0 || UnreadReactionCount > 0)
                ? Visibility.Visible
                : Visibility.Collapsed;

        public string Sender
        {
            get
            {
                var message = Topic?.LastMessage;
                if (message == null || message.IsService())
                {
                    return string.Empty;
                }

                if (message.IsOutgoing)
                {
                    return Strings.Resources.FromYou + ": ";
                }

                if (message.SenderId is MessageSenderUser userSender)
                {
                    var user = _protoService?.GetUser(userSender.UserId);
                    if (user != null)
                    {
                        var name = !string.IsNullOrWhiteSpace(user.FirstName)
                            ? user.FirstName.Trim()
                            : user.GetFullName();

                        return string.IsNullOrWhiteSpace(name) ? string.Empty : name + ": ";
                    }
                }
                else if (message.SenderId is MessageSenderChat chatSender)
                {
                    var chat = _protoService?.GetChat(chatSender.ChatId);
                    if (chat != null && !string.IsNullOrWhiteSpace(chat.Title))
                    {
                        return chat.Title.Trim() + ": ";
                    }
                }

                return string.Empty;
            }
        }

        public string Preview => GetPreview(Topic?.LastMessage);

        public string Time
        {
            get
            {
                var message = Topic?.LastMessage;
                return message == null ? string.Empty : Utils.UnixTimestampToDateTime(message.Date).ToString("HH:mm");
            }
        }

        public string UnreadText => Topic != null && Topic.UnreadCount > 0 ? Topic.UnreadCount.ToString() : string.Empty;
        public Visibility UnreadVisibility => Topic != null && Topic.UnreadCount > 0 ? Visibility.Visible : Visibility.Collapsed;

        public string Status
        {
            get
            {
                if (Topic?.Info?.IsClosed == true)
                {
                    return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText490");
                }

                return Topic?.IsPinned == true ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText491") : string.Empty;
            }
        }

        public string StatusGlyph
        {
            get
            {
                if (Topic?.Info?.IsClosed == true)
                {
                    return "\uE72E";
                }

                return Topic?.IsPinned == true ? "\uE840" : string.Empty;
            }
        }

        public Visibility StatusVisibility =>
            string.IsNullOrEmpty(StatusGlyph) ? Visibility.Collapsed : Visibility.Visible;

        private static Color ToColor(int rgb)
        {
            return Color.FromArgb(
                255,
                (byte)((rgb >> 16) & 0xFF),
                (byte)((rgb >> 8) & 0xFF),
                (byte)(rgb & 0xFF));
        }

        private static string GetPreview(Message message)
        {
            if (message == null)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText492");
            }

            if (message.Content is MessageText text)
            {
                return text.Text?.Text ?? string.Empty;
            }

            if (message.Content is MessagePhoto)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText493");
            }

            if (message.Content is MessageVideo)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText425");
            }

            if (message.Content is MessageAnimation)
            {
                return "GIF";
            }

            if (message.Content is MessageSticker)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText088");
            }

            if (message.Content is MessageVoiceNote)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText494");
            }

            if (message.Content is MessageVideoNote)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText495");
            }

            if (message.Content is MessageAudio)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText496");
            }

            if (message.Content is MessageDocument)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText360");
            }

            if (message.Content is MessagePoll)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText497");
            }

            return Strings.Resources.Message;
        }
    }
}
