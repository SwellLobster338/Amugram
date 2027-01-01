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
using Windows.UI.Core;
using Windows.UI.Input;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class ForumTopicsPage : HostedPage, IHandle<UpdateNewMessage>, IHandle<UpdateMessageContent>, IHandle<UpdateChatNotificationSettings>
    {
        private static readonly int[] TopicIconColorPalette =
        {
            0x6FB9F0, 0xFFD67E, 0xCB86DB,
            0x8EEE98, 0xFF93B2, 0xFB6F5F
        };

        private readonly IProtoService _protoService;
        private long _chatId;
        private bool _canManageTopics;
        private CancellationTokenSource _searchDebounce;

        private void TopicTitleRow_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateTopicTitleWidth(sender as Grid);
        }

        private void TopicTitleText_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateTopicTitleWidth((sender as FrameworkElement)?.Parent as Grid);
        }

        private void TopicTitleText_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
        {
            var titleRow = sender.Parent as Grid;
            _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => UpdateTopicTitleWidth(titleRow));
        }

        private void UpdateTopicTitleWidth(Grid titleRow)
        {
            if (titleRow == null)
            {
                return;
            }

            var titleText = titleRow.Children.OfType<TextBlock>().FirstOrDefault();
            var indicators = titleRow.Children.OfType<StackPanel>().FirstOrDefault();
            if (titleText == null || indicators == null)
            {
                return;
            }

            var available = Math.Max(0, titleRow.ActualWidth - indicators.ActualWidth);
            if (double.IsNaN(titleText.MaxWidth) || Math.Abs(titleText.MaxWidth - available) > 0.5)
            {
                titleText.MaxWidth = available;
            }
        }
        private int _loadGeneration;
        private readonly List<ForumTopicItem> _allTopics = new List<ForumTopicItem>();
        private int _nextOffsetDate;
        private long _nextOffsetMessageId;
        private int _nextOffsetForumTopicId;
        private bool _hasMoreTopics;
        private bool _isLoadingTopics;
        private IEventAggregator _topicUpdates;
        private CancellationTokenSource _topicRefresh;
        private double? _topicReturnOffset;
        private bool _resettingSearch;
        private string _activeQuery = string.Empty;

        public ObservableCollection<ForumTopicItem> Topics { get; } = new ObservableCollection<ForumTopicItem>();

        public ForumTopicsPage()
        {
            InitializeComponent();
            _protoService = TLContainer.Current.Resolve<IProtoService>();
            NavigationCacheMode = NavigationCacheMode.Enabled;
        }

        protected override async void OnNavigatedTo(NavigationEventArgs e)
        {
            base.OnNavigatedTo(e);

            var previousChatId = _chatId;
            long id;
            if (e.Parameter is long value)
            {
                id = value;
            }
            else if (!long.TryParse(e.Parameter?.ToString(), out id))
            {
                return;
            }

            var returningToSameForum = e.NavigationMode == NavigationMode.Back && previousChatId == id && Topics.Count > 0;
            if (previousChatId != id)
            {
                _topicReturnOffset = null;
                _searchDebounce?.Cancel();
                _resettingSearch = true;
                try { SearchBox.Text = string.Empty; }
                finally { _resettingSearch = false; }
                _activeQuery = string.Empty;
            }
            _chatId = id;
            _topicUpdates?.Unsubscribe(this);
            _topicUpdates = TLContainer.Current.Resolve<IEventAggregator>(_protoService.SessionId);
            _topicUpdates?.Subscribe(this);

            var chat = _protoService.GetChat(_chatId);
            if (chat == null)
            {
                chat = await _protoService.SendAsync(new GetChat(_chatId)) as Chat;
            }

            TopicHeader.Text = chat == null ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText475") : chat.Title + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText476");

            // Start populating the list without waiting for the separate
            // permission lookup used by the create-topic button.
            var initialLoad = returningToSameForum ? Task.CompletedTask : LoadTopicsAsync(string.Empty);
            if (returningToSameForum)
            {
                var offset = _topicReturnOffset;
                _topicReturnOffset = null;
                if (offset.HasValue)
                {
                    await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
                    {
                        if (_chatId == id)
                            TopicsList.GetScrollViewer()?.ChangeView(null, offset.Value, null, true);
                    });
                }
            }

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

            if (!returningToSameForum)
            {
                await initialLoad;
            }
            else
            {
                await RefreshVisibleTopicStateAsync();
            }
        }

        protected override void OnNavigatedFrom(NavigationEventArgs e)
        {
            _topicUpdates?.Unsubscribe(this);
            _topicUpdates = null;
            _topicRefresh?.Cancel();
            base.OnNavigatedFrom(e);
        }

        public void Handle(UpdateNewMessage update)
        {
            if (update?.Message?.ChatId == _chatId)
                QueueTopicRefresh();
        }

        public void Handle(UpdateMessageContent update)
        {
            if (update?.ChatId == _chatId)
                QueueTopicRefresh();
        }

        public async void Handle(UpdateChatNotificationSettings update)
        {
            if (update?.ChatId != _chatId) return;
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (_topicUpdates == null || update.ChatId != _chatId) return;
                var replacements = new Dictionary<long, ForumTopicItem>();
                var chat = _protoService.GetChat(_chatId);
                if (chat == null) return;
                var muted = _protoService.GetNotificationSettingsMuteFor(chat) > 0;
                foreach (var item in _allTopics)
                {
                    if (item.Topic?.NotificationSettings?.UseDefaultMuteFor == true && item.IsMuted != muted)
                        replacements[item.MessageThreadId] = new ForumTopicItem(_protoService, _chatId, item.Topic);
                }
                for (var i = 0; i < _allTopics.Count; i++)
                    if (replacements.TryGetValue(_allTopics[i].MessageThreadId, out var item)) _allTopics[i] = item;
                for (var i = 0; i < Topics.Count; i++)
                    if (replacements.TryGetValue(Topics[i].MessageThreadId, out var item)) Topics[i] = item;
            });
        }

        private async void QueueTopicRefresh()
        {
            try
            {
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, async () =>
                {
                    if (_topicUpdates == null) return;
                    _topicRefresh?.Cancel();
                    var refresh = _topicRefresh = new CancellationTokenSource();
                    try
                    {
                        await Task.Delay(350, refresh.Token);
                        if (!refresh.IsCancellationRequested)
                            await RefreshVisibleTopicStateAsync();
                    }
                    catch (TaskCanceledException) { }
                });
            }
            catch (Exception) { }
        }
        private async Task RefreshVisibleTopicStateAsync()
        {
            var chatId = _chatId;
            var generation = Volatile.Read(ref _loadGeneration);
            var query = _activeQuery;
            var response = await _protoService.SendAsync(new GetForumTopics(chatId, query, 0, false, false, 0, 0, 0, 100));
            if (_topicUpdates == null || chatId != _chatId || generation != Volatile.Read(ref _loadGeneration) ||
                !(response is ForumTopics topics) || topics.Topics == null)
            {
                return;
            }

            var refreshed = topics.Topics.Where(topic => topic?.Info != null)
                .Select(topic => new ForumTopicItem(_protoService, chatId, topic)).ToList();
            var byId = refreshed.GroupBy(item => item.MessageThreadId)
                .ToDictionary(group => group.Key, group => group.First());

            if (query.Length == 0)
            {
                // Preserve already loaded pages while applying the server's first
                // page order, including newly created topics.
                var ordered = refreshed.GroupBy(item => item.MessageThreadId)
                    .Select(group => group.First()).ToList();
                for (var index = 0; index < ordered.Count; index++)
                {
                    var item = ordered[index];
                    var current = -1;
                    for (var candidate = index; candidate < Topics.Count; candidate++)
                        if (Topics[candidate].MessageThreadId == item.MessageThreadId) { current = candidate; break; }
                    if (current < 0) Topics.Insert(index, item);
                    else
                    {
                        if (current != index) Topics.Move(current, index);
                        if (!Topics[index].HasSamePresentation(item)) Topics[index] = item;
                    }
                }
                var remaining = _allTopics.Where(item => !byId.ContainsKey(item.MessageThreadId)).ToList();
                _allTopics.Clear();
                _allTopics.AddRange(ordered);
                _allTopics.AddRange(remaining);
            }
            else
            {
                for (var index = 0; index < Topics.Count; index++)
                {
                    var existing = Topics[index];
                    if (byId.TryGetValue(existing.MessageThreadId, out var item) && !existing.HasSamePresentation(item))
                        Topics[index] = item;
                }
            }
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

        private async Task LoadTopicsAsync(string query, bool append = false)
        {
            if (_chatId == 0 || (append && (_isLoadingTopics || !_hasMoreTopics)))
            {
                return;
            }

            var normalizedQuery = (query ?? string.Empty).Trim();
            if (!append)
            {
                _activeQuery = normalizedQuery;
                if (normalizedQuery.Length == 0) _allTopics.Clear();
                _nextOffsetDate = 0;
                _nextOffsetMessageId = 0;
                _nextOffsetForumTopicId = 0;
                _hasMoreTopics = true;
                Topics.Clear();
                if (normalizedQuery.Length > 0)
                {
                    foreach (var cachedTopic in _allTopics.Where(item =>
                        item.Name.IndexOf(normalizedQuery, StringComparison.CurrentCultureIgnoreCase) >= 0))
                    {
                        Topics.Add(cachedTopic);
                    }
                }
            }

            var generation = append ? Volatile.Read(ref _loadGeneration) : Interlocked.Increment(ref _loadGeneration);
            _isLoadingTopics = true;
            LoadingRing.IsActive = !append;
            EmptyPanel.Visibility = Visibility.Collapsed;

            try
            {
                var previousDate = _nextOffsetDate;
                var previousMessageId = _nextOffsetMessageId;
                var previousTopicId = _nextOffsetForumTopicId;
                var response = await _protoService.SendAsync(new GetForumTopics(
                    _chatId, normalizedQuery, 0, false, false, previousDate, previousMessageId, previousTopicId, 100));

                if (generation != Volatile.Read(ref _loadGeneration))
                {
                    return;
                }

                if (!(response is ForumTopics topics) || topics.Topics == null)
                {
                    _hasMoreTopics = false;
                    EmptyPanel.Visibility = Topics.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                    return;
                }

                var seen = new HashSet<long>(Topics.Select(item => item.MessageThreadId));
                var result = new List<ForumTopicItem>();
                foreach (var topic in topics.Topics)
                {
                    var id = topic?.Info.GetForumTopicIdCompat() ?? 0;
                    if (id != 0 && seen.Add(id)) result.Add(new ForumTopicItem(_protoService, _chatId, topic));
                }

                foreach (var item in result) Topics.Add(item);
                if (normalizedQuery.Length == 0) _allTopics.AddRange(result);

                _nextOffsetDate = topics.NextOffsetDate;
                _nextOffsetMessageId = topics.NextOffsetMessageId;
                _nextOffsetForumTopicId = topics.NextOffsetForumTopicId;
                _hasMoreTopics = topics.Topics.Count > 0 &&
                    (_nextOffsetDate != previousDate || _nextOffsetMessageId != previousMessageId || _nextOffsetForumTopicId != previousTopicId);
                EmptyPanel.Visibility = Topics.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            finally
            {
                if (generation == Volatile.Read(ref _loadGeneration))
                {
                    _isLoadingTopics = false;
                    LoadingRing.IsActive = false;
                }
            }
        }

        private void TopicsList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue || !_hasMoreTopics || _isLoadingTopics ||
                args.ItemIndex < Math.Max(0, Topics.Count - 5)) return;

            _ = LoadTopicsAsync(_activeQuery, true);
        }

        private async void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_resettingSearch) return;
            _searchDebounce?.Cancel();
            var debounce = _searchDebounce = new CancellationTokenSource();
            var query = (SearchBox.Text ?? string.Empty).Trim();

            try
            {
                await Task.Delay(300, debounce.Token);
            }
            catch (TaskCanceledException)
            {
                return;
            }

            if (debounce.IsCancellationRequested)
            {
                return;
            }

            if (query.Length == 0)
            {
                await LoadTopicsAsync(string.Empty);
                return;
            }

            // LoadTopicsAsync seeds local matches before the TDLib query, then
            // merges the remote page by topic id instead of replacing those hits.
            await LoadTopicsAsync(query);
        }

        private void TopicCustomEmoji_Loaded(object sender, RoutedEventArgs e)
        {
            var host = sender as ContentControl;
            var existing = host?.Content as ContentControl;
            UpdateTopicCustomEmoji(host);
            // A recycled holder can be loaded after its first lookup failed or
            // completed before the row joined the visual tree. Retry on load.
            if (existing != null && ReferenceEquals(host.Content, existing) &&
                host.Tag is long id && existing.Content is TextBlock)
            {
                CustomEmojiInlineHelper.LoadAsync(_protoService, new Dictionary<long, List<ContentControl>>
                {
                    [id] = new List<ContentControl> { existing }
                }, 26);
            }
        }

        private void TopicCustomEmoji_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs args)
        {
            UpdateTopicCustomEmoji(sender as ContentControl);
        }

        private void UpdateTopicCustomEmoji(ContentControl host)
        {
            if (host == null)
            {
                return;
            }

            if (!(host.DataContext is ForumTopicItem item) || item.CustomEmojiId == 0)
            {
                host.Content = null;
                host.Tag = null;
                return;
            }

            if (host.Tag is long id && id == item.CustomEmojiId && host.Content != null)
            {
                return;
            }

            // Each recycled row gets a fresh holder. Pending downloads can only
            // update the old holder, which is no longer in the visual tree.
            host.Tag = item.CustomEmojiId;
            var placeholder = CustomEmojiInlineHelper.CreatePlaceholder(item.IsGeneral ? "#" : item.Initial, 26);
            host.Content = placeholder;
            var targets = new Dictionary<long, List<ContentControl>>
            {
                [item.CustomEmojiId] = new List<ContentControl> { placeholder }
            };

            CustomEmojiInlineHelper.LoadAsync(_protoService, targets, 26);
            _ = RetryTopicCustomEmojiAsync(host, placeholder, item.CustomEmojiId);
        }

        private async Task RetryTopicCustomEmojiAsync(ContentControl host, ContentControl placeholder, long emojiId)
        {
            foreach (var delay in new[] { 1500, 4000, 10000 })
            {
                await Task.Delay(delay);
                if (!(host.Tag is long currentId) || currentId != emojiId ||
                    !ReferenceEquals(host.Content, placeholder) || !(placeholder.Content is TextBlock))
                {
                    return;
                }

                CustomEmojiInlineHelper.LoadAsync(_protoService, new Dictionary<long, List<ContentControl>>
                {
                    [emojiId] = new List<ContentControl> { placeholder }
                }, 26);
            }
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

            var mute = new MenuFlyoutItem
            {
                Text = IsTopicMuted(item) ? Strings.Resources.UnmuteNotifications : Strings.Resources.MuteNotifications
            };
            mute.Click += async (s, e) => await ToggleTopicMutedAsync(item);
            menu.Items.Add(mute);

            if (_canManageTopics)
            {
                if (!item.IsGeneral)
                {
                    var edit = new MenuFlyoutItem { Text = Strings.Resources.EditName };
                    edit.Click += async (s, e) => await EditTopicAsync(item);
                    menu.Items.Add(edit);
                }

                var pin = new MenuFlyoutItem { Text = item.IsPinned ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText478") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText479") };
                pin.Click += async (s, e) => await ToggleTopicPinnedAsync(item);
                menu.Items.Add(pin);

                if (!item.IsGeneral)
                {
                    var close = new MenuFlyoutItem { Text = item.IsClosed ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText480") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText481") };
                    close.Click += async (s, e) => await ToggleTopicClosedAsync(item);
                    menu.Items.Add(close);

                    menu.Items.Add(new MenuFlyoutSeparator());

                    var delete = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText482") };
                    delete.Click += async (s, e) => await DeleteTopicAsync(item);
                    menu.Items.Add(delete);
                }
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

        private async Task EditTopicAsync(ForumTopicItem item)
        {
            if (!_canManageTopics || item == null || item.IsGeneral)
            {
                return;
            }

            var input = new TextBox
            {
                Text = item.Name,
                MaxLength = 128,
                TextWrapping = TextWrapping.NoWrap
            };
            input.SelectionStart = input.Text.Length;

            var dialog = new ContentDialog
            {
                Title = Strings.Resources.EditName,
                Content = input,
                PrimaryButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText255"),
                CloseButtonText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText485"),
                DefaultButton = ContentDialogButton.Primary
            };

            var result = await dialog.ShowAsync();
            var name = input.Text?.Trim();
            if (result != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(name) || name == item.Name)
            {
                return;
            }

            var response = await _protoService.SendAsync(new EditForumTopic(
                _chatId,
                unchecked((int)item.MessageThreadId),
                name,
                true,
                item.CustomEmojiId));

            if (response is Error error)
            {
                await ShowTopicErrorAsync(Strings.Resources.EditName, error);
                return;
            }

            if (response is Ok)
            {
                await LoadTopicsAsync(SearchBox.Text);
            }
            else
            {
                await ShowTopicErrorAsync(Strings.Resources.EditName, Strings.Resources.UnknownError);
            }
        }

        private async Task ToggleTopicPinnedAsync(ForumTopicItem item)
        {
            var response = await _protoService.SendAsync(
                new ToggleForumTopicIsPinned(_chatId, unchecked((int)item.MessageThreadId), !item.IsPinned));

            if (response is Error error)
            {
                await ShowTopicErrorAsync(item.Name, error);
                return;
            }

            if (response is Ok)
            {
                await LoadTopicsAsync(SearchBox.Text);
            }
        }

        private bool IsTopicMuted(ForumTopicItem item)
        {
            var settings = item?.Topic?.NotificationSettings;
            if (settings == null)
            {
                return false;
            }

            if (!settings.UseDefaultMuteFor)
            {
                return settings.MuteFor > 0;
            }

            var chat = _protoService.GetChat(_chatId);
            return chat != null && _protoService.GetNotificationSettingsMuteFor(chat) > 0;
        }

        private async Task ToggleTopicMutedAsync(ForumTopicItem item)
        {
            var current = item?.Topic?.NotificationSettings;
            if (item == null || item.MessageThreadId == 0)
            {
                return;
            }

            if (current == null)
            {
                await ShowTopicErrorAsync(item.Name, Strings.Resources.UnknownError);
                return;
            }

            var settings = new ChatNotificationSettings(
                current.UseDefaultMuteFor, current.MuteFor,
                current.UseDefaultSound, current.SoundId,
                current.UseDefaultShowPreview, current.ShowPreview,
                current.UseDefaultMuteStories, current.MuteStories,
                current.UseDefaultStorySound, current.StorySoundId,
                current.UseDefaultShowStoryPoster, current.ShowStoryPoster,
                current.UseDefaultDisablePinnedMessageNotifications, current.DisablePinnedMessageNotifications,
                current.UseDefaultDisableMentionNotifications, current.DisableMentionNotifications);
            settings.UseDefaultMuteFor = false;
            settings.MuteFor = IsTopicMuted(item) ? 0 : int.MaxValue;

            var response = await _protoService.SendAsync(new SetForumTopicNotificationSettings(
                _chatId,
                unchecked((int)item.MessageThreadId),
                settings));

            if (response is Error error)
            {
                await ShowTopicErrorAsync(item.Name, error);
                return;
            }

            if (response is Ok)
            {
                await LoadTopicsAsync(SearchBox.Text);
            }
            else
            {
                await ShowTopicErrorAsync(item.Name, Strings.Resources.UnknownError);
            }
        }

        private async Task ToggleTopicClosedAsync(ForumTopicItem item)
        {
            var response = await _protoService.SendAsync(
                new ToggleForumTopicIsClosed(_chatId, unchecked((int)item.MessageThreadId), !item.IsClosed));

            if (response is Error error)
            {
                await ShowTopicErrorAsync(item.Name, error);
                return;
            }

            if (response is Ok)
            {
                await LoadTopicsAsync(SearchBox.Text);
            }
        }

        private async Task DeleteTopicAsync(ForumTopicItem item)
        {
            if (item == null || item.IsGeneral)
            {
                return;
            }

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

            if (response is Error error)
            {
                await ShowTopicErrorAsync(item.Name, error);
                return;
            }

            if (response is Ok)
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
            var navigation = NavigationService.GetForFrame(Frame);
            if (navigation == null) return;
            _topicReturnOffset = TopicsList.GetScrollViewer()?.VerticalOffset;
            var state = new Dictionary<string, object>
            {
                ["forum_topic"] = item.Topic
            };
            var chat = _protoService.GetChat(_chatId);
            if (chat != null)
            {
                state["forum_chat"] = chat;
            }
            if (!navigation.Navigate(typeof(ChatThreadPage), $"{_chatId};{item.MessageThreadId}", state))
            {
                _topicReturnOffset = null;
            }
        }

        private async void CreateTopic_Click(object sender, RoutedEventArgs e)
        {
            var selectedColor = TopicIconColorPalette[0];
            var input = new TextBox
            {
                PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText486"),
                MaxLength = 128
            };

            var colors = new WrapGrid
            {
                Orientation = Orientation.Horizontal,
                MaximumRowsOrColumns = 4,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(-4, 4, -4, 0)
            };

            foreach (var color in TopicIconColorPalette)
            {
                var button = new Button
                {
                    Width = 48,
                    Height = 48,
                    Padding = new Thickness(0),
                    BorderThickness = new Thickness(0),
                    Background = new SolidColorBrush(Colors.Transparent),
                    Tag = color
                };
                AutomationProperties.SetName(button, "#" + color.ToString("X6"));

                var accentBrush = Application.Current.Resources.ContainsKey("SystemControlHighlightAccentBrush")
                    ? Application.Current.Resources["SystemControlHighlightAccentBrush"] as Brush
                    : null;
                if (accentBrush == null)
                {
                    accentBrush = new SolidColorBrush(Colors.White);
                }

                var ring = new Border
                {
                    Width = 40,
                    Height = 40,
                    CornerRadius = new CornerRadius(20),
                    BorderThickness = new Thickness(color == selectedColor ? 2 : 0),
                    BorderBrush = accentBrush,
                    Background = new SolidColorBrush(Colors.Transparent),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var chip = new Ellipse
                {
                    Width = 32,
                    Height = 32,
                    Fill = new SolidColorBrush(Color.FromArgb(
                        255, (byte)((color >> 16) & 0xFF), (byte)((color >> 8) & 0xFF), (byte)(color & 0xFF))),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var check = new FontIcon
                {
                    Glyph = "\uE73E",
                    FontFamily = new FontFamily("Segoe MDL2 Assets"),
                    FontSize = 14,
                    Foreground = new SolidColorBrush(Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Visibility = color == selectedColor ? Visibility.Visible : Visibility.Collapsed
                };

                var content = new Grid();
                content.Children.Add(ring);
                content.Children.Add(chip);
                content.Children.Add(check);
                button.Content = content;
                button.Click += (s, args) =>
                {
                    selectedColor = color;
                    foreach (var candidate in colors.Children.OfType<Button>())
                    {
                        if (!(candidate.Content is Grid grid) || grid.Children.Count < 3)
                        {
                            continue;
                        }

                        var selected = (int)candidate.Tag == selectedColor;
                        if (grid.Children[0] is Border border)
                        {
                            border.BorderThickness = new Thickness(selected ? 2 : 0);
                        }

                        if (grid.Children[2] is FontIcon marker)
                        {
                            marker.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
                        }
                    }
                };
                colors.Children.Add(button);
            }

            var contentPanel = new Amugram.Controls.MobileStackPanel { ItemSpacing = 8 };
            contentPanel.Children.Add(input);
            contentPanel.Children.Add(new TextBlock
            {
                Text = Strings.Resources.SelectColor,
                FontSize = 14,
                Margin = new Thickness(0, 4, 0, 0)
            });
            contentPanel.Children.Add(colors);

            var dialog = new ContentDialog
            {
                Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText487"),
                Content = contentPanel,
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
                new CreateForumTopic(_chatId, name, false, new ForumTopicIcon(selectedColor, 0)));

            if (response is Error error)
            {
                await ShowTopicErrorAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText488"), error);
                return;
            }

            if (response is Ok)
            {
                SearchBox.Text = string.Empty;
                await LoadTopicsAsync(string.Empty);
            }
        }

        private static async Task ShowTopicErrorAsync(string title, Error error)
        {
            if (error == null)
            {
                return;
            }

            await ShowTopicErrorAsync(title, error.Message);
        }

        private static async Task ShowTopicErrorAsync(string title, string message)
        {
            await new ContentDialog
            {
                Title = title,
                Content = message,
                CloseButtonText = "OK"
            }.ShowAsync();
        }
    }

    public sealed class ForumTopicItem
    {
        private readonly IProtoService _protoService;

        public ForumTopic Topic { get; }

        // Avoid recycling a visible row when a refresh returned the same
        // presentation. Replacing every row interrupts touch and icon loading.
        public bool HasSamePresentation(ForumTopicItem other)
        {
            return other != null && MessageThreadId == other.MessageThreadId &&
                LastMessageId == other.LastMessageId && Name == other.Name &&
                Sender == other.Sender && Preview == other.Preview && Time == other.Time &&
                CustomEmojiId == other.CustomEmojiId && IsGeneral == other.IsGeneral &&
                Topic?.Info?.Icon?.Color == other.Topic?.Info?.Icon?.Color &&
                IsMuted == other.IsMuted && IsPinned == other.IsPinned && IsClosed == other.IsClosed &&
                UnreadCount == other.UnreadCount && UnreadMentionCount == other.UnreadMentionCount &&
                UnreadReactionCount == other.UnreadReactionCount;
        }

        public ForumTopicItem(IProtoService protoService, long chatId, ForumTopic topic)
        {
            _protoService = protoService;
            Topic = topic;
            var notificationSettings = topic?.NotificationSettings;
            if (notificationSettings != null)
            {
                if (!notificationSettings.UseDefaultMuteFor)
                {
                    IsMuted = notificationSettings.MuteFor > 0;
                }
                else
                {
                    var chat = protoService?.GetChat(chatId);
                    IsMuted = chat != null && protoService.GetNotificationSettingsMuteFor(chat) > 0;
                }
            }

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
        public bool IsMuted { get; }
        public Visibility MutedVisibility => IsMuted ? Visibility.Visible : Visibility.Collapsed;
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
                return message == null ? string.Empty : FormatTopicTime(message.Date);
            }
        }

        internal static string FormatTopicTime(int unixTime)
        {
            if (unixTime <= 0)
            {
                return string.Empty;
            }

            var date = DateTimeOffset.FromUnixTimeSeconds(unixTime).ToLocalTime();
            var today = DateTimeOffset.Now.Date;
            var valueDate = date.Date;

            if (valueDate == today)
            {
                return date.ToString("HH:mm");
            }

            if (valueDate < today && valueDate >= today.AddDays(-6))
            {
                return date.ToString("ddd");
            }

            return date.ToString("d");
        }

        public string UnreadText => Topic != null && Topic.UnreadCount > 0 ? Topic.UnreadCount.ToString() : string.Empty;
        public Visibility UnreadVisibility => Topic != null && Topic.UnreadCount > 0 ? Visibility.Visible : Visibility.Collapsed;

        // Mirrors the upstream TopicListViewModel/ForumTopicVerticalCell
        // accessibility summary so touch and screen-reader users get the same
        // topic context even when badge/icon text is rendered separately.
        public string AutomationName
        {
            get
            {
                var parts = new List<string> { Name };
                if (UnreadCount > 0) parts.Add(Amugram.Services.LocaleService.Current.GetString("NewMessages", UnreadCount));
                if (UnreadMentionCount > 0) parts.Add("@ " + UnreadMentionCount);
                if (UnreadReactionCount > 0) parts.Add("♥ " + UnreadReactionCount);
                if (!string.IsNullOrWhiteSpace(Sender) || !string.IsNullOrWhiteSpace(Preview)) parts.Add((Sender + Preview).Trim());
                if (!string.IsNullOrWhiteSpace(Time)) parts.Add(Time);
                if (IsClosed) parts.Add(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText490"));
                else if (IsPinned) parts.Add(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText491"));
                return string.Join(", ", parts.Where(part => !string.IsNullOrWhiteSpace(part)));
            }
        }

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
