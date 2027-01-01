using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Numerics;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Telegram.Native.Calls;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Cells;
using Amugram.Controls.Chats;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.Navigation.Services;
using Amugram.Services;
using Amugram.Services.Updates;
using Amugram.ViewModels;
using Amugram.ViewModels.Delegates;
using Amugram.Views.BasicGroups;
using Amugram.Views.Channels;
using Amugram.Views.Host;
using Amugram.Views.Popups;
using Amugram.Views.Settings;
using Amugram.Views.Supergroups;
using Amugram.Views.Users;
using Windows.ApplicationModel.Core;
using Windows.ApplicationModel.DataTransfer;
using Windows.ApplicationModel.Resources.Core;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Automation.Peers;
using Windows.UI.Xaml.Automation.Provider;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Navigation;

namespace Amugram.Views
{
    public sealed partial class MainPage : Page,
        INotifyPropertyChanged,
        IRootContentPage,
        INavigatingPage,
        IChatsDelegate,
        IHandle<UpdateChatPosition>,
        IHandle<UpdateChatIsMarkedAsUnread>,
        IHandle<UpdateChatReadInbox>,
        IHandle<UpdateChatReadOutbox>,
        IHandle<UpdateChatUnreadMentionCount>,
        IHandle<UpdateChatTitle>,
        IHandle<UpdateChatPhoto>,
        IHandle<UpdateChatAction>,
        IHandle<UpdateUserStatus>,
        IHandle<UpdateMessageMentionRead>,
        IHandle<UpdateUnreadChatCount>,
        //IHandle<UpdateMessageContent>,
        IHandle<UpdateSecretChat>,
        IHandle<UpdateChatFolders>,
        IHandle<UpdateChatNotificationSettings>,
        IHandle<UpdatePasscodeLock>,
        IHandle<UpdateFile>,
        IHandle<UpdateConnectionState>,
        IHandle<UpdateOption>,
        IHandle<UpdateCallDialog>,
        IHandle<UpdateChatListLayout>,
        IHandle<UpdateChatFiltersLayout>,
        IHandle<UpdateChatActiveStories>,
        IHandle<UpdateConfetti>
    {
        public static MainPage Current { get; private set; }
        public event PropertyChangedEventHandler PropertyChanged;

        private void NotifyPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        public MainViewModel ViewModel => DataContext as MainViewModel;
        public ObservableCollection<ChatActiveStories> ActiveStories { get; } = new ObservableCollection<ChatActiveStories>();
        public RootPage Root { get; set; }
        public SettingsService CurrentSettingsService { get { return SettingsService.Current; } }

        private SettingsPage SettingsView;
        private bool _settingsMaterializing;
        private SettingsPage EnsureSettingsView()
        {
            if (!_settingsTabLoaded)
            {
                _settingsTabLoaded = true;
                NotifyPropertyChanged(nameof(IsSettingsTabLoaded));
            }
            if (SettingsView != null || _settingsMaterializing) return SettingsView;
            _settingsMaterializing = true;
            try
            {
                StartupDiagnostics.Stage("Main.settings.materialize.begin");
                // The 15063 deferred XAML loader can apply MasterDetail before
                // SettingsPage.InitializeComponent has resolved its view model.
                // Keep the page lazy, but construct and attach it in managed order.
                var view = new SettingsPage();
                view.Attach(ViewModel.Settings);
                view.MasterDetail = MasterDetail;
                SettingsView = view;
                SettingsHost.Content = view;
                _ = ViewModel.Settings.RefreshAccountAsync();
                StartupDiagnostics.Stage("Main.settings.materialize.done");
                return view;
            }
            catch (Exception ex) { StartupDiagnostics.Failure(ex, "Main.settings.materialize"); throw; }
            finally { _settingsMaterializing = false; }
        }

        private readonly ICacheService _cacheService;
        private readonly ProtoService _fileProtoService;

        private bool _unloaded;
        private int _playbackInitializationVersion;
        private bool _playbackHeaderLoaded;
        private bool _searchInitialized;
        private bool _storiesExpanded;
        private bool _authorizedStartupWorkInitialized;
        private bool _archivePreviewStartupReady;
        private bool _archivePreviewUpdateQueued;
        private bool _archivePreviewUpdateRequested;
        private int _archivePreviewUpdateVersion;
        private string _archivePreviewSnapshot;
        private IProtoService _archivePreviewSnapshotService;
        private ElementTheme _archivePreviewSnapshotTheme;
        private object _archivePreviewSnapshotBrush;

        public bool IsPlaybackHeaderLoaded => _playbackHeaderLoaded;
        private Popup _activeStoryPopup;
        private Popup _activeStoryControlsPopup;
        private FrameworkElement _activeStoryMedia;
        private MediaPlayer _activeStoryPlayer;
        private long _activeStoryChatId;
        private int _activeStoryId;
        private static readonly object _knownStorySoftwareVideosLock = new object();
        private static readonly HashSet<string> _knownStorySoftwareVideos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private IList<StoryInfo> _activeStorySequence;
        private int _activeStorySequenceIndex = -1;
        private bool _activeStoryNavigationBusy;
        private bool _activeStoryClosing;
        private int _activeStorySessionVersion;
        private int _activeStoryActionsVersion;
        private Story _activeStoryData;
        private bool _activeStoryShareBusy;
        private bool _activeStoryReactionBusy;
        private ProgressRing _activeStoryLoadingRing;

        private const string ShowStoriesOnMainPageKey = "Stories.ShowOnMainPage";

        // The Lumia ScrollViewer does not expose a stable rubber-band offset at the
        // top of a virtualized ListView. Observe the routed pointer gesture instead.
        private ScrollViewer _storiesScrollViewer;
        private bool _storiesScrollViewerAttachPending;
        private UIElement _storiesGestureRoot;
        private ManipulationModes _storiesScrollViewerOriginalManipulationMode;
        private bool _chatSearchCompact;
        private readonly HashSet<FrameworkElement> _headerTranslationElements = new HashSet<FrameworkElement>();
        private InsetClip _storiesRailClip;
        private InsetClip _searchHeaderClip;
        private bool? _storiesExpandedTransitionTarget;
        private bool? _searchCompactTransitionTarget;
        private int _storiesTransitionGeneration;
        private int _searchTransitionGeneration;
        private double _storiesTransitionFrom;
        private double _storiesTransitionTo;
        private DateTime _storiesTransitionStartedAt;
        private bool _storiesTransitionRunning;
        private double _searchTransitionFrom;
        private double _searchTransitionTo;
        private DateTime _searchTransitionStartedAt;
        private bool _searchTransitionRunning;
        private double _storiesProgress;
        private bool _compactSearchAfterStoriesCollapse;
        // Search starts expanded in the initial chats layout. Keep the
        // transition model aligned with that visible state before first use.
        private double _searchProgress = 1;
        private bool _storiesPointerPressed;
        private bool _storiesPointerStartedAtTop;
        private bool _storiesPointerStartedOnStories;
        private bool _storiesGestureHandlersAttached;
        private bool _storiesPointerGestureHandled;
        private bool _storiesPointerRawMoveTraced;
        private bool _storiesPointerSamplerTraced;
        private bool _storiesDirectManipulationCancelled;
        private bool _storiesCoreWindowCoordinateSpaceTraced;
        private bool _storiesScrollManipulationStartedAtTop;
        private DispatcherTimer _storiesPointerSampler;
        private uint _storiesPointerId;
        private DateTime _storiesPointerPressedAt;
        private Windows.Foundation.Point _storiesPointerStart;

        // Bound initial realization on Lumia without limiting the first frame
        // to a single row. The remaining viewport is released after rendering.
        private double _startupChatsOriginalMaxHeight;
        private bool _startupChatsGateActive = true;
        private bool _startupChatsRenderPending;
        private int _startupChatsRenderingPasses;
        private DispatcherTimer _startupChatsFallbackTimer;
        private bool _startupFirstChatModelLogged;
        private bool _startupFirstChatContainerLogged;
        private bool _startupInitialListAttachTraceCompleted;
        private bool _startupFirstMainPositionLogged;

        public double StartupChatsMaxHeight => _startupChatsGateActive
            ? 336
            : _startupChatsOriginalMaxHeight;

        private readonly IVoIPService _voipService;
        private bool _openGroupCallAfterNavigation;
        private long _globalGroupCallPanelChatId;
        private int _globalGroupCallPanelCallId;
        private GroupCall _globalGroupCallPanelState;
        private VoipVideoOutputSink _globalGroupCallLocalVideoSink;
        private VoipVideoOutputSink _globalGroupCallRemoteVideoSink;
        private string _globalGroupCallRemoteVideoEndpointId;
        private int _globalGroupCallFocusSequence;

        public MainPage()
        {
            StartupDiagnostics.Stage("Main.constructor");
            StartupDiagnostics.Stage("Main.xaml.begin");
            InitializeComponent();
            SizeChanged += (sender, args) => UpdatePaneToggleButtonVisibility();
            ChatsList = HomeChatsList;
            // ChatsPage is height-capped by x:Bind before its first measure so
            // it cannot realize several expensive ChatCell templates while the
            // parent MainPage is still inflating. Its normal XAML max is infinite.
            _startupChatsOriginalMaxHeight = double.PositiveInfinity;
            HomeChatsList.StartupFirstChatRowPopulating += HomeChatsList_StartupFirstChatRowPopulating;
            StartupDiagnostics.Stage("Main.xaml.done");
            Current = this;
            StartupDiagnostics.Stage("Main.viewmodel.begin");
            DataContext = TLContainer.Current.Resolve<MainViewModel>();
            StartupDiagnostics.Stage("Main.viewmodel.done");

            StartupDiagnostics.Stage("Main.voip.begin");
            _voipService = TLContainer.Current.Resolve<IVoIPService>();
            StartupDiagnostics.Stage("Main.voip.done");
            _cacheService = ViewModel.CacheService;
            _fileProtoService = ViewModel.ProtoService as ProtoService;

            StartupDiagnostics.Stage("Main.delegates.begin");
            ViewModel.Chats.Delegate = this;
            ViewModel.Chats.SelectedItems.CollectionChanged += SelectedItems_CollectionChanged;
            // Chats.SetFilter replaces the Items collection when TDLib chat folders arrive.
            // x:Bind on W10M can remain attached to the previous collection, so explicitly
            // rebind only when the Items property itself changes.
            ViewModel.Chats.PropertyChanged += Chats_PropertyChanged;
            ViewModel.ArchivedChats.Delegate = this;
            ViewModel.ArchivedChats.SelectedItems.CollectionChanged += SelectedItems_CollectionChanged;

            StartupDiagnostics.Stage("Main.delegates.done");
            NavigationCacheMode = NavigationCacheMode.Enabled;
            UpdateChatListEmojiPlayback();

            StartupDiagnostics.Stage("Main.titlebar.begin");
            InitializeTitleBar();
            StartupDiagnostics.Stage("Main.titlebar.done");
            StartupDiagnostics.Stage("Main.localization.begin");
            InitializeLocalization();
            StartupDiagnostics.Stage("Main.localization.done");
            StartupDiagnostics.Stage("Main.lock.begin");
            InitializeLock();
            StartupDiagnostics.Stage("Main.lock.done");

            var update = new UpdateConnectionState(ViewModel.CacheService.GetConnectionState());
            if (update.State != null)
            {
                Handle(update);
                ViewModel.Aggregator.Publish(update);
            }

            //InputPane.GetForCurrentView().Showing += (s, args) => args.EnsuredFocusedElementInView = true;
#if CLOUDUPDATES
            var updateShadow = DropShadowEx.Attach(UpdateShadow, 20, 0.25f);
            updateShadow.RelativeSizeAdjustment = Vector2.One;
#endif

            if (ApiInfo.CanUseNewFlyoutPlacementMode)
            {
                SettingsFlyout.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
            }

            ChatsList.RegisterPropertyChangedCallback(ChatsListView.SelectionMode2Property, List_SelectionModeChanged);

            StartupDiagnostics.Stage("Main.composition.begin");
            StartupDiagnostics.Stage("Main.composition.done");

            var show = !((TLViewModelBase)ViewModel).Settings.CollapseArchivedChats;

            ArchivedChatsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            ArchivedChatsCompactPanel.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
            StartupDiagnostics.Stage("Main.constructor.done");
        }

        public void Dispose()
        {
            try
            {
                Bindings.StopTracking();

                var viewModel = ViewModel;
                if (viewModel != null)
                {
                    viewModel.Settings.Delegate = null;
                    viewModel.Chats.ReleaseFolderItems();
                    viewModel.Chats.Delegate = null;
                    viewModel.Chats.SelectedItems.CollectionChanged -= SelectedItems_CollectionChanged;
                    viewModel.Chats.PropertyChanged -= Chats_PropertyChanged;
                    viewModel.ArchivedChats.Delegate = null;
                    viewModel.ArchivedChats.SelectedItems.CollectionChanged -= SelectedItems_CollectionChanged;

                    viewModel.Aggregator.Unsubscribe(this);
                    viewModel.Dispose();
                }

                MasterDetail.NavigationService.FrameFacade.Navigating -= OnNavigating;
                MasterDetail.NavigationService.FrameFacade.Navigated -= OnNavigated;

                MasterDetail.Dispose();
                SettingsView?.Dispose();
            }
            catch { }
        }

        private void InitializeTitleBar()
        {
            var sender = CoreApplication.GetCurrentView().TitleBar;

            TitleBarrr.Visibility = sender.IsVisible ? Visibility.Visible : Visibility.Collapsed;
            TitleBarrr.Height = sender.Height;
            TitleBarrr.ColumnDefinitions[0].Width = new GridLength(Math.Max(sender.SystemOverlayLeftInset, 6), GridUnitType.Pixel);
            TitleBarrr.ColumnDefinitions[2].Width = new GridLength(Math.Max(sender.SystemOverlayRightInset, 6), GridUnitType.Pixel);

            StateLabel.FlowDirection = sender.SystemOverlayLeftInset > 0 ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;

            sender.IsVisibleChanged += CoreTitleBar_LayoutMetricsChanged;
            sender.LayoutMetricsChanged += CoreTitleBar_LayoutMetricsChanged;
        }

        private void CoreTitleBar_LayoutMetricsChanged(CoreApplicationViewTitleBar sender, object args)
        {
            TitleBarrr.Visibility = sender.IsVisible ? Visibility.Visible : Visibility.Collapsed;
            TitleBarrr.Height = sender.Height;
            TitleBarrr.ColumnDefinitions[0].Width = new GridLength(Math.Max(sender.SystemOverlayLeftInset, 6), GridUnitType.Pixel);
            TitleBarrr.ColumnDefinitions[2].Width = new GridLength(Math.Max(sender.SystemOverlayRightInset, 6), GridUnitType.Pixel);

            StateLabel.FlowDirection = sender.SystemOverlayLeftInset > 0 ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        }

        private void InitializeLocalization()
        {
            TabChats.Header = Strings.Additional.Chats;
        }

        private void InitializeLock()
        {
            Lock.Visibility = ViewModel.Passcode.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            Lock.IsChecked = ViewModel.Passcode.IsLocked;
        }

#region Handle

        public void UpdateChatLastMessage(Chat chat)
        {
            Handle(chat.Id, ChatRowUpdate.ReadInbox | ChatRowUpdate.LastMessage);
        }

        public void Handle(UpdateChatPosition update)
        {
            if (!_startupFirstMainPositionLogged && update?.Position?.List is ChatListMain)
            {
                _startupFirstMainPositionLogged = true;
                StartupDiagnostics.Trace("Main.chatlist.firstMainPosition.update");
            }

            if (update.Position.List is ChatListArchive)
            {
                Handle(long.MinValue, ChatRowUpdate.Archive);
            }
        }

        public void Handle(UpdateChatIsMarkedAsUnread update)
        {
            Handle(update.ChatId, ChatRowUpdate.ReadInbox);
        }

        public void Handle(UpdateChatReadInbox update)
        {
            Handle(update.ChatId, ChatRowUpdate.ReadInbox);
        }

        public void Handle(UpdateChatReadOutbox update)
        {
            Handle(update.ChatId, ChatRowUpdate.ReadOutbox);
        }

        public void Handle(UpdateChatUnreadMentionCount update)
        {
            Handle(update.ChatId, ChatRowUpdate.Mentions);
        }

        public void Handle(UpdateChatTitle update)
        {
            Handle(update.ChatId, ChatRowUpdate.Title);
        }

        public void Handle(UpdateChatPhoto update)
        {
            Handle(update.ChatId, ChatRowUpdate.Photo);
        }

        public void Handle(UpdateChatAction update)
        {
            Handle(update.ChatId, ChatRowUpdate.Actions);
        }

        public void Handle(UpdateUserStatus update)
        {
            if (_cacheService.TryGetChatFromUser(update.UserId, out Chat result))
            {
                var user = _cacheService.GetUser(update.UserId);
                if (user != null && user.Type is UserTypeRegular && user.Id != _cacheService.Options.MyId && user.Id != 777000)
                {
                    Handle(result.Id, ChatRowUpdate.UserStatus);
                }
            }
        }

        public void Handle(UpdateMessageMentionRead update)
        {
            Handle(update.ChatId, ChatRowUpdate.Mentions);
        }

        public void Handle(UpdateMessageContent update)
        {
            Handle(update.ChatId, update.MessageId, chat => chat.LastMessage.Content = update.NewContent, ChatRowUpdate.LastMessage);
        }

        public void Handle(UpdateSecretChat update)
        {
            if (_cacheService.TryGetChatFromSecret(update.SecretChat.Id, out Chat result))
            {
                Handle(result.Id, ChatRowUpdate.LastMessage);
            }
        }

        public void Handle(UpdateChatNotificationSettings update)
        {
            Handle(update.ChatId, ChatRowUpdate.Notifications);
        }

        public void Handle(UpdateUnreadChatCount update)
        {
            if (update.ChatList is ChatListArchive)
            {
                Handle(long.MinValue, ChatRowUpdate.Archive);
            }
        }

        private void Handle(long chatId, long messageId, Action<Chat> update, ChatRowUpdate flags)
        {
            var chat = _cacheService.GetChat(chatId);
            if (chat == null || chat.LastMessage == null || chat.LastMessage.Id != messageId)
            {
                return;
            }

            update(chat);

            Handle(chatId, flags);
        }

        [Flags]
        private enum ChatRowUpdate
        {
            ReadInbox = 1, ReadOutbox = 2, Mentions = 4, Title = 8,
            Photo = 16, Actions = 32, UserStatus = 64, LastMessage = 128,
            Notifications = 256, Archive = 512
        }
        private readonly object _chatRowGate = new object();
        private Dictionary<long, ChatRowUpdate> _chatRowUpdates = new Dictionary<long, ChatRowUpdate>();
        private bool _chatRowPosted;

        private void Handle(long chatId, ChatRowUpdate flags)
        {
            lock (_chatRowGate)
            {
                _chatRowUpdates.TryGetValue(chatId, out var previous);
                _chatRowUpdates[chatId] = previous | flags;
                if (_chatRowPosted || _miniAppChatListsSuspended) return;
                _chatRowPosted = true;
            }
            this.BeginOnUIThread(DrainChatRows);
        }

        private void DrainChatRows()
        {
            Dictionary<long, ChatRowUpdate> batch;
            lock (_chatRowGate)
            {
                // Hidden lists have no cells to update. Retain the merged flags
                // until the lists are attached again.
                if (_miniAppChatListsSuspended)
                {
                    _chatRowPosted = false;
                    return;
                }
                batch = _chatRowUpdates;
                _chatRowUpdates = new Dictionary<long, ChatRowUpdate>();
                _chatRowPosted = false;
            }
            var measureDrain = StartupDiagnostics.IsMetricsWindowActive;
            var drainStarted = measureDrain ? System.Diagnostics.Stopwatch.GetTimestamp() : 0;
            var realizedRows = 0;
            try
            {
                foreach (var item in batch)
                {
                    if ((item.Value & ChatRowUpdate.Archive) != 0)
                    {
                        RequestArchivePreviewUpdate();
                        continue;
                    }
                    var chat = _cacheService.GetChat(item.Key);
                    if (chat == null) continue;
                    var list = GetChatListForChat(chat);
                    var cell = (list?.ContainerFromItem(chat) as ListViewItem)?.ContentTemplateRoot as ChatCell;
                    if (cell == null) continue;
                    if (measureDrain) realizedRows++;
                    var flags = item.Value;
                    if ((flags & ChatRowUpdate.ReadInbox) != 0) cell.UpdateChatReadInbox(chat);
                    if ((flags & ChatRowUpdate.ReadOutbox) != 0) cell.UpdateChatReadOutbox(chat);
                    if ((flags & ChatRowUpdate.Mentions) != 0) cell.UpdateChatUnreadMentionCount(chat);
                    if ((flags & ChatRowUpdate.Title) != 0) cell.UpdateChatTitle(chat);
                    if ((flags & ChatRowUpdate.Photo) != 0) cell.UpdateChatPhoto(chat);
                    if ((flags & ChatRowUpdate.Actions) != 0) cell.UpdateChatActions(chat, ViewModel.ProtoService.GetChatActions(chat.Id));
                    if ((flags & ChatRowUpdate.UserStatus) != 0 && chat.Type is ChatTypePrivate userChat)
                        cell.UpdateUserStatus(chat, _cacheService.GetUser(userChat.UserId)?.Status);
                    if ((flags & ChatRowUpdate.LastMessage) != 0) cell.UpdateChatLastMessage(chat);
                    if ((flags & ChatRowUpdate.Notifications) != 0) cell.UpdateNotificationSettings(chat);
                }
            }
            finally
            {
                if (measureDrain)
                {
                    StartupDiagnostics.RecordChatRowDrain(
                        System.Diagnostics.Stopwatch.GetTimestamp() - drainStarted,
                        batch.Count,
                        realizedRows);
                }
            }
        }

        public void Handle(UpdateChatActiveStories update)
        {
            if (update?.ActiveStories == null)
            {
                return;
            }

            this.BeginOnUIThread(() => UpdateActiveStories(update.ActiveStories));
        }

        private void UpdateActiveStories(ChatActiveStories active)
        {
            if (!ShowStoriesOnMainPage)
            {
                ApplyMainStoriesPreference();
                return;
            }

            var existing = ActiveStories.FirstOrDefault(x => x.ChatId == active.ChatId);
            var hasStories = active.Stories != null && active.Stories.Count > 0;
            var belongsToMain = active.List is StoryListMain;
            if (!hasStories || !belongsToMain)
            {
                if (existing != null)
                {
                    ActiveStories.Remove(existing);
                }

                RefreshStoriesPeek();
                return;
            }

            // Replace read-state updates in place so the strip retains its realized
            // container and scroll position. Move only when the server order changes.
            if (existing != null)
            {
                var index = ActiveStories.IndexOf(existing);
                ActiveStories[index] = active;
                if (existing.Order != active.Order)
                {
                    var target = 0;
                    for (var i = 0; i < ActiveStories.Count; i++)
                    {
                        if (i != index && ActiveStories[i].Order > active.Order) target++;
                    }
                    if (target != index) ActiveStories.Move(index, target);
                }
            }
            else
            {
                var insert = 0;
                while (insert < ActiveStories.Count && ActiveStories[insert].Order > active.Order) insert++;
                ActiveStories.Insert(insert, active);
            }
            RefreshStoriesPeek();
        }

        private void SetStoriesExpanded(bool expanded)
        {
            if (!ShowStoriesOnMainPage)
            {
                ApplyMainStoriesPreference();
                return;
            }

            // The collapsed Stories rail contains a ListView and its header. Do not
            // construct it during cold startup; realize it on the first expansion.
            if (StoriesStripHost == null)
            {
                if (!expanded) return;
                FindName(nameof(StoriesStripHost));
                if (StoriesStripHost == null) return;
            }

            if (_storiesExpandedTransitionTarget == expanded) return;
            if (_storiesExpanded == expanded && (expanded == (StoriesStripHost.Visibility == Visibility.Visible))) return;
            var fromProgress = GetTransitionProgress(_storiesTransitionRunning, _storiesTransitionFrom,
                _storiesTransitionTo, _storiesTransitionStartedAt, _storiesProgress);
            var toProgress = expanded ? 1d : 0d;
            var generation = ++_storiesTransitionGeneration;
            _storiesExpandedTransitionTarget = expanded;
            _storiesExpanded = expanded;
            if (expanded)
            {
                StoriesStripHost.Visibility = Visibility.Visible;
                if (_storiesRailClip == null)
                    _storiesRailClip = GetHeaderContentVisual(StoriesStripHost).Compositor.CreateInsetClip(0, 0, 0, (float)(86 * (1 - fromProgress)));
                GetHeaderContentVisual(StoriesStripHost).Clip = _storiesRailClip;
                AnimateStoriesComposition(fromProgress, toProgress, generation, () =>
                {
                    _storiesExpandedTransitionTarget = null;
                    _storiesProgress = 1;
                    _storiesTransitionRunning = false;
                    ResetHeaderContentOffsets();
                });
            }
            else if (StoriesStripHost.Visibility == Visibility.Visible)
            {
                AnimateStoriesComposition(fromProgress, toProgress, generation, () =>
                {
                    _storiesExpandedTransitionTarget = null;
                    _storiesProgress = 0;
                    _storiesTransitionRunning = false;
                    StoriesStripHost.Visibility = Visibility.Collapsed;
                    GetHeaderContentVisual(StoriesStripHost).Clip = null;
                    ResetHeaderContentOffsets();
                    if (_compactSearchAfterStoriesCollapse)
                    {
                        _compactSearchAfterStoriesCollapse = false;
                        // Removing the 86-DIP Stories row can reduce the
                        // ScrollViewer offset before this callback runs. The
                        // scroll already crossed the collapse threshold, so
                        // use that captured decision instead of rechecking the
                        // now-shifted offset (which can leave an empty search
                        // row above the chats).
                        SetChatSearchHeaderCompact(true, _storiesScrollViewer?.VerticalOffset ?? 0);
                    }
                });
            }
            else
            {
                _storiesExpandedTransitionTarget = null;
                StoriesStripHost.Visibility = Visibility.Collapsed;
            }
            RefreshStoriesPeek();
        }

        private void CollapseStoriesForNonChatTab()
        {
            if (StoriesStripHost == null || (!_storiesExpanded && StoriesStripHost.Visibility != Visibility.Visible))
                return;

            // Root-tab navigation must remove the Stories-only rail immediately.
            // Invalidate any in-flight pull animation so its completion cannot
            // restore a stale expanded state after Contacts/Calls/Settings opens.
            _storiesTransitionGeneration++;
            _storiesTransitionRunning = false;
            _storiesTransitionFrom = 0;
            _storiesTransitionTo = 0;
            _storiesProgress = 0;
            _storiesExpandedTransitionTarget = null;
            _storiesExpanded = false;
            _compactSearchAfterStoriesCollapse = false;

            var storiesVisual = GetHeaderContentVisual(StoriesStripHost);
            if (_storiesRailClip != null)
            {
                _storiesRailClip.StopAnimation("BottomInset");
                storiesVisual.Clip = null;
                _storiesRailClip = null;
            }

            StoriesStripHost.Visibility = Visibility.Collapsed;
            ResetHeaderContentOffsets();
            RefreshStoriesPeek();
            StartupDiagnostics.Trace("stories.main.collapse reason=rootTab");
        }

        private void RefreshStoriesPeek()
        {
            if (StoriesStripHost == null) return;
            ChatTabsSearch.Margin = new Thickness(0);
        }

        // The compact chat-search header and the active query TextBox are two
        // different states. Revealing the header is step one of the Android
        // pull sequence; only a focused/visible query field blocks Stories.
        private bool CanShowStoriesRail => ShowStoriesOnMainPage && _storiesExpanded &&
            SelectedRootTab == 0 && !IsChatSearchActive;

        private bool IsChatSearchActive => SearchField.Visibility == Visibility.Visible;

        private bool IsChatSearchHeaderRevealed => !_chatSearchCompact &&
            ChatSearchPanel != null && ChatSearchPanel.Visibility == Visibility.Visible && !IsChatSearchActive;


        private void AttachStoriesToChatScrollViewer()
        {
            if (_storiesScrollViewer != null)
            {
                return;
            }

            ChatsList.ApplyTemplate();
            _storiesScrollViewer = ChatsList.GetScrollViewer();

            if (_storiesScrollViewer == null)
            {
                // The template ScrollViewer may not exist until the next layout.
                // Re-queueing this method at Low priority creates an unbounded
                // dispatcher loop on devices where template realization is delayed.
                // LayoutUpdated is raised only when XAML actually makes progress.
                if (!_storiesScrollViewerAttachPending && ChatsList != null)
                {
                    _storiesScrollViewerAttachPending = true;
                    ChatsList.LayoutUpdated += ChatsList_LayoutUpdated;
                }
                return;
            }

            StopStoriesScrollViewerAttachRetry();

            _storiesScrollViewer.ViewChanged += StoriesScrollViewer_ViewChanged;
            _storiesScrollViewer.DirectManipulationStarted += StoriesScrollViewer_DirectManipulationStarted;
            _storiesScrollViewer.DirectManipulationCompleted += StoriesScrollViewer_DirectManipulationCompleted;
            _storiesScrollViewerOriginalManipulationMode = _storiesScrollViewer.ManipulationMode;
            TryAttachStoriesGestureHandler("scrollViewer.manipulationMode", () =>
                _storiesScrollViewer.ManipulationMode |= ManipulationModes.TranslateY);
            // Windows 10 Mobile 15063 rejects routed manipulation events on
            // this template ScrollViewer with ArgumentException. Routed pointer
            // events and the CoreWindow path below provide the gesture input.
            // Observe routed pointer events even when the ListView has marked them
            // handled. On Lumia, the template ScrollViewer captures direct
            // manipulation; listen there as well as on the list because its
            // captured pointer events do not reliably bubble through ListView.
            TryAttachStoriesGestureHandler("scrollViewer.pointerMoved", () =>
                _storiesScrollViewer.AddHandler(UIElement.PointerMovedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerMoved), true));
            TryAttachStoriesGestureHandler("scrollViewer.pointerReleased", () =>
                _storiesScrollViewer.AddHandler(UIElement.PointerReleasedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerReleased), true));
            TryAttachStoriesGestureHandler("scrollViewer.pointerPressed", () =>
                _storiesScrollViewer.AddHandler(UIElement.PointerPressedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerPressed), true));
            TryAttachStoriesGestureHandler("scrollViewer.manipulationCompleted", () =>
                _storiesScrollViewer.ManipulationCompleted += StoriesScrollViewer_ManipulationCompleted);
            TryAttachStoriesGestureHandler("chatsList.pointerMoved", () =>
                ChatsList.AddHandler(UIElement.PointerMovedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerMoved), true));
            TryAttachStoriesGestureHandler("chatsList.pointerReleased", () =>
                ChatsList.AddHandler(UIElement.PointerReleasedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerReleased), true));
            TryAttachStoriesGestureHandler("chatsList.pointerPressed", () =>
                ChatsList.AddHandler(UIElement.PointerPressedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerPressed), true));
            // DirectManipulation on Lumia can capture a touch on the template
            // ScrollViewer so that movement/release never reaches either the
            // ListView or MainPage. The window root is the last routed-event
            // ancestor; observe handled events there as the final fallback.
            _storiesGestureRoot = Window.Current?.Content as UIElement;
            if (_storiesGestureRoot != null && !ReferenceEquals(_storiesGestureRoot, this))
            {
                TryAttachStoriesGestureHandler("windowRoot.pointerMoved", () =>
                    _storiesGestureRoot.AddHandler(UIElement.PointerMovedEvent,
                        new PointerEventHandler(StoriesList_RootPointerMoved), true));
                TryAttachStoriesGestureHandler("windowRoot.pointerReleased", () =>
                    _storiesGestureRoot.AddHandler(UIElement.PointerReleasedEvent,
                        new PointerEventHandler(StoriesList_RootPointerReleased), true));
            }
            if (!_storiesGestureHandlersAttached)
            {
                // The chat ListView captures touch for scrolling, which can keep
                // PointerReleased from bubbling to either the list or Page on WP 10.
                var coreWindow = Window.Current.CoreWindow;
                coreWindow.PointerPressed += StoriesList_PointerPressed;
                coreWindow.PointerMoved += StoriesList_PointerMoved;
                coreWindow.PointerReleased += StoriesList_PointerReleased;
                _storiesGestureHandlersAttached = true;
            }
        }

        private void TryAttachStoriesGestureHandler(string name, Action attach)
        {
            try
            {
                attach();
                StartupDiagnostics.Trace("stories.main.handler.attached=" + name);
            }
            catch (ArgumentException ex)
            {
                // Some Windows 10 Mobile XAML implementations reject
                // handledEventsToo for template-owned events. Keep the
                // CoreWindow path alive and record the exact unsupported hook.
                StartupDiagnostics.Trace("stories.main.handler.rejected=" + name + ":" + ex.Message);
            }
        }

        private void ChatsList_LayoutUpdated(object sender, object e)
        {
            if (_unloaded)
            {
                StopStoriesScrollViewerAttachRetry();
                return;
            }

            AttachStoriesToChatScrollViewer();
        }

        private void StopStoriesScrollViewerAttachRetry()
        {
            if (!_storiesScrollViewerAttachPending) return;
            _storiesScrollViewerAttachPending = false;
            if (ChatsList != null)
                ChatsList.LayoutUpdated -= ChatsList_LayoutUpdated;
        }

        private void DetachStoriesFromChatScrollViewer()
        {
            StopStoriesScrollViewerAttachRetry();
            StopStoriesPointerSampler();
            if (_storiesScrollViewer != null)
            {
                _storiesScrollViewer.ViewChanged -= StoriesScrollViewer_ViewChanged;
                _storiesScrollViewer.DirectManipulationStarted -= StoriesScrollViewer_DirectManipulationStarted;
                _storiesScrollViewer.DirectManipulationCompleted -= StoriesScrollViewer_DirectManipulationCompleted;
                _storiesScrollViewer.ManipulationCompleted -= StoriesScrollViewer_ManipulationCompleted;
                _storiesScrollViewer.ManipulationMode = _storiesScrollViewerOriginalManipulationMode;
                _storiesScrollViewer.RemoveHandler(UIElement.PointerMovedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerMoved));
                _storiesScrollViewer.RemoveHandler(UIElement.PointerReleasedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerReleased));
                _storiesScrollViewer.RemoveHandler(UIElement.PointerPressedEvent,
                    new PointerEventHandler(StoriesList_RoutedPointerPressed));
                if (ChatsList != null)
                {
                    ChatsList.RemoveHandler(UIElement.PointerMovedEvent,
                        new PointerEventHandler(StoriesList_RoutedPointerMoved));
                    ChatsList.RemoveHandler(UIElement.PointerReleasedEvent,
                        new PointerEventHandler(StoriesList_RoutedPointerReleased));
                    ChatsList.RemoveHandler(UIElement.PointerPressedEvent,
                        new PointerEventHandler(StoriesList_RoutedPointerPressed));
                }
                if (_storiesGestureRoot != null && !ReferenceEquals(_storiesGestureRoot, this))
                {
                    _storiesGestureRoot.RemoveHandler(UIElement.PointerMovedEvent,
                        new PointerEventHandler(StoriesList_RootPointerMoved));
                    _storiesGestureRoot.RemoveHandler(UIElement.PointerReleasedEvent,
                        new PointerEventHandler(StoriesList_RootPointerReleased));
                    _storiesGestureRoot = null;
                }
                if (_storiesGestureHandlersAttached)
                {
                    var coreWindow = Window.Current.CoreWindow;
                    coreWindow.PointerPressed -= StoriesList_PointerPressed;
                    coreWindow.PointerMoved -= StoriesList_PointerMoved;
                    coreWindow.PointerReleased -= StoriesList_PointerReleased;
                    _storiesGestureHandlersAttached = false;
                }
                _storiesScrollViewer = null;
            }
        }

        private void StoriesList_PointerPressed(CoreWindow sender, PointerEventArgs e)
        {
            Windows.Foundation.Point pagePoint;
            if (TryGetMainPagePointFromCoreWindow(e.CurrentPoint.Position, out pagePoint))
            {
                HandleStoriesPointerPressed(pagePoint, e.CurrentPoint.PointerId, null);
            }
        }

        private void HandleStoriesPointerPressed(Windows.Foundation.Point point, uint pointerId, Pointer pointer)
        {
            // Both the window-level and routed handlers can observe the same
            // touch. Keep the first coordinate system and avoid resetting its
            // start point when the second handler runs.
            if (_storiesPointerPressed && _storiesPointerId == pointerId)
            {
                return;
            }

            _storiesPointerPressed = false;
            StopStoriesPointerSampler();
            if (!ShowStoriesOnMainPage || SelectedRootTab != 0 ||
                IsChatSearchActive || _storiesScrollViewer == null)
                return;

            // Virtualized ListView hit testing can report a gap between realized
            // ChatCell containers even though the pointer is still inside the
            // chat-list viewport. Accept the page's chats surface as a fallback
            // so a pull started over spacing or an unrealized row is not lost.
            var startedOnChatList = IsPointOverElement(ChatsList, point) ||
                (SelectedRootTab == 0 && IsPointOverElement(ChatsPanel, point));
            var startedOnStories = _storiesExpanded && IsPointOverElement(StoriesStripHost, point);
            if (!startedOnChatList && !startedOnStories)
                return;

            _storiesPointerPressed = true;
            _storiesPointerGestureHandled = false;
            _storiesDirectManipulationCancelled = false;
            _storiesPointerRawMoveTraced = false;
            _storiesPointerId = pointerId;
            _storiesPointerPressedAt = DateTime.UtcNow;
            _storiesPointerStart = point;
            _storiesPointerStartedOnStories = startedOnStories;
            // ItemsStackPanel can leave a few fractional DIPs after a fling to
            // the top on 15063. Treat that rounded settling offset as top so
            // the first pull still reveals search instead of being swallowed.
            _storiesPointerStartedAtTop = startedOnStories || _storiesScrollViewer.VerticalOffset <= 8;
            // Do not cancel direct manipulation on press: Lumia treats that as
            // a drag even when the pointer is only tapping a chat row. Defer it
            // until a real downward movement crosses the touch slop.
            StartupDiagnostics.Trace("stories.main.press expanded=" + _storiesExpanded +
                " top=" + _storiesPointerStartedAtTop + " offset=" + _storiesScrollViewer.VerticalOffset +
                " id=" + _storiesPointerId + " x=" + point.X + " y=" + point.Y);
        }

        private void StoriesList_PointerReleased(CoreWindow sender, PointerEventArgs e)
        {
            if (!_storiesPointerPressed) return;
            Windows.Foundation.Point pagePoint;
            if (TryGetMainPagePointFromCoreWindow(e.CurrentPoint.Position, out pagePoint))
            {
                HandleStoriesPointerReleased(pagePoint, e.CurrentPoint.PointerId);
            }
        }

        private void StoriesList_RoutedPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_storiesPointerPressed) return;
            var point = e.GetCurrentPoint(this);
            HandleStoriesPointerReleased(point.Position, point.PointerId);
        }

        private void StoriesList_RoutedPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            HandleStoriesPointerPressed(e.GetCurrentPoint(this).Position, e.Pointer.PointerId, e.Pointer);
        }

        private void StoriesList_RootPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_storiesPointerPressed) return;
            var point = e.GetCurrentPoint(this);
            TraceStoriesPointerMove("windowRoot.routed", point.PointerId, point.Position);
            HandleStoriesPointerMoved(point.Position, "windowRoot.routed");
        }

        private void StoriesList_RootPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            if (!_storiesPointerPressed) return;
            var point = e.GetCurrentPoint(this);
            HandleStoriesPointerReleased(point.Position, point.PointerId);
        }

        private void HandleStoriesPointerReleased(Windows.Foundation.Point current, uint pointerId)
        {
            if (!_storiesPointerPressed || pointerId != _storiesPointerId) return;

            StartupDiagnostics.Trace("stories.main.rawRelease id=" + pointerId +
                " active=" + _storiesPointerId + " pressed=" + _storiesPointerPressed);
            // A long press can outlive the gesture time limit. Clear its state
            // and stop polling even when it is too late to recognize a pull.
            _storiesPointerPressed = false;
            StopStoriesPointerSampler();
            if ((DateTime.UtcNow - _storiesPointerPressedAt).TotalMilliseconds > 2000)
            {
                return;
            }
            if (!_storiesPointerStartedAtTop || !ShowStoriesOnMainPage ||
                SelectedRootTab != 0 || IsChatSearchActive)
            {
                return;
            }

            var deltaY = current.Y - _storiesPointerStart.Y;
            StartupDiagnostics.Trace("stories.main.release deltaY=" + deltaY + " expanded=" + _storiesExpanded);
            if (_storiesPointerGestureHandled)
            {
                _storiesDirectManipulationCancelled = false;
                return;
            }

            // This is the compatibility path for releases that arrive without
            // a ScrollViewer ManipulationCompleted event. The list always owns
            // movement; only commit a pull if it stayed pinned at the top.
            if ((_storiesScrollViewer?.VerticalOffset ?? double.MaxValue) > 8)
            {
                _storiesDirectManipulationCancelled = false;
                return;
            }

            HandleStoriesPullGesture(deltaY);
            _storiesDirectManipulationCancelled = false;
        }

        private void StoriesList_PointerMoved(CoreWindow sender, PointerEventArgs e)
        {
            if (!_storiesPointerPressed) return;
            Windows.Foundation.Point pagePoint;
            if (TryGetMainPagePointFromCoreWindow(e.CurrentPoint.Position, out pagePoint))
            {
                TraceStoriesPointerMove("coreWindow", e.CurrentPoint.PointerId, pagePoint);
                HandleStoriesPointerMoved(pagePoint, "coreWindow");
            }
        }

        private bool TryGetMainPagePointFromCoreWindow(
            Windows.Foundation.Point coreWindowPoint,
            out Windows.Foundation.Point pagePoint)
        {
            pagePoint = default(Windows.Foundation.Point);
            var root = Window.Current?.Content;
            if (root == null)
            {
                StartupDiagnostics.Trace("stories.main.coordinates.rootUnavailable");
                return false;
            }

            try
            {
                var transform = root.TransformToVisual(this);
                pagePoint = transform.TransformPoint(coreWindowPoint);
                if (!_storiesCoreWindowCoordinateSpaceTraced)
                {
                    _storiesCoreWindowCoordinateSpaceTraced = true;
                    var origin = transform.TransformPoint(new Windows.Foundation.Point(0, 0));
                    StartupDiagnostics.Trace("stories.main.coordinates.normalized pageOrigin=" +
                        origin.X + "," + origin.Y);
                }

                return true;
            }
            catch (Exception error)
            {
                StartupDiagnostics.Trace("stories.main.coordinates.failed=" + error.GetType().Name);
                return false;
            }
        }

        private void StoriesList_RoutedPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (!_storiesPointerPressed) return;
            var point = e.GetCurrentPoint(this);
            TraceStoriesPointerMove("routed", point.PointerId, point.Position);
            HandleStoriesPointerMoved(point.Position, "routed");
        }

        private void TraceStoriesPointerMove(string source, uint pointerId, Windows.Foundation.Point current)
        {
            if (!_storiesPointerPressed || _storiesPointerRawMoveTraced)
                return;

            _storiesPointerRawMoveTraced = true;
            StartupDiagnostics.Trace("stories.main.input.move source=" + source +
                " id=" + pointerId + " active=" + _storiesPointerId +
                " ageMs=" + (DateTime.UtcNow - _storiesPointerPressedAt).TotalMilliseconds +
                " deltaY=" + (current.Y - _storiesPointerStart.Y));
        }

        private void HandleStoriesPointerMoved(Windows.Foundation.Point current, string source)
        {
            if (!_storiesPointerPressed || _storiesPointerGestureHandled ||
                (DateTime.UtcNow - _storiesPointerPressedAt).TotalMilliseconds > 2000)
                return;

            // A swipe that began while the list was scrolled must stay an
            // ordinary list scroll, even if the list reaches offset zero
            // before the finger is released. Only a fresh pull begun at the
            // top may reveal Search; Stories can still be closed from its rail.
            if (!_storiesPointerStartedAtTop && !_storiesPointerStartedOnStories)
                return;

            var deltaY = current.Y - _storiesPointerStart.Y;

            var openingHeaderPull = !_storiesExpanded && deltaY >= 44;
            var closingStoriesPull = _storiesExpanded && _storiesPointerStartedOnStories && deltaY <= -44;
            if (!openingHeaderPull && !closingStoriesPull)
                return;

            if (openingHeaderPull && !_storiesDirectManipulationCancelled)
            {
                _storiesDirectManipulationCancelled = _storiesScrollViewer != null &&
                    _storiesScrollViewer.CancelDirectManipulations();
                StartupDiagnostics.Trace("stories.main.pullCapture deltaY=" + deltaY +
                    " cancelled=" + _storiesDirectManipulationCancelled +
                    " offset=" + (_storiesScrollViewer?.VerticalOffset ?? -1));
            }

            if (openingHeaderPull && !_storiesDirectManipulationCancelled &&
                (_storiesScrollViewer?.VerticalOffset ?? double.MaxValue) > 8)
                return;

            if (HandleStoriesPullGesture(deltaY))
                StopStoriesPointerSampler();
        }

        private bool HandleStoriesPullGesture(double deltaY)
        {
            var revealSearch = !_storiesExpanded && _chatSearchCompact && deltaY >= 44;
            var expandStories = !_storiesExpanded && IsChatSearchHeaderRevealed && deltaY >= 44;
            var collapseStories = _storiesExpanded && deltaY <= -44;
            if (!revealSearch && !expandStories && !collapseStories)
                return false;

            _storiesPointerGestureHandled = true;
            if (revealSearch)
            {
                StartupDiagnostics.Trace("chats.searchHeader pullReveal");
                QueueChatSearchHeaderCompact(false);
            }
            else
            {
                QueueStoriesExpanded(expandStories);
            }

            return true;
        }

        private bool IsPointOverElement(FrameworkElement element, Windows.Foundation.Point point)
        {
            if (element == null || element.Visibility != Visibility.Visible ||
                element.ActualWidth <= 0 || element.ActualHeight <= 0)
                return false;

            try
            {
                var bounds = element.TransformToVisual(this).TransformBounds(
                    new Windows.Foundation.Rect(0, 0, element.ActualWidth, element.ActualHeight));
                return bounds.Contains(point);
            }
            catch
            {
                return false;
            }
        }

        private void QueueStoriesExpanded(bool expanded)
        {
            // Defer the header resize until ListView has finished processing the
            // pointer release. Lumia 15063 can tear down the page while its
            // virtualized list is still routing that release.
            Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
            {
                if (!_unloaded && SelectedRootTab == 0 && !IsChatSearchActive)
                {
                    try
                    {
                        StartupDiagnostics.Trace("stories.main.gesture expanded=" + expanded);
                        SetStoriesExpanded(expanded);
                    }
                    catch (Exception error)
                    {
                        StartupDiagnostics.Failure(error, "Stories gesture layout");
                    }
                }
            });
        }

        private void StoriesStripHost_ManipulationCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
        {
            if (ShowStoriesOnMainPage && SelectedRootTab == 0 && _storiesExpanded &&
                e.Cumulative.Translation.Y <= -35)
            {
                StartupDiagnostics.Trace("stories.main.railSwipe expanded=false");
                QueueStoriesExpanded(false);
            }
        }

        private void StoriesScrollViewer_DirectManipulationStarted(object sender, object e)
        {
            _storiesScrollManipulationStartedAtTop = _storiesScrollViewer != null &&
                _storiesScrollViewer.VerticalOffset <= 8;
            StartupDiagnostics.Trace("stories.main.directManipulation.started top=" +
                _storiesScrollManipulationStartedAtTop + " offset=" +
                (_storiesScrollViewer?.VerticalOffset ?? -1));
            if (_storiesScrollManipulationStartedAtTop && _storiesPointerPressed && _storiesPointerStartedAtTop)
                StartStoriesPointerSampler();
        }

        private void StoriesScrollViewer_DirectManipulationCompleted(object sender, object e)
        {
            SampleStoriesPointerPosition();
            StopStoriesPointerSampler();
            StartupDiagnostics.Trace("stories.main.directManipulation.completed top=" +
                _storiesScrollManipulationStartedAtTop + " offset=" +
                (_storiesScrollViewer?.VerticalOffset ?? -1));
            _storiesScrollManipulationStartedAtTop = false;
        }

        private void StartStoriesPointerSampler()
        {
            if (_storiesPointerSampler == null)
            {
                _storiesPointerSampler = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(32) };
                _storiesPointerSampler.Tick += StoriesPointerSampler_Tick;
            }

            _storiesPointerSamplerTraced = false;
            if (!_storiesPointerSampler.IsEnabled)
                _storiesPointerSampler.Start();
            SampleStoriesPointerPosition();
        }

        private void StopStoriesPointerSampler()
        {
            if (_storiesPointerSampler?.IsEnabled == true)
                _storiesPointerSampler.Stop();
        }

        private void StoriesPointerSampler_Tick(object sender, object e)
        {
            if (!_storiesPointerPressed || !_storiesPointerStartedAtTop ||
                (DateTime.UtcNow - _storiesPointerPressedAt).TotalMilliseconds > 2000)
            {
                StopStoriesPointerSampler();
                return;
            }

            SampleStoriesPointerPosition();
        }

        private void SampleStoriesPointerPosition()
        {
            var coreWindow = Window.Current?.CoreWindow;
            if (coreWindow == null || !_storiesPointerPressed)
                return;

            Windows.Foundation.Point pagePoint;
            if (!TryGetMainPagePointFromCoreWindow(coreWindow.PointerPosition, out pagePoint))
                return;

            var deltaY = pagePoint.Y - _storiesPointerStart.Y;
            if (!_storiesPointerSamplerTraced && Math.Abs(deltaY) >= 4)
            {
                _storiesPointerSamplerTraced = true;
                StartupDiagnostics.Trace("stories.main.pointerSampler.delta=" + deltaY +
                    " point=" + pagePoint.X + "," + pagePoint.Y);
            }

            HandleStoriesPointerMoved(pagePoint, "coreWindow.positionPoll");
        }

        private void StoriesScrollViewer_ManipulationCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
        {
            var deltaY = e.Cumulative.Translation.Y;
            var offset = _storiesScrollViewer?.VerticalOffset ?? -1;
            StartupDiagnostics.Trace("stories.main.manipulation.completed deltaY=" +
                deltaY + " offset=" + offset + " top=" + _storiesScrollManipulationStartedAtTop +
                " pointer=" + _storiesPointerPressed);

            if (_storiesPointerGestureHandled || !ShowStoriesOnMainPage ||
                SelectedRootTab != 0 || IsChatSearchActive ||
                (!_storiesPointerStartedAtTop && !_storiesScrollManipulationStartedAtTop) ||
                offset > 8 || Math.Abs(deltaY) < 44)
            {
                _storiesScrollManipulationStartedAtTop = false;
                return;
            }

            HandleStoriesPullGesture(deltaY);

            _storiesScrollManipulationStartedAtTop = false;
        }

        private void StoriesScrollViewer_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            // A committed pull is now driving a header transition. Ignore the
            // final offset notification from the same native manipulation so
            // it cannot immediately reverse that transition or leave a gap.
            if (_storiesPointerGestureHandled)
                return;

            if (_storiesScrollViewer == null)
            {
                return;
            }

            var verticalOffset = _storiesScrollViewer.VerticalOffset;
            // Apply threshold changes as the finger moves instead of waiting
            // for inertia to settle; this is the native list-scroll behavior
            // the Lumia implementation had before the delayed final-frame
            // compaction was introduced.
            if (_storiesExpandedTransitionTarget == false)
                return;

            if (ShouldCollapseStoriesForListScroll(verticalOffset))
            {
                _compactSearchAfterStoriesCollapse = verticalOffset > 72;
                SetStoriesExpanded(false);
                return;
            }

            UpdateChatSearchHeaderVisibility(verticalOffset);
        }

        private bool ShouldCollapseStoriesForListScroll(double verticalOffset)
        {
            // Opening the story row changes the viewport geometry and can itself
            // produce a ScrollViewer offset update. Ignore that layout settling;
            // collapse only after the user subsequently scrolls the actual list.
            return _storiesExpanded && verticalOffset > 56;
        }

        private void UpdateChatSearchHeaderVisibility(double verticalOffset)
        {
            if (SelectedRootTab != 0 || SearchField.Visibility == Visibility.Visible ||
                ChatsPanel?.RowDefinitions == null || ChatsPanel.RowDefinitions.Count < 2)
                return;

            // Ordinary list scrolling only hides search. At the top, the
            // explicit downward pull reveals it; scrolling toward the top
            // alone must not open either header.
            if (!_chatSearchCompact && verticalOffset > 72)
                SetChatSearchHeaderCompact(true, verticalOffset);
        }

        private void QueueChatSearchHeaderCompact(bool compact)
        {
            Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
            {
                if (!_unloaded && SelectedRootTab == 0 && SearchField.Visibility != Visibility.Visible)
                    SetChatSearchHeaderCompact(compact, _storiesScrollViewer?.VerticalOffset ?? 0);
            });
        }

        private void SetChatSearchHeaderCompact(bool compact, double verticalOffset)
        {
            if (SelectedRootTab != 0 || IsChatSearchActive || _searchHidRootHeader)
                return;
            if (_chatSearchCompact == compact || ChatsPanel?.RowDefinitions == null ||
                ChatsPanel.RowDefinitions.Count < 2)
                return;
            if (_searchCompactTransitionTarget == compact) return;
            var generation = ++_searchTransitionGeneration;
            var fromProgress = GetTransitionProgress(_searchTransitionRunning, _searchTransitionFrom,
                _searchTransitionTo, _searchTransitionStartedAt, _searchProgress);
            var toProgress = compact ? 0d : 1d;
            _searchCompactTransitionTarget = compact;
            _chatSearchCompact = compact;
            if (compact)
            {
                CompactSearch.Visibility = Visibility.Visible;
                ChatSearchPanel.Visibility = Visibility.Visible;
                if (_searchHeaderClip == null)
                    _searchHeaderClip = GetHeaderContentVisual(ChatSearchPanel).Compositor.CreateInsetClip(0, 0, 0, (float)(48 * (1 - fromProgress)));
                GetHeaderContentVisual(ChatSearchPanel).Clip = _searchHeaderClip;
                AnimateSearchComposition(fromProgress, toProgress, generation, () =>
                {
                    _searchCompactTransitionTarget = null;
                    _searchProgress = 0;
                    _searchTransitionRunning = false;
                    ChatSearchPanel.Visibility = Visibility.Collapsed;
                    GetHeaderContentVisual(ChatSearchPanel).Clip = null;
                    ResetHeaderContentOffsets();
                });
            }
            else
            {
                ChatSearchPanel.Visibility = Visibility.Visible;
                ChatSearchPanel.Height = 48;
                CompactSearch.Visibility = Visibility.Collapsed;
                if (_searchHeaderClip == null)
                _searchHeaderClip = GetHeaderContentVisual(ChatSearchPanel).Compositor.CreateInsetClip(0, 0, 0, (float)(48 * (1 - fromProgress)));
                GetHeaderContentVisual(ChatSearchPanel).Clip = _searchHeaderClip;
                AnimateSearchComposition(fromProgress, toProgress, generation, () =>
                {
                    _searchCompactTransitionTarget = null;
                    _searchProgress = 1;
                    _searchTransitionRunning = false;
                    GetHeaderContentVisual(ChatSearchPanel).Clip = null;
                    ResetHeaderContentOffsets();
                });
            }
            StartupDiagnostics.Trace("chats.searchHeader compact=" + compact +
                " offset=" + verticalOffset);
        }

        private Visual GetHeaderContentVisual(FrameworkElement element)
        {
            return element == null ? null : ElementCompositionPreview.GetElementVisual(element);
        }

        private Visual GetHeaderContentVisual() => GetHeaderContentVisual((FrameworkElement)FolderPager);

        private double GetTransitionProgress(bool running, double from, double to, DateTime startedAt, double settled)
        {
            if (!running) return settled;
            var elapsed = (DateTime.UtcNow - startedAt).TotalMilliseconds;
            var t = Math.Max(0, Math.Min(1, elapsed / 210d));
            var eased = 1 - Math.Pow(1 - t, 3);
            return from + ((to - from) * eased);
        }

        private void AnimateStoriesComposition(double fromProgress, double toProgress, int generation, Action completed)
        {
            var compositor = GetHeaderContentVisual(StoriesStripHost).Compositor;
            var targets = new List<FrameworkElement>();
            foreach (var element in new FrameworkElement[] { ChatSearchPanel, ChatTabs, FolderPager })
                if (element != null) targets.Add(element);
            _storiesTransitionFrom = fromProgress;
            _storiesTransitionTo = toProgress;
            _storiesTransitionStartedAt = DateTime.UtcNow;
            _storiesTransitionRunning = true;
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, e) =>
            {
                if (generation != _storiesTransitionGeneration) return;
                _storiesRailClip.BottomInset = (float)(86 * (1 - toProgress));
                completed?.Invoke();
            };
            var railClipAnim = CreateScalarTransition(compositor, (float)(86 * (1 - fromProgress)), (float)(86 * (1 - toProgress)));
            // Stopping a compositor animation restores the clip's base value.
            // Seed that value from the current eased progress first so reversal
            // does not flash back to the previous endpoint for one frame.
            _storiesRailClip.BottomInset = (float)(86 * (1 - fromProgress));
            _storiesRailClip.StopAnimation("BottomInset");
            _storiesRailClip.StartAnimation("BottomInset", railClipAnim);
            foreach (var element in targets)
                AnimateHeaderTranslation(element, (float)(-86 * (1 - fromProgress)),
                    (float)(-86 * (1 - toProgress)));
            batch.End();
        }

        private void AnimateSearchComposition(double fromProgress, double toProgress, int generation, Action completed)
        {
            var compositor = GetHeaderContentVisual(ChatSearchPanel).Compositor;
            var targets = new List<FrameworkElement>();
            foreach (var element in new FrameworkElement[] { ChatTabs, FolderPager })
                if (element != null) targets.Add(element);
            _searchTransitionFrom = fromProgress;
            _searchTransitionTo = toProgress;
            _searchTransitionStartedAt = DateTime.UtcNow;
            _searchTransitionRunning = true;
            var batch = compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, e) =>
            {
                if (generation != _searchTransitionGeneration) return;
                _searchHeaderClip.BottomInset = (float)(48 * (1 - toProgress));
                completed?.Invoke();
            };
            _searchHeaderClip.BottomInset = (float)(48 * (1 - fromProgress));
            _searchHeaderClip.StopAnimation("BottomInset");
            _searchHeaderClip.StartAnimation("BottomInset",
                CreateScalarTransition(compositor, (float)(48 * (1 - fromProgress)), (float)(48 * (1 - toProgress))));
            foreach (var element in targets)
                AnimateHeaderTranslation(element, (float)(-48 * (1 - fromProgress)),
                    (float)(-48 * (1 - toProgress)));
            batch.End();
        }

        private static ScalarKeyFrameAnimation CreateScalarTransition(Compositor compositor, float from, float to)
        {
            var animation = compositor.CreateScalarKeyFrameAnimation();
            animation.InsertKeyFrame(0, from);
            animation.InsertKeyFrame(1, to, compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0), new Vector2(0, 1)));
            animation.Duration = TimeSpan.FromMilliseconds(210);
            return animation;
        }

        private Visual GetHeaderTranslationVisual(FrameworkElement element)
        {
            if (_headerTranslationElements.Add(element))
            {
                ElementCompositionPreview.SetIsTranslationEnabled(element, true);
                var translated = ElementCompositionPreview.GetElementVisual(element);
                translated.Properties.InsertVector3("Translation", Vector3.Zero);
            }
            return ElementCompositionPreview.GetElementVisual(element);
        }

        private void AnimateHeaderTranslation(FrameworkElement element, float from, float to)
        {
            var visual = GetHeaderTranslationVisual(element);
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", new Vector3(0, from, 0));
            var animation = visual.Compositor.CreateVector3KeyFrameAnimation();
            animation.InsertKeyFrame(0, new Vector3(0, from, 0));
            animation.InsertKeyFrame(1, new Vector3(0, to, 0),
                visual.Compositor.CreateCubicBezierEasingFunction(new Vector2(0.2f, 0), new Vector2(0, 1)));
            animation.Duration = TimeSpan.FromMilliseconds(210);
            visual.StartAnimation("Translation", animation);
        }

        private void SetHeaderTranslation(FrameworkElement element, float y)
        {
            if (element == null) return;
            var visual = GetHeaderTranslationVisual(element);
            visual.StopAnimation("Translation");
            visual.Properties.InsertVector3("Translation", new Vector3(0, y, 0));
        }

        private void ResetHeaderContentOffsets()
        {
            SetHeaderTranslation(ChatSearchPanel, 0);
            SetHeaderTranslation(ChatTabs, 0);
            SetHeaderTranslation(FolderPager, 0);
        }

        private void StoriesStrip_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue || !(args.Item is ChatActiveStories active))
            {
                return;
            }

            var root = args.ItemContainer.ContentTemplateRoot as StackPanel;
            if (root == null || root.Children.Count < 2)
            {
                return;
            }

            var ring = root.Children[0] as Border;
            var title = root.Children[1] as TextBlock;
            var photo = ring?.Child as ProfilePicture;
            var chat = _cacheService.GetChat(active.ChatId);

            if (chat == null)
            {
                if (photo != null) photo.Source = null;
                if (title != null)
                {
                    EmojiFontFallback.ApplySelectedEmoji(title, active.ChatId.ToString());
                }

                return;
            }

            if (photo != null)
            {
                photo.SetStoryChat(ViewModel.ProtoService, chat, 46);
            }

            if (title != null)
            {
                EmojiFontFallback.ApplySelectedEmoji(title, chat.Title);
            }

            if (ring != null)
            {
                var hasUnread = active.Stories != null &&
                    active.Stories.Any(story => story.StoryId > active.MaxReadStoryId);

                ring.BorderBrush = new SolidColorBrush(hasUnread
                    ? Color.FromArgb(0xFF, 0x4C, 0xAF, 0xF0)
                    : Color.FromArgb(0xFF, 0x8E, 0x8E, 0x93));
            }
        }
        private async void StoriesStrip_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (!(e.ClickedItem is ChatActiveStories active) ||
                active.Stories == null ||
                active.Stories.Count == 0)
            {
                return;
            }

            var storyInfo = active.Stories
                .FirstOrDefault(story => story.StoryId > active.MaxReadStoryId)
                ?? active.Stories.FirstOrDefault();

            if (storyInfo == null || storyInfo.StoryId <= 0)
            {
                return;
            }

            await OpenActiveStorySequenceAsync(active, storyInfo.StoryId);
        }

        private async void CreateStory_Click(object sender, RoutedEventArgs e)
        {
            await new Amugram.Views.Popups.CreateStoryPopup(ViewModel.ProtoService).ShowQueuedAsync(ViewModel.NavigationService);
        }


        private string FormatStoryDate(int unixTime)
        {
            if (unixTime <= 0)
            {
                return string.Empty;
            }

            var date = DateTimeOffset.FromUnixTimeSeconds(unixTime).ToLocalTime();
            var now = DateTimeOffset.Now;
            var today = now.Date;
            var valueDate = date.Date;

            if (valueDate == today)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText426") + date.ToString("HH:mm");
            }

            if (valueDate == today.AddDays(-1))
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText427") + date.ToString("HH:mm");
            }

            if (valueDate.Year == today.Year)
            {
                return date.ToString("dd.MM, HH:mm");
            }

            return date.ToString("dd.MM.yyyy, HH:mm");
        }

        private async Task OpenActiveStorySequenceAsync(ChatActiveStories active, int storyId)
        {
            if (active == null || active.Stories == null || active.Stories.Count == 0)
            {
                return;
            }

            _activeStorySessionVersion++;

            _activeStorySequence = active.Stories
                .Where(info => info != null && info.StoryId > 0)
                .OrderBy(info => info.StoryId)
                .ToList();

            _activeStorySequenceIndex = _activeStorySequence
                .Select((info, index) => new { info, index })
                .Where(item => item.info.StoryId == storyId)
                .Select(item => item.index)
                .DefaultIfEmpty(0)
                .First();

            var selected = _activeStorySequence[_activeStorySequenceIndex];
            await OpenActiveStoryAsync(active.ChatId, selected.StoryId, false);
        }

        public Task OpenProfileStoryAsync(IProtoService service, long chatId, int storyId, IEnumerable<StoryInfo> sequence)
        {
            if (!ReferenceEquals(service, ViewModel.ProtoService))
                throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText428"));
            var items = (sequence ?? Enumerable.Empty<StoryInfo>()).Where(x => x != null && x.StoryId > 0)
                .GroupBy(x => x.StoryId).Select(x => x.First()).ToList();
            if (!items.Any(x => x.StoryId == storyId)) items.Add(new StoryInfo(storyId, 0, false, false));
            CloseActiveStoryViewer(true);
            return OpenActiveStorySequenceAsync(new ChatActiveStories { ChatId = chatId, Stories = items }, storyId);
        }

        private async Task MoveActiveStoryAsync(int delta)
        {
            if (_activeStoryClosing ||
                _activeStoryNavigationBusy ||
                _activeStorySequence == null ||
                _activeStorySequence.Count == 0)
            {
                return;
            }

            var next = _activeStorySequenceIndex + delta;
            if (next < 0 || next >= _activeStorySequence.Count)
            {
                return;
            }

            var sessionVersion = _activeStorySessionVersion;
            var previousIndex = _activeStorySequenceIndex;
            var previousStoryId = _activeStoryId;
            var previousStory = _activeStoryData;
            _activeStoryNavigationBusy = true;
            // Invalidate actions from the old controls as soon as navigation starts.
            // If loading the next story fails, its old controls are recreated below
            // with a fresh version instead of reviving pending share/reaction work.
            _activeStoryActionsVersion++;
            _activeStoryShareBusy = false;
            _activeStoryReactionBusy = false;

            var loadingRing = _activeStoryLoadingRing;
            if (loadingRing != null)
            {
                loadingRing.Visibility = Visibility.Visible;
                loadingRing.IsActive = true;
            }

            try
            {
                var chatId = _activeStoryChatId;
                _activeStorySequenceIndex = next;
                var selected = _activeStorySequence[next];

                await OpenActiveStoryAsync(chatId, selected.StoryId, false);

                if (!_activeStoryClosing
                    && sessionVersion == _activeStorySessionVersion
                    && _activeStoryId == previousStoryId
                    && previousStory != null)
                {
                    // The previous media remains visible on a failed transition.
                    // Restore sequence selection and publish fresh controls so its
                    // buttons do not stay permanently stale/disabled.
                    _activeStorySequenceIndex = previousIndex;
                    OpenActiveStoryControlsPopup(Window.Current.Bounds,
                        ApplicationView.GetForCurrentView().VisibleBounds, previousStory);
                }
            }
            finally
            {
                if (loadingRing != null)
                {
                    loadingRing.IsActive = false;
                    loadingRing.Visibility = Visibility.Collapsed;
                }

                if (sessionVersion == _activeStorySessionVersion)
                {
                    _activeStoryNavigationBusy = false;
                }
            }
        }

        private async Task<File> EnsureStoryFileAsync(File file)
        {
            if (file == null)
            {
                return null;
            }

            if (!file.Local.IsDownloadingCompleted)
            {
                var downloaded = await ViewModel.ProtoService.SendAsync(
                    new DownloadFile(file.Id, 32, 0, 0, true)) as File;

                if (downloaded != null)
                {
                    file = downloaded;
                }
            }

            return file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path)
                ? file
                : null;
        }

        private async Task LoadStoryThumbnailAsync(Task<File> thumbnailTask,
            int sessionVersion, int storyId, MediaPlayer player, Grid videoHost,
            Image thumbnail, AnimationView softwarePlayer)
        {
            File file;
            try
            {
                file = await thumbnailTask;
            }
            catch (Exception error)
            {
                StartupDiagnostics.Trace("stories.viewer.thumbnail.failed story=" + storyId
                    + " error=" + error.GetType().Name);
                return;
            }

            if (file == null || string.IsNullOrEmpty(file.Local.Path)) return;

            try
            {
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
                {
                    if (_activeStoryClosing || sessionVersion != _activeStorySessionVersion
                        || !ReferenceEquals(_activeStoryPlayer, player)
                        || !ReferenceEquals(_activeStoryMedia, videoHost)
                        || softwarePlayer == null || softwarePlayer.HasRenderedFrame)
                    {
                        return;
                    }

                    try
                    {
                        thumbnail.Source = new BitmapImage(UriEx.GetLocal(file.Local.Path));
                        thumbnail.Visibility = Visibility.Visible;
                        if (!videoHost.Children.Contains(thumbnail)) videoHost.Children.Add(thumbnail);
                        StartupDiagnostics.Trace("stories.viewer.thumbnail.ready story=" + storyId);
                    }
                    catch (Exception error)
                    {
                        StartupDiagnostics.Trace("stories.viewer.thumbnail.attach-failed story=" + storyId
                            + " error=" + error.GetType().Name);
                    }
                });
            }
            catch (Exception error)
            {
                StartupDiagnostics.Trace("stories.viewer.thumbnail.dispatch-failed story=" + storyId
                    + " error=" + error.GetType().Name);
            }
        }

        private async Task ShowStoryOpenErrorAsync(string message)
        {
            var dialog = new ContentDialog
            {
                Title = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText429"),
                Content = message,
                CloseButtonText = "OK"
            };

            await dialog.ShowQueuedAsync();
        }

        private async Task OpenActiveStoryAsync(long chatId, int storyId, bool clearSequence = true)
        {
            var storyOpenTimer = System.Diagnostics.Stopwatch.StartNew();
            var sessionVersion = _activeStorySessionVersion;

            if (clearSequence)
            {
                CloseActiveStoryViewer(true);
                sessionVersion = _activeStorySessionVersion;
            }

            FrameworkElement nextMedia = null;
            MediaPlayer nextPlayer = null;
            Popup nextPopup = null;
            Popup initialLoadingPopup = null;
            var initialMediaOpened = false;

            try
            {
                // The first story has no previous media to keep on screen while
                // TDLib fetches the story and downloads its media. Open a black
                // viewer shell immediately so a slow cold load is visibly busy.
                // Transitions between stories keep their existing media and ring.
                if (_activeStoryPopup == null)
                {
                    var loadingWindowBounds = Window.Current.Bounds;
                    var loadingVisibleBounds = ApplicationView.GetForCurrentView().VisibleBounds;
                    var loadingRoot = new Grid
                    {
                        Width = loadingWindowBounds.Width,
                        Height = loadingWindowBounds.Height,
                        Background = new SolidColorBrush(Colors.Black)
                    };
                    initialLoadingPopup = new Popup
                    {
                        IsLightDismissEnabled = false,
                        Child = loadingRoot,
                        HorizontalOffset = 0,
                        VerticalOffset = 0,
                        IsOpen = true
                    };
                    _activeStoryPopup = initialLoadingPopup;
                    _activeStoryMedia = loadingRoot;
                    _activeStoryChatId = chatId;
                    _activeStoryId = 0;
                    _activeStoryData = null;
                    OpenActiveStoryControlsPopup(loadingWindowBounds, loadingVisibleBounds, null);
                    if (_activeStoryLoadingRing != null)
                    {
                        _activeStoryLoadingRing.Visibility = Visibility.Visible;
                        _activeStoryLoadingRing.IsActive = true;
                    }
                    StartupDiagnostics.Trace("stories.viewer.loading.open story=" + storyId);
                }

                // IMPORTANT: when moving between stories we intentionally keep
                // the old media popup visible while the next story is fetched
                // and downloaded. This avoids a black/empty gap on W10M.
                var storyRequestTimer = System.Diagnostics.Stopwatch.StartNew();
                var storyResponse = await ViewModel.ProtoService.SendAsync(
                    new GetStory(chatId, storyId, true));
                StartupDiagnostics.Trace("stories.viewer.fetch.cache elapsedMs="
                    + storyRequestTimer.ElapsedMilliseconds
                    + " result=" + (storyResponse == null ? "null" : storyResponse.GetType().Name));

                if (storyResponse == null || storyResponse is Error)
                {
                    storyRequestTimer.Restart();
                    StartupDiagnostics.Trace("stories.viewer.fetch.remote.begin story=" + storyId);
                    storyResponse = await ViewModel.ProtoService.SendAsync(
                        new GetStory(chatId, storyId, false));
                    StartupDiagnostics.Trace("stories.viewer.fetch.remote elapsedMs="
                        + storyRequestTimer.ElapsedMilliseconds
                        + " result=" + (storyResponse == null ? "null" : storyResponse.GetType().Name));
                }

                var story = storyResponse as Story;

                if (_activeStoryClosing || sessionVersion != _activeStorySessionVersion)
                {
                    return;
                }

                if (story == null || story.Content == null)
                {
                    await ShowStoryOpenErrorAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText430"));
                    return;
                }

                File file = null;
                bool isVideo = false;
                StoryVideo storyVideo = null;
                StoryVideo originalStoryVideo = null;
                File videoThumbnailFile = null;

                if (story.Content is StoryContentPhoto photoContent)
                {
                    file = photoContent.Photo?.GetBig()?.Photo
                        ?? photoContent.Photo?.GetSmall()?.Photo;
                }
                else if (story.Content is StoryContentVideo videoContent)
                {
                    isVideo = true;
                    originalStoryVideo = videoContent.Video;
                    // TDLib provides this optional version as H.264.
                    StoryVideo alternative = videoContent.AlternativeVideo;
                    storyVideo = alternative?.Video != null ? alternative : originalStoryVideo;
                    file = storyVideo?.Video;
                    videoThumbnailFile = originalStoryVideo?.Thumbnail?.File ?? storyVideo?.Thumbnail?.File;
                }
                else
                {
                    await ShowStoryOpenErrorAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText431"));
                    return;
                }

                // The video is required before the viewer can open, but its
                // thumbnail is only a poster. Start both TDLib file checks /
                // downloads together; never put the optional poster on the
                // viewer's critical path.
                var videoThumbnailTask = isVideo && file != null && videoThumbnailFile != null
                    ? EnsureStoryFileAsync(videoThumbnailFile)
                    : null;

                var videoFileWaitTimer = System.Diagnostics.Stopwatch.StartNew();
                if (originalStoryVideo != null && !ReferenceEquals(storyVideo, originalStoryVideo))
                {
                    try { file = await EnsureStoryFileAsync(file); }
                    catch (Exception) { file = null; }
                    // Keep the H.264 alternative selected on download failure.
                    // Opening the original here can silently switch back to HEVC.
                    // The viewer reports the download error and a later tap retries.
                }
                else
                {
                    file = await EnsureStoryFileAsync(file);
                }
                StartupDiagnostics.Trace("stories.viewer.video.file-ready story=" + storyId
                    + " elapsedMs=" + videoFileWaitTimer.ElapsedMilliseconds
                    + " downloaded=" + (file != null && file.Local.IsDownloadingCompleted));

                if (_activeStoryClosing || sessionVersion != _activeStorySessionVersion)
                {
                    return;
                }

                if (file == null)
                {
                    await ShowStoryOpenErrorAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText432"));
                    return;
                }

                // Reuse a poster only when it was already available by the
                // time the required video finished. A cold poster completes
                // asynchronously after the viewer is visible.
                File videoThumbnail = videoThumbnailTask != null
                    && videoThumbnailTask.Status == TaskStatus.RanToCompletion
                    ? videoThumbnailTask.Result
                    : null;

                var windowBounds = Window.Current.Bounds;
                var visibleBounds = ApplicationView.GetForCurrentView().VisibleBounds;

                var visibleWidth = visibleBounds.Width > 0
                    ? visibleBounds.Width
                    : windowBounds.Width;
                var visibleHeight = visibleBounds.Height > 0
                    ? visibleBounds.Height
                    : windowBounds.Height;

                var leftInset = Math.Max(0, visibleBounds.X - windowBounds.X);
                var topInset = Math.Max(0, visibleBounds.Y - windowBounds.Y);
                var bottomInset = Math.Max(0, windowBounds.Height - topInset - visibleHeight);

                if (windowBounds.Width <= 720 && bottomInset < 48)
                {
                    bottomInset = 48;
                    visibleHeight = Math.Max(200, windowBounds.Height - topInset - bottomInset);
                }

                var root = new Grid
                {
                    Width = windowBounds.Width,
                    Height = windowBounds.Height,
                    Background = new SolidColorBrush(Colors.Black)
                };

                var surface = new Grid
                {
                    Width = visibleWidth,
                    Height = visibleHeight,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(leftInset, topInset, 0, bottomInset),
                    Background = new SolidColorBrush(Colors.Black)
                };

                FrameworkElement media;
                MediaPlayerView storyPlayerView = null;
                AnimationView softwareStoryVideo = null;
                Image videoThumbnailImage = null;
                var mediaOpened = 0;
                var mediaFailed = 0;
                var knownSoftwareVideo = isVideo && IsKnownStorySoftwareVideo(file.Local.Path);
                var storyVideoCodec = "unknown";
                if (isVideo && !knownSoftwareVideo)
                {
                    var codecProbeTimer = System.Diagnostics.Stopwatch.StartNew();
                    storyVideoCodec = ProbeStoryMp4SampleEntry(file.Local.Path);
                    StartupDiagnostics.Trace("stories.viewer.video.codec-probe story=" + storyId
                        + " codec=" + storyVideoCodec
                        + " elapsedMs=" + codecProbeTimer.ElapsedMilliseconds);
                    // A codec name alone cannot establish whether the OS can
                    // decode it. Try the platform first, including HEVC.
                }
                var mediaPathExists = false;
                try { mediaPathExists = System.IO.File.Exists(file.Local.Path); }
                catch { }
                StartupDiagnostics.Trace("stories.viewer.media.begin kind=" + (isVideo ? "video" : "photo")
                    + " story=" + storyId + " file=" + file.Id
                    + " downloaded=" + file.Local.IsDownloadingCompleted
                    + " bytes=" + file.Size + " pathExists=" + mediaPathExists);
                if (storyVideo != null)
                {
                    StartupDiagnostics.Trace("stories.viewer.video.metadata story=" + storyId
                        + " size=" + storyVideo.Width + "x" + storyVideo.Height
                        + " duration=" + storyVideo.Duration
                        + " animation=" + storyVideo.IsAnimation
                        + " thumbnail=" + (videoThumbnail != null));
                }

                if (isVideo)
                {
                    StorageFile storage = null;
                    if (!knownSoftwareVideo)
                    {
                        storage = await StorageFile.GetFileFromPathAsync(file.Local.Path);
                    }

                    if (_activeStoryClosing || sessionVersion != _activeStorySessionVersion)
                    {
                        return;
                    }

                    nextPlayer = new MediaPlayer
                    {
                        AutoPlay = true,
                        IsLoopingEnabled = true,
                    };
                    nextPlayer.CommandManager.IsEnabled = false;
                    // A previously failed local file can skip the platform
                    // decoder. Subscribe before assigning Source for all others.
                    var videoPlayer = nextPlayer;
                    var videoContentType = knownSoftwareVideo ? "software-fallback" : storage.ContentType;
                    videoPlayer.MediaOpened += (sender, args) =>
                    {
                        System.Threading.Interlocked.Exchange(ref mediaOpened, 1);
                        StartupDiagnostics.Trace("stories.viewer.video.opened story=" + storyId
                            + " natural=" + videoPlayer.PlaybackSession.NaturalVideoWidth + "x" + videoPlayer.PlaybackSession.NaturalVideoHeight
                            + " state=" + videoPlayer.PlaybackSession.PlaybackState
                            + " contentType=" + videoContentType);
                    };
                    videoPlayer.MediaFailed += (sender, args) =>
                    {
                        System.Threading.Interlocked.Exchange(ref mediaFailed, 1);
                        StartupDiagnostics.Trace("stories.viewer.video.failed story=" + storyId
                            + " error=" + (args.ErrorMessage ?? "unknown"));
                    };
                    videoPlayer.PlaybackSession.PlaybackStateChanged += (sender, args) =>
                        StartupDiagnostics.Trace("stories.viewer.video.state story=" + storyId
                            + " state=" + sender.PlaybackState
                            + " natural=" + sender.NaturalVideoWidth + "x" + sender.NaturalVideoHeight);
                    if (!knownSoftwareVideo)
                    {
                        nextPlayer.Source = MediaSource.CreateFromUri(UriEx.GetLocal(file.Local.Path));
                    }
                    storyPlayerView = new MediaPlayerView
                    {
                        MediaPlayer = nextPlayer,
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch
                    };
                    var videoHost = new Grid
                    {
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch
                    };
                    // Keep an empty poster element ready so a late poster can
                    // be attached while the software decoder opens. It is
                    // hidden as soon as the first decoded frame is drawn.
                    videoThumbnailImage = new Image
                    {
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch,
                        Visibility = videoThumbnail == null ? Visibility.Collapsed : Visibility.Visible
                    };
                    if (videoThumbnail != null)
                    {
                        videoThumbnailImage.Source = new BitmapImage(UriEx.GetLocal(videoThumbnail.Local.Path));
                        videoHost.Children.Add(videoThumbnailImage);
                    }
                    videoHost.Children.Add(storyPlayerView);
                    softwareStoryVideo = new AnimationView
                    {
                        AutoPlay = true,
                        IsLoopingEnabled = true,
                        UseStoryPlaybackCadence = true,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch,
                        Visibility = Visibility.Collapsed
                    };
                    videoHost.Children.Add(softwareStoryVideo);
                    media = videoHost;
                }
                else
                {
                    var bitmap = new BitmapImage();
                    bitmap.ImageOpened += (sender, args) =>
                        StartupDiagnostics.Trace("stories.viewer.photo.opened story=" + storyId
                            + " pixels=" + bitmap.PixelWidth + "x" + bitmap.PixelHeight);
                    bitmap.ImageFailed += (sender, args) =>
                        StartupDiagnostics.Trace("stories.viewer.photo.failed story=" + storyId
                            + " error=" + (args.ErrorMessage ?? "unknown"));
                    bitmap.UriSource = new Uri("file:///" + file.Local.Path.Replace("\\", "/"));
                    media = new Image
                    {
                        Source = bitmap,
                        Stretch = Stretch.Uniform,
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Stretch
                    };
                }

                surface.Children.Add(media);
                nextMedia = media;
                root.Children.Add(surface);

                var chat = _cacheService.GetChat(chatId);

                var header = new Border
                {
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(10, 8, 76, 0),
                    Padding = new Thickness(8, 6, 10, 6),
                    CornerRadius = new CornerRadius(18),
                    Background = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0))
                };

                var headerPanel = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center
                };

                var avatar = new ProfilePicture
                {
                    Width = 34,
                    Height = 34,
                    Margin = new Thickness(0, 0, 8, 0),
                    IsHitTestVisible = false
                };
                avatar.SetStoryChat(ViewModel.ProtoService, chat, 34);

                var headerText = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    VerticalAlignment = VerticalAlignment.Center
                };

                headerText.Children.Add(new TextBlock
                {
                    Text = chat?.Title ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText429"),
                    FontSize = 15,
                    FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(Colors.White),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = Math.Max(120, visibleWidth - 150)
                });

                headerText.Children.Add(new TextBlock
                {
                    Text = FormatStoryDate(story.Date),
                    FontSize = 11,
                    Opacity = 0.78,
                    Foreground = new SolidColorBrush(Colors.White),
                    Margin = new Thickness(0, 1, 0, 0)
                });

                headerPanel.Children.Add(avatar);
                headerPanel.Children.Add(headerText);
                header.Child = headerPanel;
                surface.Children.Add(header);

                if (story.Caption != null && !string.IsNullOrWhiteSpace(story.Caption.Text))
                {
                    surface.Children.Add(new Border
                    {
                        HorizontalAlignment = HorizontalAlignment.Stretch,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(12, 0, 12, 18),
                        Padding = new Thickness(10, 7, 10, 7),
                        CornerRadius = new CornerRadius(8),
                        Background = new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)),
                        Child = new TextBlock
                        {
                            Text = story.Caption.Text,
                            Foreground = new SolidColorBrush(Colors.White),
                            TextWrapping = TextWrapping.Wrap,
                            MaxHeight = 120
                        }
                    });
                }

                if (_activeStoryClosing || sessionVersion != _activeStorySessionVersion)
                {
                    try { nextPlayer?.Pause(); nextPlayer?.Dispose(); } catch { }
                    return;
                }

                // Prepare and open the new media popup BEFORE touching the old one.
                nextPopup = new Popup
                {
                    IsLightDismissEnabled = false,
                    Child = root,
                    HorizontalOffset = 0,
                    VerticalOffset = 0,
                    IsOpen = true
                };
                StartupDiagnostics.Trace("stories.viewer.popup.open story=" + storyId
                    + " elapsedMs=" + storyOpenTimer.ElapsedMilliseconds);

                // Snapshot previous media state.
                var previousPopup = _activeStoryPopup;
                var previousMedia = _activeStoryMedia;
                var previousPlayer = _activeStoryPlayer;
                var previousChatId = _activeStoryChatId;
                var previousStoryId = _activeStoryId;

                // Publish the new state atomically.
                _activeStoryPopup = nextPopup;
                _activeStoryMedia = nextMedia;
                _activeStoryPlayer = nextPlayer;
                _activeStoryChatId = chatId;
                _activeStoryId = storyId;
                _activeStoryData = story;
                _activeStoryActionsVersion++;
                _activeStoryShareBusy = false;
                _activeStoryReactionBusy = false;
                initialMediaOpened = true;

                if (videoThumbnailTask != null && videoThumbnail == null
                    && knownSoftwareVideo && videoThumbnailImage != null)
                {
                    _ = LoadStoryThumbnailAsync(videoThumbnailTask, sessionVersion, storyId,
                        nextPlayer, media as Grid, videoThumbnailImage, softwareStoryVideo);
                }

                nextPopup = null;
                nextMedia = null;
                nextPlayer = null;

                try
                {
                    _activeStoryPlayer?.Play();
                    StartupDiagnostics.Trace("stories.viewer.video.play requested story=" + storyId);
                    if (_activeStoryPlayer != null && storyPlayerView != null && softwareStoryVideo != null)
                    {
                        ShowStoryVideoFallbackIfNoFramesAsync(
                            sessionVersion,
                            storyId,
                            _activeStoryPlayer,
                            media as Grid,
                            storyPlayerView,
                            softwareStoryVideo,
                            videoThumbnailImage,
                            file.Local.Path,
                            () => System.Threading.Interlocked.CompareExchange(ref mediaOpened, 0, 0) != 0,
                            () => System.Threading.Interlocked.CompareExchange(ref mediaFailed, 0, 0) != 0,
                            knownSoftwareVideo);
                    }
                }
                catch (Exception playbackError)
                {
                    StartupDiagnostics.Trace("stories.viewer.video.play failed story=" + storyId
                        + " error=" + playbackError.Message);
                }

                ViewModel.ProtoService.Send(new OpenStory(chatId, storyId));

                // Refresh controls only after the new media popup exists.
                OpenActiveStoryControlsPopup(windowBounds, visibleBounds, story);

                // Now retire the previous media. The user never sees an empty gap.
                DetachStoryMedia(previousPopup, previousMedia, previousPlayer,
                    previousChatId, previousStoryId, true);

                // Start background download of adjacent stories for near-instant
                // next/previous navigation.
                PrefetchAdjacentStories();
            }
            catch (Exception ex)
            {
                try
                {
                    if (nextPopup != null)
                    {
                        nextPopup.Child = null;
                        nextPopup.IsOpen = false;
                    }
                }
                catch
                {
                }

                try { nextPlayer?.Pause(); nextPlayer?.Dispose(); } catch { }

                if (clearSequence)
                {
                    CloseActiveStoryViewer();
                }

                await ShowStoryOpenErrorAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText433") + ex.Message);
            }
            finally
            {
                // A failed initial load must not strand the black loading shell.
                // The identity check protects a newer story/open session from a
                // stale await that finishes after the user has navigated away.
                if (initialLoadingPopup != null && !initialMediaOpened
                    && ReferenceEquals(_activeStoryPopup, initialLoadingPopup))
                {
                    var controls = _activeStoryControlsPopup;
                    _activeStoryControlsPopup = null;
                    _activeStoryLoadingRing = null;
                    if (controls != null)
                    {
                        controls.IsOpen = false;
                        controls.Child = null;
                    }
                    initialLoadingPopup.IsOpen = false;
                    initialLoadingPopup.Child = null;
                    _activeStoryPopup = null;
                    _activeStoryMedia = null;
                    _activeStoryPlayer = null;
                    _activeStoryChatId = 0;
                    _activeStoryId = 0;
                    _activeStoryData = null;
                    StartupDiagnostics.Trace("stories.viewer.loading.dismiss story=" + storyId
                        + " reason=load-failed");
                }
            }
        }

        private async void ShowStoryVideoFallbackIfNoFramesAsync(
            int sessionVersion,
            int storyId,
            MediaPlayer player,
            Grid videoHost,
            MediaPlayerView playerView,
            AnimationView softwarePlayer,
            Image thumbnail,
            string videoPath,
            Func<bool> mediaOpened,
            Func<bool> mediaFailed,
            bool knownSoftwareVideo)
        {
            const int maximumWaitMilliseconds = 8000;
            // A MediaOpened event with no natural dimensions means the platform
            // decoder has not produced a usable video stream. Give it two poll
            // intervals to publish late dimensions, then start the software
            // decoder instead of leaving the archived Story on its poster.
            const int mediaOpenedGraceMilliseconds = 1500;
            const int readinessPollMilliseconds = 100;
            StartupDiagnostics.Trace("stories.viewer.video.fallback.wait.begin story=" + storyId
                + (knownSoftwareVideo
                    ? " state=KnownNoVideoFrames natural=0x0"
                    : " state=" + player.PlaybackSession.PlaybackState
                        + " natural=" + player.PlaybackSession.NaturalVideoWidth + "x" + player.PlaybackSession.NaturalVideoHeight));

            var waitedMilliseconds = 0;
            var openedWithoutFramesAtMilliseconds = -1;
            if (knownSoftwareVideo)
            {
                StartupDiagnostics.Trace("stories.viewer.video.fallback.cached-known story=" + storyId);
            }
            while (!knownSoftwareVideo && waitedMilliseconds < maximumWaitMilliseconds)
            {
                await Task.Delay(readinessPollMilliseconds);
                waitedMilliseconds += readinessPollMilliseconds;

                // Navigation can dispose the previous MediaPlayer while this
                // readiness loop is waiting. Revalidate before touching it.
                if (sessionVersion != _activeStorySessionVersion)
                {
                    StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=stale-session");
                    return;
                }
                if (!ReferenceEquals(_activeStoryPlayer, player))
                {
                    StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=player-changed");
                    return;
                }

                try
                {
                    if (mediaFailed != null && mediaFailed())
                    {
                        RememberStorySoftwareVideo(videoPath);
                        break;
                    }
                    var playbackSession = player.PlaybackSession;
                    var polledNaturalWidth = playbackSession.NaturalVideoWidth;
                    var polledNaturalHeight = playbackSession.NaturalVideoHeight;
                    var isMediaOpened = mediaOpened != null && mediaOpened();
                    if (isMediaOpened && polledNaturalWidth > 0 && polledNaturalHeight > 0)
                    {
                        StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=media-ready");
                        return;
                    }

                    if (isMediaOpened && (polledNaturalWidth == 0 || polledNaturalHeight == 0))
                    {
                        if (openedWithoutFramesAtMilliseconds < 0)
                        {
                            openedWithoutFramesAtMilliseconds = waitedMilliseconds;
                        }
                        else if (waitedMilliseconds - openedWithoutFramesAtMilliseconds >= mediaOpenedGraceMilliseconds)
                        {
                            RememberStorySoftwareVideo(videoPath);
                            StartupDiagnostics.Trace("stories.viewer.video.fallback.early story=" + storyId
                                + " reason=opened-without-frames waitMs=" + waitedMilliseconds);
                            break;
                        }
                    }
                    else
                    {
                        openedWithoutFramesAtMilliseconds = -1;
                    }
                }
                catch (Exception ex)
                {
                    // A player can still be invalidated between the ownership
                    // check and property access. Fall through to the existing
                    // guarded fallback path; do not emit one error per poll.
                    if (sessionVersion != _activeStorySessionVersion
                        || !ReferenceEquals(_activeStoryPlayer, player))
                    {
                        StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=stale-player-state");
                        return;
                    }

                    StartupDiagnostics.Trace("stories.viewer.video.fallback.state-failed story=" + storyId
                        + " error=" + ex.GetType().Name + " hresult=" + ex.HResult);
                    break;
                }
            }

            // Navigation can dispose the previous MediaPlayer while this delayed
            // callback is waiting. Check ownership before touching PlaybackSession:
            // on Windows 10 Mobile those getters can throw E_ABORT after Dispose.
            if (sessionVersion != _activeStorySessionVersion)
            {
                StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=stale-session");
                return;
            }
            if (!ReferenceEquals(_activeStoryPlayer, player))
            {
                StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=player-changed");
                return;
            }

            uint naturalWidth = 0;
            uint naturalHeight = 0;
            var playbackState = "Unavailable";
            var opened = false;
            if (knownSoftwareVideo)
            {
                opened = true;
                playbackState = "KnownNoVideoFrames";
            }
            else try
            {
                var playbackSession = player.PlaybackSession;
                naturalWidth = playbackSession.NaturalVideoWidth;
                naturalHeight = playbackSession.NaturalVideoHeight;
                playbackState = playbackSession.PlaybackState.ToString();
                opened = mediaOpened != null && mediaOpened();
            }
            catch (Exception ex)
            {
                // A player can still be invalidated by platform teardown between
                // the ownership check and property access. Treat that as a stale
                // callback when ownership changed; otherwise keep the software
                // decoder path available instead of surfacing async-void failure.
                if (sessionVersion != _activeStorySessionVersion
                    || !ReferenceEquals(_activeStoryPlayer, player))
                {
                    StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=stale-player-state");
                    return;
                }

                StartupDiagnostics.Trace("stories.viewer.video.fallback.state-failed story=" + storyId
                    + " error=" + ex.GetType().Name + " hresult=" + ex.HResult);
            }
            StartupDiagnostics.Trace("stories.viewer.video.fallback.timeout story=" + storyId
                + " opened=" + opened
                + " state=" + playbackState
                + " natural=" + naturalWidth + "x" + naturalHeight);

            if (sessionVersion != _activeStorySessionVersion)
            {
                StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=stale-session");
                return;
            }
            if (!ReferenceEquals(_activeStoryPlayer, player))
            {
                StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=player-changed");
                return;
            }
            if (playerView == null)
            {
                StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=view-missing");
                return;
            }
            if (opened && naturalWidth > 0 && naturalHeight > 0)
            {
                StartupDiagnostics.Trace("stories.viewer.video.fallback.skip story=" + storyId + " reason=media-ready");
                return;
            }

            if (!knownSoftwareVideo)
            {
                try
                {
                    // Release the platform decoder even when MediaFailed
                    // occurred before MediaOpened. Only one decoder should
                    // own resources while the software path is active.
                    player.Pause();
                    player.Source = null;
                    StartupDiagnostics.Trace("stories.viewer.video.fallback.pause-native story=" + storyId
                        + " sourceReleased=true");
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Trace("stories.viewer.video.fallback.pause-native-failed story=" + storyId
                        + " error=" + ex.GetType().Name);
                }
            }

            playerView.Visibility = Visibility.Collapsed;
            if (thumbnail != null)
            {
                thumbnail.Visibility = Visibility.Visible;
                // Keep the poster above the now-visible fallback until it draws.
                // A collapsed CanvasControl may not create its Win2D device, so
                // waiting for FirstFrameRendered before revealing it deadlocks startup.
                videoHost.Children.Remove(thumbnail);
                videoHost.Children.Add(thumbnail);
            }

            if (softwarePlayer != null && !string.IsNullOrEmpty(videoPath))
            {
                softwarePlayer.Visibility = Visibility.Visible;
                StartupDiagnostics.Trace("stories.viewer.decoder.activate story=" + storyId);
                softwarePlayer.FirstFrameRendered += (sender, args) =>
                {
                    if (sessionVersion != _activeStorySessionVersion ||
                        !ReferenceEquals(_activeStoryPlayer, player) ||
                        !ReferenceEquals(sender, softwarePlayer))
                    {
                        return;
                    }

                    softwarePlayer.Visibility = Visibility.Visible;
                    if (thumbnail != null) thumbnail.Visibility = Visibility.Collapsed;
                    StartupDiagnostics.Trace("stories.viewer.decoder.first-frame story=" + storyId);
                };

                try
                {
                    softwarePlayer.Source = UriEx.GetLocal(videoPath);
                    StartupDiagnostics.Trace("stories.viewer.decoder.start story=" + storyId
                        + " bytes=" + new System.IO.FileInfo(videoPath).Length);
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Trace("stories.viewer.decoder.start-failed story=" + storyId
                        + " error=" + ex.GetType().Name);
                }
            }

            StartupDiagnostics.Trace("stories.viewer.video.fallback story=" + storyId
                + " thumbnail=" + (thumbnail != null)
                + " software=" + (softwarePlayer != null)
                + " state=" + playbackState
                + " natural=" + naturalWidth + "x" + naturalHeight);
        }

        private static bool IsKnownStorySoftwareVideo(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string key;
            try
            {
                var file = new System.IO.FileInfo(path);
                if (!file.Exists) return false;
                key = file.FullName + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks;
            }
            catch { return false; }
            lock (_knownStorySoftwareVideosLock) return _knownStorySoftwareVideos.Contains(key);
        }

        private static bool IsHevcSampleEntry(string codec)
        {
            return string.Equals(codec, "hvc1", StringComparison.Ordinal)
                || string.Equals(codec, "hev1", StringComparison.Ordinal);
        }

        // Reads only MP4 box headers and stsd sample-entry headers. Box payloads
        // are skipped by seeking, and malformed or unusually complex files fall
        // back to the existing MediaPlayer path.
        private static string ProbeStoryMp4SampleEntry(string path)
        {
            const int maximumBoxes = 2048;
            const int maximumDepth = 8;
            if (string.IsNullOrEmpty(path)) return "unknown";

            try
            {
                using (var stream = new System.IO.FileStream(path, System.IO.FileMode.Open,
                    System.IO.FileAccess.Read, System.IO.FileShare.ReadWrite | System.IO.FileShare.Delete))
                using (var reader = new System.IO.BinaryReader(stream))
                {
                    var boxesRead = 0;
                    return ProbeStoryMp4Boxes(reader, stream.Length, 0, maximumDepth,
                        ref boxesRead, maximumBoxes) ?? "unknown";
                }
            }
            catch
            {
                return "unknown";
            }
        }

        private static string ProbeStoryMp4Boxes(System.IO.BinaryReader reader, long end,
            int depth, int maximumDepth, ref int boxesRead, int maximumBoxes)
        {
            var stream = reader.BaseStream;
            if (depth > maximumDepth) return null;

            while (stream.Position <= end - 8 && boxesRead < maximumBoxes)
            {
                var boxStart = stream.Position;
                var size32 = ReadStoryMp4UInt32(reader);
                var type = ReadStoryMp4FourCc(reader);
                boxesRead++;
                var headerSize = 8L;
                long boxSize = size32;
                if (size32 == 1)
                {
                    if (stream.Position > end - 8) return null;
                    var extendedSize = ReadStoryMp4UInt64(reader);
                    headerSize = 16;
                    if (extendedSize > long.MaxValue) return null;
                    boxSize = (long)extendedSize;
                }
                else if (size32 == 0)
                {
                    boxSize = end - boxStart;
                }

                if (boxSize < headerSize || boxStart > end - boxSize) return null;
                var boxEnd = boxStart + boxSize;
                var payloadStart = boxStart + headerSize;

                if (type == "stsd")
                {
                    var codec = ProbeStoryMp4SampleDescription(reader, payloadStart, boxEnd,
                        ref boxesRead, maximumBoxes);
                    if (codec != null) return codec;
                }
                else if (type == "moov" || type == "trak" || type == "mdia"
                    || type == "minf" || type == "stbl" || type == "edts" || type == "dinf")
                {
                    var nested = ProbeStoryMp4Boxes(reader, boxEnd, depth + 1,
                        maximumDepth, ref boxesRead, maximumBoxes);
                    if (nested != null) return nested;
                }

                stream.Position = boxEnd;
            }
            return null;
        }

        private static string ProbeStoryMp4SampleDescription(System.IO.BinaryReader reader,
            long payloadStart, long boxEnd, ref int boxesRead, int maximumBoxes)
        {
            var stream = reader.BaseStream;
            if (payloadStart > boxEnd - 8) return null;
            stream.Position = payloadStart;
            reader.ReadUInt32(); // version and flags
            var entryCount = ReadStoryMp4UInt32(reader);
            if (entryCount > 64) return null;

            for (uint index = 0; index < entryCount && boxesRead < maximumBoxes; index++)
            {
                var entryStart = stream.Position;
                if (entryStart > boxEnd - 8) return null;
                var size32 = ReadStoryMp4UInt32(reader);
                var codec = ReadStoryMp4FourCc(reader);
                boxesRead++;
                long headerSize = 8;
                long entrySize = size32;
                if (size32 == 1)
                {
                    if (stream.Position > boxEnd - 8) return null;
                    var extendedSize = ReadStoryMp4UInt64(reader);
                    headerSize = 16;
                    if (extendedSize > long.MaxValue) return null;
                    entrySize = (long)extendedSize;
                }
                else if (size32 == 0)
                {
                    entrySize = boxEnd - entryStart;
                }

                if (entrySize < headerSize || entryStart > boxEnd - entrySize) return null;
                if (codec == "hvc1" || codec == "hev1") return codec;
                stream.Position = entryStart + entrySize;
            }
            return null;
        }

        private static uint ReadStoryMp4UInt32(System.IO.BinaryReader reader)
        {
            var bytes = reader.ReadBytes(4);
            if (bytes.Length != 4) throw new System.IO.EndOfStreamException();
            return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16)
                | ((uint)bytes[2] << 8) | bytes[3];
        }

        private static ulong ReadStoryMp4UInt64(System.IO.BinaryReader reader)
        {
            var bytes = reader.ReadBytes(8);
            if (bytes.Length != 8) throw new System.IO.EndOfStreamException();
            ulong value = 0;
            for (var index = 0; index < bytes.Length; index++) value = (value << 8) | bytes[index];
            return value;
        }

        private static string ReadStoryMp4FourCc(System.IO.BinaryReader reader)
        {
            var bytes = reader.ReadBytes(4);
            if (bytes.Length != 4) throw new System.IO.EndOfStreamException();
            return System.Text.Encoding.ASCII.GetString(bytes, 0, bytes.Length);
        }

        private static void RememberStorySoftwareVideo(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                var file = new System.IO.FileInfo(path);
                if (!file.Exists) return;
                var key = file.FullName + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks;
                lock (_knownStorySoftwareVideosLock)
                {
                    if (_knownStorySoftwareVideos.Count >= 64) _knownStorySoftwareVideos.Clear();
                    _knownStorySoftwareVideos.Add(key);
                }
            }
            catch { }
        }

        private void DetachStoryMedia(
            Popup popup,
            FrameworkElement media,
            MediaPlayer player,
            long chatId,
            int storyId,
            bool sendClose)
        {
            if (sendClose && chatId != 0 && storyId != 0)
            {
                ViewModel.ProtoService.Send(new CloseStory(chatId, storyId));
            }

            if (media != null)
            {
                try
                {
                    if (media is Panel mediaPanel)
                    {
                        foreach (var softwarePlayer in mediaPanel.Children.OfType<AnimationView>())
                        {
                            softwarePlayer.Dispose();
                        }
                    }
                    media.Visibility = Visibility.Collapsed;
                    media.Opacity = 0;
                    if (media is MediaElement mediaElement) mediaElement.Stop();
                }
                catch
                {
                }

                try
                {
                    var parent = VisualTreeHelper.GetParent(media) as Panel;
                    parent?.Children.Remove(media);
                }
                catch
                {
                }
            }

            if (popup != null)
            {
                try
                {
                    var root = popup.Child as Panel;
                    root?.Children.Clear();
                }
                catch
                {
                }

                try
                {
                    popup.Child = null;
                    popup.IsOpen = false;
                }
                catch
                {
                }
            }

            try { player?.Pause(); player?.Dispose(); } catch { }
        }

        private void PrefetchAdjacentStories()
        {
            if (_activeStorySequence == null ||
                _activeStorySequenceIndex < 0 ||
                _activeStorySequenceIndex >= _activeStorySequence.Count)
            {
                return;
            }

            PrefetchStoryAt(_activeStorySequenceIndex - 1);
            PrefetchStoryAt(_activeStorySequenceIndex + 1);
        }

        private async void PrefetchStoryAt(int index)
        {
            if (_activeStorySequence == null ||
                index < 0 ||
                index >= _activeStorySequence.Count)
            {
                return;
            }

            var version = _activeStorySessionVersion;
            var info = _activeStorySequence[index];
            var chatId = _activeStoryChatId;

            try
            {
                var story = await ViewModel.ProtoService.SendAsync(
                    new GetStory(chatId, info.StoryId, false)) as Story;

                if (version != _activeStorySessionVersion || story?.Content == null)
                {
                    return;
                }

                File file = null;

                if (story.Content is StoryContentPhoto photoContent)
                {
                    file = photoContent.Photo?.GetBig()?.Photo
                        ?? photoContent.Photo?.GetSmall()?.Photo;
                }
                else if (story.Content is StoryContentVideo videoContent)
                {
                    file = videoContent.Video?.Video;
                }

                if (file != null && !file.Local.IsDownloadingCompleted)
                {
                    // Low-priority background warm-up. Do not block the UI.
                    ViewModel.ProtoService.Send(
                        new DownloadFile(file.Id, 8, 0, 0, false));
                }
            }
            catch
            {
                // Prefetch is optional and must never affect the viewer.
            }
        }

        private void ForceDetachActiveStoryMedia()
        {
            var popup = _activeStoryPopup;
            var media = _activeStoryMedia;
            var player = _activeStoryPlayer;

            _activeStoryPopup = null;
            _activeStoryMedia = null;
            _activeStoryPlayer = null;

            DetachStoryMedia(popup, media, player, 0, 0, false);
        }

        private void CloseActiveStoryMediaOnly()
        {
            if (_activeStoryPopup?.IsOpen == true &&
                _activeStoryChatId != 0 &&
                _activeStoryId != 0)
            {
                ViewModel.ProtoService.Send(new CloseStory(_activeStoryChatId, _activeStoryId));
            }

            ForceDetachActiveStoryMedia();
            _activeStoryId = 0;

            // Intentionally preserve:
            // - _activeStoryControlsPopup
            // - _activeStoryChatId
            // - _activeStorySequence
            // - _activeStorySequenceIndex
            // so navigation controls stay alive while the next story loads.
        }

        private sealed class StoryControlsLayout
        {
            public Windows.Foundation.Rect WindowBounds;
            public Windows.Foundation.Rect VisibleBounds;
            public bool HasPrevious;
            public bool HasNext;
            public bool CanShare;
            public bool CanReact;
            public int SegmentCount;
            public readonly List<Border> Segments = new List<Border>();
            public SolidColorBrush Filled = new SolidColorBrush(Colors.White);
            public SolidColorBrush Empty = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF));
            public Button Share;
            public Button React;
            public ProgressRing Loading;
        }

        private bool TryUpdateStoryControls(StoryControlsLayout layout, Windows.Foundation.Rect windowBounds,
            Windows.Foundation.Rect visibleBounds, Story story, bool hasPrevious, bool hasNext, bool canShare, bool canReact, int count)
        {
            if (layout == null || !layout.WindowBounds.Equals(windowBounds) || !layout.VisibleBounds.Equals(visibleBounds)
                || layout.HasPrevious != hasPrevious || layout.HasNext != hasNext
                || layout.CanShare != canShare || layout.CanReact != canReact || layout.SegmentCount != count)
                return false;

            // Keep the popup and hit targets alive between adjacent stories.
            // Refresh the action tokens before accepting input on the new story.
            if (layout.Share != null) layout.Share.Tag = Tuple.Create(_activeStoryChatId, story.Id, _activeStoryActionsVersion);
            if (layout.React != null)
            {
                layout.React.Tag = Tuple.Create(_activeStoryChatId, story.Id, _activeStoryActionsVersion);
                if (layout.React.Content is TextBlock glyph)
                {
                    var emoji = (story.ChosenReactionType as ReactionTypeEmoji)?.Emoji;
                    var text = string.IsNullOrEmpty(emoji) ? "☺" : emoji;
                    if (glyph.Text != text) glyph.Text = text;
                }
            }
            for (int i = 0; i < layout.Segments.Count; i++)
            {
                var brush = i <= _activeStorySequenceIndex ? layout.Filled : layout.Empty;
                if (layout.Segments[i].Background != brush) layout.Segments[i].Background = brush;
            }
            if (layout.Loading != null)
            {
                layout.Loading.IsActive = false;
                layout.Loading.Visibility = Visibility.Collapsed;
            }
            _activeStoryLoadingRing = layout.Loading;
            return true;
        }
        private void OpenActiveStoryControlsPopup(Windows.Foundation.Rect windowBounds, Windows.Foundation.Rect visibleBounds, Story story)
        {
            var previousControlsPopup = _activeStoryControlsPopup;
            var hasPrevious = _activeStorySequence != null && _activeStorySequenceIndex > 0;
            var hasNext = _activeStorySequence != null && _activeStorySequenceIndex >= 0
                && _activeStorySequenceIndex < _activeStorySequence.Count - 1;
            var count = _activeStorySequence?.Count ?? 0;
            var canShare = story?.CanBeForwarded == true;
            var canReact = story != null && CanReactToStory(story, _cacheService.GetChat(_activeStoryChatId));
            var previousLayout = (previousControlsPopup?.Child as Grid)?.Tag as StoryControlsLayout;
            if (previousControlsPopup?.IsOpen == true && TryUpdateStoryControls(previousLayout, windowBounds,
                visibleBounds, story, hasPrevious, hasNext, canShare, canReact, count))
                return;

            var layout = new StoryControlsLayout
            {
                WindowBounds = windowBounds, VisibleBounds = visibleBounds, HasPrevious = hasPrevious,
                HasNext = hasNext, CanShare = canShare, CanReact = canReact, SegmentCount = count
            };

            var overlay = new Grid
            {
                Width = windowBounds.Width,
                Height = windowBounds.Height,
                Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0))
            };
            var safeLeft = Math.Max(0, visibleBounds.X - windowBounds.X);
            var safeTop = Math.Max(0, visibleBounds.Y - windowBounds.Y);
            var safeRight = Math.Max(0, windowBounds.Right - visibleBounds.Right);
            var safeBottom = Math.Max(0, windowBounds.Bottom - visibleBounds.Bottom);


            if (hasPrevious)
            {
                var leftZone = new Border
                {
                    Width = visibleBounds.Width * 0.34,
                    Height = visibleBounds.Height,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(safeLeft, safeTop, 0, safeBottom),
                    Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0))
                };
                leftZone.PointerReleased += ActiveStoryPrevious_PointerReleased;

                leftZone.Child = new Border
                {
                    Width = 40,
                    Height = 64,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(8, 0, 0, 0),
                    CornerRadius = new CornerRadius(20),
                    Background = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0)),
                    IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = "‹",
                        Width = 40,
                        Height = 64,
                        FontSize = 40,
                        Foreground = new SolidColorBrush(Colors.White),
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0)
                    }
                };

                overlay.Children.Add(leftZone);
            }

            if (hasNext)
            {
                var rightZone = new Border
                {
                    Width = visibleBounds.Width * 0.34,
                    Height = visibleBounds.Height,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, safeTop, safeRight, safeBottom),
                    Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0))
                };
                rightZone.PointerReleased += ActiveStoryNext_PointerReleased;

                rightZone.Child = new Border
                {
                    Width = 40,
                    Height = 64,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0),
                    CornerRadius = new CornerRadius(20),
                    Background = new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0)),
                    IsHitTestVisible = false,
                    Child = new TextBlock
                    {
                        Text = "›",
                        Width = 40,
                        Height = 64,
                        FontSize = 40,
                        Foreground = new SolidColorBrush(Colors.White),
                        TextAlignment = TextAlignment.Center,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(0)
                    }
                };

                overlay.Children.Add(rightZone);
            }

            if (_activeStorySequence != null && _activeStorySequence.Count > 1)
            {
                var progress = new Grid
                {
                    Height = 4,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(8, Math.Max(8, visibleBounds.Y - windowBounds.Y + 6), 8, 0)
                };

                for (int i = 0; i < _activeStorySequence.Count; i++)
                {
                    progress.ColumnDefinitions.Add(new ColumnDefinition
                    {
                        Width = new GridLength(1, GridUnitType.Star)
                    });

                    var segment = new Border
                    {
                        Height = 2,
                        Margin = new Thickness(i == 0 ? 0 : 2, 0, 0, 0),
                        CornerRadius = new CornerRadius(1),
                        Background = i <= _activeStorySequenceIndex ? layout.Filled : layout.Empty
                    };
                    Grid.SetColumn(segment, i);
                    progress.Children.Add(segment);
                    layout.Segments.Add(segment);
                }

                Canvas.SetZIndex(progress, 20000);
                overlay.Children.Add(progress);
            }

            var loadingRing = new ProgressRing
            {
                Width = 48,
                Height = 48,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsActive = false,
                Visibility = Visibility.Collapsed,
                Foreground = new SolidColorBrush(Colors.White),
                IsHitTestVisible = false
            };
            Canvas.SetZIndex(loadingRing, 25000);
            overlay.Children.Add(loadingRing);

            var closeButton = new Button
            {
                Width = 64,
                Height = 64,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, Math.Max(0, visibleBounds.Y - windowBounds.Y), 4, 0),
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderBrush = new SolidColorBrush(Colors.Transparent),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                IsTabStop = true,
                Content = new Border
                {
                    Width = 64,
                    Height = 64,
                    Background = new SolidColorBrush(Color.FromArgb(0x66, 0, 0, 0)),
                    CornerRadius = new CornerRadius(4),
                    Child = new TextBlock
                    {
                        Text = "✕",
                        FontSize = 28,
                        Foreground = new SolidColorBrush(Colors.White),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center
                    }
                }
            };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(closeButton, Strings.Resources.Close);
            closeButton.PointerReleased += ActiveStoryOverlayClose_PointerReleased;
            closeButton.Click += (s, e) => CloseActiveStoryViewer();
            Canvas.SetZIndex(closeButton, 30000);
            overlay.Children.Add(closeButton);

            var actionButtons = new Amugram.Controls.MobileStackPanel
            {
                Orientation = Orientation.Vertical,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                ItemSpacing = 8,
                Margin = new Thickness(0,
                    Math.Max(0, visibleBounds.Y - windowBounds.Y) + 72,
                    Math.Max(8, windowBounds.Width - visibleBounds.Right + windowBounds.X), 0)
            };
            if (canShare)
            {
                var share = CreateStoryViewerActionButton("↗", GetStoryActionString("StoryShare"));
                layout.Share = share;
                share.Tag = Tuple.Create(_activeStoryChatId, story.Id, _activeStoryActionsVersion);
                share.Click += ActiveStoryShare_Click;
                actionButtons.Children.Add(share);
            }

            if (canReact)
            {
                var selectedEmoji = (story.ChosenReactionType as ReactionTypeEmoji)?.Emoji;
                var react = CreateStoryViewerActionButton(string.IsNullOrEmpty(selectedEmoji) ? "☺" : selectedEmoji,
                    GetStoryActionString("StoryReaction"));
                layout.React = react;
                react.Tag = Tuple.Create(_activeStoryChatId, story.Id, _activeStoryActionsVersion);
                react.Click += ActiveStoryReaction_Click;
                actionButtons.Children.Add(react);
            }

            if (actionButtons.Children.Count > 0)
            {
                Canvas.SetZIndex(actionButtons, 28000);
                overlay.Children.Add(actionButtons);
            }

            var nextControlsPopup = new Popup
            {
                IsLightDismissEnabled = false,
                Child = overlay,
                HorizontalOffset = 0,
                VerticalOffset = 0,
                IsOpen = true
            };

            if (previousControlsPopup != null)
            {
                previousControlsPopup.IsOpen = false;
                previousControlsPopup.Child = null;
            }

            layout.Loading = loadingRing;
            overlay.Tag = layout;
            _activeStoryLoadingRing = loadingRing;
            _activeStoryControlsPopup = nextControlsPopup;
        }

        private string GetStoryActionString(string key)
        {
            var language = Amugram.Services.LocaleService.Current.Language;
            var context = ResourceContext.GetForViewIndependentUse().Clone();
            context.Languages = new List<string> { language, "en" }
                .Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
            return ResourceManager.Current.MainResourceMap.GetValue("Resources/" + key, context).ValueAsString;
        }

        private static Button CreateStoryViewerActionButton(string glyph, string accessibleName)
        {
            var button = new Button
            {
                Width = 56,
                Height = 56,
                MinWidth = 56,
                MinHeight = 56,
                Padding = new Thickness(0),
                Background = new SolidColorBrush(Color.FromArgb(0x99, 0, 0, 0)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
                Foreground = new SolidColorBrush(Colors.White),
                Content = new TextBlock
                {
                    Text = glyph,
                    FontSize = 25,
                    Foreground = new SolidColorBrush(Colors.White),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(button, accessibleName);
            return button;
        }

        private bool CanReactToStory(Story story, Chat chat)
        {
            if (story == null || chat == null || ViewModel.ProtoService.IsSavedMessages(chat)) return false;
            if (story.PosterId is MessageSenderUser poster && poster.UserId == ViewModel.ProtoService.Options.MyId) return false;
            return story.CanBeReplied || chat.Type is ChatTypeSupergroup;
        }

        private bool TryGetStoryActionContext(object sender, out Tuple<long, int, int> context)
        {
            context = (sender as FrameworkElement)?.Tag as Tuple<long, int, int>;
            return context != null && IsStoryActionContextCurrent(context);
        }

        private bool IsStoryActionContextCurrent(Tuple<long, int, int> context)
        {
            return context != null && !_activeStoryClosing && !_activeStoryNavigationBusy
                && context.Item1 == _activeStoryChatId && context.Item2 == _activeStoryId
                && context.Item3 == _activeStoryActionsVersion
                && _activeStoryData != null && _activeStoryData.Id == context.Item2;
        }

        private async void ActiveStoryShare_Click(object sender, RoutedEventArgs e)
        {
            if (_activeStoryShareBusy || !TryGetStoryActionContext(sender, out var context)
                || _activeStoryData == null || !_activeStoryData.CanBeForwarded) return;

            var button = sender as Button;
            _activeStoryShareBusy = true;
            if (button != null) button.IsEnabled = false;
            try
            {
                var targets = await SharePopup.PickChatsAsync(Strings.Resources.ShareSendTo, new long[0],
                    Amugram.Collections.SearchChatsType.All);
                if (!IsStoryActionContextCurrent(context) || _activeStoryData?.CanBeForwarded != true
                    || targets == null || targets.Count == 0) return;

                var destinations = new List<Tuple<Chat, MessageTopic>>();
                foreach (var target in targets)
                {
                    if (!IsStoryActionContextCurrent(context) || _activeStoryData?.CanBeForwarded != true) return;
                    var choice = await ForwardTopicPicker.PickAsync(ViewModel.ProtoService, target);
                    if (!IsStoryActionContextCurrent(context) || _activeStoryData?.CanBeForwarded != true || choice.Canceled) return;
                    destinations.Add(Tuple.Create(target, choice.Topic));
                }

                var failures = new List<string>();
                var sent = 0;
                foreach (var destination in destinations)
                {
                    if (!IsStoryActionContextCurrent(context) || _activeStoryData?.CanBeForwarded != true) return;
                    try
                    {
                        var response = await ViewModel.ProtoService.SendAsync(new SendMessage(
                            destination.Item1.Id,
                            destination.Item2,
                            null,
                            Amugram.Common.TdExtensions.CreateLegacyMessageSendOptions(false, false, null),
                            null,
                            new InputMessageStory(context.Item1, context.Item2)));
                        if (!IsStoryActionContextCurrent(context)) return;
                        if (response is Error error) failures.Add(destination.Item1.Title + ": " + error.Message);
                        else if (response is Message) sent++;
                        else failures.Add(destination.Item1.Title + ": " + Strings.Resources.UnknownError);
                    }
                    catch (Exception ex)
                    {
                        if (!IsStoryActionContextCurrent(context)) return;
                        failures.Add(destination.Item1.Title + ": " + ex.Message);
                    }
                }

                if (!IsStoryActionContextCurrent(context)) return;
                if (failures.Count > 0)
                {
                    var prefix = sent > 0 ? sent + "/" + destinations.Count + ". " : string.Empty;
                    await MessagePopup.ShowAsync(prefix
                        + Amugram.Services.LocaleService.Current.GetString("Additional.StoryForwardFailed") + failures[0],
                        GetStoryActionString("StoryShare"), Strings.Resources.OK);
                }
                else if (sent > 0)
                {
                    await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.StoryForwarded"),
                        GetStoryActionString("StoryShare"), Strings.Resources.OK);
                }
            }
            catch (Exception ex)
            {
                if (IsStoryActionContextCurrent(context))
                    await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.StoryForwardFailed") + ex.Message,
                        GetStoryActionString("StoryShare"), Strings.Resources.OK);
            }
            finally
            {
                if (IsStoryActionContextCurrent(context))
                {
                    _activeStoryShareBusy = false;
                    if (button != null) button.IsEnabled = true;
                }
            }
        }

        private async void ActiveStoryReaction_Click(object sender, RoutedEventArgs e)
        {
            if (_activeStoryReactionBusy || !TryGetStoryActionContext(sender, out var context)) return;
            var chat = _cacheService.GetChat(context.Item1);
            if (!CanReactToStory(_activeStoryData, chat)) return;

            var button = sender as Button;
            _activeStoryReactionBusy = true;
            if (button != null) button.IsEnabled = false;
            try
            {
                var response = await ViewModel.ProtoService.SendAsync(new GetStoryAvailableReactions(8));
                if (!IsStoryActionContextCurrent(context)) return;
                if (!CanReactToStory(_activeStoryData, _cacheService.GetChat(context.Item1))) return;
                if (response is Error error) throw new InvalidOperationException(error.Message);
                var available = response as AvailableReactions;
                if (available == null) throw new InvalidOperationException(Strings.Resources.UnknownError);

                var options = new List<AvailableReaction>();
                if (available.TopReactions != null) options.AddRange(available.TopReactions);
                if (available.RecentReactions != null) options.AddRange(available.RecentReactions);
                if (available.PopularReactions != null) options.AddRange(available.PopularReactions);
                var flyout = new MenuFlyout();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                var count = 0;
                foreach (var option in options)
                {
                    if (!(option?.Type is ReactionTypeEmoji emoji) || option.NeedsPremium
                        || string.IsNullOrEmpty(emoji.Emoji) || !seen.Add(emoji.Emoji)) continue;
                    var item = new MenuFlyoutItem { Text = emoji.Emoji, Tag = option.Type };
                    item.Click += async (itemSender, args) =>
                        await ApplyStoryReactionAsync(context, item.Tag as ReactionType, button);
                    flyout.Items.Add(item);
                    if (++count == 6) break;
                }

                if (_activeStoryData.ChosenReactionType != null)
                {
                    if (flyout.Items.Count > 0) flyout.Items.Add(new MenuFlyoutSeparator());
                    var remove = new MenuFlyoutItem { Text = GetStoryActionString("StoryReactionRemove") };
                    remove.Click += async (itemSender, args) => await ApplyStoryReactionAsync(context, null, button);
                    flyout.Items.Add(remove);
                }
                if (!IsStoryActionContextCurrent(context)) return;
                if (flyout.Items.Count == 0)
                {
                    await MessagePopup.ShowAsync(GetStoryActionString("StoryReactionUnavailable"),
                        GetStoryActionString("StoryReaction"), Strings.Resources.OK);
                    return;
                }
                flyout.ShowAt(button);
            }
            catch (Exception ex)
            {
                if (IsStoryActionContextCurrent(context))
                    await MessagePopup.ShowAsync(GetStoryActionString("StoryReactionFailed") + ex.Message,
                        GetStoryActionString("StoryReaction"), Strings.Resources.OK);
            }
            finally
            {
                if (IsStoryActionContextCurrent(context))
                {
                    _activeStoryReactionBusy = false;
                    if (button != null) button.IsEnabled = true;
                }
            }
        }

        private async Task ApplyStoryReactionAsync(Tuple<long, int, int> context, ReactionType reactionType, Button button)
        {
            if (_activeStoryReactionBusy || !IsStoryActionContextCurrent(context)
                || !CanReactToStory(_activeStoryData, _cacheService.GetChat(context.Item1))) return;
            var selected = reactionType as ReactionTypeEmoji;
            var current = _activeStoryData.ChosenReactionType as ReactionTypeEmoji;
            if (selected != null && current != null && selected.Emoji == current.Emoji) reactionType = null;

            _activeStoryReactionBusy = true;
            if (button != null) button.IsEnabled = false;
            try
            {
                var response = await ViewModel.ProtoService.SendAsync(new SetStoryReaction(
                    context.Item1, context.Item2, reactionType, true));
                if (!IsStoryActionContextCurrent(context)) return;
                if (response is Error error) throw new InvalidOperationException(error.Message);
                if (!(response is Ok)) throw new InvalidOperationException(Strings.Resources.UnknownError);
                _activeStoryData.ChosenReactionType = reactionType;
                if (button?.Content is TextBlock glyph)
                    glyph.Text = (reactionType as ReactionTypeEmoji)?.Emoji ?? "☺";
            }
            catch (Exception ex)
            {
                if (IsStoryActionContextCurrent(context))
                    await MessagePopup.ShowAsync(GetStoryActionString("StoryReactionFailed") + ex.Message,
                        GetStoryActionString("StoryReaction"), Strings.Resources.OK);
            }
            finally
            {
                if (IsStoryActionContextCurrent(context))
                {
                    _activeStoryReactionBusy = false;
                    if (button != null) button.IsEnabled = true;
                }
            }
        }

        private async void ActiveStoryPrevious_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            e.Handled = true;
            await MoveActiveStoryAsync(-1);
        }

        private async void ActiveStoryNext_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            e.Handled = true;
            await MoveActiveStoryAsync(1);
        }

        private void ActiveStoryOverlayClose_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            // Stop this pointer from reaching the left/right navigation zones.
            e.Handled = true;

            if (_activeStoryClosing)
            {
                return;
            }

            CloseActiveStoryViewer();
        }

        private void CloseActiveStoryViewer()
        {
            CloseActiveStoryViewer(true);
        }

        private void CloseActiveStoryViewer(bool clearSequence)
        {
            if (_activeStoryClosing)
            {
                return;
            }

            _activeStoryClosing = true;

            // Permanently invalidate every GetStory/DownloadFile operation that
            // started before this close. A bool is not enough because it becomes
            // false again before old awaits necessarily complete.
            _activeStorySessionVersion++;
            _activeStoryActionsVersion++;
            _activeStoryData = null;
            _activeStoryShareBusy = false;
            _activeStoryReactionBusy = false;

            try
            {
                // Block any pending next/previous transition from re-opening UI
                // while the close gesture is being handled.
                _activeStoryNavigationBusy = true;

                if (_activeStoryChatId != 0 && _activeStoryId != 0)
                {
                    ViewModel.ProtoService.Send(new CloseStory(_activeStoryChatId, _activeStoryId));
                }

                // Controls first: remove all interactive overlay immediately.
                var controls = _activeStoryControlsPopup;
                _activeStoryControlsPopup = null;
                _activeStoryLoadingRing = null;

                if (controls != null)
                {
                    controls.IsOpen = false;
                    controls.Child = null;
                }

                // Tear down the native media surface before closing its Popup.
                // This is required on W10M where MediaElement can otherwise remain
                // visually alive after the XAML overlay has already disappeared.
                ForceDetachActiveStoryMedia();

                _activeStoryChatId = 0;
                _activeStoryId = 0;

                if (clearSequence)
                {
                    _activeStorySequence = null;
                    _activeStorySequenceIndex = -1;
                }

                RefreshStoriesPeek();
            }
            finally
            {
                _activeStoryNavigationBusy = false;
                _activeStoryClosing = false;
            }
        }

        public void Handle(UpdateChatFolders update)
        {
            this.BeginOnUIThread(() =>
            {
                ShowHideLeftTabs(ViewModel.Chats.Settings.IsLeftTabsEnabled && update.ChatFolders.Count > 0);
                ShowHideTopTabs(!ViewModel.Chats.Settings.IsLeftTabsEnabled && update.ChatFolders.Count > 0);
                ShowHideArchive(ViewModel.SelectedFilter == null || ViewModel.SelectedFilter.ChatList is ChatListMain);

                UpdateBackButtonVisibility();
                UpdatePaneToggleButtonVisibility();
                RebuildFolderPager();
                ScheduleAdjacentFolderPrefetch();
            });
        }

        public void Handle(UpdatePasscodeLock update)
        {
            this.BeginOnUIThread(() =>
            {
                Lock.Visibility = update.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
                Lock.IsChecked = update.IsLocked;
            });
        }

        public void Handle(UpdateFile update)
        {
            // These rows display avatar files, not download progress. Capture owners
            // before ProtoService removes completed-file mappings after publication.
            var file = update.File;
            if (file?.Local == null || !file.Local.IsDownloadingCompleted) return;
            // DataContext is a XAML property: never read it from the TDLib receive thread.
            var proto = _fileProtoService;
            Chat chat = null;
            User user = null;
            if (proto != null)
            {
                proto.TryGetChatForFileId(file.Id, out chat);
                proto.TryGetUserForFileId(file.Id, out user);
            }
            this.BeginOnUIThread(() =>
            {
                // ProtoService may already have updated the shared Chat or removed
                // its file-owner mapping. Neither is a prerequisite for repainting.
                chat?.UpdateFile(file);
                RefreshVisibleAvatarRows(ChatsList, file, proto);
                if (_folderListLoaded) RefreshVisibleAvatarRows(FolderList, file, proto);
                if (user != null && user.UpdateFile(file))
                {
                    var container = UsersListView.ContainerFromItem(user) as ListViewItem;
                    var content = container?.ContentTemplateRoot as Grid;
                    var photo = content?.Children.FirstOrDefault() as ProfilePicture;
                    if (photo != null) photo.Source = PlaceholderHelper.GetUser(null, user, 36);
                }
                SettingsView?.UpdateFile(file);
            });
        }

        private static void RefreshVisibleAvatarRows(ListViewBase list, File file, IProtoService proto)
        {
            var panel = list?.ItemsPanelRoot;
            if (panel == null) return;
            // Inspect realized containers only, never scan the full chat cache.
            foreach (var container in panel.Children.OfType<ListViewItem>().Take(80))
            {
                var chat = container.Content as Chat;
                if (chat == null || proto == null) continue;
                var photoId = chat.Photo?.Small?.Id ?? 0;
                if (photoId == 0 && proto.TryGetUser(chat, out User user))
                    photoId = user.ProfilePhoto?.Small?.Id ?? 0;
                if (photoId != file.Id) continue;
                chat.UpdateFile(file);
                (container.ContentTemplateRoot as ChatCell)?.UpdateFile(chat, file, proto);
            }
        }

        public void Handle(UpdateConfetti update)
        {
            this.BeginOnUIThread(() =>
            {
                FindName(nameof(Confetti));
                Confetti.Start();
            });
        }

        public void Handle(UpdateConnectionState update)
        {
            this.BeginOnUIThread(() =>
            {
                SetProxyVisibility(_cacheService.Options.EnabledProxyId, update.State);

                switch (update.State)
                {
                    case ConnectionStateWaitingForNetwork waitingForNetwork:
                        ShowState(Strings.Resources.WaitingForNetwork);
                        break;
                    case ConnectionStateConnecting connecting:
                        ShowState(Strings.Resources.Connecting);
                        break;
                    case ConnectionStateConnectingToProxy connectingToProxy:
                        ShowState(Strings.Resources.ConnectingToProxy);
                        break;
                    case ConnectionStateUpdating updating:
                        ShowState(Strings.Resources.Updating);
                        break;
                    case ConnectionStateReady ready:
                        //ShowStatus(Strings.Resources.Connected);
                        HideStatus();
                        return;
                }
            });
        }

        public void Handle(UpdateOption update)
        {
            if (update.Name.Equals("expect_blocking") || update.Name.Equals("enabled_proxy_id"))
            {
                this.BeginOnUIThread(() => SetProxyVisibility(_cacheService.Options.EnabledProxyId, _cacheService.GetConnectionState()));
            }
        }

        private void SetProxyVisibility(long proxyId, ConnectionState connectionState)
        {
            _proxyMenuGlyph = connectionState is ConnectionStateReady && proxyId != 0 ? "\uE916" : "\uE915";
        }

        private void ShowState(string text)
        {
            State.IsIndeterminate = true;
            StateLabel.Text = text;

            var peer = FrameworkElementAutomationPeer.FromElement(StateLabel);
            peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }

        private void HideStatus()
        {
            State.IsIndeterminate = false;
            StateLabel.Text = Constants.AppDisplayName;
        }

        public void Handle(UpdateCallDialog update)
        {
            this.BeginOnUIThread(() =>
            {
                CallBanner.Visibility = update.IsOpen ? Visibility.Collapsed : Visibility.Visible;
            });
        }

        public void Handle(UpdateChatListLayout update)
        {
            this.BeginOnUIThread(() =>
            {
                ChatsList.UpdateViewState(MasterDetail.CurrentState);
                ArchivedChats?.UpdateViewState(new ChatListArchive(), false, MasterDetail.CurrentState == MasterDetailState.Compact, ((TLViewModelBase)ViewModel).Settings.UseThreeLinesLayout);
            });
        }

        public void Handle(UpdateChatFiltersLayout update)
        {
            this.BeginOnUIThread(() =>
            {
                ShowHideTopTabs(!ViewModel.Chats.Settings.IsLeftTabsEnabled && ViewModel.Filters.Count > 0);
                ShowHideLeftTabs(ViewModel.Chats.Settings.IsLeftTabsEnabled && ViewModel.Filters.Count > 0);
            });
        }

#endregion

        public void ShowChatsUndo(IList<Chat> chats, UndoType type, Action<IList<Chat>> undo, Action<IList<Chat>> action = null)
        {
            Undo.Show(chats, type, undo, action);
        }

        private bool _tabsTopCollapsed = true;
        private bool _tabsLeftCollapsed = true;

        private void ShowHideTopTabs(bool show)
        {
            if ((show && ChatTabs?.Visibility == Visibility.Visible) || (!show && (ChatTabs == null || ChatTabs.Visibility == Visibility.Collapsed || _tabsTopCollapsed)))
            {
                return;
            }

            if (show)
            {
                _tabsTopCollapsed = false;
            }

            if (Window.Current.Content is RootPage root && show)
            {
                root.SetTopPadding(new Thickness());
            }

            if (ChatTabs == null)
                FindName(nameof(ChatTabs));

            var element = VisualTreeHelper.GetChild(ChatsList, 0) as UIElement;
            if (element == null)
            {
                // Too early, no animation needed
                ChatsList.Margin = new Thickness();

                if (show)
                {
                    _tabsTopCollapsed = false;
                }
                else
                {
                    ChatTabs.Visibility = Visibility.Collapsed;
                }

                return;
            }

            ChatTabs.Visibility = Visibility.Visible;
            ChatsList.Margin = new Thickness(0, 0, 0, -40);

            var parent = ElementCompositionPreview.GetElementVisual(ChatsList);

            var visual = ElementCompositionPreview.GetElementVisual(element);
            var header = ElementCompositionPreview.GetElementVisual(ChatTabsView);

            parent.Clip = null;

            var batch = visual.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                header.Offset = new Vector3();
                visual.Offset = new Vector3();

                ChatsList.Margin = new Thickness();

                if (show)
                {
                    _tabsTopCollapsed = false;
                }
                else
                {
                    ChatTabs.Visibility = Visibility.Collapsed;
                }
            };

            var offset = visual.Compositor.CreateVector3KeyFrameAnimation();
            offset.InsertKeyFrame(show ? 0 : 1, new Vector3(0, -40, 0));
            offset.InsertKeyFrame(show ? 1 : 0, new Vector3());
            //offset.Duration = TimeSpan.FromMilliseconds(150);

            var opacity1 = visual.Compositor.CreateScalarKeyFrameAnimation();
            opacity1.InsertKeyFrame(show ? 0 : 1, 0);
            opacity1.InsertKeyFrame(show ? 1 : 0, 1);
            opacity1.Duration = TimeSpan.FromTicks(opacity1.Duration.Ticks / 2); // newer Framework / C# language spec is able to do that: opacity1.Duration /= 2; 

            var opacity2 = visual.Compositor.CreateScalarKeyFrameAnimation();
            opacity2.InsertKeyFrame(show ? 0 : 1, 1);
            opacity2.InsertKeyFrame(show ? 1 : 0, 0);
            opacity2.Duration = TimeSpan.FromTicks(opacity2.Duration.Ticks / 2); //opacity2.Duration /= 2;

            header.StartAnimation("Offset", offset);
            visual.StartAnimation("Offset", offset);

            batch.End();
        }

        private void ShowHideLeftTabs(bool show)
        {
            if ((show && ChatTabsLeft?.Visibility == Visibility.Visible) || (!show && (ChatTabsLeft == null || ChatTabsLeft.Visibility == Visibility.Collapsed || _tabsLeftCollapsed)))
            {
                UpdateLeftTabsScale(show);
                return;
            }

            if (show)
            {
                _tabsLeftCollapsed = false;
            }

            //if (Window.Current.Content is RootPage root)
            //{
            //    root.SetTopPadding(new Thickness(show ? 72 : 0, 0, 0, 0));
            //}

            if (ChatTabsLeft == null)
                FindName(nameof(ChatTabsLeft));

            UpdateLeftTabsScale(show);

            var element = VisualTreeHelper.GetChild(ChatsList, 0) as UIElement;
            if (element == null)
            {
                // Too early, no animation needed
                ChatsList.Margin = new Thickness();

                if (show)
                {
                    _tabsLeftCollapsed = false;
                }
                else
                {
                    ChatTabs.Visibility = Visibility.Collapsed;
                }

                return;
            }

            ChatTabsLeft.Visibility = Visibility.Visible;
            ChatsList.Margin = new Thickness(0, 0, 0, -40);

            var parent = ElementCompositionPreview.GetElementVisual(ChatsList);

            var visual = ElementCompositionPreview.GetElementVisual(element);
            var header = ElementCompositionPreview.GetElementVisual(ChatTabsView);

            parent.Clip = null;

            var batch = visual.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                header.Offset = new Vector3();
                visual.Offset = new Vector3();

                ChatsList.Margin = new Thickness();

                if (show)
                {
                    _tabsLeftCollapsed = false;
                }
                else
                {
                    ChatTabsLeft.Visibility = Visibility.Collapsed;
                }
            };

            var offset = visual.Compositor.CreateVector3KeyFrameAnimation();
            offset.InsertKeyFrame(show ? 0 : 1, new Vector3(0, -40, 0));
            offset.InsertKeyFrame(show ? 1 : 0, new Vector3());
            //offset.Duration = TimeSpan.FromMilliseconds(150);

            var opacity1 = visual.Compositor.CreateScalarKeyFrameAnimation();
            opacity1.InsertKeyFrame(show ? 0 : 1, 0);
            opacity1.InsertKeyFrame(show ? 1 : 0, 1);
            opacity1.Duration = TimeSpan.FromTicks(opacity1.Duration.Ticks / 2); // newer Framework / language is able to do that: opacity1.Duration /= 2; 

            var opacity2 = visual.Compositor.CreateScalarKeyFrameAnimation();
            opacity2.InsertKeyFrame(show ? 0 : 1, 1);
            opacity2.InsertKeyFrame(show ? 1 : 0, 0);
            opacity2.Duration = TimeSpan.FromTicks(opacity2.Duration.Ticks / 2); //opacity2.Duration /= 2;

            header.StartAnimation("Offset", offset);
            visual.StartAnimation("Offset", offset);

            batch.End();
        }

        private void UpdateLeftTabsScale(bool show)
        {
            if (ChatFiltersSide?.RenderTransform is ScaleTransform scaleTransform && (scaleTransform.ScaleX != SettingsService.Current.Appearance.TabsLeftLayoutScale || ChatTabsLeft.Width.Equals(double.NaN)))
            {
                scaleTransform.ScaleX = SettingsService.Current.Appearance.TabsLeftLayoutScale;
                scaleTransform.ScaleY = scaleTransform.ScaleX;
                ChatTabsLeft.Width = 72 * scaleTransform.ScaleX;
                ChatFiltersSide.Margin = new Thickness(0, 0, -72 + 72 * scaleTransform.ScaleX, 0);
            }

            if (Window.Current.Content is RootPage root)
            {
                root.SetTopPadding(new Thickness(show ? 72 * SettingsService.Current.Appearance.TabsLeftLayoutScale : 0, 0, 0, 0));
            }
        }

        public void OnBackRequesting(HandledRoutedEventArgs args)
        {
            /*if (SearchField.FocusState != FocusState.Unfocused && !string.IsNullOrEmpty(SearchField.Text))
            {
                SearchField.Text = string.Empty;
                args.Handled = true;
            }
            else*/
            if (SearchField.Visibility == Visibility.Visible)
            {
                Search_LostFocus(null, null);
                args.Handled = true;
            }
            else if (ViewModel.Chats.SelectionMode == ListViewSelectionMode.Multiple)
            {
                Manage_Click(null, null);
                args.Handled = true;
            }
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
        {
            if (_activeStoryPopup?.IsOpen == true || _activeStoryControlsPopup?.IsOpen == true)
            {
                CloseActiveStoryViewer();
                args.Handled = true;
                return;
            }

            OnBackRequesting(args);

            if (args.Handled)
            {
                return;
            }

            if (SelectedRootTab > 0)
            {
                SelectedRootTab = 0;
                args.Handled = true;
            }
            else if (FolderPanel.Visibility == Visibility.Visible)
            {
                SetFolder(new ChatListMain());
                args.Handled = true;
            }
            else if (ViewModel.Chats.Items.ChatList is ChatListFolder)
            {
                ViewModel.SelectedFilter = ChatFilterViewModel.Main;
                ConvertFilter(ChatFilterViewModel.Main);
                args.Handled = true;
            }
        }

        private ChatsPage GetChatListForChat(Chat chat)
        {
            if (chat.Positions.Any(x => x.List.ListEquals(ViewModel.Chats.Items.ChatList)))
            {
                return ChatsList;
            }
            else if (chat.Positions.Any(x => x.List.ListEquals(ViewModel.Folder?.Items.ChatList, false)))
            {
                return _folderListLoaded ? FolderList : null;
            }

            return null;
        }

        private bool ShowStoriesOnMainPage
        {
            get
            {
                var values = ApplicationData.Current.LocalSettings.Values;

                if (values.TryGetValue(ShowStoriesOnMainPageKey, out object stored) &&
                    stored is bool enabled)
                {
                    return enabled;
                }

                // First launch / no saved choice: stories are enabled by default.
                return true;
            }
            set
            {
                ApplicationData.Current.LocalSettings.Values[ShowStoriesOnMainPageKey] = value;
            }
        }

        private void ApplyMainStoriesPreference()
        {
            if (!ShowStoriesOnMainPage)
            {
                _storiesExpanded = false;

                if (StoriesStripHost != null)
                {
                    StoriesStripHost.Visibility = Visibility.Collapsed;
                }

                if (ChatTabsSearch != null)
                {
                    ChatTabsSearch.Margin = new Thickness(0);
                }

                return;
            }

            RefreshStoriesPeek();

            if (_storiesExpanded && StoriesStripHost != null)
            {
                StoriesStripHost.Visibility = Visibility.Visible;
            }

            if (ActiveStories.Count == 0
                && ViewModel?.ProtoService?.GetAuthorizationState() is AuthorizationStateReady)
            {
                ViewModel.ProtoService.Send(new LoadActiveStories(new StoryListMain()));
            }
        }

        private void InstallMainStoriesToggle()
        {
            if (!(MasterDetail?.NavigationService?.Frame?.Content is SettingsAppearancePage page))
            {
                return;
            }

            // Avoid duplicate insertion when the cached settings page is revisited.
            if (FindElementByName(page, "ShowMainStoriesToggle") != null)
            {
                return;
            }

            var scrollingHost = FindElementByName(page, "ScrollingHost") as ScrollViewer;
            var root = scrollingHost?.Content as StackPanel;

            if (root == null)
            {
                return;
            }

            var toggle = new ToggleSwitch
            {
                Name = "ShowMainStoriesToggle",
                IsOn = ShowStoriesOnMainPage,
                Header = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText434"),
                Style = Application.Current.Resources["CheckButtonStyle"] as Style
            };

            toggle.Toggled += MainStoriesToggle_Toggled;

            var section = new HeaderedControl
            {
                Header = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText230")
            };

            section.Items.Add(toggle);
            root.Children.Add(section);
        }

        private DependencyObject FindElementByName(DependencyObject root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root is FrameworkElement element && element.Name == name)
            {
                return root;
            }

            var count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                var found = FindElementByName(VisualTreeHelper.GetChild(root, i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private void MainStoriesToggle_Toggled(object sender, RoutedEventArgs e)
        {
            if (sender is ToggleSwitch toggle)
            {
                ShowStoriesOnMainPage = toggle.IsOn;
                ApplyMainStoriesPreference();
            }
        }

        private void SetGlobalGroupCallPanelVisibility(Visibility visibility)
        {
            if (visibility == Visibility.Visible)
            {
                EnsureGlobalGroupCallPanel();
            }

            if (GlobalGroupCallPanel == null)
            {
                return;
            }

            GlobalGroupCallPanel.Visibility = visibility;

            // The RootPage navigation pane toggle lives above MainPage in the visual tree.
            // When the global voice-chat surface is open it otherwise remains visible under
            // our collapse arrow, producing two overlapping buttons on the chat list.
            if (visibility == Visibility.Visible)
            {
                Root?.SetPaneToggleButtonVisibility(Visibility.Collapsed);
                UpdateGlobalGroupCallVideoSurfaces();
            }
            else
            {
                ReleaseGlobalGroupCallVideoSurfaces();
                UpdatePaneToggleButtonVisibility();
            }
        }

        public async void OpenGlobalGroupCallPanel(Chat chat, GroupCall groupCall = null)
        {
            var groupCallId = chat?.VideoChat?.GroupCallId ?? 0;
            if (groupCallId == 0)
            {
                return;
            }

            EnsureGlobalGroupCallPanel();

            _globalGroupCallPanelChatId = chat.Id;
            _globalGroupCallPanelCallId = groupCallId;
            _globalGroupCallPanelState = groupCall?.Id == groupCallId ? groupCall : null;

            RefreshGlobalGroupCallPanel();
            SetGlobalGroupCallPanelVisibility(Visibility.Visible);

            // When the user has not joined yet, VoIPService intentionally has no active
            // call state. Fetch the public GroupCall snapshot so the global surface can
            // still show title/count and a proper Join button.
            if (_voipService.ActiveGroupCallId == groupCallId)
            {
                return;
            }

            try
            {
                var response = await ViewModel.ProtoService.SendAsync(new GetGroupCall(groupCallId));
                if (_globalGroupCallPanelCallId != groupCallId ||
                    _globalGroupCallPanelChatId != chat.Id)
                {
                    return;
                }

                if (response is GroupCall fetched)
                {
                    _globalGroupCallPanelState = fetched;
                    RefreshGlobalGroupCallPanel();
                }
            }
            catch
            {
                // The preview surface is supplementary. A failed refresh must not affect
                // the already-working group-call audio path.
            }
        }

        private void OnGroupCallStateChanged(object sender, EventArgs e)
        {
            this.BeginOnUIThread(() =>
            {
                UpdateGlobalGroupCallBar();

                if (GlobalGroupCallPanel != null &&
                    GlobalGroupCallPanel.Visibility == Visibility.Visible)
                {
                    RefreshGlobalGroupCallPanel();
                }
            });
        }

        internal void UpdateGlobalGroupCallBar()
        {
            var groupCallId = _voipService.ActiveGroupCallId;
            var chatId = _voipService.ActiveGroupChatId;

            if (groupCallId == 0 || chatId == 0)
            {
                if (GlobalGroupCallBar != null)
                    GlobalGroupCallBar.Visibility = Visibility.Collapsed;

                // Do not collapse the full global surface here: it is also used as
                // the pre-join preview. JoinGroupCallAsync briefly has no active native
                // controller while connecting, and collapsing here caused the UI to
                // disappear exactly when the user pressed "Войти".
                return;
            }

            // The persistent bar is only needed during a group call. Loading it
            // here avoids creating its controls and bindings on every cold start.
            if (GlobalGroupCallBar == null)
                FindName(nameof(GlobalGroupCallBar));
            if (GlobalGroupCallBar == null) return;

            var chat = ViewModel?.ProtoService?.GetChat(chatId);

            GlobalGroupCallTitle.Text =
                !string.IsNullOrWhiteSpace(chat?.Title)
                    ? chat.Title
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415");

            var groupCall = _voipService.ActiveGroupCall;
            var count = groupCall?.ParticipantCount ?? _voipService.ActiveGroupParticipants.Count;
            var countText = count > 0 ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText416") + count : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415");

            GlobalGroupCallSubtitle.Text = countText +
                (_voipService.IsGroupCallMuted
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText435")
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText436"));

            GlobalGroupCallMicIcon.Foreground = new SolidColorBrush(_voipService.IsGroupCallMuted
                ? Color.FromArgb(255, 227, 77, 85)
                : Color.FromArgb(255, 22, 139, 210));
            GlobalGroupCallMicSlash.Visibility = _voipService.IsGroupCallMuted
                ? Visibility.Visible : Visibility.Collapsed;

            var groupCallMuteLabel = _voipService.IsGroupCallMuted
                ? Strings.Resources.ChatsUnmute
                : Strings.Resources.ChatsMute;
            AutomationProperties.SetName(GlobalGroupCallMute, groupCallMuteLabel);
            ToolTipService.SetToolTip(GlobalGroupCallMute, groupCallMuteLabel);

            // The chat already has a banner with join, microphone and leave
            // controls. Keep the global entry available everywhere else.
            var chatPage = MasterDetail.NavigationService?.Frame?.Content as ChatPage;
            GlobalGroupCallBar.Visibility = chatPage?.View?.IsGroupCallBannerVisible(groupCallId) == true
                ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void GlobalGroupCallMute_Click(object sender, RoutedEventArgs e)
        {
            if (_voipService.ActiveGroupCallId == 0)
            {
                UpdateGlobalGroupCallBar();
                return;
            }

            GlobalGroupCallMute.IsEnabled = false;
            await _voipService.SetGroupCallMutedAsync(!_voipService.IsGroupCallMuted);
            GlobalGroupCallMute.IsEnabled = true;

            UpdateGlobalGroupCallBar();
        }

        private void GlobalGroupCallOpen_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (_voipService.ActiveGroupCallId == 0)
            {
                UpdateGlobalGroupCallBar();
                return;
            }

            EnsureGlobalGroupCallPanel();
            RefreshGlobalGroupCallPanel();
            SetGlobalGroupCallPanelVisibility(Visibility.Visible);
        }

        private void TryOpenPendingGroupCallPanel()
        {
            _openGroupCallAfterNavigation = false;
        }

        private static string GetGlobalGroupCallParticipantKey(MessageSender sender)
        {
            if (sender is MessageSenderUser user)
            {
                return "u:" + user.UserId;
            }

            if (sender is MessageSenderChat chat)
            {
                return "c:" + chat.ChatId;
            }

            return sender?.ToString() ?? string.Empty;
        }

        private string GetGlobalGroupCallParticipantName(GroupCallParticipant participant)
        {
            if (participant == null)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText241");
            }

            if (participant.IsCurrentUser)
            {
                return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText437");
            }

            if (participant.ParticipantId is MessageSenderUser userSender)
            {
                var user = ViewModel.ProtoService.GetUser(userSender.UserId);
                if (user != null)
                {
                    return user.GetFullName();
                }
            }
            else if (participant.ParticipantId is MessageSenderChat chatSender)
            {
                var chat = ViewModel.ProtoService.GetChat(chatSender.ChatId);
                if (chat != null)
                {
                    return chat.Title;
                }
            }

            return Amugram.Services.LocaleService.Current.GetString("Additional.BackportText241");
        }

        private bool IsGlobalGroupCallParticipantSpeaking(GroupCallParticipant participant)
        {
            var speaker = _voipService.ActiveGroupSpeaker;
            if (participant == null || speaker == null)
            {
                return false;
            }

            return GetGlobalGroupCallParticipantKey(participant.ParticipantId) ==
                GetGlobalGroupCallParticipantKey(speaker.ParticipantId);
        }

        private FrameworkElement CreateGlobalGroupCallParticipantRow(GroupCallParticipant participant)
        {
            var isSpeaking = participant != null &&
                (participant.IsSpeaking || IsGlobalGroupCallParticipantSpeaking(participant));
            var muted = participant.IsMutedForAllUsers || participant.IsMutedForCurrentUser;

            var root = new Border
            {
                Margin = new Thickness(4, 2, 4, 2),
                Padding = new Thickness(10, 7, 10, 7),
                CornerRadius = new CornerRadius(10),
                Background = isSpeaking
                    ? new SolidColorBrush(Color.FromArgb(0x22, 0x33, 0xC6, 0x59))
                    : new SolidColorBrush(Colors.Transparent)
            };

            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var photo = new ProfilePicture
            {
                Width = 42,
                Height = 42,
                Margin = new Thickness(0, 0, 12, 0),
                IsEnabled = false,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (participant.ParticipantId is MessageSenderUser userSender)
            {
                var user = ViewModel.ProtoService.GetUser(userSender.UserId);
                if (user != null)
                {
                    photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 42)
                        ?? PlaceholderHelper.GetUser(user, 42);
                    _ = LoadGlobalGroupCallAvatarAsync(photo, user);
                }
            }
            else if (participant.ParticipantId is MessageSenderChat chatSender)
            {
                var chat = ViewModel.ProtoService.GetChat(chatSender.ChatId);
                if (chat != null)
                {
                    photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 42);
                }
            }

            Grid.SetColumn(photo, 0);
            row.Children.Add(photo);

            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(new TextBlock
            {
                Text = GetGlobalGroupCallParticipantName(participant),
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 15,
                FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap
            });

            text.Children.Add(new TextBlock
            {
                Text = isSpeaking
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText438")
                    : muted
                        ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText439")
                        : participant.IsCurrentUser
                            ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText440")
                            : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText441"),
                Foreground = isSpeaking
                    ? new SolidColorBrush(Color.FromArgb(0xFF, 0x33, 0xC6, 0x59))
                    : new SolidColorBrush(Color.FromArgb(0x99, 0xFF, 0xFF, 0xFF)),
                FontSize = 12,
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap
            });

            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            var mic = new TextBlock
            {
                Text = muted ? "\uE74F" : "\uE720",
                FontFamily = new FontFamily("Segoe MDL2 Assets"),
                FontSize = 18,
                Foreground = isSpeaking
                    ? new SolidColorBrush(Color.FromArgb(0xFF, 0x33, 0xC6, 0x59))
                    : new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xFF, 0xFF)),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 2, 0)
            };

            Grid.SetColumn(mic, 2);
            row.Children.Add(mic);

            root.Child = row;
            return root;
        }

        private async Task LoadGlobalGroupCallAvatarAsync(ProfilePicture picture, User user)
        {
            try
            {
                var file = user?.ProfilePhoto?.Small;
                if (picture == null || file == null)
                {
                    return;
                }

                if (!file.Local.IsDownloadingCompleted && file.Local.CanBeDownloaded)
                {
                    var downloaded = await ViewModel.ProtoService.SendAsync(
                        new DownloadFile(file.Id, 16, 0, 0, true)) as File;

                    if (downloaded != null)
                    {
                        file = downloaded;
                    }
                }

                if (!file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path))
                {
                    return;
                }

                var path = file.Local.Path;
                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                {
                    try
                    {
                        picture.Source = new BitmapImage(UriEx.GetLocal(path))
                        {
                            DecodePixelWidth = 42,
                            DecodePixelHeight = 42,
                            DecodePixelType = DecodePixelType.Logical
                        };
                    }
                    catch
                    {
                        picture.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 42)
                            ?? PlaceholderHelper.GetUser(user, 42);
                    }
                });
            }
            catch
            {
            }
        }

        private VoipVideoOutputSink CreateGlobalGroupCallVideoSink(
            FrameworkElement host,
            bool mirrored,
            bool uniformToFill)
        {
            if (host == null)
            {
                return null;
            }

            var hostVisual = ElementCompositionPreview.GetElementVisual(host);
            var compositor = hostVisual.Compositor;
            var videoVisual = compositor.CreateSpriteVisual();
            videoVisual.RelativeSizeAdjustment = Vector2.One;
            ElementCompositionPreview.SetElementChildVisual(host, videoVisual);

            return new VoipVideoOutputSink(
                compositor,
                videoVisual,
                mirrored,
                uniformToFill);
        }

        private GroupCallParticipant FindGlobalGroupCallRemoteVideoParticipant()
        {
            var speaker = _voipService.ActiveGroupSpeaker;
            if (speaker != null && !speaker.IsCurrentUser &&
                speaker.VideoInfo != null &&
                !string.IsNullOrEmpty(speaker.VideoInfo.EndpointId))
            {
                return speaker;
            }

            return _voipService.ActiveGroupParticipants
                .FirstOrDefault(x =>
                    x != null &&
                    !x.IsCurrentUser &&
                    x.VideoInfo != null &&
                    !string.IsNullOrEmpty(x.VideoInfo.EndpointId));
        }

        private void ConfigureGlobalGroupCallLocalPreviewLayout(bool hasRemote)
        {
            if (GlobalGroupCallLocalVideoContainer == null)
            {
                return;
            }

            if (hasRemote)
            {
                GlobalGroupCallLocalVideoContainer.Width = 112;
                GlobalGroupCallLocalVideoContainer.Height = 150;
                GlobalGroupCallLocalVideoContainer.HorizontalAlignment = HorizontalAlignment.Right;
                GlobalGroupCallLocalVideoContainer.VerticalAlignment = VerticalAlignment.Bottom;
                GlobalGroupCallLocalVideoContainer.Margin = new Thickness(0, 0, 8, 8);
            }
            else
            {
                GlobalGroupCallLocalVideoContainer.Width = double.NaN;
                GlobalGroupCallLocalVideoContainer.Height = double.NaN;
                GlobalGroupCallLocalVideoContainer.HorizontalAlignment = HorizontalAlignment.Stretch;
                GlobalGroupCallLocalVideoContainer.VerticalAlignment = VerticalAlignment.Stretch;
                GlobalGroupCallLocalVideoContainer.Margin = new Thickness(0);
            }
        }

        private void UpdateGlobalGroupCallVideoSurfaces()
        {
            if (GlobalGroupCallVideoStage == null ||
                GlobalGroupCallPanel == null ||
                GlobalGroupCallPanel.Visibility != Visibility.Visible ||
                _voipService.ActiveGroupCallId == 0)
            {
                return;
            }

            var localVideo = _voipService.IsGroupCallVideoEnabled;
            var remoteParticipant = FindGlobalGroupCallRemoteVideoParticipant();
            var remoteEndpoint = remoteParticipant?.VideoInfo?.EndpointId;
            var hasRemote = !string.IsNullOrEmpty(remoteEndpoint);

            if (localVideo)
            {
                if (_globalGroupCallLocalVideoSink == null)
                {
                    try
                    {
                        _globalGroupCallLocalVideoSink = CreateGlobalGroupCallVideoSink(
                            GlobalGroupCallLocalVideoHost,
                            _voipService.IsGroupCallUsingFrontCamera,
                            false);
                        _voipService.SetGroupCallLocalVideoOutput(
                            _globalGroupCallLocalVideoSink);
                    }
                    catch
                    {
                        _globalGroupCallLocalVideoSink = null;
                    }
                }
                else
                {
                    _globalGroupCallLocalVideoSink.IsMirrored =
                        _voipService.IsGroupCallUsingFrontCamera;
                }

                GlobalGroupCallLocalVideoContainer.Visibility =
                    _globalGroupCallLocalVideoSink != null
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            }
            else
            {
                if (_globalGroupCallLocalVideoSink != null)
                {
                    _voipService.SetGroupCallLocalVideoOutput(null);
                    try
                    {
                        _globalGroupCallLocalVideoSink.Stop();
                    }
                    catch
                    {
                    }
                    _globalGroupCallLocalVideoSink = null;
                    ElementCompositionPreview.SetElementChildVisual(
                        GlobalGroupCallLocalVideoHost, null);
                }

                GlobalGroupCallLocalVideoContainer.Visibility = Visibility.Collapsed;
            }

            if (hasRemote)
            {
                if (_globalGroupCallRemoteVideoSink == null ||
                    !string.Equals(
                        _globalGroupCallRemoteVideoEndpointId,
                        remoteEndpoint,
                        StringComparison.Ordinal))
                {
                    if (_globalGroupCallRemoteVideoSink != null)
                    {
                        try
                        {
                            _globalGroupCallRemoteVideoSink.Stop();
                        }
                        catch
                        {
                        }
                        _globalGroupCallRemoteVideoSink = null;
                        ElementCompositionPreview.SetElementChildVisual(
                            GlobalGroupCallRemoteVideoHost, null);
                    }

                    _voipService.ClearGroupCallRemoteVideoOutput();

                    try
                    {
                        var sink = CreateGlobalGroupCallVideoSink(
                            GlobalGroupCallRemoteVideoHost,
                            false,
                            false);
                        if (_voipService.SetGroupCallRemoteVideoOutput(
                            remoteParticipant, sink))
                        {
                            _globalGroupCallRemoteVideoSink = sink;
                            _globalGroupCallRemoteVideoEndpointId = remoteEndpoint;
                        }
                        else
                        {
                            sink?.Stop();
                            ElementCompositionPreview.SetElementChildVisual(
                                GlobalGroupCallRemoteVideoHost, null);
                        }
                    }
                    catch
                    {
                        _globalGroupCallRemoteVideoSink = null;
                        _globalGroupCallRemoteVideoEndpointId = null;
                    }
                }

                GlobalGroupCallRemoteVideoHost.Visibility =
                    _globalGroupCallRemoteVideoSink != null
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                GlobalGroupCallRemoteVideoLabel.Text =
                    GetGlobalGroupCallParticipantName(remoteParticipant);
                GlobalGroupCallRemoteVideoLabelContainer.Visibility =
                    _globalGroupCallRemoteVideoSink != null
                        ? Visibility.Visible
                        : Visibility.Collapsed;
            }
            else
            {
                if (_globalGroupCallRemoteVideoSink != null)
                {
                    _voipService.ClearGroupCallRemoteVideoOutput();
                    try
                    {
                        _globalGroupCallRemoteVideoSink.Stop();
                    }
                    catch
                    {
                    }
                    _globalGroupCallRemoteVideoSink = null;
                    _globalGroupCallRemoteVideoEndpointId = null;
                    ElementCompositionPreview.SetElementChildVisual(
                        GlobalGroupCallRemoteVideoHost, null);
                }

                GlobalGroupCallRemoteVideoHost.Visibility = Visibility.Collapsed;
                GlobalGroupCallRemoteVideoLabelContainer.Visibility = Visibility.Collapsed;
            }

            ConfigureGlobalGroupCallLocalPreviewLayout(hasRemote);
            GlobalGroupCallVideoStage.Visibility =
                localVideo || _globalGroupCallRemoteVideoSink != null
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        private void ReleaseGlobalGroupCallVideoSurfaces()
        {
            _globalGroupCallFocusSequence++;

            try
            {
                _voipService.SetGroupCallLocalVideoOutput(null);
                _voipService.ClearGroupCallRemoteVideoOutput();
            }
            catch
            {
            }

            if (_globalGroupCallLocalVideoSink != null)
            {
                try
                {
                    _globalGroupCallLocalVideoSink.Stop();
                }
                catch
                {
                }
                _globalGroupCallLocalVideoSink = null;
            }

            if (_globalGroupCallRemoteVideoSink != null)
            {
                try
                {
                    _globalGroupCallRemoteVideoSink.Stop();
                }
                catch
                {
                }
                _globalGroupCallRemoteVideoSink = null;
            }

            _globalGroupCallRemoteVideoEndpointId = null;

            if (GlobalGroupCallLocalVideoHost != null)
            {
                ElementCompositionPreview.SetElementChildVisual(
                    GlobalGroupCallLocalVideoHost, null);
                GlobalGroupCallLocalVideoContainer.Visibility = Visibility.Collapsed;
            }
            if (GlobalGroupCallRemoteVideoHost != null)
            {
                ElementCompositionPreview.SetElementChildVisual(
                    GlobalGroupCallRemoteVideoHost, null);
                GlobalGroupCallRemoteVideoHost.Visibility = Visibility.Collapsed;
            }
            if (GlobalGroupCallRemoteVideoLabelContainer != null)
            {
                GlobalGroupCallRemoteVideoLabelContainer.Visibility = Visibility.Collapsed;
            }
            if (GlobalGroupCallFocusIndicator != null)
            {
                GlobalGroupCallFocusIndicator.Visibility = Visibility.Collapsed;
            }
            if (GlobalGroupCallVideoStage != null)
            {
                GlobalGroupCallVideoStage.Visibility = Visibility.Collapsed;
            }
        }

        private async void GlobalGroupCallLocalVideoHost_Tapped(
            object sender,
            TappedRoutedEventArgs e)
        {
            if (!_voipService.IsGroupCallVideoEnabled ||
                GlobalGroupCallLocalVideoHost == null ||
                GlobalGroupCallLocalVideoContainer.ActualWidth <= 0 ||
                GlobalGroupCallLocalVideoContainer.ActualHeight <= 0)
            {
                return;
            }

            var point = e.GetPosition(GlobalGroupCallLocalVideoContainer);
            var normalizedX = point.X / GlobalGroupCallLocalVideoContainer.ActualWidth;
            var normalizedY = point.Y / GlobalGroupCallLocalVideoContainer.ActualHeight;

            if (!_voipService.FocusGroupCallCamera(normalizedX, normalizedY))
            {
                return;
            }

            e.Handled = true;

            var sequence = ++_globalGroupCallFocusSequence;
            const double size = 46;
            Canvas.SetLeft(
                GlobalGroupCallFocusIndicator,
                Math.Max(0, Math.Min(
                    GlobalGroupCallLocalVideoContainer.ActualWidth - size,
                    point.X - size / 2)));
            Canvas.SetTop(
                GlobalGroupCallFocusIndicator,
                Math.Max(0, Math.Min(
                    GlobalGroupCallLocalVideoContainer.ActualHeight - size,
                    point.Y - size / 2)));
            GlobalGroupCallFocusIndicator.Visibility = Visibility.Visible;

            await Task.Delay(800);
            if (sequence == _globalGroupCallFocusSequence &&
                GlobalGroupCallFocusIndicator != null)
            {
                GlobalGroupCallFocusIndicator.Visibility = Visibility.Collapsed;
            }
        }

        private void RefreshGlobalGroupCallPanel()
        {
            if (GlobalGroupCallPanel == null)
            {
                return;
            }

            var activeId = _voipService.ActiveGroupCallId;
            var joined = activeId != 0 &&
                (_globalGroupCallPanelCallId == 0 || activeId == _globalGroupCallPanelCallId);

            var groupCallId = joined ? activeId : _globalGroupCallPanelCallId;
            var chatId = joined ? _voipService.ActiveGroupChatId : _globalGroupCallPanelChatId;

            if (groupCallId == 0 || chatId == 0)
            {
                SetGlobalGroupCallPanelVisibility(Visibility.Collapsed);
                return;
            }

            if (joined)
            {
                _globalGroupCallPanelCallId = activeId;
                _globalGroupCallPanelChatId = _voipService.ActiveGroupChatId;
                if (_voipService.ActiveGroupCall != null)
                {
                    _globalGroupCallPanelState = _voipService.ActiveGroupCall;
                }
            }

            var chat = ViewModel.ProtoService.GetChat(chatId);
            var groupCall = joined ? _voipService.ActiveGroupCall : _globalGroupCallPanelState;
            var participants = joined
                ? _voipService.ActiveGroupParticipants
                : new List<GroupCallParticipant>();
            var speaker = joined ? _voipService.ActiveGroupSpeaker : null;

            GlobalGroupCallPanelTitle.Text =
                !string.IsNullOrWhiteSpace(groupCall?.Title)
                    ? groupCall.Title
                    : !string.IsNullOrWhiteSpace(chat?.Title)
                        ? chat.Title
                        : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415");

            var count = groupCall?.ParticipantCount ?? participants.Count;
            var countText = count > 0
                ? count + (count == 1 ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText442") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText443"))
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText444");

            GlobalGroupCallPanelSubtitle.Text = joined
                ? countText + (_voipService.IsGroupCallMuted
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText435")
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText436"))
                : countText + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText445");

            GlobalGroupCallPanelMute.Glyph = joined
                ? (_voipService.IsGroupCallMuted ? "\uE720" : "\uE74F")
                : "\uE720";
            GlobalGroupCallPanelMuteLabel.Text = joined
                ? (_voipService.IsGroupCallMuted ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText446") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText447"))
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText448");
            GlobalGroupCallPanelMute.Background = new SolidColorBrush(
                joined && !_voipService.IsGroupCallMuted
                    ? Color.FromArgb(0xFF, 0x33, 0xC6, 0x59)
                    : Color.FromArgb(0xFF, 0x33, 0x90, 0xEC));

            // Camera and Leave exist only after the Lumia has really joined.
            // Pre-join keeps one large Join button across the entire footer.
            GlobalGroupCallPanelVideoContainer.Visibility = joined
                ? Visibility.Visible
                : Visibility.Collapsed;
            GlobalGroupCallPanelLeaveContainer.Visibility = joined
                ? Visibility.Visible
                : Visibility.Collapsed;
            Grid.SetColumn(GlobalGroupCallPanelPrimaryContainer, joined ? 1 : 0);
            Grid.SetColumnSpan(GlobalGroupCallPanelPrimaryContainer, joined ? 1 : 3);
            Grid.SetColumn(GlobalGroupCallPanelVideoContainer, 0);
            Grid.SetColumn(GlobalGroupCallPanelLeaveContainer, 2);
            Grid.SetColumnSpan(GlobalGroupCallPanelLeaveContainer, 1);

            if (joined)
            {
                var videoEnabled = _voipService.IsGroupCallVideoEnabled;
                GlobalGroupCallPanelVideo.Glyph = "\uE722";
                GlobalGroupCallPanelVideoLabel.Text = videoEnabled
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText449")
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText159");
                GlobalGroupCallPanelVideo.Background = new SolidColorBrush(
                    videoEnabled
                        ? Color.FromArgb(0xFF, 0x33, 0xC6, 0x59)
                        : Color.FromArgb(0xFF, 0x33, 0x90, 0xEC));

                var canSwitchCamera = videoEnabled && _voipService.CanSwitchGroupCallCamera;
                GlobalGroupCallPanelCameraSwitch.Visibility = canSwitchCamera
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            }
            else
            {
                GlobalGroupCallPanelCameraSwitch.Visibility = Visibility.Collapsed;
            }

            GlobalGroupCallNowSpeaking.Text = joined
                ? (speaker != null
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText450") + GetGlobalGroupCallParticipantName(speaker)
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText451"))
                : (count > 0
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText452")
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText453"));

            GlobalGroupCallParticipants.Items.Clear();
            if (joined)
            {
                foreach (var participant in participants)
                {
                    GlobalGroupCallParticipants.Items.Add(
                        CreateGlobalGroupCallParticipantRow(participant));
                }
            }

            GlobalGroupCallParticipantsEmptyText.Text = joined
                ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText454")
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText452");
            GlobalGroupCallParticipantsEmpty.Visibility = !joined || participants.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;

            UpdateGlobalGroupCallVideoSurfaces();
        }

        private void GlobalGroupCallPanelCollapse_Click(object sender, RoutedEventArgs e)
        {
            SetGlobalGroupCallPanelVisibility(Visibility.Collapsed);
        }

        private void GlobalGroupCallPanelAudio_Click(object sender, RoutedEventArgs e)
        {
            _voipService?.ShowCallAudioOutputMenu(sender as FrameworkElement);
        }

        private async void GlobalGroupCallPanelMute_Click(object sender, RoutedEventArgs e)
        {
            var panelCallId = _globalGroupCallPanelCallId;
            if (panelCallId == 0)
            {
                return;
            }

            GlobalGroupCallPanelMute.IsEnabled = false;

            if (_voipService.ActiveGroupCallId == panelCallId)
            {
                await _voipService.SetGroupCallMutedAsync(!_voipService.IsGroupCallMuted);
            }
            else
            {
                var chat = ViewModel.ProtoService.GetChat(_globalGroupCallPanelChatId);
                if (chat != null && chat.VideoChat != null &&
                    chat.VideoChat.GroupCallId == panelCallId)
                {
                    GlobalGroupCallPanelSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText410");
                    GlobalGroupCallPanelMuteLabel.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText455");
                    await _voipService.JoinGroupCallAsync(chat);
                }
            }

            GlobalGroupCallPanelMute.IsEnabled = true;
            RefreshGlobalGroupCallPanel();
            UpdateGlobalGroupCallBar();
        }

        private async void GlobalGroupCallPanelVideo_Click(object sender, RoutedEventArgs e)
        {
            if (_voipService.ActiveGroupCallId == 0)
            {
                return;
            }

            GlobalGroupCallPanelVideo.IsEnabled = false;
            try
            {
                await _voipService.SetGroupCallVideoEnabledAsync(
                    !_voipService.IsGroupCallVideoEnabled);
            }
            finally
            {
                GlobalGroupCallPanelVideo.IsEnabled = true;
                RefreshGlobalGroupCallPanel();
                UpdateGlobalGroupCallBar();
            }
        }

        private async void GlobalGroupCallPanelCameraSwitch_Click(object sender, RoutedEventArgs e)
        {
            if (_voipService.ActiveGroupCallId == 0 || !_voipService.IsGroupCallVideoEnabled)
            {
                return;
            }

            GlobalGroupCallPanelCameraSwitch.IsEnabled = false;
            try
            {
                await _voipService.SwitchGroupCallCameraAsync();
            }
            finally
            {
                GlobalGroupCallPanelCameraSwitch.IsEnabled = true;
                RefreshGlobalGroupCallPanel();
            }
        }

        private bool _groupCallLeavePromptOpen;

        private async void GlobalGroupCallPanelLeave_Click(object sender, RoutedEventArgs e)
        {
            var callId = _voipService.ActiveGroupCallId;
            if (callId == 0 || _groupCallLeavePromptOpen) return;
            _groupCallLeavePromptOpen = true;
            try
            {
                var canManage = _voipService.ActiveGroupCall?.CanBeManaged == true;
                if (!canManage)
                {
                    _voipService.LeaveGroupCall();
                    SetGlobalGroupCallPanelVisibility(Visibility.Collapsed);
                    UpdateGlobalGroupCallBar();
                    return;
                }
                // Use the app's queued dialog on Mobile. ContentDialogResult is
                // stable across the WinRT boundary and dismissal means cancel.
                var choice = await MessagePopup.ShowAsync(
                    Amugram.Services.LocaleService.Current.GetString("Additional.EndGroupCallConfirm"),
                    Strings.Resources.AppName,
                    Amugram.Services.LocaleService.Current.GetString("Additional.LeaveGroupCallTitle"),
                    Amugram.Services.LocaleService.Current.GetString("Additional.EndGroupCallTitle"));
                if (_voipService.ActiveGroupCallId != callId) return;
                if (choice == ContentDialogResult.Secondary && canManage)
                {
                    if (_voipService.ActiveGroupCall?.CanBeManaged != true) return;
                    var response = await ViewModel.ProtoService.SendAsync(new EndGroupCall(callId));
                    if (_voipService.ActiveGroupCallId != callId) return;
                    if (response is Error)
                    {
                        await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.EndGroupCallFailed"), Strings.Resources.AppName, Strings.Resources.OK);
                        return;
                    }
                }
                else if (choice != ContentDialogResult.Primary) return;

                _voipService.LeaveGroupCall();
                SetGlobalGroupCallPanelVisibility(Visibility.Collapsed);
                UpdateGlobalGroupCallBar();
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Failure(ex, "Leave group call");
            }
            finally { _groupCallLeavePromptOpen = false; }
        }

        private void HomeChatsList_StartupFirstChatRowPopulating(object sender, EventArgs args)
        {
            if (!_startupFirstChatContainerLogged)
            {
                _startupFirstChatContainerLogged = true;
                var list = sender as ChatsListView;
                StartupDiagnostics.Trace("Main.chatlist.firstContainer.phase0 count="
                    + (list?.Items?.Count ?? 0));
            }

            if (!_startupChatsGateActive || _startupChatsRenderPending)
            {
                return;
            }

            // ContainerContentChanging phase 0 fills the first row. Waiting
            // for Rendering ensures we only lift the viewport cap after that
            // populated row has had a chance to reach the compositor.
            _startupChatsRenderPending = true;
            StartupDiagnostics.Stage("Main.chatlist.firstRowGate.renderPending");
            Windows.UI.Xaml.Media.CompositionTarget.Rendering += StartupChats_FirstRowRendering;
        }

        private void StartupChats_FirstRowRendering(object sender, object args)
        {
            if (!_startupChatsGateActive || _unloaded)
            {
                Windows.UI.Xaml.Media.CompositionTarget.Rendering -= StartupChats_FirstRowRendering;
                return;
            }

            // Rendering fires before a frame is submitted. Keep the cap through
            // the next callback so the populated row can reach the compositor,
            // then release it without waiting for a coarse dispatcher timer.
            if (++_startupChatsRenderingPasses < 2) return;

            Windows.UI.Xaml.Media.CompositionTarget.Rendering -= StartupChats_FirstRowRendering;
            ReleaseStartupChatsGate();
        }

        private void ReleaseStartupChatsGate(bool attachStories = true)
        {
            if (!_startupChatsGateActive) return;

            _startupChatsGateActive = false;
            NotifyPropertyChanged(nameof(StartupChatsMaxHeight));
            StopStartupChatsFallbackTimer();
            Windows.UI.Xaml.Media.CompositionTarget.Rendering -= StartupChats_FirstRowRendering;

            if (HomeChatsList != null)
            {
                HomeChatsList.MaxHeight = _startupChatsOriginalMaxHeight;
            }
            StartupDiagnostics.Stage("Main.chatlist.firstRowGate.released");

            if (attachStories)
                ViewModel?.Chats?.Items?.ReleaseStartupInitialLoad();

            // Archive preview cells are deliberately deferred until the first
            // populated chat row has reached the compositor.
            if (_archivePreviewUpdateRequested && _archivePreviewStartupReady)
                RequestArchivePreviewUpdate();

            // Stories subscribe to chat-list scrolling and install several routed
            // pointer handlers. Attach them after the first row is on screen so
            // their setup cannot compete with the initial chat-list layout.
            if (attachStories && ShowStoriesOnMainPage &&
                ViewModel?.ProtoService?.GetAuthorizationState() is AuthorizationStateReady)
            {
                AttachStoriesToChatScrollViewer();
            }
        }

        private void StartStartupChatsFallbackTimer()
        {
            if (!_startupChatsGateActive) return;
            if (_startupChatsFallbackTimer == null)
            {
                _startupChatsFallbackTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                _startupChatsFallbackTimer.Tick += StartupChats_FallbackTimerTick;
            }
            _startupChatsFallbackTimer.Stop();
            _startupChatsFallbackTimer.Start();
        }

        private void StopStartupChatsFallbackTimer()
        {
            _startupChatsFallbackTimer?.Stop();
        }

        private void StartupChats_FallbackTimerTick(object sender, object args)
        {
            StopStartupChatsFallbackTimer();
            // A genuinely empty list or a failed LoadChats request never raises
            // phase 0. Do not leave the viewport constrained or Story gestures
            // detached forever; the first-row path still wins on normal startup.
            if (_startupChatsGateActive && !_unloaded)
            {
                StartupDiagnostics.Stage("Main.chatlist.firstRowGate.fallback");
                ReleaseStartupChatsGate();
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            StartupDiagnostics.Stage(_unloaded ? "Main.loaded.begin:reentry" : "Main.loaded.begin:cold");
            var wasUnloaded = _unloaded;
            _unloaded = false;
            if (wasUnloaded)
            {
                // Cached MainPage re-entry does not pass through the cold-start
                // overlay callback, so its Loaded path is the visibility gate.
                _archivePreviewStartupReady = true;
                ViewModel?.Chats?.Items?.ReleaseStartupInitialLoad();
            }
            UpdateMiniAppChatLists(MasterDetail?.NavigationService?.CurrentPageType);
            StartupDiagnostics.Stage("Main.loaded.folderSelection.begin");
            // Folder/list sources are attached during navigation, before the
            // first measure pass. Refresh here only if filters changed while
            // this page was being prewarmed behind the startup overlay.
            RebuildFolderPager();
            StartupDiagnostics.Stage("Main.loaded.folderSelection.done");
            DisableRootPivotSwipe();
            StartupDiagnostics.Stage("Main.loaded");
            StartStartupChatsFallbackTimer();


            _voipService.GroupCallStateChanged -= OnGroupCallStateChanged;
            _voipService.GroupCallStateChanged += OnGroupCallStateChanged;
            UpdateGlobalGroupCallBar();

            ViewModel.Aggregator.Subscribe(this);

            // Ask TDLib to populate the main active-stories list only when the
            // home-screen stories feature is enabled. Forwarded stories are not
            // affected by this local preference.
            if (ShowStoriesOnMainPage && !_startupChatsGateActive)
            {
                AttachStoriesToChatScrollViewer();
            }

            InitializeAuthorizedStartupWork();

            Window.Current.CoreWindow.CharacterReceived += OnCharacterReceived;
            WindowContext.GetForCurrentView().AcceleratorKeyActivated += OnAcceleratorKeyActivated;

            OnStateChanged(null, null);

            var update = new UpdateConnectionState(ViewModel.CacheService.GetConnectionState());
            if (update.State != null)
            {
                Handle(update);
                ViewModel.Aggregator.Publish(update);
            }

            if (wasUnloaded)
            {
                ChatsList.ItemsSource = null;

                Bindings.StopTracking();
                Bindings.Update();

                // W10M can leave the nested compiled binding detached after the
                // cached MainPage is loaded again. Keep the legacy lifecycle intact,
                // but explicitly reconnect the already-populated chat collection.
                StartupDiagnostics.Stage("Main.loaded.reconnectAfterUnload.begin");
                ReconnectChatList();
                StartupDiagnostics.Stage("Main.loaded.reconnectAfterUnload.done");
            }

            RequestArchivePreviewUpdate();
        }

        private volatile bool _miniAppChatListsSuspended;
        private readonly Dictionary<ChatsPage, double> _miniAppChatListOffsets = new Dictionary<ChatsPage, double>();
        private readonly Dictionary<ListViewBase, double> _miniAppExtraListOffsets = new Dictionary<ListViewBase, double>();

        private void SuspendMiniAppExtraList(ListViewBase list)
        {
            if (list == null) return;
            var scroll = list.GetScrollViewer();
            if (scroll != null) _miniAppExtraListOffsets[list] = scroll.VerticalOffset;
            list.ItemsSource = null;
        }

        private void RestoreMiniAppExtraListOffset(ListViewBase list)
        {
            if (list == null || !_miniAppExtraListOffsets.TryGetValue(list, out var offset) || offset <= 0) return;
            _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
            {
                if (!_miniAppChatListsSuspended && list.ItemsSource != null)
                    list.GetScrollViewer()?.ChangeView(null, offset, null, true);
            });
        }

        private IEnumerable<ChatsPage> MaterializedChatLists()
        {
            var seen = new HashSet<ChatsPage>();
            if (_homeChatsList != null && seen.Add(_homeChatsList)) yield return _homeChatsList;
            if (ChatsList != null && seen.Add(ChatsList)) yield return ChatsList;
            if (FolderPager == null) yield break;
            foreach (var item in FolderPager.Items.OfType<PivotItem>())
            {
                if (item.Content is ChatsPage page && seen.Add(page)) yield return page;
            }
        }

        // On compact phones the master list is hidden behind the detail frame.
        // Release its item visuals while the Mini App is active. The story rail
        // also holds photo containers behind the detail frame. Keep both models
        // intact so their current contents reappear on return.
        private void UpdateMiniAppChatLists(Type pageType)
        {
            var suspend = pageType == typeof(MiniAppPage) &&
                MasterDetail != null && MasterDetail.CurrentState == MasterDetailState.Minimal &&
                (_miniAppChatListsSuspended || MiniAppPage.NeedsMemoryRelief());
            if (!suspend) MasterDetail?.RestoreMasterAfterMiniApp();
            if (suspend == _miniAppChatListsSuspended) return;
            if (!suspend && (ViewModel?.Chats == null || _unloaded)) return;
            _miniAppChatListsSuspended = suspend;
            if (suspend)
            {
                if (StoriesStrip != null) StoriesStrip.ItemsSource = null;
                // Search results and the separate folder overlay are not part
                // of MaterializedChatLists, but retain photo/row containers.
                SuspendMiniAppExtraList(DialogsSearchListView);
                SuspendMiniAppExtraList(ContactsSearchListView);
                SuspendMiniAppExtraList(FolderList);
                foreach (var page in MaterializedChatLists())
                {
                    var scroll = page.GetScrollViewer();
                    if (scroll != null) _miniAppChatListOffsets[page] = scroll.VerticalOffset;
                    page.ItemsSource = null;
                }
                MasterDetail.SuspendMasterForMiniApp();
                return;
            }

            var offsets = new Dictionary<ChatsPage, double>(_miniAppChatListOffsets);
            _miniAppChatListOffsets.Clear();
            if (StoriesStrip != null) StoriesStrip.ItemsSource = ActiveStories;
            if (DialogsSearchListView != null) DialogsSearchListView.ItemsSource = ChatsResults.View;
            if (ContactsSearchListView != null) ContactsSearchListView.ItemsSource = ContactsResults.View;
            if (FolderList != null) FolderList.ItemsSource = ViewModel.Folder?.Items;
            RestoreMiniAppExtraListOffset(DialogsSearchListView);
            RestoreMiniAppExtraListOffset(ContactsSearchListView);
            RestoreMiniAppExtraListOffset(FolderList);
            _miniAppExtraListOffsets.Clear();
            foreach (var page in MaterializedChatLists())
            {
                var chats = ViewModel.Chats;
                page.DataContext = chats;
                page.ItemsSource = chats.GetFolderItems(page.DisplayedChatList ?? chats.Items.ChatList);
                if (offsets.TryGetValue(page, out var offset) && offset > 0)
                {
                    var restoredPage = page;
                    _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                    {
                        if (!_miniAppChatListsSuspended)
                            restoredPage.GetScrollViewer()?.ChangeView(null, offset, null, true);
                    });
                }
            }
            lock (_chatRowGate)
            {
                if (_chatRowUpdates.Count == 0 || _chatRowPosted) return;
                _chatRowPosted = true;
            }
            this.BeginOnUIThread(DrainChatRows);
        }

        private void ReconnectChatList()
        {
            if (_miniAppChatListsSuspended) return;
            var chats = ViewModel?.Chats;
            if (chats == null || ChatsList == null) return;
            var traceStartupAttach = !_startupInitialListAttachTraceCompleted;
            if (traceStartupAttach) StartupDiagnostics.Stage("Main.list.attach.dataContext.begin");
            ChatsList.DataContext = chats;
            if (traceStartupAttach) StartupDiagnostics.Stage("Main.list.attach.dataContext.done");
            if (traceStartupAttach) StartupDiagnostics.Stage("Main.list.attach.items.resolve.begin");
            var items = chats.GetFolderItems(ChatsList.DisplayedChatList ?? chats.Items.ChatList);
            if (traceStartupAttach) StartupDiagnostics.Stage("Main.list.attach.items.resolve.done count=" + items.Count);
            if (!ReferenceEquals(ChatsList.ItemsSource, items))
            {
                if (traceStartupAttach) StartupDiagnostics.Stage("Main.list.attach.itemsSource.begin count=" + items.Count);
                ChatsList.ItemsSource = items;
                if (traceStartupAttach) StartupDiagnostics.Stage("Main.list.attach.itemsSource.done count=" + items.Count);
            }

            // This is the earliest point owned by MainPage where TDLib/cache
            // hydration has produced a bindable first chat model. Keep the
            // marker one-shot and omit chat identifiers from the startup log.
            if (!_startupFirstChatModelLogged && items.Count > 0)
            {
                _startupFirstChatModelLogged = true;
                _startupInitialListAttachTraceCompleted = true;
                StartupDiagnostics.Trace("Main.chatlist.firstModel.available count=" + items.Count);
            }
            StartupDiagnostics.Trace("Main.list.attach count=" + items.Count + ",page=" + FolderPager.SelectedIndex);
        }

        private void Chats_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(ChatsViewModel.Items))
            {
                this.BeginOnUIThread(() =>
                {
                    if (!_folderPagerUpdating && _folderPagerInitialized)
                    {
                        var index = _folderPageIds.IndexOf(ViewModel.SelectedFilter?.ChatFilterId ?? int.MinValue);
                        if (index >= 0) FolderPager.SelectedIndex = index;
                    }
                    if (!_folderPagerUpdating) ReconnectChatList();
                });
            }
        }

        private void OnCurrentItemChanged(object sender, PropertyChangedEventArgs e)
        {
            this.BeginOnUIThread(() => ShowHideBanner(ViewModel.PlaybackService.CurrentItem != null));
        }

        private bool _bannerCollapsed;
        private bool _bannerRequested;
        private int _bannerVersion;

        private async void ShowHideBanner(bool show)
        {
            if (_bannerRequested == show &&
                (show ? Playback.Visibility == Visibility.Visible : Playback.Visibility == Visibility.Collapsed || _bannerCollapsed))
            {
                return;
            }
            _bannerRequested = show;
            var version = ++_bannerVersion;

            if (show)
            {
                _bannerCollapsed = false;
            }
            else
            {
                _bannerCollapsed = true;
            }

            Playback.Visibility = Visibility.Visible;
            await Playback.UpdateLayoutAsync();
            if (version != _bannerVersion) return;

            var detail = ElementCompositionPreview.GetElementVisual(MasterDetail.NavigationService.Frame);
            var playback = ElementCompositionPreview.GetElementVisual(Playback);

            var batch = detail.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                if (version != _bannerVersion) return;
                detail.Offset = new Vector3();
                MasterDetail.NavigationService.Frame.Margin = new Thickness();

                if (show)
                {
                    _bannerCollapsed = false;
                }
                else
                {
                    Playback.Visibility = Visibility.Collapsed;
                }
            };

            var y = (float)Playback.ActualHeight;

            MasterDetail.NavigationService.Frame.Margin = new Thickness(0, 0, 0, -y);

            float y0, y1;

            if (show)
            {
                y0 = -y;
                y1 = 0;
            }
            else
            {
                y0 = 0;
                y1 = -y;
            }

            var offset0 = detail.Compositor.CreateVector3KeyFrameAnimation();
            offset0.InsertKeyFrame(0, new Vector3(0, y0, 0));
            offset0.InsertKeyFrame(1, new Vector3(0, y1, 0));
            detail.StartAnimation("Offset", offset0);
            playback.StartAnimation("Offset", offset0);

            batch.End();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopStartupChatsFallbackTimer();
            ReleaseStartupChatsGate(false);
            if (ViewModel.IsPlaybackServiceCreated)
                ViewModel.PlaybackService.PropertyChanged -= OnCurrentItemChanged;
            _voipService.GroupCallStateChanged -= OnGroupCallStateChanged;

            //var viewModel = ViewModel;
            //if (viewModel != null)
            //{
            //    viewModel.Chats.SelectedItems.CollectionChanged -= SelectedItems_CollectionChanged;
            //    viewModel.ArchivedChats.SelectedItems.CollectionChanged -= SelectedItems_CollectionChanged;

            //    viewModel.Aggregator.Unsubscribe(this);
            //}

            DetachStoriesFromChatScrollViewer();

            Window.Current.CoreWindow.CharacterReceived -= OnCharacterReceived;
            WindowContext.GetForCurrentView().AcceleratorKeyActivated -= OnAcceleratorKeyActivated;

            var titleBar = CoreApplication.GetCurrentView().TitleBar;
            titleBar.IsVisibleChanged -= CoreTitleBar_LayoutMetricsChanged;
            titleBar.LayoutMetricsChanged -= CoreTitleBar_LayoutMetricsChanged;

            //MasterDetail.Dispose();
            //SettingsView.Dispose();

            //DataContext = null;
            Bindings.StopTracking();

            _unloaded = true;
            _authorizedStartupWorkInitialized = false;
            _playbackInitializationVersion++;
            _archivePreviewStartupReady = false;
            _archivePreviewUpdateRequested = true;
            _archivePreviewUpdateQueued = false;
            _archivePreviewUpdateVersion++;
            _archivePreviewSnapshot = null;
            _archivePreviewSnapshotService = null;
            _archivePreviewSnapshotBrush = null;
        }

        public void OnAuthorizationReady()
        {
            // RootPage calls this after its startup content has a non-zero layout
            // and is about to remove the startup overlay. Keep archive preview
            // hydration out of Main.Initialize so it cannot delay that first frame.
            _archivePreviewStartupReady = true;
            RequestArchivePreviewUpdate();
            InitializeAuthorizedStartupWork();
        }

        private void RequestArchivePreviewUpdate()
        {
            if (_unloaded) return;

            _archivePreviewUpdateRequested = true;
            if (!_archivePreviewStartupReady || _startupChatsGateActive || _archivePreviewUpdateQueued) return;

            _archivePreviewUpdateQueued = true;
            var version = ++_archivePreviewUpdateVersion;
            Dispatcher.RunIdleAsync(_ =>
            {
                if (version != _archivePreviewUpdateVersion) return;

                _archivePreviewUpdateQueued = false;
                if (_unloaded || !_archivePreviewStartupReady || !_archivePreviewUpdateRequested) return;

                // Read the canonical archive list at execution time. Updates that
                // arrive before the dispatcher becomes idle are coalesced without
                // changing TDLib ordering or exposing an intermediate snapshot.
                _archivePreviewUpdateRequested = false;
                var service = ViewModel?.ProtoService;
                if (service == null) return;
                var snapshot = GetArchivePreviewSnapshot(service, out var brush);
                if (snapshot != null && snapshot == _archivePreviewSnapshot
                    && ReferenceEquals(service, _archivePreviewSnapshotService)
                    && ReferenceEquals(brush, _archivePreviewSnapshotBrush)
                    && ActualTheme == _archivePreviewSnapshotTheme) return;
                EnsureArchivePreviewCells();
                StartupDiagnostics.Stage("Main.archivePreview.update.begin");
                ArchivedChats.UpdateChatList(service, ViewModel.Chats, new ChatListArchive());
                _archivePreviewSnapshot = snapshot;
                _archivePreviewSnapshotService = service;
                _archivePreviewSnapshotTheme = ActualTheme;
                _archivePreviewSnapshotBrush = brush;
                StartupDiagnostics.Stage("Main.archivePreview.update.done");
            });
        }

        private void EnsureArchivePreviewCells()
        {
            // Both archive previews contain a full ChatCell. Construct them only
            // after the first list frame, when the idle preview update needs them.
            if (ArchivedChats == null) FindName(nameof(ArchivedChats));
            if (ArchivedChatsCompact == null) FindName(nameof(ArchivedChatsCompact));
        }

        private static string GetArchivePreviewSnapshot(IProtoService service, out object brush)
        {
            brush = null;
            var archive = new ChatListArchive();
            var response = (service as ProtoService)?.PeekChatList(archive, 6);
            if (!(response is Telegram.Td.Api.Chats chats)) return null;

            // Match the fields consumed by ChatCell.UpdateChatList. Length-prefix
            // text so punctuation in a title cannot collide with another entry.
            var count = service.GetUnreadCount(archive).UnreadChatCount;
            var title = Strings.Resources.ArchivedChats ?? string.Empty;
            var key = new System.Text.StringBuilder();
            key.Append(count.UnreadCount).Append('/').Append(count.TotalCount)
                .Append(':').Append(title.Length).Append(':').Append(title);
            foreach (var id in chats.ChatIds)
            {
                var chat = service.GetChat(id);
                key.Append('|').Append(id).Append(':');
                if (chat == null) { key.Append('-'); continue; }
                var name = chat.Title ?? string.Empty;
                var unread = chat.IsUnread();
                if (unread && brush == null)
                    brush = App.Current.Resources["ListViewItemForegroundSelected"];
                key.Append(unread ? '1' : '0').Append(':').Append(name.Length).Append(':').Append(name);
            }
            return key.ToString();
        }

        private void InitializeAuthorizedStartupWork()
        {
            if (_unloaded || _authorizedStartupWorkInitialized
                || !(ViewModel?.ProtoService?.GetAuthorizationState() is AuthorizationStateReady))
            {
                return;
            }

            _authorizedStartupWorkInitialized = true;
            ScheduleAdjacentFolderPrefetch();
            QueuePlaybackInitialization();
            ApplyMainStoriesPreference();
            if (ShowStoriesOnMainPage && !_startupChatsGateActive)
                AttachStoriesToChatScrollViewer();
        }

        private void QueuePlaybackInitialization()
        {
            var version = ++_playbackInitializationVersion;
            Window.Current.Dispatcher.RunIdleAsync(_ =>
            {
                if (_unloaded || version != _playbackInitializationVersion)
                    return;

                try
                {
                    if (!_playbackHeaderLoaded)
                    {
                        _playbackHeaderLoaded = true;
                        NotifyPropertyChanged(nameof(IsPlaybackHeaderLoaded));
                    }

                    var playbackService = ViewModel.PlaybackService;
                    Playback.Update(ViewModel.ProtoService, playbackService, ViewModel.NavigationService, ViewModel.Aggregator);
                    playbackService.PropertyChanged -= OnCurrentItemChanged;
                    playbackService.PropertyChanged += OnCurrentItemChanged;
                    ShowHideBanner(playbackService.CurrentItem != null);
                    StartupDiagnostics.Stage("Main.playback.initialized");
                }
                catch (Exception ex)
                {
                    StartupDiagnostics.Failure(ex, "Main.playback.initialize");
                }
            });
        }

        private void OnCharacterReceived(CoreWindow sender, CharacterReceivedEventArgs args)
        {
            if (MasterDetail.NavigationService.Frame.Content is BlankPage == false)
            {
                return;
            }

            var character = System.Text.Encoding.UTF32.GetString(BitConverter.GetBytes(args.KeyCode));
            if (character.Length == 0 || char.IsControl(character[0]) || char.IsWhiteSpace(character[0]))
            {
                return;
            }

            var focused = FocusManager.GetFocusedElement();
            if (focused == null || (focused is TextBox == false && focused is RichEditBox == false))
            {
                var popups = VisualTreeHelper.GetOpenPopups(Window.Current);
                if (popups.Count > 0)
                {
                    return;
                }

                Search_Click(null, null);
                SearchField.Text = character;
                SearchField.SelectionStart = character.Length;

                args.Handled = true;
            }
        }

        private void OnAcceleratorKeyActivated(CoreDispatcher sender, AcceleratorKeyEventArgs args)
        {
            var commands = ViewModel.ShortcutService.Process(args);
            foreach (var command in commands)
            {
                ProcessChatCommands(command, args);
                ProcessFolderCommands(command, args);
                ProcessAppCommands(command, args);
            }
        }

        private async void ProcessAppCommands(ShortcutCommand command, AcceleratorKeyEventArgs args)
        {
            if (command == ShortcutCommand.Search)
            {
                if (MasterDetail.NavigationService.Frame.Content is ISearchablePage child && args.VirtualKey != Windows.System.VirtualKey.E)
                {
                    child.Search();
                }
                else
                {
                    Search_Click(null, null);
                }

                args.Handled = true;
            }
            else if (command == ShortcutCommand.Quit || command == ShortcutCommand.Close)
            {
                if (args.VirtualKey == Windows.System.VirtualKey.Q && App.Connection != null)
                {
                    await App.Connection.SendMessageAsync(new Windows.Foundation.Collections.ValueSet { { "Exit", string.Empty } });
                }

                Amugram.App.ExitWithMiniDiagnostic("exit_shortcut");
            }
            else if (command == ShortcutCommand.Lock)
            {
                Lock_Click(null, null);
            }
        }

        private void ProcessFolderCommands(ShortcutCommand command, AcceleratorKeyEventArgs args)
        {
            var folders = ViewModel.Filters;
            if (folders.IsEmpty())
            {
                return;
            }

            if (command == ShortcutCommand.FolderPrevious)
            {
                args.Handled = true;
                ScrollFolder(-1, true);
            }
            else if (command == ShortcutCommand.FolderNext)
            {
                args.Handled = false;
                ScrollFolder(+1, true);
            }
            else if (command == ShortcutCommand.ShowAllChats)
            {
                args.Handled = true;
                ScrollFolder(int.MinValue, true);
            }
            else if (command == ShortcutCommand.ShowFolderLast)
            {
                args.Handled = true;
                ScrollFolder(int.MaxValue, true);
            }
            else if (command == ShortcutCommand.ShowArchive)
            {
                args.Handled = true;
                ArchivedChats_Click(null, null);
            }
            else if (command >= ShortcutCommand.ShowFolder1 && command <= ShortcutCommand.ShowFolder6)
            {
                var index = command - ShortcutCommand.ShowAllChats;
                if (folders.Count > index)
                {
                    ViewModel.SelectedFilter = folders[index];
                }
            }
        }

        private async void ProcessChatCommands(ShortcutCommand command, AcceleratorKeyEventArgs args)
        {
            if (command == ShortcutCommand.ChatPrevious)
            {
                args.Handled = true;
                Scroll(-1, true);
            }
            else if (command == ShortcutCommand.ChatNext)
            {
                args.Handled = true;
                Scroll(+1, true);
            }
            else if (command == ShortcutCommand.ChatFirst)
            {
                args.Handled = true;
                Scroll(int.MinValue, true);
            }
            else if (command == ShortcutCommand.ChatLast)
            {
                args.Handled = true;
                Scroll(int.MaxValue, true);
            }
            else if (command == ShortcutCommand.ChatSelf)
            {
                args.Handled = true;

                var response = await ViewModel.ProtoService.SendAsync(new CreatePrivateChat(ViewModel.CacheService.Options.MyId, false));
                if (response is Chat chat)
                {
                    MasterDetail.NavigationService.NavigateToChat(chat, force: false);
                    MasterDetail.NavigationService.GoBackAt(0, false);
                }
            }
            else if (command >= ShortcutCommand.ChatPinned1 && command <= ShortcutCommand.ChatPinned5)
            {
                var folders = ViewModel.Filters;
                if (folders.Count > 0)
                {
                    return;
                }

                var index = command - ShortcutCommand.ChatPinned1;

                var response = await ViewModel.ProtoService.GetChatListAsync(new ChatListMain(), 0, (int)ViewModel.CacheService.Options.PinnedChatCountMax * 2 + 1);
                if (response is Telegram.Td.Api.Chats chats && index >= 0 && index < chats.ChatIds.Count)
                {
                    for (int i = 0; i < chats.ChatIds.Count; i++)
                    {
                        var chat = ViewModel.CacheService.GetChat(chats.ChatIds[i]);
                        if (chat == null)
                        {
                            return;
                        }

                        //if (chat.Source != null)
                        //{
                        //    index++;
                        //}
                        //else if (i == index)
                        //{
                        //    if (chat.IsPinned)
                        //    {
                        //        MasterDetail.NavigationService.NavigateToChat(chats.ChatIds[index]);
                        //        MasterDetail.NavigationService.GoBackAt(0, false);
                        //    }

                        //    return;
                        //}
                    }
                }
            }
        }

        public void Scroll(int offset, bool navigate)
        {
            int index;
            if (offset == int.MaxValue)
            {
                index = ViewModel.Chats.Items.Count - 1;
            }
            else if (offset == int.MinValue)
            {
                index = 0;
            }
            else
            {
                var already = ViewModel.Chats.Items.FirstOrDefault(x => x.Id == ViewModel.Chats.SelectedItem);
                if (already == null)
                {
                    return;
                }

                index = ViewModel.Chats.Items.IndexOf(already) + offset;
            }

            if (index >= 0 && index < ViewModel.Chats.Items.Count)
            {
                ChatsList.SelectedIndex = index;

                if (navigate)
                {
                    Navigate(ChatsList.SelectedItem);
                }
            }
            else if (index < 0 && offset == -1 && !navigate)
            {
                Search_Click(null, null);
            }
        }

        public void ScrollFolder(int offset, bool navigate)
        {
            if (FolderPanel.Visibility == Visibility.Visible)
            {
                SetFolder(new ChatListMain());
            }

            var already = ViewModel.SelectedFilter;
            if (already == null)
            {
                return;
            }

            var index = ViewModel.Filters.IndexOf(already);
            if (offset == int.MaxValue)
            {
                index = ViewModel.Filters.Count - 1;
            }
            else if (offset == int.MinValue)
            {
                index = 0;
            }
            else
            {
                index += offset;
            }

            if (index >= 0 && index < ViewModel.Filters.Count)
            {
                ViewModel.SelectedFilter = ViewModel.Filters[index];
            }
        }

        private bool _folderPagerUpdating;
        // XAML owns HomeChatsList; its generated connector must never overwrite
        // the independent reference to the currently displayed folder page.
        private ChatsPage ChatsList { get; set; }
        private bool _folderPagerInitialized;
        private bool _folderListLoaded;
        private bool _folderShadowAttached;
        private bool _isArchiveView;

        private void UpdateClientLogoVisibility()
        {
            ClientLogo.Visibility = SelectedRootTab == 0 && _isArchiveView
                ? Visibility.Collapsed
                : Visibility.Visible;
        }

        private string _proxyMenuGlyph = "\uE915";
        private bool _contactsTabLoaded;
        private bool _callsTabLoaded;
        private bool _settingsTabLoaded;
        private bool _globalGroupCallPanelLoaded;
        private bool _searchPanelLoaded;
        private int _nativeRootTab = -1;
        private readonly List<int> _folderPageIds = new List<int>();
        private ChatsPage _homeChatsList;
        private readonly List<PivotItem> _sectionPages = new List<PivotItem>();
        private readonly HashSet<int> _prefetchedSwipeFolders = new HashSet<int>();
        private DispatcherTimer _folderPrefetchTimer;
        private bool _archivePreviewPrefetched;

        private int FolderPageCount => Math.Max(1, _folderPageIds.Count);
        private int SelectedRootTab
        {
            get => _folderPagerInitialized ? Math.Max(0, FolderPager.SelectedIndex - FolderPageCount + 1) : 0;
            set
            {
                if (!_folderPagerInitialized) return;
                if (value != 0)
                {
                    CollapseStoriesForNonChatTab();
                    ReleaseStartupChatsGate();
                }
                var index = value == 0 ? Math.Max(0, _folderPageIds.IndexOf(ViewModel.SelectedFilter?.ChatFilterId ?? int.MinValue)) : FolderPageCount - 1 + value;
                FolderPager.SelectedIndex = Math.Min(FolderPager.Items.Count - 1, index);
            }
        }

        // Contacts and call history are inactive root tabs on normal chat
        // launches. Keep their sizable list/template trees out of
        // MainPage.InitializeComponent and create them on first selection.
        public bool IsCallsTabLoaded => _callsTabLoaded;
        public bool IsContactsTabLoaded => _contactsTabLoaded;
        public bool IsSettingsTabLoaded => _settingsTabLoaded;
        public bool IsFolderListLoaded => _folderListLoaded;
        public bool IsGlobalGroupCallPanelLoaded => _globalGroupCallPanelLoaded;
        public bool IsSearchPanelLoaded => _searchPanelLoaded;

        private void EnsureSearchPanelLoaded()
        {
            if (_searchPanelLoaded) return;
            _searchPanelLoaded = true;
            NotifyPropertyChanged(nameof(IsSearchPanelLoaded));
            StartupDiagnostics.Stage("Main.searchPanel.materialized");
        }

        private void EnsureFolderListView()
        {
            if (_folderListLoaded) return;

            _folderListLoaded = true;
            NotifyPropertyChanged(nameof(IsFolderListLoaded));
            FolderPanel.UpdateLayout();
            StartupDiagnostics.Stage("Main.folderList.materialized");
        }

        private void EnsureGlobalGroupCallPanel()
        {
            if (_globalGroupCallPanelLoaded) return;
            _globalGroupCallPanelLoaded = true;
            NotifyPropertyChanged(nameof(IsGlobalGroupCallPanelLoaded));
            StartupDiagnostics.Stage("Main.groupCallPanel.materialized");
        }

        private void EnsureContactsTabView()
        {
            if (_contactsTabLoaded) return;
            _contactsTabLoaded = true;
            // Refresh only the x:Load binding for Contacts. Bindings.Update()
            // refreshes every page binding and can relayout an inactive desktop
            // SettingsPage while the compact Pivot is changing tabs.
            NotifyPropertyChanged(nameof(IsContactsTabLoaded));
            StartupDiagnostics.Stage("Main.contactsTab.materialized");
        }

        private void EnsureCallsTabView()
        {
            if (_callsTabLoaded) return;
            _callsTabLoaded = true;
            NotifyPropertyChanged(nameof(IsCallsTabLoaded));
            StartupDiagnostics.Stage("Main.callsTab.materialized");
        }

        private void DisableRootPivotSwipe()
        {
            // One native pager owns the entire sequence, including folder pages.
            rpMasterTitlebar.IsLocked = true;
            var scroll = rpMasterTitlebar.GetScrollViewer();
            if (scroll != null) scroll.HorizontalScrollMode = ScrollMode.Disabled;
            if (FolderPager != null)
                FolderPager.IsLocked = SearchField.Visibility == Visibility.Visible || FolderPanel.Visibility == Visibility.Visible
                    || ViewModel.Chats.SelectionMode == ListViewSelectionMode.Multiple || ViewModel.Chats.SelectedItems.Count > 0;
        }

        private void RebuildFolderPager()
        {
            if (ViewModel == null || _folderPagerUpdating) return;
            var ids = ViewModel.Filters.Select(x => x.ChatFilterId).ToList();
            if (_folderPagerInitialized && _folderPageIds.SequenceEqual(ids)) return;
            _folderPagerUpdating = true;
            try
            {
                var root = SelectedRootTab;
                if (!_folderPagerInitialized)
                {
                    _homeChatsList = ChatsList;
                    while (rpMasterTitlebar.Items.Count > 1)
                    {
                        var section = (PivotItem)rpMasterTitlebar.Items[1];
                        rpMasterTitlebar.Items.RemoveAt(1);
                        _sectionPages.Add(section);
                    }
                    _folderPagerInitialized = true;
                }
                var home = (PivotItem)FolderPager.Items[0];
                foreach (var section in _sectionPages) FolderPager.Items.Remove(section);
                while (FolderPager.Items.Count > 1) FolderPager.Items.RemoveAt(FolderPager.Items.Count - 1);
                var filters = ViewModel.Filters;
                var first = filters.Count > 0 ? filters[0].ChatList : new ChatListMain();
                if (!Equals(_homeChatsList.DisplayedChatList, first))
                {
                    StartupDiagnostics.Stage("Main.folderPager.homeDisplayedList.begin");
                    _homeChatsList.DisplayedChatList = first;
                    StartupDiagnostics.Stage("Main.folderPager.homeDisplayedList.done");
                }
                StartupDiagnostics.Stage("Main.folderPager.homeItems.resolve.begin");
                var firstItems = ViewModel.Chats.GetFolderItems(first);
                StartupDiagnostics.Stage("Main.folderPager.homeItems.resolve.done count=" + firstItems.Count);
                if (!_miniAppChatListsSuspended && !ReferenceEquals(_homeChatsList.ItemsSource, firstItems))
                {
                    StartupDiagnostics.Stage("Main.folderPager.homeItemsSource.begin count=" + firstItems.Count);
                    _homeChatsList.ItemsSource = firstItems;
                    StartupDiagnostics.Stage("Main.folderPager.homeItemsSource.done count=" + firstItems.Count);
                }
                for (var i = 1; i < filters.Count; i++)
                {
                    // Folder pages are rarely opened on launch. Keep their XAML
                    // trees out of the cold-start path and materialize them only
                    // when the user selects that folder.
                    FolderPager.Items.Add(new PivotItem());
                }
                foreach (var section in _sectionPages) FolderPager.Items.Add(section);
                _folderPageIds.Clear();
                _folderPageIds.AddRange(ids);
                ViewModel.Chats.PruneFolderItems(ViewModel.Filters.Select(x => x.ChatList));
                SelectedRootTab = root;
            }
            finally { _folderPagerUpdating = false; }
            StartupDiagnostics.Stage("Main.folderPager.selectionChanged.begin");
            FolderPager_SelectionChanged(FolderPager, null);
            StartupDiagnostics.Stage("Main.folderPager.selectionChanged.done");
        }

        private void FolderPager_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Pivot can report its internal presenter as OriginalSource on Mobile.
            // Accept only selection of our own pages, not bubbled chat-row selection.
            if (!IsFolderPageSelection(e)) return;
            if (!_folderPagerInitialized || _folderPagerUpdating || ViewModel == null || MasterDetail.NavigationService == null) return;
            _folderPagerUpdating = true;
            try
            {
                var index = FolderPager.SelectedIndex;
                if (index >= 0 && index < FolderPageCount)
                {
                    var item = (PivotItem)FolderPager.Items[index];
                    var filter = index < _folderPageIds.Count
                        ? ViewModel.Filters.FirstOrDefault(x => x.ChatFilterId == _folderPageIds[index]) : null;
                    var page = item.Content as ChatsPage;
                    if (page == null && filter != null)
                    {
                        page = new ChatsPage
                        {
                            Main = ViewModel, DataContext = ViewModel.Chats, AllowSelection = true,
                            DisplayedChatList = filter.ChatList,
                            ItemsSource = _miniAppChatListsSuspended ? null : ViewModel.Chats.GetFolderItems(filter.ChatList)
                        };
                        page.SetBinding(ChatsListView.SelectionMode2Property, new Windows.UI.Xaml.Data.Binding
                        { Path = new PropertyPath("SelectionMode"), Mode = Windows.UI.Xaml.Data.BindingMode.TwoWay });
                        page.RegisterPropertyChangedCallback(ChatsListView.SelectionMode2Property, List_SelectionModeChanged);
                        item.Content = page;
                    }
                    if (page != null && !ReferenceEquals(ChatsList, page))
                    {
                        DetachStoriesFromChatScrollViewer();
                        ChatsList = page;
                        if (ShowStoriesOnMainPage) AttachStoriesToChatScrollViewer();
                    }
                    if (filter != null)
                    {
                        SynchronizeFolderSelection(filter);
                    }
                    ReconnectChatList();
                    ChatsList.UpdateViewState(MasterDetail.CurrentState);
                }
                if (ChatTabs != null) ChatTabs.Visibility = SelectedRootTab == 0 && !_tabsTopCollapsed ? Visibility.Visible : Visibility.Collapsed;
                RefreshStoriesPeek();
                MediaTrace.Write("navigation.pivot", "page=" + index + ",section=" + SelectedRootTab);
                var root = SelectedRootTab;
                if (root != 0) CollapseStoriesForNonChatTab();
                UpdateChatListEmojiPlayback();
                if (_nativeRootTab != root)
                {
                    _nativeRootTab = root;
                    Pivot_SelectionChanged(sender, e);
                }
                else DisableRootPivotSwipe();
            }
            finally { _folderPagerUpdating = false; }
        }

        private bool IsFolderPageSelection(SelectionChangedEventArgs e)
        {
            return e == null || e.AddedItems.Any(x => x is PivotItem && FolderPager.Items.Contains(x));
        }

        private void SynchronizeFolderSelection(ChatFilterViewModel filter)
        {
            ViewModel.SelectedFilter = filter;
            ConvertFilter(filter);
            // Only the panel selected by the layout setting is loaded (x:Load).
            // Do not dereference or force creation of its inactive counterpart.
            if (ChatFilters != null) ChatFilters.SelectedItem = filter;
            if (ChatFiltersSide != null) ChatFiltersSide.SelectedItem = filter;
        }

        private void ScheduleAdjacentFolderPrefetch()
        {
            // Let the first chat-list request and initial frame settle before
            // competing for TDLib/CPU with lists that are only needed on swipe.
            if (_folderPrefetchTimer == null)
            {
                _folderPrefetchTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _folderPrefetchTimer.Tick += (sender, args) =>
                {
                    _folderPrefetchTimer.Stop();
                    if (_unloaded) return;

                    // The initial main-list request owns the first useful rows.
                    // On ARM32 it can take several seconds, and starting the
                    // archive/folder previews beside it creates a second TDLib
                    // burst before the chat list has settled. Wait only while
                    // that request is in flight, then prefetch once. If no main
                    // request exists (for example an empty/unready account), do
                    // not poll in the background.
                    if (ViewModel?.ProtoService is ProtoService protoService)
                    {
                        var mainList = new ChatListMain();
                        if (!protoService.IsChatListLoaded(mainList))
                        {
                            if (protoService.IsChatListLoading(mainList))
                            {
                                _folderPrefetchTimer.Interval = TimeSpan.FromSeconds(2);
                                _folderPrefetchTimer.Start();
                            }
                            return;
                        }
                    }

                    _folderPrefetchTimer.Interval = TimeSpan.FromSeconds(1);
                    PrefetchAdjacentFolders();
                };
            }
            _folderPrefetchTimer.Stop();
            _folderPrefetchTimer.Start();
        }

        private void PrefetchAdjacentFolders()
        {
            // The archive preview is useful on the main list, but loading it during
            // TDLib authorization competes with the first main-list snapshot. Start
            // its bounded request only after the initial page has settled.
            if (!_archivePreviewPrefetched)
            {
                _archivePreviewPrefetched = true;
                _ = PrefetchArchivePreviewAsync();
            }

            if (ViewModel?.Filters == null) return;
            var index = ViewModel.Filters.IndexOf(ViewModel.SelectedFilter);
            for (var i = Math.Max(0, index - 1); i <= Math.Min(ViewModel.Filters.Count - 1, index + 1); i++)
            {
                if (i == index || !_prefetchedSwipeFolders.Add(ViewModel.Filters[i].ChatFilterId)) continue;
                _ = PrefetchFolderAsync(ViewModel.Filters[i].ChatList);
            }
        }

        private async Task PrefetchArchivePreviewAsync()
        {
            try { await ViewModel.ProtoService.GetChatListAsync(new ChatListArchive(), 0, 6); }
            catch (Exception ex) { StartupDiagnostics.Failure(ex, "Archive.preview.prefetch"); }
        }

        private async Task PrefetchFolderAsync(ChatList list)
        {
            try { await ViewModel.ProtoService.GetChatListAsync(list, 0, 20); }
            catch (Exception ex) { StartupDiagnostics.Failure(ex, "Folder.prefetch"); }
        }

        public void Initialize()
        {
            StartupDiagnostics.Stage("Main.initialize.begin");
            StartupDiagnostics.Stage("Main.initialize.backStackClear.begin");
            Frame.BackStack.Clear();
            StartupDiagnostics.Stage("Main.initialize.backStackClear.done");

            if (MasterDetail.NavigationService == null)
            {
                StartupDiagnostics.Stage("Main.initialize.masterDetailInitialize.begin");
                MasterDetail.Initialize("Main", Frame, ViewModel.ProtoService.SessionId);
                StartupDiagnostics.Stage("Main.initialize.masterDetailInitialize.done");
                MasterDetail.NavigationService.FrameFacade.Navigating += OnNavigating;
                MasterDetail.NavigationService.FrameFacade.Navigated += OnNavigated;
                StartupDiagnostics.Stage("Main.initialize.navigationHandlers.done");
            }

            StartupDiagnostics.Stage("Main.initialize.navigationServices.begin");
            ViewModel.NavigationService = MasterDetail.NavigationService;
            ViewModel.Chats.NavigationService = MasterDetail.NavigationService;
            ViewModel.Contacts.NavigationService = MasterDetail.NavigationService;
            ViewModel.Calls.NavigationService = MasterDetail.NavigationService;
            ViewModel.Settings.NavigationService = MasterDetail.NavigationService;
            StartupDiagnostics.Stage("Main.initialize.navigationServices.done");

            // Archive preview is display-only and can be hydrated after the first
            // visible frame. MainPage.Loaded and authorization-ready paths both
            // request it, with the dispatcher helper coalescing those requests.
            RequestArchivePreviewUpdate();
            StartupDiagnostics.Stage("Main.initialize.done");
        }

        protected override void OnNavigatedTo(NavigationEventArgs e)
        {
            StartupDiagnostics.Stage("Main.navigatedTo.begin");
            StartupDiagnostics.Stage("Main.navigatedTo.initialize.begin");
            Initialize();
            StartupDiagnostics.Stage("Main.navigatedTo.initialize.done");
            StartupDiagnostics.Stage("Main.navigatedTo.folderPager.begin");
            RebuildFolderPager();
            StartupDiagnostics.Stage("Main.navigatedTo.folderPager.done");
            StartupDiagnostics.Stage("Main.navigatedTo.listAttached");
        }

        public async void Activate(string parameter)
        {
            Initialize();

            if (parameter == null)
            {
                return;
            }

            if (parameter.StartsWith("tg:toast"))
            {
                parameter = parameter.Substring("tg:toast?".Length);
            }
            else if (parameter.StartsWith("tg://toast"))
            {
                parameter = parameter.Substring("tg://toast?".Length);
            }

            if (Uri.TryCreate(parameter, UriKind.Absolute, out Uri scheme))
            {
                Activate(scheme);
            }
            else
            {
                var data = Toast.SplitArguments(parameter);
                if (data.TryGetValue("call_id", out string callText) && int.TryParse(callText, out int callId))
                {
                    var calls = TLContainer.Current.Resolve<IVoIPService>(ViewModel.ProtoService.SessionId);
                    if (data.TryGetValue("action", out string callAction) && (callAction == "answerCall" || callAction == "declineCall"))
                        await calls.HandleIncomingCallActionAsync(callId, callAction == "answerCall");
                    else if (calls.ActiveCall?.Id == callId)
                        calls.Show();
                    return;
                }
                if (data.ContainsKey("from_id") && int.TryParse(data["from_id"], out int from_id))
                {
                    var response = await ViewModel.ProtoService.SendAsync(new CreatePrivateChat(from_id, false));
                    if (response is Chat chat)
                    {
                        MasterDetail.NavigationService.NavigateToChat(chat, force: false);
                    }
                }
                else if (data.ContainsKey("chat_id") && int.TryParse(data["chat_id"], out int chat_id))
                {
                    var response = await ViewModel.ProtoService.SendAsync(new CreateBasicGroupChat(chat_id, false));
                    if (response is Chat chat)
                    {
                        MasterDetail.NavigationService.NavigateToChat(chat, force: false);
                    }
                }
                else if (data.ContainsKey("channel_id") && int.TryParse(data["channel_id"], out int channel_id))
                {
                    var response = await ViewModel.ProtoService.SendAsync(new CreateSupergroupChat(channel_id, false));
                    if (response is Chat chat)
                    {
                        MasterDetail.NavigationService.NavigateToChat(chat, force: false);
                    }
                }
            }
        }

        public async void Activate(Uri scheme)
        {
            if (App.DataPackages.TryRemove(0, out DataPackageView package))
            {
                await SharePopup.GetForCurrentView().ShowAsync(package);
            }

            if (MessageHelper.IsTelegramUrl(scheme))
            {
                MessageHelper.OpenTelegramUrl(ViewModel.ProtoService, MasterDetail.NavigationService, scheme);
            }
            else if (scheme.Scheme.Equals("ms-contact-profile") || scheme.Scheme.Equals("ms-ipmessaging"))
            {
                var query = scheme.Query.ParseQueryString();
                if (query.TryGetValue("ContactRemoteIds", out string remote) && int.TryParse(remote.Substring(1), out int from_id))
                {
                    var response = await ViewModel.ProtoService.SendAsync(new CreatePrivateChat(from_id, false));
                    if (response is Chat chat)
                    {
                        MasterDetail.NavigationService.NavigateToChat(chat, force: false);
                    }
                }
            }
        }

        private void OnNavigating(object sender, NavigatingEventArgs e)
        {
            var frame = sender as Frame;
            UpdateChatListEmojiPlayback(e.SourcePageType);

            MasterDetail.BackgroundOpacity =
                e.SourcePageType == typeof(ChatPage) ||
                e.SourcePageType == typeof(ChatPinnedPage) ||
                e.SourcePageType == typeof(ChatThreadPage) ||
                e.SourcePageType == typeof(ChatScheduledPage) ||
                e.SourcePageType == typeof(ChatEventLogPage) ||
                e.SourcePageType == typeof(BlankPage) ||
                frame.CurrentSourcePageType == typeof(ChatPage) ||
                frame.CurrentSourcePageType == typeof(ChatPinnedPage) ||
                frame.CurrentSourcePageType == typeof(ChatThreadPage) ||
                frame.CurrentSourcePageType == typeof(ChatScheduledPage) ||
                frame.CurrentSourcePageType == typeof(ChatEventLogPage) ||
                frame.CurrentSourcePageType == typeof(BlankPage) ? 1 : 0;
        }

        private void OnNavigated(object sender, NavigatedEventArgs e)
        {
            UpdateMiniAppChatLists(e.SourcePageType);
            // Navigation can reuse the chat page before its view model and banner
            // have finished updating. Re-evaluate after the frame changes.
            Dispatcher.RunAsync(CoreDispatcherPriority.Low, UpdateGlobalGroupCallBar);
            //if (e.SourcePageType == typeof(BlankPage))
            //{
            //    Grid.SetRow(Separator, 0);
            //    Separator.Visibility = Visibility.Collapsed;
            //}
            //else
            //{
            //    Grid.SetRow(Separator, 1);
            //    Separator.Visibility = Visibility.Visible;
            //}

            if (MasterDetail.CurrentState == MasterDetailState.Minimal)
            {
                SetTitleBarVisibility(Visibility.Visible);
                MasterDetail.AllowCompact = true;
            }
            else
            {
                SetTitleBarVisibility(e.SourcePageType == typeof(BlankPage) ? Visibility.Collapsed : Visibility.Visible);
                MasterDetail.AllowCompact = e.SourcePageType != typeof(BlankPage) && SelectedRootTab == 0;
            }

            UpdatePaneToggleButtonVisibility();
            UpdateListViewsSelectedItem(MasterDetail.NavigationService.GetPeerFromBackStack());
            UpdateChatListEmojiPlayback(e.SourcePageType);

            if (e.SourcePageType == typeof(SettingsAppearancePage))
            {
                // The navigation callback can run before the page finishes its
                // visual tree. Dispatch once so ScrollingHost is available.
                Dispatcher.RunAsync(CoreDispatcherPriority.Low, () => InstallMainStoriesToggle());
            }
            else if (e.SourcePageType == typeof(BlankPage))
            {
                ApplyMainStoriesPreference();
            }

            if (_openGroupCallAfterNavigation && e.SourcePageType == typeof(ChatPage))
            {
                Dispatcher.RunAsync(
                    CoreDispatcherPriority.Low,
                    TryOpenPendingGroupCallPanel);
            }
        }

        private void OnStateChanged(object sender, EventArgs e)
        {
            UpdateMiniAppChatLists(MasterDetail?.NavigationService?.CurrentPageType);
            if (MasterDetail.CurrentState == MasterDetailState.Minimal)
            {
                if (ViewModel.Chats.SelectionMode != ListViewSelectionMode.Multiple)
                {
                    ViewModel.Chats.SelectedItem = null;
                    ViewModel.Chats.SelectionMode = ListViewSelectionMode.None;
                }

                Separator.BorderThickness = new Thickness(0);
                Separator.Visibility = Visibility.Collapsed;

                SetTitleBarVisibility(Visibility.Visible);
                Header.Visibility = Visibility.Visible;
                StateLabel.Visibility = Visibility.Visible;
            }
            else
            {
                if (ViewModel.Chats.SelectionMode != ListViewSelectionMode.Multiple)
                {
                    if (ChatsList.SelectedItem2 is Chat chat)
                    {
                        ViewModel.Chats.SelectedItem = chat.Id;
                    }

                    ViewModel.Chats.SelectionMode = ListViewSelectionMode.Single;
                    //ViewModel.Chats.SelectedItem = ViewModel.Chats.SelectedItem;
                }

                Separator.BorderThickness = new Thickness(0, 0, 1, 0);
                Separator.Visibility = Visibility.Visible;

                SetTitleBarVisibility(MasterDetail.NavigationService.CurrentPageType == typeof(BlankPage) ? Visibility.Collapsed : Visibility.Visible);
                Header.Visibility = MasterDetail.CurrentState == MasterDetailState.Expanded ? Visibility.Visible : Visibility.Collapsed;
                StateLabel.Visibility = MasterDetail.CurrentState == MasterDetailState.Expanded ? Visibility.Visible : Visibility.Collapsed;
            }

            UpdatePaneToggleButtonVisibility();

            ChatsList.UpdateViewState(MasterDetail.CurrentState);
            UpdateChatListEmojiPlayback();
        }

        private void UpdateChatListEmojiPlayback(Type destinationPageType = null)
        {
            var currentPageType = destinationPageType ?? MasterDetail?.NavigationService?.CurrentPageType;
            var chatListActive = SelectedRootTab == 0 &&
                (MasterDetail.CurrentState != MasterDetailState.Minimal || currentPageType == typeof(BlankPage));
            InlineEmojiPlayback.SetChatListActive(chatListActive);
        }

        private void UpdatePaneToggleButtonVisibility()
        {
            UpdatePhoneNavigation();
            var drawerEnabled = MasterDetail.CurrentState != MasterDetailState.Minimal || IsLandscapeWindow;
            ChatMore.Visibility = !drawerEnabled && SelectedRootTab == 0 ? Visibility.Visible : Visibility.Collapsed;
            Root?.SetDrawerEnabled(drawerEnabled);

            SetHomePaneToggleVisibility(EvalutatePaneToggleButtonVisibility());
        }

        private void SetHomePaneToggleVisibility(Visibility visibility)
        {
            Root?.SetPaneToggleButtonVisibility(visibility);
            UpdateHomeHeaderSpacing(visibility);
        }

        private static bool IsLandscapeWindow
        {
            get
            {
                var bounds = Window.Current?.Bounds;
                return bounds.HasValue && bounds.Value.Width > bounds.Value.Height;
            }
        }

        private void UpdateHomeHeaderSpacing(Visibility visibility)
        {
            if (MainHeader != null)
                MainHeader.Padding = new Thickness(IsLandscapeWindow && visibility == Visibility.Visible ? 48 : 12, 0, 4, 0);
        }

        private void UpdateBackButtonVisibility()
        {
            // Root destinations are peers in the bottom navigation. A back arrow
            // on Contacts or Settings duplicates that navigation and shifts the
            // shared title; reserve it for temporary in-page modes only.
            if (FolderPanel.Visibility == Visibility.Visible || SearchField.Visibility == Visibility.Visible)
            {
                BackButton.Visibility = Visibility.Visible;
            }
            else
            {
                BackButton.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdatePhoneNavigation()
        {
            if (PhoneNavigation == null || ChatsList == null || MasterDetail.NavigationService == null) return;

            var phone = MasterDetail.CurrentState == MasterDetailState.Minimal;
            var show = phone && _folderPagerInitialized &&
                MasterDetail.NavigationService.CurrentPageType == typeof(BlankPage) &&
                SearchField.Visibility != Visibility.Visible && FolderPanel.Visibility != Visibility.Visible &&
                (GlobalGroupCallPanel == null || GlobalGroupCallPanel.Visibility != Visibility.Visible) &&
                ChatsList.SelectionMode2 != ListViewSelectionMode.Multiple &&
                (!_folderListLoaded || FolderList.SelectionMode2 != ListViewSelectionMode.Multiple);
            PhoneNavigation.Visibility = show ? Visibility.Visible : Visibility.Collapsed;

            if (show)
            {
                var section = SelectedRootTab;
                PhoneChatsTab.IsChecked = section == 0;
                PhoneContactsTab.IsChecked = section == 1;
                PhoneCallsTab.IsChecked = section == 2;
                PhoneSettingsTab.IsChecked = section == 3;
            }
        }

        private void PhoneSection_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is RadioButton tab) || !int.TryParse(tab.Tag as string, out var section) || section == SelectedRootTab) return;

            switch (section)
            {
                case 0: NavigationView_ItemClick(RootDestination.Chats); break;
                case 1: NavigationView_ItemClick(RootDestination.Contacts); break;
                case 2: NavigationView_ItemClick(RootDestination.Calls); break;
                case 3: NavigationView_ItemClick(RootDestination.Settings); break;
            }
        }

        private void UpdateListViewsSelectedItem(long chatId)
        {
            ViewModel.Chats.SelectedItem = chatId;

            var dialog = ViewModel.Chats.Items.FirstOrDefault(x => x.Id == chatId);
            if (ViewModel.Chats.SelectionMode != ListViewSelectionMode.Multiple)
            {
                ChatsList.SelectedItem2 = dialog;
            }

            var folder = ViewModel.Folder;
            if (folder == null)
            {
                return;
            }

            folder.SelectedItem = chatId;

            dialog = folder.Items.FirstOrDefault(x => x.Id == chatId);
            if (_folderListLoaded && folder.SelectionMode != ListViewSelectionMode.Multiple)
            {
                FolderList.SelectedItem2 = dialog;
            }
        }

        private void SetTitleBarVisibility(Visibility visibility)
        {
            MasterDetail.IsBlank = visibility == Visibility.Collapsed;
            VisualStateManager.GoToState(this, visibility == Visibility.Collapsed ? "Normal" : "TitleBar", false);
        }

        public Visibility EvalutatePaneToggleButtonVisibility()
        {
            var currentPageType = MasterDetail?.NavigationService?.CurrentPageType;
            var singlePaneDetailVisible = MasterDetail?.CurrentState == MasterDetailState.Minimal &&
                (!IsLandscapeWindow || currentPageType != typeof(BlankPage));
            var hidden = MasterDetail == null || singlePaneDetailVisible ||
                currentPageType == typeof(MiniAppPage) ||
                BackButton?.Visibility == Visibility.Visible || SearchField?.Visibility == Visibility.Visible ||
                GlobalGroupCallPanel?.Visibility == Visibility.Visible ||
                ChatsList?.SelectionMode2 == ListViewSelectionMode.Multiple ||
                FolderList?.SelectionMode2 == ListViewSelectionMode.Multiple;
            var visibility = hidden ? Visibility.Collapsed : Visibility.Visible;
            UpdateHomeHeaderSpacing(visibility);
            return visibility;
        }

        private void ListView_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (ViewModel.Chats.SelectionMode == ListViewSelectionMode.Multiple && e.ClickedItem is Chat chat)
            {
                if (ViewModel.Chats.SelectedItems.Contains(chat))
                {
                    ViewModel.Chats.SelectedItems.Remove(chat);
                }
                else
                {
                    ViewModel.Chats.SelectedItems.Add(chat);
                }

                if (ViewModel.Chats.SelectedItems.IsEmpty())
                {
                    ViewModel.Chats.SelectionMode = MasterDetail.CurrentState == MasterDetailState.Minimal
                        ? ListViewSelectionMode.None
                        : ListViewSelectionMode.Single;
                }
            }
            else
            {
                Navigate(e.ClickedItem);
            }
        }

        public async void Navigate(object item)
        {
            if (item is TLCallGroup callGroup)
            {
                item = callGroup.Message;
            }

            if (item is Message message)
            {
                ViewModel.Chats.SelectedItem = message.ChatId;

                MasterDetail.NavigationService.NavigateToChat(message.ChatId, message: message.Id, force: false);
            }
            else
            {
                // Hide and invalidate the search before clearing its text.
                // Otherwise TextChanged starts a fresh top-chats request as
                // the bot opens, retaining its results under the Mini App.
                Search_LostFocus(null, null);
                SearchField.Text = string.Empty;
            }

            if (item is TLCallGroup group)
            {
                item = group.Message;
            }
            else if (item is SearchResult result)
            {
                if (result.Chat != null)
                {
                    item = result.Chat;
                    ViewModel.ProtoService.Send(new AddRecentlyFoundChat(result.Chat.Id));
                }
                else
                {
                    item = result.User;
                }
            }

            //if (item is TLMessageCommonBase message)
            //{
            //    if (message.Parent != null)
            //    {
            //        MasterDetail.NavigationService.NavigateToDialog(message.Parent, message.Id);
            //    }
            //}
            //else
            //{
            //    SearchField.Text = string.Empty;
            //}

            if (item is User user)
            {
                // Search can return a user even when its private chat is
                // already cached. Open that chat without a TDLib round trip.
                if (_cacheService.TryGetChatFromUser(user.Id, out Chat cachedChat))
                {
                    item = cachedChat;
                }
                else
                {
                    var response = await ViewModel.ProtoService.SendAsync(new CreatePrivateChat(user.Id, false));
                    if (response is Chat createdChat)
                        item = createdChat;
                }
            }

            if (item is Chat chat)
            {
                ViewModel.Chats.SelectedItem = chat.Id;

                var folder = ViewModel.Folder;
                if (folder != null)
                {
                    folder.SelectedItem = chat.Id;
                }

                if (chat.Type is ChatTypeSupergroup super)
                {
                    // Telegram Android opens TopicsFragment only while the
                    // current account is in "view as topics" mode. TDLib
                    // keeps that preference on Chat and syncs it across the
                    // user's sessions. Use the cached preference immediately
                    // instead of waiting for GetSupergroup before navigation.
                    if (chat.ViewAsTopics)
                    {
                        MasterDetail.NavigationService.Navigate(typeof(ForumTopicsPage), chat.Id);
                        MasterDetail.NavigationService.GoBackAt(0, false);
                        return;
                    }
                }

                MasterDetail.NavigationService.NavigateToChat(chat, force: false);
                MasterDetail.NavigationService.GoBackAt(0, false);
            }
        }

        private async void ListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateManage();

            var listView = sender as ListView;
            if (listView.SelectedItem != null)
            {
                //listView.ScrollIntoView(listView.SelectedItem);
            }
            else
            {
                // Find another solution
                await Task.Delay(500);
                UpdateListViewsSelectedItem(MasterDetail.NavigationService.GetPeerFromBackStack());
            }
        }

        private void SelectedItems_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            UpdateManage();
        }

        private void InitializeSearch()
        {
            if (_searchInitialized) return;
            _searchInitialized = true;

            var observable = Observable.FromEventPattern<TextChangedEventArgs>(SearchField, "TextChanged");
            var throttled = observable.Throttle(TimeSpan.FromMilliseconds(Constants.TypingTimeout)).ObserveOnDispatcher().Subscribe(async x =>
            {
                if (SearchField.Visibility != Visibility.Visible) return;
                if (SelectedRootTab == 0)
                {
                    var items = ViewModel.Chats.Search;
                    if (items != null && string.Equals(SearchField.Text, items.Query))
                    {
                        await items.LoadMoreItemsAsync(2);
                        if (SearchField.Visibility != Visibility.Visible || !ReferenceEquals(ViewModel.Chats.Search, items)) return;
                        await items.LoadMoreItemsAsync(3);
                        if (SearchField.Visibility != Visibility.Visible || !ReferenceEquals(ViewModel.Chats.Search, items)) return;
                        await items.LoadMoreItemsAsync(4);
                    }
                }
                else if (SelectedRootTab == 1)
                {
                    var items = ViewModel.Contacts.Search;
                    if (items != null && string.Equals(SearchField.Text, items.Query))
                    {
                        await items.LoadMoreItemsAsync(1);
                        await items.LoadMoreItemsAsync(2);
                    }
                }
                else if (SelectedRootTab == 3)
                {
                    var items = ViewModel.Contacts.Search;
                    if (items != null && string.Equals(SearchField.Text, items.Query))
                    {
                        await items.LoadMoreItemsAsync(1);
                        await items.LoadMoreItemsAsync(2);
                    }
                }
            });
        }

#region Context menu

        private void TopChat_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var chat = element.Tag as Chat;

            flyout.CreateFlyoutItem(_ => true, ViewModel.Chats.TopChatDeleteCommand, chat, Strings.Resources.Delete, new FontIcon { Glyph = Icons.Delete });

            args.ShowAt(flyout, element);
        }

        private void Call_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var call = element.Tag as TLCallGroup;

            flyout.CreateFlyoutItem(_ => true, ViewModel.Calls.CallDeleteCommand, call, Strings.Resources.Delete, new FontIcon { Glyph = Icons.Delete });

            args.ShowAt(flyout, element);
        }




        private Visibility CallDelete_Loaded(TLCallGroup group)
        {
            return Visibility.Visible;
        }

#endregion

#region Binding

        private string ConvertGeoLive(int count, IList<Message> items)
        {
            //if (count > 1)
            //{
            //    return string.Format("sharing to {0} chats", count);
            //}
            //else if (count == 1 && items[0].Parent is ITLDialogWith with)
            //{
            //    return string.Format("sharing to {0}", with.DisplayName);
            //}

            return null;
        }

        private string ConvertSortedBy(bool epoch)
        {
            return epoch ? Strings.Resources.SortedByLastSeen : Strings.Resources.SortedByName;
        }

#endregion

        private void NewContact_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(UserCreatePage));
        }

        private void Pivot_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ViewModel == null || MasterDetail.NavigationService == null) return;
            MasterDetail.AllowCompact = MasterDetail.NavigationService.CurrentPageType != typeof(BlankPage) && SelectedRootTab == 0;
            
            switch (SelectedRootTab)
            {
                case 0:
                    Root?.SetSelectedIndex(RootDestination.Chats);
                    break;
                case 1:
                    EnsureContactsTabView();
                    Root?.SetSelectedIndex(RootDestination.Contacts);
                    break;
                case 2:
                    EnsureCallsTabView();
                    Root?.SetSelectedIndex(RootDestination.Calls);
                    break;
                case 3:
                    EnsureSettingsView();
                    Root?.SetSelectedIndex(RootDestination.Settings);
                    break;
            }


            SearchField.Text = string.Empty;
            SearchField.Visibility = Visibility.Collapsed;
            UpdateClientLogoVisibility();

            UpdateBackButtonVisibility();

            UpdateHeader();
            UpdatePaneToggleButtonVisibility();

            try
            {
                SearchReset();
                DisableRootPivotSwipe();
            }
            catch { }

            MasterDetail.NavigationService.GoBackAt(0);

            for (int i = 0; i < ViewModel.Children.Count; i++)
            {
                if (ViewModel.Children[i] is IChildViewModel child)
                {
                    if (i == SelectedRootTab)
                    {
                        child.Activate();
                    }
                    else
                    {
                        child.Deactivate();
                    }
                }
            }
        }

        private void UpdateHeader()
        {
            if (SettingsHost != null)
            {
                SettingsHost.Visibility = SelectedRootTab == 3 ? Visibility.Visible : Visibility.Collapsed;
            }

            ChatsOptions.Visibility = SelectedRootTab == 0 ? Visibility.Visible : Visibility.Collapsed;
            ContactsOptions.Visibility = SelectedRootTab == 1 ? Visibility.Visible : Visibility.Collapsed;
            SettingsOptions.Visibility = SelectedRootTab == 3 ? Visibility.Visible : Visibility.Collapsed;
            CallsFilterHeader.Visibility = SelectedRootTab == 2 ? Visibility.Visible : Visibility.Collapsed;
            // Keep one title element for every root tab so text metrics and
            // placement stay identical when switching between Chats/Contacts/
            // Calls/Settings.
            ClientTitle.Text = SelectedRootTab == 2
                ? Strings.Resources.Calls
                : SelectedRootTab == 0 && _isArchiveView
                    ? Strings.Resources.ArchivedChats
                    : "Amugram";
            ClientTitle.Visibility = Visibility.Visible;
            UpdateClientLogoVisibility();
            ChatTabsSearch.Visibility = SelectedRootTab == 2 ? Visibility.Collapsed : Visibility.Visible;
            RootSearchIcon.Visibility = ChatTabsSearch.Visibility;
            // The folder pager hosts Calls inside the chat panel. Hide the
            // entire search surface there so its border and margin do not
            // reserve an empty row above the call history.
            ChatSearchPanel.Visibility = SelectedRootTab == 2 || _searchHidRootHeader ||
                (SelectedRootTab == 0 && _chatSearchCompact) ? Visibility.Collapsed : Visibility.Visible;

            SearchField.PlaceholderText = SelectedRootTab == 3 ? Strings.Resources.SearchInSettings : Strings.Resources.Search;

            switch (SelectedRootTab)
            {
                case 0:
                    ChatTabsSearch.Content = $"{Strings.Resources.Search} ({Strings.Additional.Chats})";
                    break;
                case 1:
                    ChatTabsSearch.Content = $"{Strings.Resources.Search} ({Strings.Resources.Contacts})";
                    break;
                case 2:
                    ChatTabsSearch.Content = $"{Strings.Resources.Search} ({Strings.Resources.Calls})";
                    break;
                case 3:
                    ChatTabsSearch.Content = Strings.Resources.SearchInSettings;
                    break;
            }

            UpdateChatSearchHeaderVisibility(_storiesScrollViewer?.VerticalOffset ?? 0);
        }

        #region Search

        private bool _searchCollapsed = true;

        private void ShowHideSearch(bool show)
        {
            if ((show && DialogsPanel.Visibility == Visibility.Collapsed) || (!show && (DialogsPanel.Visibility == Visibility.Visible || _searchCollapsed)))
            {
                return;
            }

            if (show)
            {
                _searchCollapsed = false;
            }
            else
            {
                _searchCollapsed = true;
            }

            DialogsPanel.Visibility = Visibility.Visible;

            var chats = ElementCompositionPreview.GetElementVisual(DialogsPanel);
            var panel = ElementCompositionPreview.GetElementVisual(DialogsSearchPanel);

            chats.CenterPoint = panel.CenterPoint = new Vector3((float)DialogsPanel.ActualWidth / 2, (float)DialogsPanel.ActualHeight / 2, 0);

            var batch = panel.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                if (show)
                {
                    _searchCollapsed = false;
                    DialogsPanel.Visibility = Visibility.Collapsed;
                }
            };

            var scale1 = panel.Compositor.CreateVector3KeyFrameAnimation();
            scale1.InsertKeyFrame(show ? 0 : 1, new Vector3(1.05f, 1.05f, 1));
            scale1.InsertKeyFrame(show ? 1 : 0, new Vector3(1));
            scale1.Duration = TimeSpan.FromMilliseconds(200);

            var scale2 = panel.Compositor.CreateVector3KeyFrameAnimation();
            scale2.InsertKeyFrame(show ? 0 : 1, new Vector3(1));
            scale2.InsertKeyFrame(show ? 1 : 0, new Vector3(0.95f, 0.95f, 1));
            scale2.Duration = TimeSpan.FromMilliseconds(200);

            var opacity1 = panel.Compositor.CreateScalarKeyFrameAnimation();
            opacity1.InsertKeyFrame(show ? 0 : 1, 0);
            opacity1.InsertKeyFrame(show ? 1 : 0, 1);
            opacity1.Duration = TimeSpan.FromMilliseconds(200);

            var opacity2 = panel.Compositor.CreateScalarKeyFrameAnimation();
            opacity2.InsertKeyFrame(show ? 0 : 1, 1);
            opacity2.InsertKeyFrame(show ? 1 : 0, 0);
            opacity2.Duration = TimeSpan.FromMilliseconds(200);

            panel.StartAnimation("Scale", scale1);
            panel.StartAnimation("Opacity", opacity1);

            chats.StartAnimation("Scale", scale2);
            chats.StartAnimation("Opacity", opacity2);

            batch.End();
        }

        private bool _searchHidRootHeader;

        private void Search_Click(object sender, RoutedEventArgs e)
        {
            StartupDiagnostics.Stage("Main.search.begin");
            EnsureSearchPanelLoaded();
            InitializeSearch();
            StartupDiagnostics.Stage("Main.search.done");

            MainHeader.Visibility = Visibility.Collapsed;
            ClientLogo.Visibility = Visibility.Collapsed;
            if (ChatSearchPanel != null)
            {
                _searchHidRootHeader = true;
                ChatSearchPanel.Visibility = Visibility.Collapsed;
            }
            SearchField.Visibility = Visibility.Visible;
            RefreshStoriesPeek();
            UpdateBackButtonVisibility();
            UpdatePaneToggleButtonVisibility();

            // Wait for the newly visible input to participate in the layout before
            // requesting keyboard focus. On Mobile, focusing it in the same click
            // that reveals it can leave the search page open without the keyboard.
            Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (SearchField.Visibility == Visibility.Visible)
                {
                    SearchField.Focus(FocusState.Keyboard);
                }
            });
            Search_TextChanged(null, null);
        }

        private void Search_LostFocus(object sender, RoutedEventArgs e)
        {
            MainHeader.Visibility = Visibility.Visible;
            UpdateClientLogoVisibility();
            SearchField.Visibility = Visibility.Collapsed;
            if (_searchHidRootHeader)
            {
                _searchHidRootHeader = false;
                ChatSearchPanel.Visibility = SelectedRootTab == 2 || (SelectedRootTab == 0 && _chatSearchCompact)
                    ? Visibility.Collapsed : Visibility.Visible;
            }
            RefreshStoriesPeek();
            UpdateBackButtonVisibility();
            UpdatePaneToggleButtonVisibility();

            DisableRootPivotSwipe();
            MasterDetail.AllowCompact = MasterDetail.NavigationService.CurrentPageType != typeof(BlankPage) && SelectedRootTab == 0;

            SearchReset();
        }

        private int _searchRevision;

        private async void Search_TextChanged(object sender, TextChangedEventArgs e)
        {
            var revision = ++_searchRevision;
            var query = SearchField.Text;
            var tab = SelectedRootTab;
            if (SearchField.Visibility != Visibility.Visible ||
                (SearchField.FocusState == FocusState.Unfocused && string.IsNullOrWhiteSpace(SearchField.Text)))
            {
                return;
            }

            rpMasterTitlebar.IsLocked = true;
            FolderPager.IsLocked = true;
            MasterDetail.AllowCompact = false;

            if (SelectedRootTab == 0)
            {
                //DialogsPanel.Visibility = Visibility.Collapsed;
                ShowHideSearch(true);

                if (string.IsNullOrEmpty(SearchField.Text))
                {
                    ViewModel.Chats.SearchMessagesChatType = SearchMessagesChatType.All;
                }

                if (ViewModel.Chats.SearchFilters.IsEmpty() && string.IsNullOrEmpty(SearchField.Text))
                {
                    var top = ViewModel.Chats.TopChats = new TopChatsCollection(ViewModel.ProtoService, new TopChatCategoryUsers(), 30);
                    await top.LoadMoreItemsAsync(0);
                    if (revision != _searchRevision || tab != SelectedRootTab) return;
                }
                else
                {
                    ViewModel.Chats.TopChats = null;
                }

                var items = ViewModel.Chats.Search = new SearchChatsCollection(ViewModel.ProtoService, query, ViewModel.Chats.SearchFilters, messagesChatType: ViewModel.Chats.SearchMessagesChatType);

                // Fast local results now; remote/public/message search is already
                // performed by InitializeSearch() after the typing debounce.
                for (uint phase = 0; phase <= 1; phase++)
                {
                    await items.LoadMoreItemsAsync(phase);

                    if (revision != _searchRevision || tab != SelectedRootTab || !ReferenceEquals(ViewModel.Chats.Search, items))
                    {
                        return;
                    }
                }
            }
            else if (SelectedRootTab == 1)
            {
                if (string.IsNullOrWhiteSpace(SearchField.Text))
                {
                    SearchReset();
                }
                else
                {
                    ContactsPanel.Visibility = Visibility.Collapsed;

                    var items = ViewModel.Contacts.Search = new SearchUsersCollection(ViewModel.ProtoService, SearchField.Text);
                    await items.LoadMoreItemsAsync(0);
                }
            }
            else if (SelectedRootTab == 3)
            {
                if (string.IsNullOrWhiteSpace(SearchField.Text))
                {
                    SearchReset();
                }
                else
                {
                    var settings = EnsureSettingsView();
                    if (settings != null) settings.Visibility = Visibility.Collapsed;

                    ViewModel.Settings.Search(SearchField.Text);
                }
            }
        }

        private void SearchReset()
        {
            ++_searchRevision;
            //DialogsPanel.Visibility = Visibility.Visible;
            ShowHideSearch(false);
            if (ContactsPanel != null) ContactsPanel.Visibility = Visibility.Visible;
            if (SettingsView != null) SettingsView.Visibility = Visibility.Visible;

            ViewModel.Chats.SearchFilters.Clear();
            ViewModel.Chats.TopChats = null;
            ViewModel.Chats.Search = null;
            ViewModel.Contacts.Search = null;
            ViewModel.Settings.Results.Clear();
        }

        private async void Search_KeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (SelectedRootTab == 0 && e.Key == Windows.System.VirtualKey.Back)
            {
                if (SearchField.SelectionStart == 0 && SearchField.SelectionLength == 0)
                {
                    if (ViewModel.Chats.SearchFilters?.Count > 0)
                    {
                        e.Handled = true;
                        ++_searchRevision;
                        ViewModel.Chats.SearchFilters.RemoveAt(ViewModel.Chats.SearchFilters.Count - 1);

                        var items = ViewModel.Chats.Search = new SearchChatsCollection(ViewModel.ProtoService, SearchField.Text, ViewModel.Chats.SearchFilters, messagesChatType: ViewModel.Chats.SearchMessagesChatType);
                        for (uint phase = 0; phase <= 4; phase++)
                        {
                            await items.LoadMoreItemsAsync(phase);
                            if (!ReferenceEquals(ViewModel.Chats.Search, items))
                            {
                                return;
                            }
                        }

                        return;
                    }
                }
            }

            var activePanel = SelectedRootTab == 0 ? DialogsPanel : ContactsPanel;
            var activeList = SelectedRootTab == 0 ? DialogsSearchListView : ContactsSearchListView;
            var activeResults = SelectedRootTab == 0 ? ChatsResults : ContactsResults;

            if (activePanel.Visibility == Visibility.Visible)
            {
                return;
            }

            if (e.Key == Windows.System.VirtualKey.Up || e.Key == Windows.System.VirtualKey.Down)
            {
                var index = e.Key == Windows.System.VirtualKey.Up ? -1 : 1;
                var next = activeList.SelectedIndex + index;
                if (next >= 0 && next < activeResults?.View.Count)
                {
                    activeList.SelectedIndex = next;
                    activeList.ScrollIntoView(activeList.SelectedItem);
                }

                e.Handled = true;
            }
            else if (e.Key == Windows.System.VirtualKey.Enter)
            {
                var index = Math.Max(activeList.SelectedIndex, 0);
                var selectedItem = activeList.SelectedItem;
                if (selectedItem == null && index < activeList.Items.Count)
                {
                    selectedItem = activeList.Items[index];
                }

                var container = activeList.ContainerFromIndex(index) as ListViewItem;
                var invoked = false;
                if (container != null)
                {
                    var peer = new ListViewItemAutomationPeer(container);
                    var invokeProv = peer.GetPattern(PatternInterface.Invoke) as IInvokeProvider;
                    if (invokeProv != null)
                    {
                        invokeProv.Invoke();
                        invoked = true;
                    }
                }

                // Virtualized rows may not have a container immediately after
                // Up/Down changed selection. Keep Enter functional in that case
                // by routing the selected result through the same navigation
                // method used by a touch click.
                if (!invoked && selectedItem != null)
                {
                    Navigate(selectedItem);
                }

                e.Handled = true;
            }
        }

#endregion

        private void Lock_Click(object sender, RoutedEventArgs e)
        {
            if (!ViewModel.Passcode.IsEnabled)
            {
                return;
            }

            Lock.IsChecked = !Lock.IsChecked;

            if (Lock.IsChecked == true)
            {
                ViewModel.Passcode.Lock();

                if (UIViewSettings.GetForCurrentView().UserInteractionMode == UserInteractionMode.Mouse)
                {
                    App.ShowPasscode();
                }

                Automation.SetToolTip(Lock, Strings.Resources.AccDescrPasscodeUnlock);
            }
            else
            {
                Automation.SetToolTip(Lock, Strings.Resources.AccDescrPasscodeLock);
            }
        }

        private void EditPhoto_Click(object sender, RoutedEventArgs e)
        {
            EnsureSettingsView()?.EditPhoto_Click(sender, e);
        }

        private void OnUpdate(object sender, EventArgs e)
        {
            Bindings.Update();
        }

        private void DialogsSearchListView_ChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new TextListViewItem();
                args.ItemContainer.Style = DialogsSearchListView.ItemContainerStyle;
                args.ItemContainer.ContextRequested += RecentSearch_ContextRequested;
            }

            args.ItemContainer.ContentTemplate = DialogsSearchListView.ItemTemplateSelector.SelectTemplate(args.Item, args.ItemContainer);
            args.IsContainerPrepared = true;
        }

        private void RecentSearch_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var collection = ViewModel.Chats.Search;
            var container = sender as ListViewItem;
            if (!string.IsNullOrEmpty(collection?.Query) || collection == null ||
                !(container?.Content is SearchResult result) || result.Chat == null || !collection.Local.Contains(result)) return;
            var chatId = result.Chat.Id;
            var flyout = new MenuFlyout();
            var remove = new MenuFlyoutItem { Text = Strings.Resources.DeleteFromRecent, Icon = new SymbolIcon(Symbol.Delete) };
            remove.Click += async (s, e) =>
            {
                try
                {
                    var chat = result.Chat;
                    var title = ViewModel.ProtoService.GetTitle(chat);
                    var alert = ViewModel.ProtoService.TryGetUser(chat, out User user)
                        ? Strings.Resources.ClearSearchSingleUserAlertText
                        : Strings.Resources.ClearSearchSingleChatAlertText;
                    var confirm = await MessagePopup.ShowAsync(
                        string.Format(alert, title),
                        Strings.Resources.ClearSearchSingleAlertTitle,
                        Strings.Resources.ClearSearchRemove,
                        Strings.Resources.Cancel);
                    if (confirm != ContentDialogResult.Primary ||
                        !ReferenceEquals(ViewModel.Chats.Search, collection) ||
                        !string.IsNullOrEmpty(collection.Query))
                    {
                        return;
                    }

                    var response = await ViewModel.ProtoService.SendAsync(new RemoveRecentlyFoundChat(chatId));
                    if (response is Error error) throw new InvalidOperationException(error.Message);
                    if (ReferenceEquals(ViewModel.Chats.Search, collection))
                    {
                        collection.RemoveRecentChat(chatId);
                    }
                }
                catch (Exception ex) { await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK); }
            };
            flyout.Items.Add(remove);
            args.ShowAt(flyout, container);
        }

        private void DialogsSearchListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.Item is SearchResult result)
            {
                var content = args.ItemContainer.ContentTemplateRoot as Grid;
                if (content == null)
                {
                    return;
                }

                if (args.Phase == 0)
                {
                    var grid = content.Children[1] as Grid;

                    var title = grid.Children[0] as TextBlock;
                    title.Style = App.Current.Resources[result?.Chat?.Type is ChatTypeSecret ? "SecretBodyTextBlockStyle" : "BodyTextBlockStyle"] as Style;

                    if (result.Chat != null)
                    {
                        EmojiFontFallback.ApplySelectedEmoji(title, ViewModel.ProtoService.GetTitle(result.Chat));
                    }
                    else if (result.User != null)
                    {
                        EmojiFontFallback.ApplySelectedEmoji(title, result.User.GetFullName());
                    }

                    var verified = grid.Children[1] as FrameworkElement;

                    if (result.User != null || result.Chat.Type is ChatTypePrivate || result.Chat.Type is ChatTypeSecret)
                    {
                        var user = result.User ?? ViewModel.ProtoService.GetUser(result.Chat);
                        verified.Visibility = user != null && (user.VerificationStatus?.IsVerified == true) ? Visibility.Visible : Visibility.Collapsed;
                    }
                    else if (result.Chat != null && result.Chat.Type is ChatTypeSupergroup supergroup)
                    {
                        var group = ViewModel.ProtoService.GetSupergroup(supergroup.SupergroupId);
                        verified.Visibility = group != null && (group.VerificationStatus?.IsVerified == true) ? Visibility.Visible : Visibility.Collapsed;
                    }
                    else
                    {
                        verified.Visibility = Visibility.Collapsed;
                    }
                }
                else if (args.Phase == 1)
                {
                    var subtitle = content.Children[2] as TextBlock;
                    if (result.User != null || result.Chat != null && (result.Chat.Type is ChatTypePrivate privata || result.Chat.Type is ChatTypeSecret))
                    {
                        var user = result.User ?? ViewModel.ProtoService.GetUser(result.Chat);
                        if (result.IsPublic)
                        {
                            subtitle.Text = $"@{user.GetActiveUsername()}";
                        }
                        else
                        {
                            subtitle.Text = LastSeenConverter.GetLabel(user, true);
                        }
                    }
                    else if (result.Chat != null && result.Chat.Type is ChatTypeSupergroup super)
                    {
                        var supergroup = ViewModel.ProtoService.GetSupergroup(super.SupergroupId);
                        if (result.IsPublic)
                        {
                            if (supergroup.MemberCount > 0)
                            {
                                subtitle.Text = string.Format("@{0}, {1}", supergroup.GetActiveUsername(), Locale.Declension(supergroup.IsChannel ? "Subscribers" : "Members", supergroup.MemberCount));
                            }
                            else
                            {
                                subtitle.Text = $"@{supergroup.GetActiveUsername()}";
                            }
                        }
                        else if (supergroup.MemberCount > 0)
                        {
                            subtitle.Text = Locale.Declension(supergroup.IsChannel ? "Subscribers" : "Members", supergroup.MemberCount);
                        }
                        else
                        {
                            subtitle.Text = string.Empty;
                        }
                    }
                    else
                    {
                        subtitle.Text = string.Empty;
                    }

                    if (ApiInfo.CanUseTextHighlighters)
                    {
                        if (subtitle.Text.StartsWith($"@{result.Query}", StringComparison.OrdinalIgnoreCase))
                        {
                            var highligher = new TextHighlighter();
                            highligher.Foreground = new SolidColorBrush(Colors.Red);
                            highligher.Background = new SolidColorBrush(Colors.Transparent);
                            highligher.Ranges.Add(new Windows.UI.Xaml.Documents.TextRange { StartIndex = 1, Length = result.Query.Length });

                            subtitle.TextHighlighters.Add(highligher);
                        }
                        else
                        {
                            subtitle.TextHighlighters.Clear();
                        }
                    }
                }
                else if (args.Phase == 2)
                {
                    var photo = content.Children[0] as ProfilePicture;
                    if (result.Chat != null)
                    {
                        photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, result.Chat, 36);
                    }
                    else if (result.User != null)
                    {
                        photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, result.User, 36);
                    }
                }

                if (args.Phase < 2)
                {
                    args.RegisterUpdateCallback(DialogsSearchListView_ContainerContentChanging);
                }
            }
            else if (args.Item is Message message)
            {
                var content = args.ItemContainer.ContentTemplateRoot as ChatCell;
                if (content == null)
                {
                    return;
                }

                content.UpdateMessage(ViewModel.ProtoService, ViewModel.Chats, message);
            }

            args.Handled = true;
        }

        private void UsersListView_ChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new TextListViewItem();
                args.ItemContainer.Style = UsersListView.ItemContainerStyle;
                args.ItemContainer.ContentTemplate = UsersListView.ItemTemplate;
            }

            args.IsContainerPrepared = true;
        }

        private void UsersListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                //var photo = content.Children[0] as ProfilePicture;
                //photo.Source = null;

                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as Grid;
            var user = args.Item as User;

            if (args.Phase == 0)
            {
                var title = content.Children[1] as TextBlock;
                EmojiFontFallback.ApplySelectedEmoji(title, user.GetFullName());
            }
            else if (args.Phase == 1)
            {
                var subtitle = content.Children[2] as TextBlock;
                subtitle.Text = LastSeenConverter.GetLabel(user, false);
                subtitle.Foreground = App.Current.Resources[user.Status is UserStatusOnline ? "SystemControlForegroundAccentBrush" : "SystemControlDisabledChromeDisabledLowBrush"] as Brush;
            }
            else if (args.Phase == 2)
            {
                var photo = content.Children[0] as ProfilePicture;
                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);
            }

            if (args.Phase < 2)
            {
                args.RegisterUpdateCallback(UsersListView_ContainerContentChanging);
            }

            args.Handled = true;
        }

        private void Settings_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            string GetPath(SettingsSearchEntry item)
            {
                if (item.Parent != null)
                {
                    return GetPath(item.Parent) + " > " + item.Text;
                }

                return item.Text;
            }

            var entry = args.Item as SettingsSearchEntry;
            var button = args.ItemContainer.ContentTemplateRoot as BadgeButton;
            button.Command = ViewModel.Settings.NavigateCommand;
            button.CommandParameter = entry;

            button.Content = entry.Text;
            button.Glyph = entry.Glyph ?? string.Empty;

            if (entry.Parent == null)
            {
                button.Badge = null;
                button.BadgeVisibility = Visibility.Collapsed;
            }
            else
            {
                button.Badge = GetPath(entry.Parent);
                button.BadgeVisibility = Visibility.Visible;
            }

            args.Handled = true;
        }

        private void ContactsSearchListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                //var photo = content.Children[0] as ProfilePicture;
                //photo.Source = null;

                return;
            }

            var result = args.Item as SearchResult;
            var chat = result.Chat;
            var user = result.User ?? ViewModel.ProtoService.GetUser(chat);

            if (user == null)
            {
                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as Grid;
            if (content == null)
            {
                return;
            }

            if (args.Phase == 0)
            {
                var title = content.Children[1] as TextBlock;
                EmojiFontFallback.ApplySelectedEmoji(title, user.GetFullName());
            }
            else if (args.Phase == 1)
            {
                var subtitle = content.Children[2] as TextBlock;
                if (result.IsPublic)
                {
                    subtitle.Text = $"@{user.GetActiveUsername()}";
                }
                else
                {
                    subtitle.Text = LastSeenConverter.GetLabel(user, true);
                }

                if (ApiInfo.CanUseTextHighlighters)
                {
                    if (subtitle.Text.StartsWith($"@{result.Query}", StringComparison.OrdinalIgnoreCase))
                    {
                        var highligher = new TextHighlighter();
                        highligher.Foreground = new SolidColorBrush(Colors.Red);
                        highligher.Background = new SolidColorBrush(Colors.Transparent);
                        highligher.Ranges.Add(new Windows.UI.Xaml.Documents.TextRange { StartIndex = 1, Length = result.Query.Length });

                        subtitle.TextHighlighters.Add(highligher);
                    }
                    else
                    {
                        subtitle.TextHighlighters.Clear();
                    }
                }
            }
            else if (args.Phase == 2)
            {
                var photo = content.Children[0] as ProfilePicture;
                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);
            }

            if (args.Phase < 2)
            {
                args.RegisterUpdateCallback(ContactsSearchListView_ContainerContentChanging);
            }

            args.Handled = true;
        }

        private void TopChats_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as StackPanel;
            var chat = args.Item as Chat;

            args.ItemContainer.Tag = chat;
            content.Tag = chat;

            var grid = content.Children[0] as Grid;

            var photo = grid.Children[0] as ProfilePicture;
            var title = content.Children[1] as TextBlock;

            photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 48);
            EmojiFontFallback.ApplySelectedEmoji(title, ViewModel.ProtoService.GetTitle(chat, true));

            var badge = grid.Children[1] as Border;
            var text = badge.Child as TextBlock;

            badge.Visibility = chat.UnreadCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            text.Text = chat.UnreadCount.ToString();

            var user = ViewModel.CacheService.GetUser(chat);
            if (user != null)
            {
                var online = grid.Children[2] as Border;
                online.Visibility = user.Status is UserStatusOnline ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void Calls_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            var content = args.ItemContainer.ContentTemplateRoot as CallCell;
            var call = args.Item as TLCallGroup;

            args.ItemContainer.Tag = call;
            content.Tag = call;
            if (call != null)
            {
                AutomationProperties.SetName(args.ItemContainer, call.ToString());
            }

            content.UpdateCall(ViewModel.ProtoService, call);
        }

        private void CallsFilter_Click(object sender, RoutedEventArgs e)
        {
            var filter = sender as RadioButton;
            if (filter == null || !(filter.Tag is string value)) return;

            bool missedOnly;
            if (bool.TryParse(value, out missedOnly))
            {
                CallsEmptyText.Text = missedOnly
                    ? LocaleService.Current.GetString("Additional.CallsEmptyMissed")
                    : Strings.Resources.NoCallLog;
                ViewModel.Calls.SetMissedOnly(missedOnly);
            }
        }

        private async void RetryContacts_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.Contacts.RetryAsync();
        }

        private async void RetryCalls_Click(object sender, RoutedEventArgs e)
        {
            await ViewModel.Calls.Items.RetryAsync();
        }

        public async void NavigationView_ItemClick(RootDestination destination)
        {
            if (destination == RootDestination.NewChat)
            {
                MasterDetail.NavigationService.Navigate(typeof(BasicGroupCreateStep1Page));
            }
            else if (destination == RootDestination.NewSecretChat)
            {
                ViewModel.CreateSecretChatCommand.Execute();
            }
            else if (destination == RootDestination.NewChannel)
            {
                MasterDetail.NavigationService.Navigate(typeof(ChannelCreateStep1Page));
            }
            else if (destination == RootDestination.Chats)
            {
                SelectedRootTab = 0;
                MasterDetail.Push(true);
            }
            else if (destination == RootDestination.Contacts)
            {
                EnsureContactsTabView();
                SelectedRootTab = 1;
                MasterDetail.Push(true);
            }
            else if (destination == RootDestination.Calls)
            {
                EnsureCallsTabView();
                SelectedRootTab = 2;
                MasterDetail.Push(true);
            }
            else if (destination == RootDestination.Settings)
            {
                // RootPage can expose its hamburger before MainPage's Loaded
                // callback has finished assembling the folder pager. Make this
                // entry path self-sufficient: ensure both the target section and
                // its lazy view exist before selecting it. Pivot_SelectionChanged
                // still covers swipe and direct pivot selection as usual.
                if (!_folderPagerInitialized) RebuildFolderPager();
                EnsureSettingsView();
                SelectedRootTab = 3;
                MasterDetail.Push(true);
            }
            else if (destination == RootDestination.InviteFriends)
            {
                MasterDetail.NavigationService.Navigate(typeof(InvitePage));
            }
            else if (destination == RootDestination.SavedMessages)
            {
                var response = await ViewModel.ProtoService.SendAsync(new CreatePrivateChat(ViewModel.CacheService.Options.MyId, false));
                if (response is Chat chat)
                {
                    MasterDetail.NavigationService.NavigateToChat(chat, force: false);
                }
            }
            else if (destination == RootDestination.News)
            {
                MessageHelper.NavigateToUsername(ViewModel.ProtoService, MasterDetail.NavigationService, "amugram_mobile", null, null, null, null);
            }
        }

        private void ComposeNewGroup_Click(object sender, RoutedEventArgs e) => NavigationView_ItemClick(RootDestination.NewChat);

        private void ComposeNewSecretChat_Click(object sender, RoutedEventArgs e) => NavigationView_ItemClick(RootDestination.NewSecretChat);

        private void ComposeNewChannel_Click(object sender, RoutedEventArgs e) => NavigationView_ItemClick(RootDestination.NewChannel);

        private void ChatMore_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is FrameworkElement anchor)) return;

            var menu = new MenuFlyout();
            void AddAction(string text, string glyph, RootDestination destination)
            {
                var item = new MenuFlyoutItem
                {
                    Text = text,
                    Icon = new FontIcon { Glyph = glyph }
                };
                item.Click += (source, args) => NavigationView_ItemClick(destination);
                menu.Items.Add(item);
            }

            AddAction(Strings.Resources.NewGroup, "\uE902", RootDestination.NewChat);
            AddAction(Strings.Resources.NewSecretChat, "\uE72E", RootDestination.NewSecretChat);
            AddAction(Strings.Resources.NewChannel, "\uE789", RootDestination.NewChannel);
            menu.Items.Add(new MenuFlyoutSeparator());
            AddAction(Strings.Resources.SavedMessages, "\uE8A5", RootDestination.SavedMessages);
            AddAction(Strings.Additional.News, "\uE789", RootDestination.News);

            var proxy = new MenuFlyoutItem
            {
                Text = Strings.Resources.ProxySettings,
                Icon = new FontIcon
                {
                    Glyph = _proxyMenuGlyph,
                    FontFamily = App.Current.Resources["TelegramThemeFontFamily"] as FontFamily
                }
            };
            proxy.Click += Proxy_Click;
            menu.Items.Add(proxy);

            menu.ShowAt(anchor);
        }

        private void Arrow_Click(object sender, RoutedEventArgs e)
        {
            var scrollViewer = ChatsList.GetScrollViewer();
            if (scrollViewer != null)
            {
                scrollViewer.ChangeView(null, 0, null);
            }
        }

        private void Proxy_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(SettingsProxiesPage));
        }

        private void ChatBackgroundPresenter_Loading(FrameworkElement sender, object args)
        {
            if (sender is ChatBackgroundPresenter presenter)
            {
                presenter.Update(ViewModel.SessionId, ViewModel.ProtoService, ViewModel.Aggregator);
            }
        }

        private void ChatsNearby_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(ChatsNearbyPage));
        }

        private void LogOut_Click(object sender, RoutedEventArgs e)
        {
            MasterDetail.NavigationService.Navigate(typeof(LogOutPage));
        }

        private void EditName_Click(object sender, RoutedEventArgs e)
        {
            EnsureSettingsView()?.EditName_Click(sender, e);
        }

        private ChatFilterViewModel ConvertFilter(ChatFilterViewModel filter)
        {
            ShowHideTopTabs(!ViewModel.Chats.Settings.IsLeftTabsEnabled && ViewModel.Filters.Count > 0);
            ShowHideLeftTabs(ViewModel.Chats.Settings.IsLeftTabsEnabled && ViewModel.Filters.Count > 0);
            ShowHideArchive(filter == null || filter.ChatList is ChatListMain);

            UpdateBackButtonVisibility();
            UpdatePaneToggleButtonVisibility();

            return filter;
        }

        private void ConvertFilterBack(object obj)
        {
            if (obj is ChatFilterViewModel filter)
            {
                ViewModel.SelectedFilter = filter;
                ConvertFilter(filter);
            }
        }

        private void SetFolder(ChatList chatList)
        {
            var hide = chatList is ChatListMain || chatList == null;
            var show = !hide;

            _isArchiveView = chatList is ChatListArchive;
            ViewModel.SetFolder(chatList);
            UpdateClientLogoVisibility();

            if (chatList is ChatListMain || chatList == null)
            {
                DisableRootPivotSwipe();
                ChatTabsSearch.Content = Strings.Resources.Search;
            }
            else if (chatList is ChatListArchive)
            {
                rpMasterTitlebar.IsLocked = true;
                FolderPager.IsLocked = true;
                ChatTabsSearch.Content = Strings.Resources.ArchivedChats;
            }

            if (show)
            {
                EnsureFolderListView();
            }
            else if (!_folderListLoaded)
            {
                // There is no folder surface to animate out before the first folder is opened.
                FolderPanel.Visibility = Visibility.Collapsed;
                UpdateBackButtonVisibility();
                UpdateHeader();
                UpdatePaneToggleButtonVisibility();
                return;
            }

            FolderPanel.Visibility = Visibility.Visible;

            UpdateBackButtonVisibility();
            UpdateHeader();
            UpdatePaneToggleButtonVisibility();

            var chats = ElementCompositionPreview.GetElementVisual(ChatsPanel);
            var folder = ElementCompositionPreview.GetElementVisual(FolderList);
            // The folder surface is initially collapsed. Create its composition
            // shadow only when the surface is first used.
            if (!_folderShadowAttached)
            {
                var folderShadow = DropShadowEx.Attach(FolderShadow, 20, 0.25f);
                folderShadow.RelativeSizeAdjustment = Vector2.One;
                _folderShadowAttached = true;
            }

            var shadow = ElementCompositionPreview.GetElementVisual(FolderShadow);

            var anim1 = chats.Compositor.CreateScalarKeyFrameAnimation();
            anim1.InsertKeyFrame(show ? 0 : 1, 0);
            anim1.InsertKeyFrame(show ? 1 : 0, -(float)(DialogsPanel.ActualWidth / 3));

            var anim2 = chats.Compositor.CreateScalarKeyFrameAnimation();
            anim2.InsertKeyFrame(show ? 0 : 1, (float)DialogsPanel.ActualWidth);
            anim2.InsertKeyFrame(show ? 1 : 0, 0);

            var anim3 = chats.Compositor.CreateScalarKeyFrameAnimation();
            anim3.InsertKeyFrame(show ? 0 : 1, 0);
            anim3.InsertKeyFrame(show ? 1 : 0, 1);

            var batch = chats.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                FolderPanel.Visibility = show
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                DisableRootPivotSwipe();

                chats.Offset = new Vector3();
                folder.Offset = new Vector3();
                shadow.Opacity = 0;

                UpdateBackButtonVisibility();
                UpdateHeader();
                UpdatePaneToggleButtonVisibility();
            };

            chats.StartAnimation("Offset.X", anim1);
            folder.StartAnimation("Offset.X", anim2);
            shadow.StartAnimation("Opacity", anim3);
            batch.End();
        }

        public void ArchivedChats_Click(object sender, RoutedEventArgs e)
        {
            SetFolder(new ChatListArchive());
        }

        private void ChatFilter_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            if (ViewModel == null)
            {
                return;
            }

            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var filter = ChatFilters?.ItemFromContainer(sender) as ChatFilterViewModel;

            if (filter == null)
            {
                filter = ChatFiltersSide.ItemFromContainer(sender) as ChatFilterViewModel;
            }

            if (filter.ChatFilterId == Constants.ChatListMain)
            {
                flyout.CreateFlyoutItem(ViewModel.FilterEditCommand, filter, Strings.Resources.FilterEditAll, new FontIcon { Glyph = Icons.Edit });
                flyout.CreateFlyoutItem(ViewModel.FilterMarkAsReadCommand, filter, Strings.Resources.MarkAsRead, new FontIcon { Glyph = Icons.MarkAsRead });
            }
            else
            {
                flyout.CreateFlyoutItem(ViewModel.FilterEditCommand, filter, Strings.Resources.FilterEdit, new FontIcon { Glyph = Icons.Edit });
                flyout.CreateFlyoutItem(ViewModel.FilterMarkAsReadCommand, filter, Strings.Resources.MarkAsRead, new FontIcon { Glyph = Icons.MarkAsRead });
                flyout.CreateFlyoutItem(ViewModel.FilterAddCommand, filter, Strings.Resources.FilterAddChats, new FontIcon { Glyph = Icons.Add });
                flyout.CreateFlyoutSeparator();
                flyout.CreateFlyoutItem(ViewModel.FilterDeleteCommand, filter, Strings.Resources.Delete, new FontIcon { Glyph = Icons.Delete });
            }

            if (ApiInfo.CanUseNewFlyoutPlacementMode)
            {
                flyout.ShowAt(element, new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft });
            }
            else
            {
                flyout.ShowAt(element);
            }
        }

        private void ArchivedChats_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var viewModel = ViewModel;
            if (viewModel == null)
            {
                return;
            }

            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var chat = element.Tag as Chat;

            if (((TLViewModelBase)ViewModel).Settings.CollapseArchivedChats)
            {
                flyout.CreateFlyoutItem(new RelayCommand(ToggleArchive), Strings.Resources.AccDescrExpandPanel, new FontIcon { FontFamily = new FontFamily("Segoe MDL2 Assets"), Glyph = "\uE70D" });
            }
            else
            {
                flyout.CreateFlyoutItem(new RelayCommand(ToggleArchive), Strings.Resources.AccDescrCollapsePanel, new FontIcon { FontFamily = new FontFamily("Segoe MDL2 Assets"), Glyph = "\uE70E" });
            }

            flyout.CreateFlyoutItem(ViewModel.FilterMarkAsReadCommand, Strings.Resources.MarkAllAsRead, new FontIcon { FontFamily = new FontFamily("Segoe MDL2 Assets"), Glyph = "\uE73E" });

            args.ShowAt(flyout, element);
        }

        private async void ToggleArchive()
        {
            EnsureArchivePreviewCells();
            ViewModel.ToggleArchiveCommand.Execute();

            ArchivedChatsPanel.Visibility = Visibility.Visible;
            ArchivedChatsCompactPanel.Visibility = Visibility.Visible;

            await ArchivedChatsPanel.UpdateLayoutAsync();

            var show = !((TLViewModelBase)ViewModel).Settings.CollapseArchivedChats;

            var element = VisualTreeHelper.GetChild(ChatsList, 0) as UIElement;

            var presenter = ElementCompositionPreview.GetElementVisual(ArchivedChatsPresenter);
            var parent = ElementCompositionPreview.GetElementVisual(ChatsList);

            var chats = ElementCompositionPreview.GetElementVisual(element);
            var panel = ElementCompositionPreview.GetElementVisual(ArchivedChatsPanel);
            var compact = ElementCompositionPreview.GetElementVisual(ArchivedChatsCompactPanel);

            presenter.Clip = chats.Compositor.CreateInsetClip();
            parent.Clip = chats.Compositor.CreateInsetClip();

            var batch = chats.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                chats.Offset = new Vector3();
                panel.Offset = new Vector3();
                compact.Offset = new Vector3();

                ArchivedChatsPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                ArchivedChatsCompactPanel.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
                ChatsList.Margin = new Thickness();
            };

            var panelY = (float)ArchivedChatsPanel.ActualHeight;
            var compactY = (float)ArchivedChatsCompactPanel.ActualHeight;

            ChatsList.Margin = new Thickness(0, 0, 0, -(panelY - compactY));

            float y0, y1;

            if (show)
            {
                y0 = -(panelY - compactY);
                y1 = 0;
            }
            else
            {
                y0 = 0;
                y1 = -(panelY - compactY);
            }

            var offset0 = chats.Compositor.CreateVector3KeyFrameAnimation();
            offset0.InsertKeyFrame(0, new Vector3(0, y0, 0));
            offset0.InsertKeyFrame(1, new Vector3(0, y1, 0));
            chats.StartAnimation("Offset", offset0);

            var offset1 = chats.Compositor.CreateVector3KeyFrameAnimation();
            offset1.InsertKeyFrame(0, new Vector3(0, show ? 0 : compactY, 0));
            offset1.InsertKeyFrame(1, new Vector3(0, show ? compactY : 0, 0));
            compact.StartAnimation("Offset", offset1);

            var offset2 = chats.Compositor.CreateVector3KeyFrameAnimation();
            offset2.InsertKeyFrame(0, new Vector3(0, show ? -compactY : 0, 0));
            offset2.InsertKeyFrame(1, new Vector3(0, show ? 0 : -compactY, 0));
            panel.StartAnimation("Offset", offset2);

            batch.End();
        }

        private bool _archiveCollapsed;

        private async void ShowHideArchive(bool show)
        {
            // The archive header belongs only to the home page. Folder selection
            // can change while this animation is awaiting layout.
            var list = _homeChatsList ?? HomeChatsList;
            if ((show && ArchivedChatsPresenter.Visibility == Visibility.Visible) || (!show && (ArchivedChatsPresenter.Visibility == Visibility.Collapsed || _archiveCollapsed)))
            {
                return;
            }

            if (show)
            {
                _archiveCollapsed = false;
            }
            else
            {
                _archiveCollapsed = true;
            }

            ArchivedChatsPresenter.Visibility = Visibility.Visible;
            await ArchivedChatsPanel.UpdateLayoutAsync();
            if (list == null || VisualTreeHelper.GetChildrenCount(list) == 0)
            {
                ArchivedChatsPresenter.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            var element = VisualTreeHelper.GetChild(list, 0) as UIElement;

            var parent = ElementCompositionPreview.GetElementVisual(list);

            var chats = ElementCompositionPreview.GetElementVisual(element);
            var panel = ElementCompositionPreview.GetElementVisual(ArchivedChatsPanel);
            var compact = ElementCompositionPreview.GetElementVisual(ArchivedChatsCompactPanel);

            parent.Clip = chats.Compositor.CreateInsetClip();

            var batch = chats.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                chats.Offset = new Vector3();
                list.Margin = new Thickness();

                if (show)
                {
                    _archiveCollapsed = false;
                }
                else
                {
                    ArchivedChatsPresenter.Visibility = Visibility.Collapsed;
                }
            };

            var y = (float)ArchivedChatsPresenter.ActualHeight;

            list.Margin = new Thickness(0, 0, 0, -y);

            float y0, y1;

            if (show)
            {
                y0 = -y;
                y1 = 0;
            }
            else
            {
                y0 = 0;
                y1 = -y;
            }

            var offset0 = chats.Compositor.CreateVector3KeyFrameAnimation();
            offset0.InsertKeyFrame(0, new Vector3(0, y0, 0));
            offset0.InsertKeyFrame(1, new Vector3(0, y1, 0));
            chats.StartAnimation("Offset", offset0);

            batch.End();
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (SearchField.Visibility == Visibility.Visible)
            {
                Search_LostFocus(null, null);
            }
            else if (SelectedRootTab > 0)
            {
                SelectedRootTab = 0;
            }
            else if (FolderPanel.Visibility == Visibility.Visible)
            {
                SetFolder(new ChatListMain());
            }
        }

#region Selection

        private void List_SelectionModeChanged(DependencyObject sender, DependencyProperty dp)
        {
            DisableRootPivotSwipe();
            if (ViewModel.Chats.SelectionMode == ListViewSelectionMode.Multiple)
            {
                ShowHideManagePanel(true);
            }
            else
            {
                ShowHideManagePanel(false);
            }

            UpdatePaneToggleButtonVisibility();
        }

        private void EnsureManagePanel()
        {
            if (ManagePanel == null)
            {
                FindName(nameof(ManagePanel));
            }
        }

        private void ShowHideManagePanel(bool show)
        {
            // Selection mode is uncommon. Build its toolbar only on first use.
            if (show) EnsureManagePanel();
            if (ManagePanel == null) return;

            var manage = ElementCompositionPreview.GetElementVisual(ManagePanel);
            var info = ElementCompositionPreview.GetElementVisual(MainHeader);

            manage.StopAnimation("Offset");
            manage.StopAnimation("Opacity");
            info.StopAnimation("Offset");
            info.StopAnimation("Opacity");

            if ((show && MainHeader.Visibility == Visibility.Collapsed) || (!show && ManagePanel.Visibility == Visibility.Collapsed))
            {
                return;
            }

            manage.Offset = new Vector3(show ? -32 : 0, 0, 0);
            manage.Opacity = show ? 0 : 1;

            info.Offset = new Vector3(show ? 0 : 32, 0, 0);
            info.Opacity = show ? 1 : 0;

            var batch = manage.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                manage.Offset = new Vector3(show ? 0 : -32, 0, 0);
                manage.Opacity = show ? 1 : 0;

                info.Offset = new Vector3(show ? 32 : 0, 0, 0);
                info.Opacity = show ? 0 : 1;

                if (show)
                {
                    MainHeader.Visibility = Visibility.Collapsed;
                    ManagePanel.Visibility = Visibility.Visible;
                }
                else
                {
                    MainHeader.Visibility = Visibility.Visible;
                    ManagePanel.Visibility = Visibility.Collapsed;

                    ViewModel.Chats.SelectedItems.Clear();
                }
            };

            var offset1 = manage.Compositor.CreateVector3KeyFrameAnimation();
            offset1.InsertKeyFrame(show ? 0 : 1, new Vector3(-32, 0, 0));
            offset1.InsertKeyFrame(show ? 1 : 0, new Vector3());

            var opacity1 = manage.Compositor.CreateScalarKeyFrameAnimation();
            opacity1.InsertKeyFrame(show ? 0 : 1, 0);
            opacity1.InsertKeyFrame(show ? 1 : 0, 1);

            var offset2 = manage.Compositor.CreateVector3KeyFrameAnimation();
            offset2.InsertKeyFrame(show ? 0 : 1, new Vector3());
            offset2.InsertKeyFrame(show ? 1 : 0, new Vector3(32, 0, 0));

            var opacity2 = manage.Compositor.CreateScalarKeyFrameAnimation();
            opacity2.InsertKeyFrame(show ? 0 : 1, 1);
            opacity2.InsertKeyFrame(show ? 1 : 0, 0);

            manage.StartAnimation("Offset", offset1);
            manage.StartAnimation("Opacity", opacity1);
            info.StartAnimation("Offset", offset2);
            info.StartAnimation("Opacity", opacity2);

            batch.End();

            if (show)
            {
                ManagePanel.Visibility = Visibility.Visible;
            }
            else
            {
                MainHeader.Visibility = Visibility.Visible;
            }
        }

        private void Manage_Click(object sender, RoutedEventArgs e)
        {
            if (ViewModel.Chats.SelectionMode != ListViewSelectionMode.Multiple)
            {
                ViewModel.Chats.SelectionMode = ListViewSelectionMode.Multiple;
            }
            else
            {
                ViewModel.Chats.SelectionMode = MasterDetail.CurrentState == MasterDetailState.Minimal
                    ? ListViewSelectionMode.None
                    : ListViewSelectionMode.Single;
            }
        }

        public void SetSelectionMode(bool enabled)
        {
            if (enabled)
            {
                ViewModel.Chats.SelectionMode = ListViewSelectionMode.Multiple;
            }
            else
            {
                ViewModel.Chats.SelectionMode = MasterDetail.CurrentState == MasterDetailState.Minimal
                    ? ListViewSelectionMode.None
                    : ListViewSelectionMode.Single;
            }
        }

        public void SetSelectedItem(Chat chat)
        {
            if (ViewModel.Chats.SelectionMode != ListViewSelectionMode.Multiple)
            {
                ChatsList.SelectedItem2 = chat;
            }
        }

        public void SetSelectedItems(IList<Chat> chats)
        {
            ChatsList.SetSelectedItems(null);

            //if (ViewModel.Chats.SelectionMode == ListViewSelectionMode.Multiple)
            //{
            //    foreach (var item in chats)
            //    {
            //        if (!ChatsList.SelectedItems.Contains(item))
            //        {
            //            ChatsList.SelectedItems.Add(item);
            //        }
            //    }

            //    foreach (Chat item in ChatsList.SelectedItems)
            //    {
            //        if (!chats.Contains(item))
            //        {
            //            ChatsList.SelectedItems.Remove(item);
            //        }
            //    }
            //}
        }

        public bool IsItemSelected(Chat chat)
        {
            return ViewModel.Chats.SelectedItems.Contains(chat);
        }

        private void UpdateManage()
        {
            if (ViewModel.Chats.SelectedItems.Count > 0)
            {
                EnsureManagePanel();
                var muted = ViewModel.Chats.SelectedItems.Any(x => ViewModel.CacheService.GetNotificationSettingsMuteFor(x) > 0);
                ManageMute.Glyph = muted ? Icons.Unmute : Icons.Mute;
                Automation.SetToolTip(ManageMute, muted ? Strings.Resources.UnmuteNotifications : Strings.Resources.MuteNotifications);

                var unread = ViewModel.Chats.SelectedItems.Any(x => x.IsUnread());
                ManageMark.Glyph = unread ? Icons.MarkAsRead : Icons.MarkAsUnread;
                Automation.SetToolTip(ManageMark, unread ? Strings.Resources.MarkAsRead : Strings.Resources.MarkAsUnread);

                ManageClear.IsEnabled = ViewModel.Chats.SelectedItems.All(x => ChatsList.DialogClear_Loaded(x));
            }
        }

#endregion

        private void Confetti_Completed(object sender, EventArgs e)
        {
            this.BeginOnUIThread(() =>
            {
                UnloadObject(Confetti);
            });
        }

        public static string GetFilterIcon(ChatListFilterFlags filter)
        {
            if (filter == ChatListFilterFlags.ExcludeMuted)
            {
                return Icons.Unmute;
            }
            else if (filter == ChatListFilterFlags.ExcludeRead)
            {
                return Icons.MarkAsUnread; //FontFamily = App.Current.Resources["TelegramThemeFontFamily"] as FontFamily };
            }
            else if (filter == ChatListFilterFlags.ExcludeArchived)
            {
                return Icons.Archive;
            }
            else if (filter == ChatListFilterFlags.IncludeContacts)
            {
                return Icons.Contact;
            }
            else if (filter == ChatListFilterFlags.IncludeNonContacts)
            {
                return Icons.Help;
            }
            else if (filter == ChatListFilterFlags.IncludeGroups)
            {
                return Icons.Group;
            }
            else if (filter == ChatListFilterFlags.IncludeChannels)
            {
                return Icons.Channel;
            }
            else if (filter == ChatListFilterFlags.IncludeBots)
            {
                return Icons.Bot;
            }

            return null;
        }

        private void ChatFilters_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
        {
            var list = sender as TopNavView;
            if (list == null)
            {
                return;
            }

            if (e.Items.Count > 1 || e.Items[0] is ChatFilterViewModel filter && filter.ChatList is ChatListMain)
            {
                list.CanReorderItems = false;
                e.Cancel = true;
            }
            else
            {
                var items = ViewModel?.Filters;
                if (items == null || items.Count < 3)
                {
                    list.CanReorderItems = false;
                    e.Cancel = true;
                }
                else
                {
                    list.CanReorderItems = true;
                }
            }
        }

        private void ChatFilters_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
        {
            sender.CanReorderItems = false;

            if (args.DropResult == DataPackageOperation.Move && args.Items.Count == 1 && args.Items[0] is ChatFilterViewModel filter)
            {
                var items = ViewModel?.Filters;
                var index = items.IndexOf(filter);

                var compare = items[index > 0 ? index - 1 : index + 1];
                if (compare.ChatList is ChatListMain && index > 0)
                {
                    compare = items[index + 1];
                }

                if (compare.ChatList is ChatListFolder)
                {
                    ViewModel.ProtoService.Send(new ReorderChatFolders(items.Where(x => x.ChatList is ChatListFolder).Select(x => x.ChatFilterId).ToArray(), 0));
                }
                else
                {
                    ViewModel.Handle(new UpdateChatFolders(ViewModel.CacheService.ChatFilters, 0, false));
                }
            }
        }

        private void ChatFilter_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_folderPagerUpdating || !_folderPagerInitialized) return;
            if (sender is TopNavView menu && menu.SelectedItem is ChatFilterViewModel filter)
                SelectFolderPage(filter);
        }

        private void SelectFolderPage(ChatFilterViewModel filter)
        {
            if (_folderPagerUpdating || !_folderPagerInitialized) return;
            var index = _folderPageIds.IndexOf(filter.ChatFilterId);
            if (index < 0 || index >= FolderPageCount) return;
            // The user selects a folder page directly; section indices never enter this path.
            ViewModel.SelectedFilter = filter;
            FolderPager.SelectedIndex = index;
            FolderPager_SelectionChanged(FolderPager, null);
            if (MasterDetail.CurrentState == MasterDetailState.Minimal &&
                MasterDetail.NavigationService.CurrentPageType != typeof(BlankPage))
                MasterDetail.NavigationService.GoBackAt(0);
        }

        private void SearchFilters_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.Item is ISearchChatsFilter filter)
            {
                var content = args.ItemContainer.ContentTemplateRoot as StackPanel;
                if (content == null)
                {
                    return;
                }

                var glyph = content.Children[0] as TextBlock;
                glyph.Text = filter.Glyph ?? string.Empty;

                var title = content.Children[1] as TextBlock;
                EmojiFontFallback.ApplySelectedEmoji(title, filter.Text ?? string.Empty);
            }
        }

        private async void SearchFilters_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is ISearchChatsFilter filter)
            {
                ++_searchRevision;
                ViewModel.Chats.SearchFilters.Add(filter);
                SearchField.Text = string.Empty;

                var items = ViewModel.Chats.Search = new SearchChatsCollection(ViewModel.ProtoService, SearchField.Text, ViewModel.Chats.SearchFilters, messagesChatType: ViewModel.Chats.SearchMessagesChatType);
                for (uint phase = 0; phase <= 4; phase++)
                {
                    if (!ReferenceEquals(ViewModel.Chats.Search, items)) return;
                    await items.LoadMoreItemsAsync(phase);
                }
            }
        }

        private FrameworkElement _searchMessagesGroupHeader;

        private void DialogsSearchListView_Loaded(object sender, RoutedEventArgs e)
        {
            UpdateSearchMessagesTypeFilterButton();
        }

        private void DialogsSearchListView_Unloaded(object sender, RoutedEventArgs e)
        {
            var button = GetSearchMessagesTypeFilterButton(_searchMessagesGroupHeader);
            if (button != null)
            {
                button.Visibility = Visibility.Collapsed;
            }
        }

        private void DialogsSearchListView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateSearchMessagesTypeFilterButton();
        }

        private bool IsSearchMessagesGroupHeader(FrameworkElement element)
        {
            var group = element?.DataContext as KeyedList<string, object>;
            return string.Equals(group?.Key, Strings.Resources.SearchMessages, StringComparison.Ordinal);
        }

        private void SearchMessagesGroupHeader_Loaded(object sender, RoutedEventArgs e)
        {
            var header = sender as FrameworkElement;
            if (IsSearchMessagesGroupHeader(header))
            {
                _searchMessagesGroupHeader = header;
                UpdateSearchMessagesTypeFilterButton();
            }
        }

        private void SearchMessagesGroupHeader_DataContextChanged(FrameworkElement sender, DataContextChangedEventArgs e)
        {
            if (!IsSearchMessagesGroupHeader(sender))
            {
                var previousButton = GetSearchMessagesTypeFilterButton(sender);
                if (previousButton != null) previousButton.Visibility = Visibility.Collapsed;
            }

            if (ReferenceEquals(_searchMessagesGroupHeader, sender))
            {
                _searchMessagesGroupHeader = null;
            }

            if (IsSearchMessagesGroupHeader(sender))
            {
                _searchMessagesGroupHeader = sender;
            }

            UpdateSearchMessagesTypeFilterButton();
        }

        private void SearchMessagesGroupHeader_Unloaded(object sender, RoutedEventArgs e)
        {
            var header = sender as FrameworkElement;
            if (ReferenceEquals(_searchMessagesGroupHeader, header))
            {
                _searchMessagesGroupHeader = null;
            }

            UpdateSearchMessagesTypeFilterButton();
        }

        private Button GetSearchMessagesTypeFilterButton(FrameworkElement header)
        {
            var grid = header as Grid;
            if (grid != null)
            {
                foreach (var child in grid.Children)
                {
                    var button = child as Button;
                    if (button != null)
                    {
                        return button;
                    }
                }
            }

            return null;
        }

        private void UpdateSearchMessagesTypeFilterButton()
        {
            var header = _searchMessagesGroupHeader;
            var button = GetSearchMessagesTypeFilterButton(header);
            var collection = ViewModel?.Chats?.Search;
            if (button == null)
            {
                return;
            }

            if (header == null || collection == null || collection.HasChatFilter ||
                SelectedRootTab != 0 || collection.Messages?.Key == null || !IsSearchMessagesGroupHeader(header))
            {
                button.Visibility = Visibility.Collapsed;
                return;
            }

            var label = GetSearchMessagesTypeLabel(ViewModel.Chats.SearchMessagesChatType) + "  ⌄";
            if (!Equals(button.Content, label))
            {
                button.Content = label;
            }

            button.Visibility = Visibility.Visible;
        }

        private string GetSearchMessagesTypeLabel(SearchMessagesChatType type)
        {
            string key;
            switch (type)
            {
                case SearchMessagesChatType.Private:
                    key = "Additional.SearchMessagesFilterPrivate";
                    break;
                case SearchMessagesChatType.Group:
                    key = "Additional.SearchMessagesFilterGroup";
                    break;
                case SearchMessagesChatType.Channel:
                    key = "Additional.SearchMessagesFilterChannels";
                    break;
                default:
                    key = "Additional.SearchMessagesFilterAll";
                    break;
            }

            return LocaleService.Current.GetString(key);
        }

        private void SearchMessagesTypeFilterButton_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var collection = ViewModel.Chats.Search;
            if (button == null || collection == null || collection.HasChatFilter)
            {
                return;
            }

            var root = Window.Current.Content as FrameworkElement;
            if (root == null)
            {
                return;
            }

            var popup = new Popup { IsLightDismissEnabled = true };
            var surface = new Border
            {
                Width = 164,
                Padding = new Thickness(4),
                CornerRadius = new CornerRadius(10),
                Background = App.Current.Resources["AmugramMobileSurfaceBrush"] as Brush,
                BorderBrush = App.Current.Resources["AmugramMobileSeparatorBrush"] as Brush,
                BorderThickness = new Thickness(1)
            };
            var options = new StackPanel();
            AddSearchMessagesTypeMenuItem(options, SearchMessagesChatType.All);
            AddSearchMessagesTypeMenuItem(options, SearchMessagesChatType.Private);
            AddSearchMessagesTypeMenuItem(options, SearchMessagesChatType.Group);
            AddSearchMessagesTypeMenuItem(options, SearchMessagesChatType.Channel);
            surface.Child = options;
            popup.Child = surface;

            var position = button.TransformToVisual(root).TransformPoint(new Windows.Foundation.Point(0, 0));
            var width = 164d;
            var height = 4 * 40d + surface.Padding.Top + surface.Padding.Bottom + surface.BorderThickness.Top + surface.BorderThickness.Bottom;
            popup.HorizontalOffset = Math.Max(8, Math.Min(position.X + button.ActualWidth - width, root.ActualWidth - width - 8));
            const double verticalMargin = 8;
            var below = Math.Max(0, root.ActualHeight - verticalMargin - (position.Y + button.ActualHeight));
            var above = Math.Max(0, position.Y - verticalMargin);
            var openBelow = below >= height || below >= above;
            var available = openBelow ? below : above;
            surface.MaxHeight = available;
            if (available < height)
            {
                options.Height = double.NaN;
                surface.Child = new ScrollViewer
                {
                    Content = options,
                    VerticalScrollMode = ScrollMode.Auto,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
                    MaxHeight = Math.Max(0, available - surface.Padding.Top - surface.Padding.Bottom - surface.BorderThickness.Top - surface.BorderThickness.Bottom)
                };
            }
            popup.VerticalOffset = openBelow
                ? Math.Max(verticalMargin, position.Y + button.ActualHeight)
                : Math.Max(verticalMargin, position.Y - Math.Min(height, available));
            popup.Closed += (s, args) =>
            {
                if (ReferenceEquals(_searchMessagesTypePopup, popup))
                {
                    _searchMessagesTypePopup = null;
                }
            };
            if (_searchMessagesTypePopup != null)
            {
                _searchMessagesTypePopup.IsOpen = false;
            }
            _searchMessagesTypePopup = popup;
            popup.IsOpen = true;
        }

        private Popup _searchMessagesTypePopup;

        private void AddSearchMessagesTypeMenuItem(Panel panel, SearchMessagesChatType type)
        {
            var item = new Button
            {
                Tag = type,
                Height = 40,
                Padding = new Thickness(8, 0, 8, 0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Foreground = App.Current.Resources["SystemControlForegroundBaseHighBrush"] as Brush,
                FontSize = 14
            };

            var content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition());
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            content.Children.Add(new TextBlock
            {
                Text = GetSearchMessagesTypeLabel(type),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            var check = new FontIcon
            {
                Glyph = type == ViewModel.Chats.SearchMessagesChatType ? Icons.Confirm : string.Empty,
                FontSize = 14,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(check, 1);
            content.Children.Add(check);
            item.Content = content;

            item.Click += SearchMessagesTypeMenuItem_Click;
            panel.Children.Add(item);
        }

        private async void SearchMessagesTypeMenuItem_Click(object sender, RoutedEventArgs e)
        {
            if (_searchMessagesTypePopup != null)
            {
                _searchMessagesTypePopup.IsOpen = false;
            }
            var item = sender as Button;
            if (item?.Tag is SearchMessagesChatType type)
            {
                ViewModel.Chats.SearchMessagesChatType = type;
                UpdateSearchMessagesTypeFilterButton();

                var collection = ViewModel.Chats.Search;
                if (collection != null)
                {
                    await collection.ReloadMessagesAsync(type);
                }
            }
        }
    }

    public class HostedPage : Page
    {
        public UIElement Header
        {
            get { return (UIElement)GetValue(HeaderProperty); }
            set { SetValue(HeaderProperty, value); }
        }

        public static readonly DependencyProperty HeaderProperty =
            DependencyProperty.Register("Header", typeof(UIElement), typeof(HostedPage), new PropertyMetadata(null));
    }

    public class HostedUserControl : UserControl
    {
        public UIElement Header
        {
            get { return (UIElement)GetValue(HeaderProperty); }
            set { SetValue(HeaderProperty, value); }
        }

        public static readonly DependencyProperty HeaderProperty =
            DependencyProperty.Register("Header", typeof(UIElement), typeof(HostedUserControl), new PropertyMetadata(null));
    }
}
