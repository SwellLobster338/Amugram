using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Unigram.Common;
using Unigram.Navigation.Services;
using Unigram.Services;
using Windows.System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Unigram.Views
{
    public sealed partial class ForumTopicsPage : HostedPage
    {
        private readonly IProtoService _protoService;
        private long _chatId;
        private bool _loading;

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

            TopicHeader.Text = chat == null ? "Темы" : chat.Title + " · темы";

            // TDLib allows creating topics either through the ordinary-member
            // can_create_topics permission or through the administrator
            // can_manage_topics right. Do not show a dead + button otherwise.
            var canCreateTopics = await CanCreateTopicsAsync(chat);
            CreateTopicButton.Visibility = canCreateTopics
                ? Visibility.Visible
                : Visibility.Collapsed;
            CreateTopicColumn.Width = canCreateTopics
                ? new GridLength(48)
                : new GridLength(0);

            await LoadTopicsAsync(string.Empty);
        }

        private async Task<bool> CanCreateTopicsAsync(Chat chat)
        {
            if (chat == null)
            {
                return false;
            }

            // Regular members may be explicitly allowed to create topics.
            if (chat.Permissions != null && chat.Permissions.CanCreateTopics)
            {
                return true;
            }

            if (!(chat.Type is ChatTypeSupergroup supergroupType))
            {
                return false;
            }

            var supergroup = _protoService.GetSupergroup(supergroupType.SupergroupId);
            if (supergroup == null)
            {
                supergroup = await _protoService.SendAsync(new GetSupergroup(supergroupType.SupergroupId)) as Supergroup;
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

        private async void SearchBox_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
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
                PlaceholderText = "Название темы",
                MaxLength = 128
            };

            var dialog = new ContentDialog
            {
                Title = "Новая тема",
                Content = input,
                PrimaryButtonText = "Создать",
                CloseButtonText = "Отмена",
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
                    Title = "Не удалось создать тему",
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
            IconBrush = new SolidColorBrush(ToColor(topic?.Info?.Icon?.Color ?? 0x6FB9F0));
        }

        public long MessageThreadId => Topic?.Info.GetForumTopicIdCompat() ?? 0;
        public long LastMessageId => Topic?.LastMessage?.Id ?? 0;
        public string Name => Topic?.Info?.Name ?? "Тема";

        public string Initial
        {
            get
            {
                var name = Name.Trim();
                return name.Length == 0 ? "#" : name.Substring(0, 1).ToUpperInvariant();
            }
        }

        public Brush IconBrush { get; }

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
                    return "закрыта";
                }

                return Topic?.IsPinned == true ? "закреплена" : string.Empty;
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
                return "Нет сообщений";
            }

            if (message.Content is MessageText text)
            {
                return text.Text?.Text ?? string.Empty;
            }

            if (message.Content is MessagePhoto)
            {
                return "Фото";
            }

            if (message.Content is MessageVideo)
            {
                return "Видео";
            }

            if (message.Content is MessageAnimation)
            {
                return "GIF";
            }

            if (message.Content is MessageSticker)
            {
                return "Стикер";
            }

            if (message.Content is MessageVoiceNote)
            {
                return "Голосовое сообщение";
            }

            if (message.Content is MessageVideoNote)
            {
                return "Видеосообщение";
            }

            if (message.Content is MessageAudio)
            {
                return "Аудио";
            }

            if (message.Content is MessageDocument)
            {
                return "Файл";
            }

            if (message.Content is MessagePoll)
            {
                return "Опрос";
            }

            return Strings.Resources.Message;
        }
    }
}
