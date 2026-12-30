using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Numerics;
using System.Reactive.Linq;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Cells;
using Amugram.Controls.Chats;
using Amugram.Controls.Gallery;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.Views.Popups;
using Amugram.ViewModels.Chats;
using Amugram.ViewModels.Delegates;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views.Chats
{
    public sealed partial class ChatSharedMediaView : UserControl, INavigablePage, IFileDelegate
    {
        private readonly ConditionalWeakTable<MediaCollection, MediaMonthGroups> _mediaGroups =
            new ConditionalWeakTable<MediaCollection, MediaMonthGroups>();

        private object CreateMediaGroups(MediaCollection source)
        {
            if (source == null) return null;
            return _mediaGroups.GetValue(source, collection => new MediaMonthGroups(collection)).View;
        }

        [Windows.UI.Xaml.Data.Bindable]
        public sealed class MediaMonth : ObservableCollection<Message>
        {
            public string Key { get; set; }
            public DateTime Month { get; set; }
        }

        private sealed class MediaMonthGroups : ObservableCollection<MediaMonth>
        {
            private readonly MediaCollection _source;
            private readonly Windows.UI.Xaml.Data.CollectionViewSource _viewSource;
            public object View => _viewSource.View;

            public MediaMonthGroups(MediaCollection source)
            {
                _source = source;
                foreach (var message in source) AddMessage(message);
                source.CollectionChanged += SourceChanged;
                _viewSource = new Windows.UI.Xaml.Data.CollectionViewSource
                {
                    IsSourceGrouped = true,
                    Source = this
                };
            }

            private void SourceChanged(object sender, NotifyCollectionChangedEventArgs args)
            {
                if (args.Action == NotifyCollectionChangedAction.Add)
                {
                    foreach (var item in args.NewItems)
                        if (item is Message message) AddMessage(message);
                }
                else
                {
                    Clear();
                    foreach (var message in _source) AddMessage(message);
                }
            }

            private void AddMessage(Message message)
            {
                if (message == null || message.Content is MessageHeaderDate) return;
                var date = Utils.UnixTimestampToDateTime(message.Date);
                var month = new DateTime(date.Year, date.Month, 1);
                var group = this.FirstOrDefault(x => x.Month == month);
                if (group == null)
                {
                    group = new MediaMonth { Month = month, Key = BindConvert.MonthGrouping(date) };
                    var index = 0;
                    while (index < Count && this[index].Month > month) index++;
                    Insert(index, group);
                }
                if (group.Any(x => x.Id == message.Id)) return;
                var position = group.Count;
                while (position > 0 && group[position - 1].Id < message.Id) position--;
                group.Insert(position, message);
            }
        }
        public ChatSharedMediaViewModel ViewModel => DataContext as ChatSharedMediaViewModel;

        public ChatSharedMediaView()
        {
            InitializeComponent();
            MediaBody.AddHandler(PointerPressedEvent, new PointerEventHandler(MediaBody_PointerPressed), true);
            MediaBody.AddHandler(PointerMovedEvent, new PointerEventHandler(MediaBody_PointerMoved), true);
            MediaBody.AddHandler(PointerReleasedEvent, new PointerEventHandler(MediaBody_PointerReleased), true);
            MediaBody.AddHandler(PointerCanceledEvent, new PointerEventHandler(MediaBody_PointerCanceled), true);

            _tabs = new ObservableCollection<ChatSharedMediaTab>();
            _tabs.Add(_mediaHeader = new ChatSharedMediaTab { Title = Strings.Resources.SharedMediaTab2 });
            _tabs.Add(_filesHeader = new ChatSharedMediaTab { Title = Strings.Resources.SharedFilesTab2 });
            _tabs.Add(_linksHeader = new ChatSharedMediaTab { Title = Strings.Resources.SharedLinksTab2 });
            _tabs.Add(_musicHeader = new ChatSharedMediaTab { Title = Strings.Resources.SharedMusicTab2 });
            _tabs.Add(_voiceHeader = new ChatSharedMediaTab { Title = Strings.Resources.SharedVoiceTab2 });
            _tabs.Add(new ChatSharedMediaTab { Title = Services.LocaleService.Current.GetString("Additional.SharedPollTab") });

            Header.ItemsSource = _tabs;
            Header.SelectedIndex = 0;
            Loaded += View_Loaded;
            Unloaded += View_Unloaded;
        }

        private long _modernChatId;
        protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size availableSize)
        {
            try { return base.MeasureOverride(availableSize); }
            catch
            {
                MasterDetailPanel.RecordLayoutFailure("ChatSharedMediaView.Measure selected=" + ScrollingHost.SelectedIndex, this, availableSize);
                throw;
            }
        }

        private sealed class ModernProfileTab { public ModernFeaturePopup Content; }
        private readonly List<ModernProfileTab> _modernTabs = new List<ModernProfileTab>();
        private ModernProfileTab _selectedModernTab;
        private ModernFeaturePopup _activeModernTab;
        private bool _updatingTabs;
        private bool _syncingHeader;
        private bool _changingSelection;
        private bool _viewLoaded;
        private MediaCollection _emptyStateMedia;
        private MediaCollection _emptyStateFiles;
        private MediaCollection _emptyStateLinks;
        private MediaCollection _emptyStateMusic;
        private MediaCollection _emptyStateVoice;
        private MediaCollection _emptyStatePolls;
        private bool _emptyStateUpdatePending;
        private string _lastFilesStateTrace;
        private int? _mediaTotalCount;
        private long? _mediaStateChatId;
        private int _searchLifetime;
        private readonly List<IDisposable> _searchSubscriptions = new List<IDisposable>();
        private readonly List<ScrollViewer> _gestureScrollViewers = new List<ScrollViewer>();
        private uint? _swipePointer;
        private CoreWindow _swipeCoreWindow;
        private Windows.Foundation.Point _swipeStart;
        protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size finalSize)
        {
            try { return base.ArrangeOverride(finalSize); }
            catch
            {
                MasterDetailPanel.RecordLayoutFailure("ChatSharedMediaView.Arrange selected=" + ScrollingHost.SelectedIndex, this, finalSize);
                throw;
            }
        }

        public void SetModernTabs(Chat chat, Amugram.Navigation.Services.INavigationService navigation)
        {
            _updatingTabs = true;
            try { SetModernTabsCore(chat, navigation); }
            finally
            {
                _updatingTabs = false;
                SyncHeaderSelection();
                ActivateModernTab();
            }
        }
        private void SetModernTabsCore(Chat chat, Amugram.Navigation.Services.INavigationService navigation)
        {
            if (chat?.Id == _modernChatId) return;
            _activeModernTab?.Deactivate(); _activeModernTab = null;
            SelectModernTab(null);
            for (var i = 0; i < _modernTabs.Count; i++) _tabs.RemoveAt(0);
            _modernTabs.Clear(); _modernChatId = chat?.Id ?? 0;
            if (chat == null) return;
            if (ViewModel.ProtoService.IsSavedMessages(chat))
            {
                var stories = Services.LocaleService.Current.GetString("Additional.BackportText230");
                var archive = Services.LocaleService.Current.GetString("Desktop.ProfileStoriesArchive");
                AddModernTab(stories, () => new ProfileStoriesGrid(ViewModel.ProtoService, chat.Id, true, false, false), navigation);
                AddModernTab(archive, () => new ProfileStoriesGrid(ViewModel.ProtoService, chat.Id, true, true), navigation);
                SelectModernTab(_modernTabs[0]);
                return;
            }
            if (!(chat?.Type is ChatTypePrivate) && !(chat?.Type is ChatTypeSupergroup channel && channel.IsChannel)) return;
            AddModernTab(Services.LocaleService.Current.GetString("Additional.BackportText230"),
                () => new ProfileStoriesGrid(ViewModel.ProtoService, chat.Id, false), navigation);
            AddModernTab(Services.LocaleService.Current.GetString("Additional.BackportText231"),
                () => new ProfileGiftsGrid(ViewModel.ProtoService, chat.Id), navigation);
            SelectModernTab(_modernTabs[0]);
        }
        private void AddModernTab(string title, Func<ModernFeaturePopup> create, Amugram.Navigation.Services.INavigationService navigation)
        {
            // Keep modern controls outside the phone's native Pivot collection.
            var view = create();
            view.SetNavigation(navigation);
            view.Loaded += (s, e) => AttachModernScroll(view);
            var item = new ModernProfileTab { Content = view };
            var index = _modernTabs.Count;
            _modernTabs.Add(item);
            _tabs.Insert(index, new ChatSharedMediaTab { Title = title });
        }
        private void SyncHeaderSelection()
        {
            var index = _selectedModernTab != null ? _modernTabs.IndexOf(_selectedModernTab)
                : _modernTabs.Count + ScrollingHost.SelectedIndex;
            if (_tabs == null || index < 0 || index >= _tabs.Count) return;
            _syncingHeader = true;
            try
            {
                Header.SelectedItem = _tabs[index];
                // On phone-sized layouts the profile tab strip is wider than the
                // viewport. Keep selection synchronized after content swipes too,
                // so the active tab does not remain off-screen.
                Header.ScrollIntoView(_tabs[index]);
            }
            finally { _syncingHeader = false; }
        }
        private void SelectModernTab(ModernProfileTab tab)
        {
            if (_selectedModernTab != tab) { _activeModernTab?.Deactivate(); _activeModernTab = null; }
            _selectedModernTab = tab;
            ModernHost.Content = tab?.Content;
            ModernHost.Visibility = tab != null ? Visibility.Visible : Visibility.Collapsed;
            ScrollingHost.Visibility = tab != null ? Visibility.Collapsed : Visibility.Visible;
            if (!_updatingTabs && !_changingSelection) { SyncHeaderSelection(); ActivateModernTab(); }
        }
        private void AttachModernScroll(ModernFeaturePopup view)
        {
            var viewer = view.ScrollViewer;
            if (viewer == null) return;
            viewer.ViewChanged -= ScrollViewer_ViewChanged;
            viewer.ViewChanged += ScrollViewer_ViewChanged;
            AttachGestureToActiveScrollViewer();
            viewer.VerticalScrollMode = !_isEmbedded || _isLocked ? ScrollMode.Auto : ScrollMode.Disabled;
            viewer.VerticalScrollBarVisibility = !_isEmbedded || _isLocked ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden;
            if (!(view is ProfileMediaGrid) && viewer.Content is FrameworkElement panel) panel.MinHeight = ScrollingHost.ActualHeight + 12;
            viewer.ChangeView(null, 12, null, true);
        }
        private void ActivateModernTab()
        {
            if (!_viewLoaded || _updatingTabs || ViewModel?.Chat == null) return;
            AttachGestureToActiveScrollViewer();
            if (_activeModernTab == _selectedModernTab?.Content) return;
            _activeModernTab?.Deactivate(); _activeModernTab = null;
            if (_selectedModernTab != null)
            {
                _activeModernTab = _selectedModernTab.Content;
                _activeModernTab?.Activate();
            }
        }

        public void OnNavigatedTo(NavigationEventArgs e)
        {
            StartSearchSubscriptions();
            ViewModel.PropertyChanged += OnPropertyChanged;
            LoadPollsIfSelected();
        }

        public void OnNavigatedFrom(NavigationEventArgs e)
        {
            ViewModel.PropertyChanged -= OnPropertyChanged;
            StopSearchSubscriptions();
        }

        private void View_Loaded(object sender, RoutedEventArgs e)
        {
            _viewLoaded = true;
            RefreshEmptyStateCollections();
            StartSearchSubscriptions();
            ActivateModernTab();
            AttachGestureToActiveScrollViewer();
            LoadPollsIfSelected();
            EnsureSelectedLegacyCollection();
            UpdateEmptyStateVisibility();
        }

        private void View_Unloaded(object sender, RoutedEventArgs e)
        {
            _viewLoaded = false;
            DetachEmptyStateCollections();
            ClearBodySwipeTracking();
            StopSearchSubscriptions();
            ClearGestureScrollViewers();
            _activeModernTab?.Deactivate();
            _activeModernTab = null;
        }

        private void StartSearchSubscriptions()
        {
            if (_searchSubscriptions.Count > 0)
            {
                return;
            }

            var lifetime = ++_searchLifetime;
            _searchSubscriptions.Add(InitializeSearch(SearchFiles, () => new SearchMessagesFilterDocument(), lifetime));
            _searchSubscriptions.Add(InitializeSearch(SearchLinks, () => new SearchMessagesFilterUrl(), lifetime));
            _searchSubscriptions.Add(InitializeSearch(SearchMusic, () => new SearchMessagesFilterAudio(), lifetime));
            _searchSubscriptions.Add(InitializeSearch(SearchVoice, () => new SearchMessagesFilterVoiceNote(), lifetime));
            _searchSubscriptions.Add(InitializeSearch(SearchPolls, () => new SearchMessagesFilterPoll(), lifetime));
        }

        private void StopSearchSubscriptions()
        {
            _searchLifetime++;
            foreach (var subscription in _searchSubscriptions)
            {
                subscription.Dispose();
            }

            _searchSubscriptions.Clear();
        }

        public void UpdateSharedCount(Chat chat)
        {
            if (chat == null || ViewModel?.ProtoService == null)
            {
                return;
            }

            if (_mediaStateChatId != chat.Id)
            {
                _mediaStateChatId = chat.Id;
                _mediaTotalCount = null;
                _mediaHeader.Subtitle = null;
                _filesHeader.Subtitle = null;
                _linksHeader.Subtitle = null;
                _musicHeader.Subtitle = null;
                _voiceHeader.Subtitle = null;
                QueueEmptyStateUpdate();
            }

            ViewModel.ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(chat.Id, string.Empty, null, 0, 0, 1, new SearchMessagesFilterPhotoAndVideo(), 0), result =>
            {
                if (!IsCurrentSharedCountChat(chat.Id)) return;
                if (result is FoundChatMessages found)
                {
                    _mediaHeader.Subtitle = found.TotalCount.ToString();
                    _mediaTotalCount = found.TotalCount;
                    QueueEmptyStateUpdate();
                }
                else if (result is Messages messages)
                {
                    _mediaHeader.Subtitle = messages.TotalCount.ToString();
                    _mediaTotalCount = messages.TotalCount;
                    QueueEmptyStateUpdate();
                }
            });

            ViewModel.ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(chat.Id, string.Empty, null, 0, 0, 1, new SearchMessagesFilterDocument(), 0), result =>
            {
                if (!IsCurrentSharedCountChat(chat.Id)) return;
                if (result is FoundChatMessages found)
                    _filesHeader.Subtitle = found.TotalCount.ToString();
                else if (result is Messages messages)
                    _filesHeader.Subtitle = messages.TotalCount.ToString();
            });

            ViewModel.ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(chat.Id, string.Empty, null, 0, 0, 1, new SearchMessagesFilterUrl(), 0), result =>
            {
                if (!IsCurrentSharedCountChat(chat.Id)) return;
                if (result is FoundChatMessages found)
                    _linksHeader.Subtitle = found.TotalCount.ToString();
                else if (result is Messages messages)
                    _linksHeader.Subtitle = messages.TotalCount.ToString();
            });

            ViewModel.ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(chat.Id, string.Empty, null, 0, 0, 1, new SearchMessagesFilterAudio(), 0), result =>
            {
                if (!IsCurrentSharedCountChat(chat.Id)) return;
                if (result is FoundChatMessages found)
                    _musicHeader.Subtitle = found.TotalCount.ToString();
                else if (result is Messages messages)
                    _musicHeader.Subtitle = messages.TotalCount.ToString();
            });

            ViewModel.ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacySearchChatMessages(chat.Id, string.Empty, null, 0, 0, 1, new SearchMessagesFilterVoiceNote(), 0), result =>
            {
                if (!IsCurrentSharedCountChat(chat.Id)) return;
                if (result is FoundChatMessages found)
                    _voiceHeader.Subtitle = found.TotalCount.ToString();
                else if (result is Messages messages)
                    _voiceHeader.Subtitle = messages.TotalCount.ToString();
            });
        }

        private bool IsCurrentSharedCountChat(long chatId)
        {
            return _mediaStateChatId == chatId;
        }

        private readonly ObservableCollection<ChatSharedMediaTab> _tabs;
        private ChatSharedMediaTab _mediaHeader;
        private ChatSharedMediaTab _filesHeader;
        private ChatSharedMediaTab _linksHeader;
        private ChatSharedMediaTab _musicHeader;
        private ChatSharedMediaTab _voiceHeader;

        private bool _isLocked = false;

        private bool _isEmbedded;
        public bool IsEmbedded
        {
            get => _isEmbedded;
            set
            {
                Update(value, _isLocked);
            }
        }

        private IProfileTab _tab;
        public IProfileTab Tab
        {
            get => _tab;
            set
            {
                if (_tab != null && _tab is UserControl prev)
                {
                    prev.Loaded -= Tab_Loaded;

                    var index = ScrollingHost.Items.Cast<PivotItem>().ToList().FindIndex(x => ReferenceEquals(x.Content, prev));
                    if (index >= 0) { ScrollingHost.Items.RemoveAt(index); _tabs.RemoveAt(index + _modernTabs.Count); }
                }

                _tab = value;

                if (value != null && value is UserControl next)
                {
                    next.Loaded += Tab_Loaded;

                    var pivotItem = new PivotItem
                    {
                        Header = value.Text,
                        Content = next
                    };

                    var index = value.Index;
                    ScrollingHost.Items.Insert(index, pivotItem);

                    var tab = new ChatSharedMediaTab {Title = value.Text};
                    switch (value)
                    {
                        case Users.UserCommonChatsView uccv:
                            tab.Subtitle = uccv.GroupInCommonCount.ToString();
                            break;
                        case Supergroups.SupergroupMembersView sgmv:
                            if (ViewModel.Chat?.Type is ChatTypeBasicGroup dbasic && ViewModel.ProtoService.GetBasicGroup(dbasic.BasicGroupId) is BasicGroup dgroup)
                            {
                                tab.Subtitle = dgroup.MemberCount.ToString();
                                if (dgroup.MemberCount != sgmv.ViewModel.Members?.Count)
                                    sgmv.ViewModel.Members = new ViewModels.ChatMemberGroupedCollection(sgmv.ViewModel.ProtoService, sgmv.ViewModel.Chat.Id, string.Empty, !sgmv.ViewModel.IsEmbedded);
                            }
                            else if (ViewModel.Chat?.Type is ChatTypeSupergroup dsuper && ViewModel.ProtoService.GetSupergroup(dsuper.SupergroupId) is Supergroup dsgroup)
                                tab.Subtitle = dsgroup.MemberCount.ToString();
                            else
                                sgmv.ViewModel.PropertyChanged += SupergroupMembersViewModelPropertyChanged;
                            void SupergroupMembersViewModelPropertyChanged(object sender, PropertyChangedEventArgs e)
                            {
                                if (e.PropertyName.Equals("Members") && sender is ViewModels.Supergroups.SupergroupMembersViewModel vm)
                                {
                                    if (vm.Chat?.Type is ChatTypeBasicGroup basic && vm.ProtoService.GetBasicGroup(basic.BasicGroupId) is BasicGroup group)
                                        tab.Subtitle = group.MemberCount.ToString();
                                    else if (vm.Chat?.Type is ChatTypeSupergroup super && vm.ProtoService.GetSupergroup(super.SupergroupId) is Supergroup sgroup)
                                        tab.Subtitle = sgroup.MemberCount.ToString();
                                    sgmv.ViewModel.PropertyChanged -= SupergroupMembersViewModelPropertyChanged;
                                }
                            }
                            break;
                    }

                    _tabs.Insert(index + _modernTabs.Count, tab);
                }
            }
        }

        private void Update(bool embedded, bool locked)
        {
            _tab?.Update(embedded, locked);

            _isEmbedded = embedded;
            _isLocked = locked;

            var previous = (float)HeaderPage.ActualWidth;
            var size = embedded ? 640 : (float)ActualWidth;

            //Header.IsBackEnabled = !embedded;
            //Header.IsBackButtonVisible = embedded ? Microsoft.UI.Xaml.Controls.NavigationViewBackButtonVisible.Collapsed : Microsoft.UI.Xaml.Controls.NavigationViewBackButtonVisible.Visible;
            Header.Height = embedded ? 40 : 48;
            HeaderPage.Height = embedded ? 40 : 48;
            HeaderPage.BackVisibility = embedded ? Visibility.Collapsed : Visibility.Visible;
            HeaderPanel.CornerRadius = new CornerRadius(embedded ? 8 : 0, embedded ? 8 : 0, 0, 0);
            HeaderPanel.MaxWidth = double.PositiveInfinity;
            HeaderPanel.Margin = new Thickness(0);

            HeaderMedia.Padding = new Thickness(0, embedded ? 12 : embedded ? 12 + 8 : 8, 0, 0);
            HeaderFiles.Padding = HeaderLinks.Padding = HeaderMusic.Padding = HeaderVoice.Padding = HeaderPolls.Padding = new Thickness(0);
            HeaderFiles.Radius = HeaderLinks.Radius = HeaderMusic.Radius = HeaderVoice.Radius = HeaderPolls.Radius = new CornerRadius(embedded ? 0 : 8, embedded ? 0 : 8, 8, 8);
        }

        public ScrollViewer GetScrollViewer()
        {
            if (_selectedModernTab != null) return _selectedModernTab.Content.ScrollViewer;
            var tab = _tab;
            if (tab != null && ScrollingHost.SelectedItem is PivotItem profile && ReferenceEquals(profile.Content, tab)) return tab.GetScrollViewer();
            switch (LegacyTabIndex())
            {
                case 0:
                    return ScrollingMedia.GetScrollViewer();
                case 1:
                    return ScrollingFiles.GetScrollViewer();
                case 2:
                    return ScrollingLinks.GetScrollViewer();
                case 3:
                    return ScrollingMusic.GetScrollViewer();
                case 4:
                    return ScrollingVoice.GetScrollViewer();
                case 5:
                    return ScrollingPolls.GetScrollViewer();
            }

            return null;
        }

        private void AttachGestureToActiveScrollViewer()
        {
            DependencyObject activeContent = _selectedModernTab != null
                ? (DependencyObject)_selectedModernTab.Content
                : (ScrollingHost.SelectedItem as PivotItem)?.Content as DependencyObject;
            var next = new List<ScrollViewer>();
            CollectGestureScrollViewers(activeContent, next);
            // ProfilePage wraps this control in another ScrollViewer. That parent
            // can own the direct-manipulation pointer even when the child content
            // has its own virtualized GridView scroller.
            var ancestor = VisualTreeHelper.GetParent(MediaBody);
            while (ancestor != null)
            {
                if (ancestor is ScrollViewer parentScrollViewer && !next.Contains(parentScrollViewer))
                {
                    next.Add(parentScrollViewer);
                }
                ancestor = VisualTreeHelper.GetParent(ancestor);
            }

            var changed = false;
            foreach (var previous in _gestureScrollViewers.ToArray())
            {
                if (next.Contains(previous)) continue;
                previous.RemoveHandler(PointerPressedEvent, new PointerEventHandler(MediaBody_PointerPressed));
                previous.RemoveHandler(PointerMovedEvent, new PointerEventHandler(MediaBody_PointerMoved));
                previous.RemoveHandler(PointerReleasedEvent, new PointerEventHandler(MediaBody_PointerReleased));
                previous.RemoveHandler(PointerCanceledEvent, new PointerEventHandler(MediaBody_PointerCanceled));
                _gestureScrollViewers.Remove(previous);
                changed = true;
            }

            foreach (var scrollViewer in next)
            {
                if (_gestureScrollViewers.Contains(scrollViewer)) continue;
                // A descendant ListView/GridView may capture the touch instead of
                // bubbling its press/move/release to MediaBody or the page ScrollViewer.
                _gestureScrollViewers.Add(scrollViewer);
                scrollViewer.AddHandler(PointerPressedEvent, new PointerEventHandler(MediaBody_PointerPressed), true);
                scrollViewer.AddHandler(PointerMovedEvent, new PointerEventHandler(MediaBody_PointerMoved), true);
                scrollViewer.AddHandler(PointerReleasedEvent, new PointerEventHandler(MediaBody_PointerReleased), true);
                scrollViewer.AddHandler(PointerCanceledEvent, new PointerEventHandler(MediaBody_PointerCanceled), true);
                changed = true;
            }
            if (changed)
                StartupDiagnostics.Trace("profile.tabGesture.scrollers=" + string.Join(",", _gestureScrollViewers.Select(x => x.GetType().Name)));
        }

        private void ClearGestureScrollViewers()
        {
            foreach (var scrollViewer in _gestureScrollViewers)
            {
                scrollViewer.RemoveHandler(PointerPressedEvent, new PointerEventHandler(MediaBody_PointerPressed));
                scrollViewer.RemoveHandler(PointerMovedEvent, new PointerEventHandler(MediaBody_PointerMoved));
                scrollViewer.RemoveHandler(PointerReleasedEvent, new PointerEventHandler(MediaBody_PointerReleased));
                scrollViewer.RemoveHandler(PointerCanceledEvent, new PointerEventHandler(MediaBody_PointerCanceled));
            }

            _gestureScrollViewers.Clear();
        }

        private void CollectGestureScrollViewers(DependencyObject root, IList<ScrollViewer> viewers)
        {
            if (root == null) return;
            if (root is ScrollViewer scrollViewer && !viewers.Contains(scrollViewer))
            {
                viewers.Add(scrollViewer);
            }

            var count = VisualTreeHelper.GetChildrenCount(root);
            for (var index = 0; index < count; index++)
            {
                CollectGestureScrollViewers(VisualTreeHelper.GetChild(root, index), viewers);
            }
        }

        private int LegacyTabIndex()
        {
            return ScrollingHost.Items.Cast<PivotItem>().Take(ScrollingHost.SelectedIndex)
                .Count(x => !ReferenceEquals(x.Content, _tab));
        }

        public void SetScrollMode(bool enable)
        {
            foreach (var scrollViewer in GetScrollViewers())
            {
                if (enable)
                {
                    scrollViewer.VerticalScrollMode = ScrollMode.Auto;
                    scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
                    scrollViewer.ChangeView(null, 12, null, true);
                }
                else
                {
                    scrollViewer.ChangeView(null, 12, null, true);
                    scrollViewer.VerticalScrollMode = ScrollMode.Disabled;
                    scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
                }

                Update(_isEmbedded, enable);
            }
        }

        private IEnumerable<ScrollViewer> GetScrollViewers()
        {
            foreach (var item in _modernTabs)
                if (item.Content is ModernFeaturePopup view && view.ScrollViewer != null) yield return view.ScrollViewer;
            var viewer1 = ScrollingMedia?.GetScrollViewer();
            if (viewer1 != null)
            {
                yield return viewer1;
            }

            var viewer2 = ScrollingFiles?.GetScrollViewer();
            if (viewer2 != null)
            {
                yield return viewer2;
            }

            var viewer3 = ScrollingLinks?.GetScrollViewer();
            if (viewer3 != null)
            {
                yield return viewer3;
            }

            var viewer4 = ScrollingMusic?.GetScrollViewer();
            if (viewer4 != null)
            {
                yield return viewer4;
            }

            var viewer5 = ScrollingVoice?.GetScrollViewer();
            if (viewer5 != null)
            {
                yield return viewer5;
            }

            var pollsViewer = ScrollingPolls?.GetScrollViewer();
            if (pollsViewer != null)
            {
                yield return pollsViewer;
            }

            var viewer6 = _tab?.GetScrollViewer();
            if (viewer6 != null)
            {
                yield return viewer6;
            }
        }

        public event EventHandler<ScrollViewerViewChangedEventArgs> ViewChanged;
        public event EventHandler ProfileTopRequested;

        private IDisposable InitializeSearch(TextBox field, Func<SearchMessagesFilter> filter, int lifetime)
        {
            // Layout is supplied by SharedMediaSearchStyle before the tab is shown.
            var observable = Observable.FromEventPattern<TextChangedEventArgs>(field, "TextChanged");
            return observable.Throttle(TimeSpan.FromMilliseconds(Constants.TypingTimeout)).ObserveOnDispatcher().Subscribe(x =>
            {
                RunSearch(lifetime, field, filter);
            });
        }

        private void RunSearch(int lifetime, TextBox field, Func<SearchMessagesFilter> filter)
        {
            var viewModel = ViewModel;
            if (!_viewLoaded || lifetime != _searchLifetime || viewModel?.Chat == null)
            {
                return;
            }

            if (field == SearchPolls && (_selectedModernTab != null || ScrollingHost.SelectedItem != PollsTab))
            {
                return;
            }

            viewModel.Find(filter(), field.Text);
            if (field != SearchPolls)
            {
                field.Focus(FocusState.Programmatic);
            }
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatSharedMediaViewModel.Chat))
            {
                SearchPolls.Text = string.Empty;
                RefreshEmptyStateCollections();
                LoadPollsIfSelected();
                return;
            }

            if (e.PropertyName == nameof(ChatSharedMediaViewModel.Media) ||
                e.PropertyName == nameof(ChatSharedMediaViewModel.Files) ||
                e.PropertyName == nameof(ChatSharedMediaViewModel.Links) ||
                e.PropertyName == nameof(ChatSharedMediaViewModel.Music) ||
                e.PropertyName == nameof(ChatSharedMediaViewModel.Voice) ||
                e.PropertyName == nameof(ChatSharedMediaViewModel.Polls))
            {
                RefreshEmptyStateCollections();
                return;
            }

            if (e.PropertyName.Equals("SelectedItems"))
            {
                if (_selectedModernTab != null || (ScrollingHost.SelectedItem is PivotItem current && ReferenceEquals(current.Content, _tab))) return;
                switch (LegacyTabIndex())
                {
                    case 0:
                        ScrollingMedia.SelectedItems.AddRange(ViewModel.SelectedItems);
                        break;
                    case 1:
                        ScrollingFiles.SelectedItems.AddRange(ViewModel.SelectedItems);
                        break;
                    case 2:
                        ScrollingLinks.SelectedItems.AddRange(ViewModel.SelectedItems);
                        break;
                    case 3:
                        ScrollingMusic.SelectedItems.AddRange(ViewModel.SelectedItems);
                        break;
                    case 4:
                        ScrollingVoice.SelectedItems.AddRange(ViewModel.SelectedItems);
                        break;
                    case 5:
                        ScrollingPolls.SelectedItems.AddRange(ViewModel.SelectedItems);
                        break;
                }
            }
        }

        private void RefreshEmptyStateCollections()
        {
            var viewModel = ViewModel;
            ReplaceEmptyStateCollection(ref _emptyStateMedia, viewModel?.Media);
            ReplaceEmptyStateCollection(ref _emptyStateFiles, viewModel?.Files);
            ReplaceEmptyStateCollection(ref _emptyStateLinks, viewModel?.Links);
            ReplaceEmptyStateCollection(ref _emptyStateMusic, viewModel?.Music);
            ReplaceEmptyStateCollection(ref _emptyStateVoice, viewModel?.Voice);
            ReplaceEmptyStateCollection(ref _emptyStatePolls, viewModel?.Polls);
            QueueEmptyStateUpdate();
        }

        private void ReplaceEmptyStateCollection(ref MediaCollection current, MediaCollection next)
        {
            if (ReferenceEquals(current, next)) return;
            if (current != null)
            {
                current.CollectionChanged -= EmptyStateCollection_CollectionChanged;
                ((INotifyPropertyChanged)current).PropertyChanged -= EmptyStateCollection_PropertyChanged;
            }
            current = next;
            if (current != null)
            {
                current.CollectionChanged += EmptyStateCollection_CollectionChanged;
                ((INotifyPropertyChanged)current).PropertyChanged += EmptyStateCollection_PropertyChanged;
            }
        }

        private void DetachEmptyStateCollections()
        {
            ReplaceEmptyStateCollection(ref _emptyStateMedia, null);
            ReplaceEmptyStateCollection(ref _emptyStateFiles, null);
            ReplaceEmptyStateCollection(ref _emptyStateLinks, null);
            ReplaceEmptyStateCollection(ref _emptyStateMusic, null);
            ReplaceEmptyStateCollection(ref _emptyStateVoice, null);
            ReplaceEmptyStateCollection(ref _emptyStatePolls, null);
        }

        private void EmptyStateCollection_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            QueueEmptyStateUpdate();
        }

        private void EmptyStateCollection_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(MediaCollection.IsLoading) || e.PropertyName == nameof(MediaCollection.HasLoadError)) QueueEmptyStateUpdate();
        }

        private void QueueEmptyStateUpdate()
        {
            if (!_viewLoaded || _emptyStateUpdatePending) return;
            _emptyStateUpdatePending = true;
            var dispatcher = Window.Current?.Dispatcher;
            if (dispatcher == null)
            {
                _emptyStateUpdatePending = false;
                UpdateEmptyStateVisibility();
                return;
            }

            _ = dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                _emptyStateUpdatePending = false;
                UpdateEmptyStateVisibility();
            });
        }

        private void UpdateEmptyStateVisibility()
        {
            var mediaIsEmpty = ShouldShowMediaEmptyState(_emptyStateMedia != null && !_emptyStateMedia.HasLoadError,
                _emptyStateMedia?.IsLoading ?? false, _emptyStateMedia?.Count ?? 0,
                _emptyStateMedia?.HasMoreItems ?? false, _mediaTotalCount);
            MediaEmptyState.Visibility = mediaIsEmpty ? Visibility.Visible : Visibility.Collapsed;
            var filesSelected = _selectedModernTab == null && ReferenceEquals(Header.SelectedItem, _filesHeader);
            var filesWaiting = filesSelected && ViewModel?.Chat != null && (_emptyStateFiles == null || (_emptyStateFiles.Count == 0 && _emptyStateFiles.HasMoreItems && !_emptyStateFiles.HasLoadError));
            FilesLoadingRing.IsActive = filesWaiting;
            FilesLoadingRing.Visibility = filesWaiting ? Visibility.Visible : Visibility.Collapsed;
            FilesLoadState.Visibility = filesWaiting || (filesSelected && (_emptyStateFiles?.HasLoadError ?? false)) ? Visibility.Visible : Visibility.Collapsed;
            var filesStateTrace = "selected=" + filesSelected + ",headerIndex=" + Header.SelectedIndex + ",hasHeader=" + (_filesHeader != null) + ",collection=" + (_emptyStateFiles != null) + ",count=" + (_emptyStateFiles?.Count ?? -1) + ",loading=" + (_emptyStateFiles?.IsLoading ?? false) + ",more=" + (_emptyStateFiles?.HasMoreItems ?? false) + ",error=" + (_emptyStateFiles?.HasLoadError ?? false) + ",ring=" + FilesLoadingRing.Visibility + ",overlay=" + FilesLoadState.Visibility;
            if (!string.Equals(_lastFilesStateTrace, filesStateTrace, StringComparison.Ordinal))
            {
                _lastFilesStateTrace = filesStateTrace;
                StartupDiagnostics.Trace("shared.filesState " + filesStateTrace);
            }
            FilesEmptyState.Visibility = ShouldShowEmptyState(_emptyStateFiles != null && !_emptyStateFiles.HasLoadError,
                _emptyStateFiles?.IsLoading ?? false, _emptyStateFiles?.Count ?? 0,
                _emptyStateFiles?.HasMoreItems ?? false) ? Visibility.Visible : Visibility.Collapsed;
            LinksEmptyState.Visibility = ShouldShowEmptyState(_emptyStateLinks != null && !_emptyStateLinks.HasLoadError,
                _emptyStateLinks?.IsLoading ?? false, _emptyStateLinks?.Count ?? 0,
                _emptyStateLinks?.HasMoreItems ?? false) ? Visibility.Visible : Visibility.Collapsed;
            MusicEmptyState.Visibility = ShouldShowEmptyState(_emptyStateMusic != null && !_emptyStateMusic.HasLoadError,
                _emptyStateMusic?.IsLoading ?? false, _emptyStateMusic?.Count ?? 0,
                _emptyStateMusic?.HasMoreItems ?? false) ? Visibility.Visible : Visibility.Collapsed;
            VoiceEmptyState.Visibility = ShouldShowEmptyState(_emptyStateVoice != null && !_emptyStateVoice.HasLoadError,
                _emptyStateVoice?.IsLoading ?? false, _emptyStateVoice?.Count ?? 0,
                _emptyStateVoice?.HasMoreItems ?? false) ? Visibility.Visible : Visibility.Collapsed;
            PollsEmptyState.Visibility = ShouldShowEmptyState(_emptyStatePolls != null && !_emptyStatePolls.HasLoadError,
                _emptyStatePolls?.IsLoading ?? false, _emptyStatePolls?.Count ?? 0,
                _emptyStatePolls?.HasMoreItems ?? false) ? Visibility.Visible : Visibility.Collapsed;
        }

        private static bool ShouldShowEmptyState(bool hasCollection, bool isLoading, int itemCount, bool hasMoreItems)
        {
            return hasCollection && !isLoading && itemCount == 0 && !hasMoreItems;
        }

        private static bool ShouldShowMediaEmptyState(bool hasCollection, bool isLoading, int itemCount, bool hasMoreItems, int? knownTotalCount)
        {
            return hasCollection && (ShouldShowEmptyState(hasCollection, isLoading, itemCount, hasMoreItems) ||
                (knownTotalCount.HasValue && knownTotalCount.Value == 0 && !isLoading && itemCount == 0));
        }

        private async void RetryMedia_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is MediaCollection collection)
                await collection.RetryAsync();
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
        {
            if (ViewModel.SelectionMode != ListViewSelectionMode.None)
            {
                ViewModel.SelectionMode = ListViewSelectionMode.None;
                args.Handled = true;
            }
        }

        private async void Photo_Click(object sender, RoutedEventArgs e)
        {
            var element = sender as FrameworkElement;
            var message = element.Tag as Message;

            var viewModel = new ChatGalleryViewModel(ViewModel.ProtoService, ViewModel.Aggregator, message.ChatId, 0, message, true);
            await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => element);
        }

        private void List_SelectionModeChanged(DependencyObject sender, DependencyProperty dp)
        {
            //ScrollingMedia.IsItemClickEnabled = ViewModel.SelectionMode == ListViewSelectionMode.None;
            //ScrollingFiles.IsItemClickEnabled = ViewModel.SelectionMode == ListViewSelectionMode.None;
            //ScrollingLinks.IsItemClickEnabled = ViewModel.SelectionMode == ListViewSelectionMode.None;
            //ScrollingMusic.IsItemClickEnabled = ViewModel.SelectionMode == ListViewSelectionMode.None;

            if (ViewModel.SelectionMode == ListViewSelectionMode.None)
            {
                ManagePanel.Visibility = Visibility.Collapsed;
                //InfoPanel.Visibility = Visibility.Visible;
            }
            else
            {
                ManagePanel.Visibility = Visibility.Visible;
                //InfoPanel.Visibility = Visibility.Collapsed;
            }

            ViewModel.MessagesForwardCommand.RaiseCanExecuteChanged();
            ViewModel.MessagesDeleteCommand.RaiseCanExecuteChanged();
        }

        private void Manage_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.SelectionMode == ListViewSelectionMode.None)
            {
                ViewModel.SelectionMode = ListViewSelectionMode.Multiple;
            }
            else
            {
                ViewModel.SelectionMode = ListViewSelectionMode.None;
            }
        }

        private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ViewModel.SelectionMode == ListViewSelectionMode.Multiple)
            {
                var selected = ((ListViewBase)sender).SelectedItems.Cast<Message>();
                if (sender == ScrollingPolls)
                {
                    selected = selected.Where(message => message.Content is MessagePoll);
                }

                ViewModel.SelectedItems = selected.ToList();
            }
        }

        private void Poll_ItemClick(object sender, ItemClickEventArgs e)
        {
            var viewModel = ViewModel;
            if (viewModel?.SelectionMode == ListViewSelectionMode.None &&
                e.ClickedItem is Message message && message.Content is MessagePoll &&
                message.ChatId == viewModel.Chat?.Id)
            {
                viewModel.MessageViewCommand.Execute(message);
            }
        }

        private bool ConvertSelectionMode(ListViewSelectionMode mode)
        {
            List_SelectionModeChanged(null, null);
            return mode == ListViewSelectionMode.None ? false : true;
        }

        #region Context menu

        private void Message_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var element = sender as FrameworkElement;
            if (!(element?.Tag is Message message) || message.Content is MessageHeaderDate)
            {
                return;
            }

            var flyout = new MenuFlyout();
            var selected = ViewModel.SelectedItems;
            if (selected.Count > 0)
            {
                if (selected.Contains(message))
                {
                    //TODO: New feature for later. ;) Needs Translation (Beta guys)
                    //flyout.CreateFlyoutItem(ViewModel.MessagesForwardCommand, "Forward Selected", new FontIcon { Glyph = Icons.Share });
                    //flyout.CreateFlyoutItem(ViewModel.MessagesDeleteCommand, "Delete Selected", new FontIcon { Glyph = Icons.Delete });
                    //flyout.CreateFlyoutItem(ViewModel.MessagesUnselectCommand, "Clear Selection");
                }
                else
                {
                    flyout.CreateFlyoutItem(MessageSelect_Loaded, ViewModel.MessageSelectCommand, message, Strings.Additional.Select, new FontIcon { Glyph = Icons.Select });
                }
            }
            else
            {

                flyout.CreateFlyoutItem(MessageView_Loaded, ViewModel.MessageViewCommand, message, Strings.Resources.ShowInChat, new FontIcon { Glyph = Icons.Message });
                flyout.CreateFlyoutItem(MessageDelete_Loaded, ViewModel.MessageDeleteCommand, message, Strings.Resources.Delete, new FontIcon { Glyph = Icons.Delete });
                flyout.CreateFlyoutItem(MessageForward_Loaded, ViewModel.MessageForwardCommand, message, Strings.Resources.Forward, new FontIcon { Glyph = Icons.Forward });
                flyout.CreateFlyoutItem(MessageSelect_Loaded, ViewModel.MessageSelectCommand, message, Strings.Additional.Select, new FontIcon { Glyph = Icons.Select });
                if (!(message.Content is MessagePoll))
                {
                    flyout.CreateFlyoutItem(MessageSave_Loaded, ViewModel.MessageSaveCommand, message, Strings.Additional.SaveAs, new FontIcon { Glyph = Icons.SaveAs });
                }
            }

            args.ShowAt(flyout, element);
        }

        private bool MessageView_Loaded(Message message)
        {
            return true;
        }

        private bool MessageSave_Loaded(Message message)
        {
            return true;
        }

        private bool MessageDelete_Loaded(Message message)
        {
            return message.CanBeDeletedOnlyForSelfCompat() || message.CanBeDeletedForAllUsersCompat();
        }

        private bool MessageForward_Loaded(Message message)
        {
            return message.CanBeForwardedCompat();
        }

        private bool MessageSelect_Loaded(Message message)
        {
            return ViewModel.SelectionMode == ListViewSelectionMode.None;
        }

        #endregion

        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                if (sender is ListView)
                {
                    args.ItemContainer = new AccessibleChatListViewItem(ViewModel.ProtoService);
                }
                else
                {
                    args.ItemContainer = new ChatGridViewItem(ViewModel.ProtoService);
                }

                args.ItemContainer.Style = sender.ItemContainerStyle;
                args.ItemContainer.ContextRequested += Message_ContextRequested;
            }

            args.ItemContainer.ContentTemplate = sender.ItemTemplateSelector.SelectTemplate(args.Item, args.ItemContainer);
            if (ReferenceEquals(sender, ScrollingMedia))
            {
                args.ItemContainer.Width = double.NaN;
                args.ItemContainer.Height = double.NaN;
                args.ItemContainer.Margin = new Thickness(4);
            }
            args.IsContainerPrepared = true;
        }

        private void MediaItemsPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!(sender is ItemsWrapGrid panel) || e.NewSize.Width <= 0) return;
            var size = Math.Floor(e.NewSize.Width / 4);
            if (size <= 0) return;
            if (double.IsNaN(panel.ItemWidth) || Math.Abs(panel.ItemWidth - size) > 0.1) panel.ItemWidth = size;
            if (double.IsNaN(panel.ItemHeight) || Math.Abs(panel.ItemHeight - size) > 0.1) panel.ItemHeight = size;
        }

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            args.ItemContainer.Tag = args.Item;

            var message = args.Item as Message;
            if (message == null)
            {
                return;
            }
            if (sender == ScrollingPolls)
            {
                AutomationProperties.SetName(args.ItemContainer, string.Empty);
            }

            if (args.ItemContainer.ContentTemplateRoot is SimpleHyperlinkButton hyperlink)
            {
                if (message.Content is MessagePhoto photoMessage)
                {
                    var small = photoMessage.Photo.GetSmall();
                    var photo = hyperlink.Content as Image;
                    photo.Source = PlaceholderHelper.GetBitmap(ViewModel.ProtoService, small.Photo, 0, 0);
                }
                else if (message.Content is MessageVideo videoMessage && videoMessage.Video.Thumbnail != null)
                {
                    var grid = hyperlink.Content as Grid;
                    var photo = grid.Children[0] as Image;
                    photo.Source = PlaceholderHelper.GetBitmap(ViewModel.ProtoService, videoMessage.Video.Thumbnail.File, 0, 0);

                    var panel = grid.Children[1] as Grid;
                    var duration = panel.Children[1] as TextBlock;
                    duration.Text = videoMessage.Video.GetDuration();
                }
            }
            else if (args.ItemContainer.ContentTemplateRoot is SharedFileCell fileCell)
            {
                fileCell.UpdateMessage(ViewModel.ProtoService, ViewModel, message);
            }
            else if (args.ItemContainer.ContentTemplateRoot is SharedLinkCell linkCell)
            {
                linkCell.UpdateMessage(ViewModel.ProtoService, ViewModel.NavigationService, message);
            }
            else if (args.ItemContainer.ContentTemplateRoot is SharedAudioCell audioCell)
            {
                audioCell.UpdateMessage(ViewModel.PlaybackService, ViewModel.ProtoService, message);
            }
            else if (args.ItemContainer.ContentTemplateRoot is SharedVoiceCell voiceCell)
            {
                voiceCell.UpdateMessage(ViewModel.PlaybackService, ViewModel.ProtoService, message);
            }
            else if (sender == ScrollingPolls && message.Content is MessagePoll poll &&
                args.ItemContainer.ContentTemplateRoot is Grid row &&
                row.FindName("PollQuestion") is TextBlock title && row.FindName("PollDetails") is TextBlock subtitle)
            {
                var question = poll.Poll?.Question?.Text;
                title.Text = string.IsNullOrWhiteSpace(question) ? Strings.Resources.Poll : question;
                var type = poll.Poll?.Type is PollTypeQuiz ? Strings.Resources.QuizPoll : Strings.Resources.Poll;
                subtitle.Text = type + " · " + BindConvert.Current.DateExtended(message.Date);
                AutomationProperties.SetName(args.ItemContainer, title.Text + ", " + subtitle.Text);
            }
            else if (message.Content is MessageHeaderDate && args.ItemContainer.ContentTemplateRoot is TextBlock header)
            {
                header.Text = BindConvert.MonthGrouping(Utils.UnixTimestampToDateTime(message.Date));
            }

            if (args.ItemContainer.ContentTemplateRoot is FrameworkElement element)
            {
                element.Tag = message;
            }
        }

        public void UpdateFile(Telegram.Td.Api.File file)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            if (viewModel.Media != null && viewModel.Media.TryGetMessagesForFileId(file.Id, out IList<Message> messages))
            {
                foreach (var message in messages)
                {
                    message.UpdateFile(file);

                    var container = ScrollingMedia.ContainerFromItem(message) as GridViewItem;
                    var content = container?.ContentTemplateRoot as HyperlinkButton;

                    if (content == null)
                    {
                        continue;
                    }

                    if (message.Content is MessagePhoto photo)
                    {
                        var small = photo.Photo.GetSmall();
                        if (small != null && small.Photo.Id == file.Id && file.Local.IsDownloadingCompleted)
                        {
                            var thumbnail = content.Content as Image;
                            thumbnail.Source = PlaceholderHelper.GetBitmap(ViewModel.ProtoService, small.Photo, 0, 0);
                        }
                    }
                    else if (message.Content is MessageVideo video)
                    {
                        var thumb = video.Video.Thumbnail;
                        if (thumb != null && thumb.File.Id == file.Id && file.Local.IsDownloadingCompleted)
                        {
                            var grid = content.Content as Grid;
                            var thumbnail = grid.Children[0] as Image;
                            thumbnail.Source = PlaceholderHelper.GetBitmap(ViewModel.ProtoService, thumb.File, 0, 0);
                        }
                    }
                }

                if (file.Local.IsDownloadingCompleted && file.Remote.IsUploadingCompleted)
                {
                    messages.Clear();
                }
            }

            if (viewModel.Files != null && viewModel.Files.TryGetMessagesForFileId(file.Id, out messages))
            {
                foreach (var message in messages)
                {
                    message.UpdateFile(file);

                    var container = ScrollingFiles.ContainerFromItem(message) as ListViewItem;
                    var content = container?.ContentTemplateRoot as SharedFileCell;

                    if (container == null)
                    {
                        continue;
                    }

                    content.UpdateFile(message, file);
                }
            }

            if (viewModel.Music != null && viewModel.Music.TryGetMessagesForFileId(file.Id, out messages))
            {
                foreach (var message in messages)
                {
                    message.UpdateFile(file);

                    var container = ScrollingMusic.ContainerFromItem(message) as ListViewItem;
                    var content = container?.ContentTemplateRoot as SharedFileCell;

                    if (content == null)
                    {
                        continue;
                    }

                    content.UpdateFile(message, file);
                }
            }

            if (viewModel.Voice != null && viewModel.Voice.TryGetMessagesForFileId(file.Id, out messages))
            {
                foreach (var message in messages)
                {
                    message.UpdateFile(file);

                    var container = ScrollingVoice.ContainerFromItem(message) as ListViewItem;
                    var content = container?.ContentTemplateRoot as SharedFileCell;

                    if (content == null)
                    {
                        continue;
                    }

                    content.UpdateFile(message, file);
                }
            }
        }

        private void Header_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_syncingHeader || _updatingTabs || _changingSelection || _tabs == null) return;
            SelectHeaderIndex(Header.SelectedIndex);
        }

        private void SelectHeaderIndex(int index)
        {
            if (_tabs == null || index < 0 || index >= _tabs.Count || _changingSelection) return;
            _changingSelection = true;
            try
            {
                if (index < _modernTabs.Count) SelectModernTab(_modernTabs[index]);
                else { SelectModernTab(null); ScrollingHost.SelectedIndex = index - _modernTabs.Count; }
            }
            finally { _changingSelection = false; }
            SyncHeaderSelection();
            ActivateModernTab();
            if (_selectedModernTab == null) ScrollingHost_SelectionChanged(ScrollingHost, null);
            EnsureSelectedLegacyCollection();
            UpdateEmptyStateVisibility();
        }

        private int GetSwipeTarget(double horizontal, double vertical)
        {
            if (_tabs == null || _tabs.Count == 0 || Math.Abs(horizontal) < 50 || Math.Abs(horizontal) <= Math.Abs(vertical) * 1.5) return -1;
            var current = _selectedModernTab != null ? _modernTabs.IndexOf(_selectedModernTab) : _modernTabs.Count + ScrollingHost.SelectedIndex;
            return Math.Max(0, Math.Min(_tabs.Count - 1, current + (horizontal < 0 ? 1 : -1)));
        }

        private void MediaBody_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            if (e.Pointer.PointerDeviceType != Windows.Devices.Input.PointerDeviceType.Touch || ViewModel?.SelectionMode != ListViewSelectionMode.None) return;
            // The same press may bubble through the active content ScrollViewer,
            // the profile page ScrollViewer, and MediaBody. Keep the first sample
            // so all later move/release events use one stable gesture origin.
            if (_swipePointer == e.Pointer.PointerId) return;
            _swipePointer = e.Pointer.PointerId;
            _swipeStart = e.GetCurrentPoint(Window.Current.Content as UIElement ?? (UIElement)this).Position;
            AttachCoreWindowSwipeTracking();
            StartupDiagnostics.Trace("profile.tabGesture.press source=" + sender.GetType().Name
                + ",type=" + e.Pointer.PointerDeviceType + ",x=" + (int)_swipeStart.X + ",y=" + (int)_swipeStart.Y);
        }

        private void AttachCoreWindowSwipeTracking()
        {
            var coreWindow = Window.Current?.CoreWindow;
            if (coreWindow == null || ReferenceEquals(_swipeCoreWindow, coreWindow)) return;
            DetachCoreWindowSwipeTracking();
            _swipeCoreWindow = coreWindow;
            _swipeCoreWindow.PointerMoved += SwipeCoreWindow_PointerMoved;
            _swipeCoreWindow.PointerReleased += SwipeCoreWindow_PointerReleased;
        }

        private void DetachCoreWindowSwipeTracking()
        {
            if (_swipeCoreWindow == null) return;
            _swipeCoreWindow.PointerMoved -= SwipeCoreWindow_PointerMoved;
            _swipeCoreWindow.PointerReleased -= SwipeCoreWindow_PointerReleased;
            _swipeCoreWindow = null;
        }

        private void ClearBodySwipeTracking()
        {
            _swipePointer = null;
            DetachCoreWindowSwipeTracking();
        }

        private void SwipeCoreWindow_PointerMoved(CoreWindow sender, PointerEventArgs e)
        {
            if (_swipePointer != e.CurrentPoint.PointerId) return;
            HandleBodySwipeMoved(e.CurrentPoint.PointerId, e.CurrentPoint.Position, "coreWindow", null);
        }

        private void SwipeCoreWindow_PointerReleased(CoreWindow sender, PointerEventArgs e)
        {
            if (_swipePointer != e.CurrentPoint.PointerId) return;
            CompleteBodySwipe(e.CurrentPoint.PointerId, e.CurrentPoint.Position, "coreWindow", null);
        }

        private void MediaBody_PointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (_swipePointer == e.Pointer.PointerId)
            {
                StartupDiagnostics.Trace("profile.tabGesture.canceled type=" + e.Pointer.PointerDeviceType);
                ClearBodySwipeTracking();
            }
        }

        private void MediaBody_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_swipePointer != e.Pointer.PointerId) return;
            var position = e.GetCurrentPoint(Window.Current.Content as UIElement ?? (UIElement)this).Position;
            HandleBodySwipeMoved(e.Pointer.PointerId, position, sender.GetType().Name, e);
        }

        private void HandleBodySwipeMoved(uint pointerId, Windows.Foundation.Point position, string source, PointerRoutedEventArgs routedArgs)
        {
            if (_swipePointer != pointerId) return;
            var horizontal = position.X - _swipeStart.X;
            var vertical = position.Y - _swipeStart.Y;
            if (Math.Abs(horizontal) >= 10 || Math.Abs(vertical) >= 10)
                StartupDiagnostics.Trace("profile.tabGesture.motion source=" + source
                    + ",dx=" + (int)horizontal + ",dy=" + (int)vertical);
            if (Math.Abs(horizontal) < 50 || Math.Abs(horizontal) <= Math.Abs(vertical) * 1.5) return;

            var target = GetSwipeTarget(horizontal, vertical);
            StartupDiagnostics.Trace("profile.tabGesture.move source=" + source + ",dx=" + (int)horizontal
                + ",dy=" + (int)vertical + ",target=" + target);
            if (target < 0) return;

            // A nested ScrollViewer can capture the touch and keep the final
            // PointerReleased event from reaching MediaBody. Switch once the
            // horizontal intent is clear, before that capture cancels the gesture.
            ClearBodySwipeTracking();
            SelectHeaderIndex(target);
            if (routedArgs != null) routedArgs.Handled = true;
        }

        private void MediaBody_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (_swipePointer != e.Pointer.PointerId) return;
            var position = e.GetCurrentPoint(Window.Current.Content as UIElement ?? (UIElement)this).Position;
            CompleteBodySwipe(e.Pointer.PointerId, position, sender.GetType().Name, e);
        }

        private void CompleteBodySwipe(uint pointerId, Windows.Foundation.Point position, string source, PointerRoutedEventArgs routedArgs)
        {
            if (_swipePointer != pointerId) return;
            ClearBodySwipeTracking();
            if (position.Y - _swipeStart.Y >= 50 && Math.Abs(position.Y - _swipeStart.Y) > Math.Abs(position.X - _swipeStart.X) * 1.5
                && GetScrollViewer()?.VerticalOffset <= 12)
            {
                ProfileTopRequested?.Invoke(this, EventArgs.Empty);
                return;
            }
            var target = GetSwipeTarget(position.X - _swipeStart.X, position.Y - _swipeStart.Y);
            StartupDiagnostics.Trace("profile.tabGesture.release source=" + source + ",dx=" + (int)(position.X - _swipeStart.X)
                + ",dy=" + (int)(position.Y - _swipeStart.Y) + ",target=" + target);
            if (target < 0) return;
            SelectHeaderIndex(target);
            if (routedArgs != null) routedArgs.Handled = true;
        }

        private void ScrollingHost_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_updatingTabs || _changingSelection || _tabs == null || ScrollingHost.SelectedIndex < 0 || ScrollingHost.SelectedIndex >= _tabs.Count) return;
            if (_selectedModernTab != null) return;
            SyncHeaderSelection();
            LoadPollsIfSelected();
            AttachGestureToActiveScrollViewer();
            var vm = ViewModel;
            if (vm?.Chat == null) return;
            switch (ScrollingHost.SelectedIndex)
            {
                case 0: if (vm.Media == null) vm.Find(new SearchMessagesFilterPhotoAndVideo(), null); break;
                case 1:
                    if (vm.Files == null) vm.Find(new SearchMessagesFilterDocument(), null);
                    RefreshEmptyStateCollections();
                    break;
                case 2: if (vm.Links == null) vm.Find(new SearchMessagesFilterUrl(), null); break;
                case 3: if (vm.Music == null) vm.Find(new SearchMessagesFilterAudio(), null); break;
                case 4: if (vm.Voice == null) vm.Find(new SearchMessagesFilterVoiceNote(), null); break;
            }
        }

        private void EnsureSelectedLegacyCollection()
        {
            var viewModel = ViewModel;
            if (_selectedModernTab != null || viewModel?.Chat == null) return;

            if (ReferenceEquals(Header.SelectedItem, _filesHeader))
            {
                if (viewModel.Files == null) viewModel.Find(new SearchMessagesFilterDocument(), null);
                RefreshEmptyStateCollections();
                UpdateEmptyStateVisibility();
                return;
            }

            var index = Header.SelectedIndex - _modernTabs.Count;
            if (index < 0 || index >= ScrollingHost.Items.Count) return;
            switch (index)
            {
                case 0: if (viewModel.Media == null) viewModel.Find(new SearchMessagesFilterPhotoAndVideo(), null); break;
                case 2: if (viewModel.Links == null) viewModel.Find(new SearchMessagesFilterUrl(), null); break;
                case 3: if (viewModel.Music == null) viewModel.Find(new SearchMessagesFilterAudio(), null); break;
                case 4: if (viewModel.Voice == null) viewModel.Find(new SearchMessagesFilterVoiceNote(), null); break;
            }
            RefreshEmptyStateCollections();
        }
        private void LoadPollsIfSelected()
        {
            var viewModel = ViewModel;
            if (_selectedModernTab == null && ScrollingHost.SelectedItem == PollsTab &&
                viewModel?.Chat != null)
            {
                viewModel.Find(new SearchMessagesFilterPoll(), SearchPolls.Text);
            }
        }

        private void Scrolling_Loaded(object sender, RoutedEventArgs e)
        {
            if (ReferenceEquals(sender, ScrollingMedia))
            {
                var viewer = ScrollingMedia.GetScrollViewer();
                if (viewer != null)
                {
                    viewer.ViewChanged -= ScrollViewer_ViewChanged;
                    viewer.ViewChanged += ScrollViewer_ViewChanged;
                }
            }
            if (!_isEmbedded)
            {
                return;
            }

            var selector = sender as ListViewBase;
            selector.ItemsPanelRoot.MinHeight = ScrollingHost.ActualHeight + 12;

            if (selector == ScrollingMedia)
            {
                // Preserve offset zero so the first month and tile remain visible.
            }
            else if (selector == ScrollingFiles)
            {
                selector.ItemsPanelRoot.SizeChanged += ScrollingFiles_SizeChanged;
            }
            else if (selector == ScrollingLinks)
            {
                selector.ItemsPanelRoot.SizeChanged += ScrollingLinks_SizeChanged;
            }
            else if (selector == ScrollingMusic)
            {
                selector.ItemsPanelRoot.SizeChanged += ScrollingMusic_SizeChanged;
            }
            else if (selector == ScrollingVoice)
            {
                selector.ItemsPanelRoot.SizeChanged += ScrollingVoice_SizeChanged;
            }
            else if (selector == ScrollingPolls)
            {
                selector.ItemsPanelRoot.SizeChanged += ScrollingPolls_SizeChanged;
            }

            var scrollViewer = selector.GetScrollViewer();
            AttachGestureToActiveScrollViewer();
            scrollViewer.ChangeView(null, 12, null, true);
            scrollViewer.VerticalScrollMode = ScrollMode.Disabled;
            scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            scrollViewer.ViewChanged += ScrollViewer_ViewChanged;
        }

        private void Tab_Loaded(object sender, RoutedEventArgs e)
        {
            var tab = sender as IProfileTab;
            tab.Update(_isEmbedded, _isLocked);

            var selector = tab.GetSelector();
            selector.ItemsPanelRoot.MinHeight = ScrollingHost.ActualHeight + 12;

            selector.ItemsPanelRoot.SizeChanged += Tab_SizeChanged;

            var scrollViewer = selector.GetScrollViewer();
            AttachGestureToActiveScrollViewer();
            scrollViewer.ChangeView(null, 12, null, true);
            scrollViewer.VerticalScrollMode = ScrollMode.Disabled;
            scrollViewer.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden;
            scrollViewer.ViewChanged += ScrollViewer_ViewChanged;
        }

        public void UpdateMediaViewport(ScrollViewer viewer)
        {
            if (viewer == null || _selectedModernTab != null || LegacyTabIndex() != 0) return;
            if (viewer.ScrollableHeight - viewer.VerticalOffset < Math.Max(240, viewer.ViewportHeight))
                LoadNextMediaPage();
        }
        private async void LoadNextMediaPage()
        {
            var media = ViewModel?.Media;
            if (media == null || media.IsLoading || media.HasLoadError || !media.HasMoreItems) return;
            try { await media.LoadMoreItemsAsync(50); }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
        }
        private void ScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            if (sender is ScrollViewer viewer && ScrollingMedia != null &&
                ReferenceEquals(viewer, ScrollingMedia.GetScrollViewer()) &&
                viewer.ScrollableHeight - viewer.VerticalOffset < Math.Max(240, viewer.ViewportHeight))
            {
                LoadNextMediaPage();
            }
            ViewChanged?.Invoke(sender, e);
        }

        private void ScrollingHost_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!_isEmbedded)
            {
                return;
            }
            foreach (var item in _modernTabs)
                if (item.Content is ModernFeaturePopup feature && !(feature is ProfileMediaGrid) && feature.ScrollViewer?.Content is FrameworkElement panel)
                    panel.MinHeight = e.NewSize.Height + 12;

            if (ScrollingMedia?.ItemsPanelRoot != null)
            {
                ScrollingMedia.ItemsPanelRoot.MinHeight = e.NewSize.Height + 12;
            }

            if (ScrollingFiles?.ItemsPanelRoot != null)
            {
                ScrollingFiles.ItemsPanelRoot.MinHeight = e.NewSize.Height + 12;
                ScrollingFiles.GetScrollViewer().ChangeView(null, 12, null, true);
            }

            if (ScrollingLinks?.ItemsPanelRoot != null)
            {
                ScrollingLinks.ItemsPanelRoot.MinHeight = e.NewSize.Height + 12;
                ScrollingLinks.GetScrollViewer().ChangeView(null, 12, null, true);
            }

            if (ScrollingMusic?.ItemsPanelRoot != null)
            {
                ScrollingMusic.ItemsPanelRoot.MinHeight = e.NewSize.Height + 12;
                ScrollingMusic.GetScrollViewer().ChangeView(null, 12, null, true);
            }

            if (ScrollingVoice?.ItemsPanelRoot != null)
            {
                ScrollingVoice.ItemsPanelRoot.MinHeight = e.NewSize.Height + 12;
                ScrollingVoice.GetScrollViewer().ChangeView(null, 12, null, true);
            }

            if (ScrollingPolls?.ItemsPanelRoot != null)
            {
                ScrollingPolls.ItemsPanelRoot.MinHeight = e.NewSize.Height + 12;
                ScrollingPolls.GetScrollViewer()?.ChangeView(null, 12, null, true);
            }
            //TODO: Animations...
        }

        private void Tab_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_tab.GetScrollViewer().VerticalOffset < 12)
            {
                _tab.GetSelector().ItemsPanelRoot.SizeChanged -= Tab_SizeChanged;
                _tab.GetScrollViewer().ChangeView(null, 12, null, true);
            }
        }

        private void ScrollingFiles_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (ScrollingFiles.GetScrollViewer().VerticalOffset < 12)
            {
                ScrollingFiles.ItemsPanelRoot.SizeChanged -= ScrollingFiles_SizeChanged;
                ScrollingFiles.GetScrollViewer().ChangeView(null, 12, null, true);
            }
        }

        private void ScrollingLinks_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (ScrollingLinks.GetScrollViewer().VerticalOffset < 12)
            {
                ScrollingLinks.ItemsPanelRoot.SizeChanged -= ScrollingLinks_SizeChanged;
                ScrollingLinks.GetScrollViewer().ChangeView(null, 12, null, true);
            }
        }

        private void ScrollingMusic_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (ScrollingMusic.GetScrollViewer().VerticalOffset < 12)
            {
                ScrollingMusic.ItemsPanelRoot.SizeChanged -= ScrollingMusic_SizeChanged;
                ScrollingMusic.GetScrollViewer().ChangeView(null, 12, null, true);
            }
        }

        private void ScrollingVoice_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (ScrollingVoice.GetScrollViewer().VerticalOffset < 12)
            {
                ScrollingVoice.ItemsPanelRoot.SizeChanged -= ScrollingVoice_SizeChanged;
                ScrollingVoice.GetScrollViewer().ChangeView(null, 12, null, true);
            }
        }

        private void ScrollingPolls_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var scrollViewer = ScrollingPolls.GetScrollViewer();
            if (scrollViewer?.VerticalOffset < 12)
            {
                if (sender is FrameworkElement panel)
                {
                    panel.SizeChanged -= ScrollingPolls_SizeChanged;
                }

                scrollViewer.ChangeView(null, 12, null, true);
            }
        }


    }

    public class ChatSharedMediaTab : INotifyPropertyChanged
    {
        private readonly CoreDispatcher _dispatcher = Window.Current?.Dispatcher;
        private string _subtitle;

        public string Title { get; set; }

        public string Subtitle
        {
            get => _subtitle;
            set
            {
                if (_subtitle == value) return;
                _subtitle = value;
                if (_dispatcher != null && !_dispatcher.HasThreadAccess)
                {
                    _ = _dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Subtitle))));
                }
                else
                {
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Subtitle)));
                }
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;
    }

    public interface IProfileTab
    {
        int Index { get; }
        string Text { get; }

        ListViewBase GetSelector();
        ScrollViewer GetScrollViewer();

        void Update(bool embedded, bool locked);
    }
}
