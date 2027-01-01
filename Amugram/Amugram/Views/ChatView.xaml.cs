using LinqToVisualTree;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using Telegram.Td;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Common.Chats;
using Amugram.Controls;
using Amugram.Controls.Cells;
using Amugram.Controls.Chats;
using Amugram.Controls.Drawers;
using Amugram.Controls.Gallery;
using Amugram.Controls.Messages;
using Amugram.Converters;
using Amugram.Navigation;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.ViewModels.Chats;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Users;
using Amugram.Views.Chats;
using Amugram.Views.Popups;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Windows.ApplicationModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.Devices.Input;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Foundation.Metadata;
using Windows.Media.Editing;
using Windows.Media;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.Text;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Animation;
using Windows.UI.Xaml.Media.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using Point = Windows.Foundation.Point;

namespace Amugram.Views
{
    public sealed partial class ChatView : HostedPage, INavigablePage, ISearchablePage, IDialogDelegate, IActivablePage
    {
        public DialogViewModel ViewModel => DataContext as DialogViewModel;

        internal bool IsGroupCallBannerVisible(int groupCallId)
        {
            return groupCallId != 0 && ViewModel?.Type == DialogType.History
                && ViewModel.Chat?.VideoChat?.GroupCallId == groupCallId
                && GroupCallBanner.Visibility == Visibility.Visible;
        }

        public BindConvert Convert => BindConvert.Current;

        private Func<IDialogDelegate, DialogViewModel> _getViewModel;
        private DialogViewModel _viewModel;
        private double _lastKnownKeyboardHeight;

        private readonly TLWindowContext _windowContext;

        private bool _myPeople;

        private bool _selectionFromItemClick;
        private string _chatTitleText = string.Empty;
        private long _renderedTitleEmojiId;
        private bool _hasRenderedChatTitle;

        private DispatcherTimer _slowModeTimer;
        private DateTime _slowModeExpiresAtUtc;
        private bool _isLoaded;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private long _diagnosticRenderStart;
        private long _diagnosticRenderNavigation;
        private int _diagnosticRenderPasses;
        private MessageViewModel _diagnosticRenderMessage;
        private bool _diagnosticRenderSubscribed;

        private void BeginDiagnosticRenderObservation()
        {
            EndDiagnosticRenderObservation();
            Amugram.Controls.Messages.MessageBubble.ResetDiagnosticUpdateTiming();
            _diagnosticRenderStart = System.Diagnostics.Stopwatch.GetTimestamp();
            _diagnosticRenderNavigation = 0;
            _diagnosticRenderPasses = 0;
            _diagnosticRenderMessage = null;
            Windows.UI.Xaml.Media.CompositionTarget.Rendering += OnDiagnosticRendering;
            _diagnosticRenderSubscribed = true;
        }

        private void EndDiagnosticRenderObservation()
        {
            if (!_diagnosticRenderSubscribed) return;
            Windows.UI.Xaml.Media.CompositionTarget.Rendering -= OnDiagnosticRendering;
            _diagnosticRenderSubscribed = false;
        }

        private void OnDiagnosticRendering(object sender, object args)
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            var frequency = System.Diagnostics.Stopwatch.Frequency;
            if (!_isLoaded || now - _diagnosticRenderStart > 15L * frequency)
            {
                EndDiagnosticRenderObservation();
                return;
            }

            var vm = ViewModel;
            var navigation = vm?.DiagnosticNavigationStarted ?? 0;
            var historyReady = vm?.DiagnosticHistoryReady ?? 0;
            if (navigation == 0 || historyReady < navigation) return;
            if (_diagnosticRenderNavigation != navigation)
            {
                _diagnosticRenderNavigation = navigation;
                _diagnosticRenderPasses = 0;
                _diagnosticRenderMessage = null;
            }

            var panel = Messages.ItemsPanelRoot as ItemsStackPanel;
            MessageViewModel visibleMessage = null;
            var first = panel?.FirstVisibleIndex ?? -1;
            var last = panel?.LastVisibleIndex ?? -1;
            for (int index = first; index >= 0 && index <= last; index++)
            {
                var container = Messages.ContainerFromIndex(index) as SelectorItem;
                if (container == null || !(Messages.ItemFromContainer(container) is MessageViewModel message)) continue;
                var root = container.ContentTemplateRoot as FrameworkElement;
                var bubble = root as Amugram.Controls.Messages.MessageBubble
                    ?? (root as Grid)?.FindName("Bubble") as Amugram.Controls.Messages.MessageBubble;
                if (bubble != null && ReferenceEquals(bubble.Tag, message))
                {
                    visibleMessage = message;
                    break;
                }
            }
            if (visibleMessage == null)
            {
                _diagnosticRenderPasses = 0;
                _diagnosticRenderMessage = null;
                return;
            }
            if (!ReferenceEquals(_diagnosticRenderMessage, visibleMessage))
            {
                _diagnosticRenderMessage = visibleMessage;
                _diagnosticRenderPasses = 0;
            }

            // Rendering is raised before submission. A second callback gives
            // the populated container an opportunity to reach the compositor.
            if (++_diagnosticRenderPasses < 2) return;
            EndDiagnosticRenderObservation();
            StartupDiagnostics.Trace("chat.timeline.renderOpportunity navMs="
                + ((now - navigation) * 1000L / frequency)
                + " afterHistoryMs=" + ((now - historyReady) * 1000L / frequency)
                + " requestMs=" + (vm.DiagnosticNavigationRequested > 0 && vm.DiagnosticNavigationRequested <= navigation
                    ? (now - vm.DiagnosticNavigationRequested) * 1000L / frequency : -1)
                + DiagnosticContainerSummary(navigation)
                + Amugram.Controls.Messages.MessageBubble.GetDiagnosticUpdateTiming());
        }
#endif
        private Visibility _contextMenuVisibilityBeforeRecording = Visibility.Collapsed;
        private Visibility _stickerVisibilityBeforeRecording = Visibility.Visible;
        private float? _attachButtonOffsetBeforeRecording;
        private IRandomAccessStream _videoReviewStream;
        private int _videoReviewGeneration;

        // Phase22.3: lightweight voice-chat UI state. The actual media engine stays in
        // VoIPService; ChatView only mirrors TDLib participant updates for presentation.
        private readonly Dictionary<string, GroupCallParticipant> _groupCallParticipants =
            new Dictionary<string, GroupCallParticipant>();
        private GroupCall _groupCallPanelState;
        private int _groupCallPanelId;
        private bool _groupCallParticipantsLoadPending;

        private DispatcherTimer _stickersTimer;
        private Visual _stickersPanel;
        private StickerPanel _stickersPanelControl;
        private bool _stickersInitialized;
        private StickerPanel StickersPanel => _stickersPanelControl;
        private StickersPanelMode _stickersMode = StickersPanelMode.Collapsed;
        private StickersPanelMode _stickersModeWide = StickersPanelMode.Sidebar;

#if MOBILE
        private const double SIDEBAR_MIN_WIDTH = 380 + 320 - 104;
#else
        private const double SIDEBAR_MIN_WIDTH = 380 + 320;
#endif

        private DispatcherTimer _elapsedTimer;
        private Visual _messageVisual;
        private Visual _ellipseVisual;
        private Visual _elapsedVisual;
        private Visual _slideVisual;
        private Visual _recordVisual;
        private Visual _rootVisual;
        private Visual _textShadowVisual;

        private DispatcherTimer _dateHeaderTimer;
        private Visual _dateHeaderPanel;
        private Visual _dateHeader;

        private Compositor _compositor;

        private DispatcherTimer _videoPreviewTimer;
        private MediaCapture _liveVideoPreviewCapture;
        private CanvasBitmap _liveVideoPreviewBitmap;
        private bool _liveVideoPreviewFramePending;
        private bool _liveVideoPreviewFramePresented;
        private int _liveVideoPreviewConsecutiveFailures;
        private int _liveVideoPreviewGeneration;
        private int _liveVideoPreviewRotation;
        private bool _videoSendTransitionActive;
        private int _videoSendTransitionVersion;
        private Vector3 _videoSendOriginalOffset;

        private ZoomableListHandler _autocompleteZoomer;
        private AnimatedListHandler<Sticker> _autocompleteHandler;

        public ChatView(Func<IDialogDelegate, DialogViewModel> getViewModel)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var chatViewCtorTimer = System.Diagnostics.Stopwatch.StartNew();
#endif
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V0";
#endif
            InitializeComponent();
#if DEBUG || AMUGRAM_DIAGNOSTICS
            Amugram.Common.StartupDiagnostics.Stage("chat.view.xaml.ms=" + chatViewCtorTimer.ElapsedMilliseconds);
            chatViewCtorTimer.Restart();
#endif
            btnVoiceMessage.ModeChanged += VoiceButton_ModeChanged;
            UpdateCameraSwitchVisibility();
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V1";
#endif
            DataContextChanged += (s, args) =>
            {
                _viewModel = ViewModel;
            };
#if DEBUG || AMUGRAM_DIAGNOSTICS
            Amugram.Common.StartupDiagnostics.Stage("chat.view.preViewModel.ms=" + chatViewCtorTimer.ElapsedMilliseconds);
            chatViewCtorTimer.Restart();
#endif
            DataContext = getViewModel(this);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            Amugram.Common.StartupDiagnostics.Stage("chat.view.viewmodel.resolve.ms=" + chatViewCtorTimer.ElapsedMilliseconds);
            chatViewCtorTimer.Restart();
#endif
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V2";
#endif
            ViewModel.Sticker_Click = Stickers_ItemClick;



            TextField.IsFormattingVisible = ViewModel.Settings.IsTextFormattingVisible;
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V3";
#endif

            _getViewModel = getViewModel;

            NavigationCacheMode = Windows.UI.Xaml.Navigation.NavigationCacheMode.Required;

            _typeToItemHashSetMapping.Add("UserMessageTemplate", new HashSet<SelectorItem>());
            _typeToItemHashSetMapping.Add("ChatFriendMessageTemplate", new HashSet<SelectorItem>());
            _typeToItemHashSetMapping.Add("FriendMessageTemplate", new HashSet<SelectorItem>());
            _typeToItemHashSetMapping.Add("ServiceMessageTemplate", new HashSet<SelectorItem>());
            _typeToItemHashSetMapping.Add("ServiceMessagePhotoTemplate", new HashSet<SelectorItem>());
            _typeToItemHashSetMapping.Add("ServiceMessageUnreadTemplate", new HashSet<SelectorItem>());
            _typeToItemHashSetMapping.Add("EmptyMessageTemplate", new HashSet<SelectorItem>());

            // Resolve each message template only when its first container is
            // realized. Most chats do not use every service-message template.

#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V4";
#endif
            _windowContext = TLWindowContext.GetForCurrentView();
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V5";
#endif

            if (_windowContext != null && _windowContext.ContactPanel != null)
            {
                _myPeople = true;
                _windowContext.ContactPanel.LaunchFullAppRequested += ContactPanel_LaunchFullAppRequested;

                Header.Visibility = Visibility.Collapsed;
                FindName("BackgroundPresenter");
                BackgroundPresenter.Update(ViewModel.SessionId, ViewModel.ProtoService, ViewModel.Aggregator);
            }
            else if (_windowContext != null && !Windows.ApplicationModel.Core.CoreApplication.GetCurrentView().IsMain)
            {
                FindName("BackgroundPresenter");
                BackgroundPresenter.Update(ViewModel.SessionId, ViewModel.ProtoService, ViewModel.Aggregator);
            }

#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V6";
#endif
            ViewModel.TextField = TextField;
            ViewModel.ListField = Messages;

            // The scheduled-message view reuses this virtualized chat list. Give
            // assistive technology a localized list name in that mode.
            if (ViewModel.Type == DialogType.ScheduledMessages)
            {
                AutomationProperties.SetName(Messages, Strings.Resources.ScheduledMessages);
            }

            CheckMessageBoxEmpty();

            ViewModel.PropertyChanged += OnPropertyChanged;

            InitializeAutomation();
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V7";
#endif
            // Sticker/emoji panel is intentionally created on first use.
            // It is an isolated compatibility boundary for the modern UI port.
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V8";
#endif

            PinnedMessage.InitializeParent(Clipper);

            Messages.RegisterPropertyChangedCallback(ListViewBase.SelectionModeProperty, List_SelectionModeChanged);

#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V9";
#endif
            _messageVisual = ElementCompositionPreview.GetElementVisual(TextField);
            _ellipseVisual = ElementCompositionPreview.GetElementVisual(Ellipse);
            _elapsedVisual = ElementCompositionPreview.GetElementVisual(ElapsedPanel);
            _slideVisual = ElementCompositionPreview.GetElementVisual(SlidePanel);
            _recordVisual = ElementCompositionPreview.GetElementVisual(ButtonRecord);
            _rootVisual = ElementCompositionPreview.GetElementVisual(TextArea);
            _compositor = _slideVisual.Compositor;

            _ellipseVisual.CenterPoint = new Vector3(28);
            _ellipseVisual.Scale = new Vector3(0);

            _rootVisual.Clip = _compositor.CreateInsetClip(0, -100, 0, 0);

            if (DateHeaderPanel != null)
            {
                _dateHeaderTimer = new DispatcherTimer();
                _dateHeaderTimer.Interval = TimeSpan.FromMilliseconds(2000);
                _dateHeaderTimer.Tick += (s, args) =>
                {
                    _dateHeaderTimer.Stop();
                    ShowHideDateHeader(false, true);
                };

                _dateHeaderPanel = ElementCompositionPreview.GetElementVisual(DateHeaderRelative);
                _dateHeader = ElementCompositionPreview.GetElementVisual(DateHeader);

                _dateHeaderPanel.Clip = _compositor.CreateInsetClip();
            }

            _elapsedTimer = new DispatcherTimer();
            _elapsedTimer.Interval = TimeSpan.FromMilliseconds(100);
            _elapsedTimer.Tick += (s, args) =>
            {
                ElapsedLabel.Text = btnVoiceMessage.Elapsed.ToString("m\\:ss\\.ff");
            };

            _slowModeTimer = new DispatcherTimer();
            _slowModeTimer.Interval = TimeSpan.FromSeconds(1);
            _slowModeTimer.Tick += (s, args) =>
            {
                if (!_isLoaded || !UpdateSlowModeCountdown())
                {
                    _slowModeTimer.Stop();
                }
            };

#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V10";
#endif
            var visual = DropShadowEx.Attach(ArrowShadow, 2, 0.25f, null);
            visual.Size = new Vector2(36, 36);
            visual.Offset = new Vector3(0, 1, 0);

            visual = DropShadowEx.Attach(ArrowMentionsShadow, 2, 0.25f, null);
            visual.Size = new Vector2(36, 36);
            visual.Offset = new Vector3(0, 1, 0);

            //if (ApiInformation.IsMethodPresent("Windows.UI.Xaml.Hosting.ElementCompositionPreview", "SetImplicitShowAnimation"))
            //{
            //    var showShowAnimation = Window.Current.Compositor.CreateSpringScalarAnimation();
            //    showShowAnimation.InitialValue = 0;
            //    showShowAnimation.FinalValue = 1;
            //    showShowAnimation.Target = nameof(Visual.Opacity);

            //    var hideHideAnimation = Window.Current.Compositor.CreateSpringScalarAnimation();
            //    hideHideAnimation.InitialValue = 1;
            //    hideHideAnimation.FinalValue = 0;
            //    hideHideAnimation.Target = nameof(Visual.Opacity);

            //    ElementCompositionPreview.SetImplicitShowAnimation(ManagePanel, showShowAnimation);
            //    ElementCompositionPreview.SetImplicitHideAnimation(ManagePanel, hideHideAnimation);
            //}

            _textShadowVisual = DropShadowEx.Attach(Separator, 20, 0.25f);
            _textShadowVisual.IsVisible = false;
#if DEBUG || AMUGRAM_DIAGNOSTICS
            Amugram.Common.StartupDiagnostics.Stage("chat.view.postViewModelCtor.ms=" + chatViewCtorTimer.ElapsedMilliseconds);
#endif
#if DEBUG
            Amugram.Common.StartupDiagnostics.ChatStage = "V11";
#endif

            //TextField.Language = Native.NativeUtils.GetCurrentCulture();
        }

        private void InitializeAutomation()
        {
            Subtitle.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnHeaderContentChanged);
            ChatActionLabel.RegisterPropertyChangedCallback(TextBlock.TextProperty, OnHeaderContentChanged);
        }

        private void OnHeaderContentChanged(DependencyObject sender, DependencyProperty dp)
        {
            if (Title == null || Subtitle == null || ChatActionLabel == null)
            {
                return;
            }

            var result = (_chatTitleText ?? string.Empty).TrimEnd('.', ',');
            if (ChatActionLabel.Text.Length > 0)
            {
                result += ", " + ChatActionLabel.Text;
            }
            else if (Subtitle.Text.Length > 0)
            {
                result += ", " + Subtitle.Text;
            }

            AutomationProperties.SetName(Profile, result);
        }

        private StickerPanel EnsureStickersPanel()
        {
            if (_stickersPanelControl != null)
            {
                return _stickersPanelControl;
            }

            try
            {
                var panel = new StickerPanel
                {
                    Visibility = Visibility.Collapsed,
                    Height = 260,
                    MaxHeight = 360,
                    MinHeight = 260
                };

                panel.ToggleExpand += StickersPanel_ExpandButtonClicked;
                panel.DeleteLast += StickersPanel_DeleteLast;

                StickersPanelHost.Children.Add(panel);
                _stickersPanelControl = panel;
                InitializeStickers();
                return panel;
            }
            catch (Exception ex)
            {
#if DEBUG
                Windows.Storage.ApplicationData.Current.LocalSettings.Values["PortLastUnhandled"] =
                    "StickerPanel:" + ex.GetType().Name;
#endif
                if (_stickersPanelControl != null)
                {
                    StickersPanelHost.Children.Remove(_stickersPanelControl);
                    _stickersPanelControl = null;
                }

                _stickersInitialized = false;
                return null;
            }
        }

        private void InitializeStickers()
        {
            if (_stickersInitialized || StickersPanel == null)
            {
                return;
            }

            _stickersInitialized = true;
            StickersPanel.EmojiClick = Emojis_ItemClick;
            StickersPanel.CustomEmojiClick = CustomEmoji_ItemClick;

            StickersPanel.StickerClick = Stickers_ItemClick;
            StickersPanel.StickerContextRequested += Sticker_ContextRequested;

            StickersPanel.AnimationClick = Animations_ItemClick;
            StickersPanel.AnimationContextRequested += Animation_ContextRequested;

            if (ApiInfo.IsFullExperience)
            {
                _stickersModeWide = SettingsService.Current.IsSidebarOpen
                    && SettingsService.Current.Stickers.IsSidebarEnabled
                    ? StickersPanelMode.Sidebar
                    : StickersPanelMode.Collapsed;
                _stickersPanel = ElementCompositionPreview.GetElementVisual(StickersPanel.Presenter);

                _stickersTimer = new DispatcherTimer();
                _stickersTimer.Interval = TimeSpan.FromMilliseconds(300);
                _stickersTimer.Tick += (s, args) =>
                {
                    _stickersTimer.Stop();

                if (_stickersMode == StickersPanelMode.Sidebar)
                {
                    return;
                }

                var popups = VisualTreeHelper.GetOpenPopups(Window.Current);
                if (popups.Count > 0)
                {
                    return;
                }

                Collapse_Click(StickersPanel, null);
                TextField.Focus(FocusState.Programmatic);
            };

                // Not working here
                VisualStateManager.GoToState(this, "FilledState", false);
                StickersPanel.SetView(StickersPanelMode.Overlay);

                ButtonStickers.PointerEntered += Stickers_Click;
                ButtonStickers.PointerExited += StickersPanel_PointerExited;

                StickersPanel.PointerEntered += StickersPanel_PointerEntered;
                StickersPanel.PointerExited += StickersPanel_PointerExited;

                StickersPanel.AllowFocusOnInteraction = true;
            }
            else
            {
                // Not working here
                VisualStateManager.GoToState(this, "NarrowState", false);
                StickersPanel.SetView(StickersPanelMode.Mobile);

                StickersPanel.AllowFocusOnInteraction = false;
            }

            //switch (ViewModel.Settings.Stickers.SelectedTab)
            //{
            //    case Services.Settings.StickersTab.Emoji:
            //        ButtonStickers.Glyph = "\uE76E";
            //        break;
            //    case Services.Settings.StickersTab.Animations:
            //        ButtonStickers.Glyph = "\uF4A9";
            //        break;
            //    case Services.Settings.StickersTab.Stickers:
            //        ButtonStickers.Glyph = "\uF4AA";
            //        break;
            //}
        }

        public void HideStickers()
        {
            if (StickersPanel != null && (_stickersMode == StickersPanelMode.Overlay || _stickersMode == StickersPanelMode.Mobile))
            {
                Collapse_Click(StickersPanel, null);
            }

            TextField.Focus(FocusState.Programmatic);
        }

        private void ContactPanel_LaunchFullAppRequested(Windows.ApplicationModel.Contacts.ContactPanel sender, Windows.ApplicationModel.Contacts.ContactPanelLaunchFullAppRequestedEventArgs args)
        {
            sender.ClosePanel();
            args.Handled = true;

            this.BeginOnUIThread(async () =>
            {
                var chat = ViewModel.Chat;
                if (chat == null)
                {
                    return;
                }

                if (chat.Type is ChatTypePrivate privata)
                {
                    var options = new Windows.System.LauncherOptions();
                    options.TargetApplicationPackageFamilyName = Package.Current.Id.FamilyName;

                    await Windows.System.Launcher.LaunchUriAsync(new Uri("ms-contact-profile://meh?ContactRemoteIds=u" + privata.UserId), options);
                }
            });
        }

        private bool SearchTextBoxHasPointerFocus()
        {
            return FocusManager.GetFocusedElement() is TextBox tb && (tb.Name == "FieldEmoji" || tb.Name == "FieldAnimations" || tb.Name == "FieldStickers");
        }



        private void StickersPanel_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            if (_stickersTimer.IsEnabled)
            {
                _stickersTimer.Stop();
            }
        }

        private void StickersPanel_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (e.Pointer.PointerDeviceType != PointerDeviceType.Touch)
            {
                _stickersTimer.Start();
            }
            else if (_stickersTimer.IsEnabled)
            {
                _stickersTimer.Stop();
            }
        }

        private void Stickers_Click(object sender, PointerRoutedEventArgs e)
        {
            if (_stickersTimer.IsEnabled)
            {
                _stickersTimer.Stop();
            }

            var stickersPanel = EnsureStickersPanel();
            if (stickersPanel == null)
            {
                ButtonStickers.IsChecked = false;
                return;
            }

            if (_stickersMode == StickersPanelMode.Sidebar || stickersPanel.Visibility == Visibility.Visible)
            {
                return;
            }

            _stickersMode = StickersPanelMode.Overlay;
            ButtonStickers.IsChecked = false;
            SettingsService.Current.IsSidebarOpen = false;

            VisualStateManager.GoToState(this, "FilledState", false);
            StickersPanel.SetView(StickersPanelMode.Overlay);

            Focus(FocusState.Programmatic);
            TextField.Focus(FocusState.Programmatic);

            InputPane.GetForCurrentView().TryHide();

            _stickersPanel.Opacity = 0;
            _stickersPanel.Clip = _compositor.CreateInsetClip(48, 48, 0, 0);

            StickersPanel.Visibility = Visibility.Visible;
            StickersPanel.Refresh();

            ViewModel.OpenStickersCommand.Execute(null);

            var opacity = _compositor.CreateScalarKeyFrameAnimation();
            opacity.InsertKeyFrame(0, 0);
            opacity.InsertKeyFrame(1, 1);

            var clip = _compositor.CreateScalarKeyFrameAnimation();
            clip.InsertKeyFrame(0, 48);
            clip.InsertKeyFrame(1, 0);

            _stickersPanel.StopAnimation("Opacity");
            _stickersPanel.Clip.StopAnimation("LeftInset");
            _stickersPanel.Clip.StopAnimation("TopInset");

            _stickersPanel.StartAnimation("Opacity", opacity);
            _stickersPanel.Clip.StartAnimation("LeftInset", clip);
            _stickersPanel.Clip.StartAnimation("TopInset", clip);
        }

#pragma warning disable CA1063 // Implement IDisposable Correctly
        public void Dispose()
#pragma warning restore CA1063 // Implement IDisposable Correctly
        {
            if (ViewModel != null)
            {
                ViewModel.PropertyChanged -= OnPropertyChanged;
                ViewModel.Items.AttachChanged = null;
                //ViewModel.Items.CollectionChanged -= OnCollectionChanged;

                //ViewModel.Items.Dispose();
                //ViewModel.Items.Clear();

                ViewModel.Delegate = null;
                ViewModel.TextField = null;
                ViewModel.ListField = null;
                ViewModel.Sticker_Click = null;

                ViewModel.Dispose();
            }
        }

        public void Activate()
        {
            DataContext = _getViewModel(this);
            Bindings.Update();
            if (CallbackQueryAnswerPanel != null || ViewModel.InformativeMessage != null)
                UpdateCallbackQueryAnswer(null, ViewModel.InformativeMessage);

            ViewModel.TextField = TextField;
            ViewModel.ListField = Messages;
            ViewModel.Sticker_Click = Stickers_ItemClick;

            AttachRecent.Visibility = SettingsService.Current.ShowRecentFiles ? Visibility.Visible : Visibility.Collapsed;
            AttachCamera.Visibility = SettingsService.Current.ShowRecentFiles ? Visibility.Collapsed : Visibility.Visible;

            ViewModel.SetText(null, false);

            Messages.SetScrollMode(ItemsUpdatingScrollMode.KeepLastItemInView, true);

            CheckMessageBoxEmpty();

            if (ViewModel.Search != null)
            {
                EnsureSearchMaskLoaded();
            }

            if (SearchMask != null)
            {
                SearchMask.Update(ViewModel.Search);
            }

            ViewModel.PropertyChanged += OnPropertyChanged;
            //ViewModel.Items.CollectionChanged += OnCollectionChanged;
            ViewModel.Items.AttachChanged = OnAttachChanged;

            //Playback.Update(ViewModel.CacheService, ViewModel.PlaybackService, ViewModel.NavigationService);

            UpdateTextAreaRadius();

            TextField.IsReplaceEmojiEnabled = ViewModel.Settings.IsReplaceEmojiEnabled;
            TextField.IsTextPredictionEnabled = SettingsService.Current.AutocorrectWords;
            TextField.IsSpellCheckEnabled = SettingsService.Current.HighlightWords;
            TextField.Focus(FocusState.Programmatic);

            Options.Visibility = ViewModel.Type == DialogType.History
                ? Visibility.Visible
                : Visibility.Collapsed;

            ContextMenu.Visibility = UIViewSettings.GetForCurrentView().UserInteractionMode == UserInteractionMode.Touch ? Visibility.Visible : Visibility.Collapsed;

            //Hide Stickers on opening a chat on mobile
            if (!(ApiInfo.IsFullExperience || UIViewSettings.GetForCurrentView().UserInteractionMode == UserInteractionMode.Mouse)) {
                Collapse_Click(null, null);
            }
        }

        private async void OnCollectionChanged(object sender, NotifyCollectionChangedEventArgs args)
        {
            var panel = Messages.ItemsStack;
            if (panel == null)
            {
                return;
            }

            if (args.Action == NotifyCollectionChangedAction.Remove && panel.FirstCacheIndex < args.OldStartingIndex && panel.LastCacheIndex >= args.OldStartingIndex)
            {
                //var container = ContainerFromItem(args.OldItems[0]);
                //if (container == null)
                //{
                //    return;
                //}

                var owner = panel.Descendants<SelectorItem>().FirstOrDefault(x => x is SelectorItem item && item.ContentTemplateRoot is FrameworkElement element && element.Tag == args.OldItems[0]) as SelectorItem;
                if (owner == null)
                {
                    return;
                }

                owner.Measure(new Size(ActualWidth, ActualHeight));

                var batch = Window.Current.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);

                var anim = Window.Current.Compositor.CreateVector3KeyFrameAnimation();
                anim.InsertKeyFrame(0, new Vector3(0, -(float)owner.DesiredSize.Height, 0));
                anim.InsertKeyFrame(1, new Vector3());
                //anim.Duration = TimeSpan.FromSeconds(1);

                for (int i = panel.FirstCacheIndex; i < args.OldStartingIndex; i++)
                {
                    var container = Messages.ContainerFromIndex(i) as SelectorItem;
                    var child = VisualTreeHelper.GetChild(container, 0) as UIElement;

                    var visual = ElementCompositionPreview.GetElementVisual(child);
                    visual.StartAnimation("Offset", anim);
                }

                batch.End();
            }
            else if (args.Action == NotifyCollectionChangedAction.Add && panel.LastVisibleIndex >= args.NewStartingIndex - 1)
            {
                await Messages.ItemsStack.UpdateLayoutAsync();

                var owner = Messages.ContainerFromItem(args.NewItems[0]) as SelectorItem;
                if (owner == null)
                {
                    return;
                }

                owner.Measure(new Size(ActualWidth, ActualHeight));

                var batch = Window.Current.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);

                var anim = Window.Current.Compositor.CreateVector3KeyFrameAnimation();
                anim.InsertKeyFrame(0, new Vector3(0, (float)owner.DesiredSize.Height, 0));
                anim.InsertKeyFrame(1, new Vector3());
                //anim.Duration = TimeSpan.FromSeconds(1);

                for (int i = panel.FirstCacheIndex; i <= args.NewStartingIndex; i++)
                {
                    var container = Messages.ContainerFromIndex(i) as SelectorItem;
                    var child = VisualTreeHelper.GetChild(container, 0) as UIElement;

                    var visual = ElementCompositionPreview.GetElementVisual(child);
                    visual.StartAnimation("Offset", anim);
                }

                batch.End();
            }
        }


        //private void DialogPage_LosingFocus(UIElement sender, LosingFocusEventArgs args)
        //{
        //    if (args.NewFocusedElement is DialogListViewItem && args.OldFocusedElement is BubbleTextBox)
        //    {
        //        args.Cancel = true;
        //        args.Handled = true;
        //    }
        //}

        private void OnAttachChanged(IEnumerable<MessageViewModel> items)
        {
            foreach (var message in items)
            {
                if (message == null)
                {
                    continue;
                }

                var container = Messages.ContainerFromItem(message) as SelectorItem;
                if (container == null)
                {
                    continue;
                }

                var content = container.ContentTemplateRoot as FrameworkElement;
                if (content == null)
                {
                    continue;
                }

                if (content is MessageBubble == false)
                {
                    var photo = content.FindName("Photo") as ProfilePicture;
                    if (photo != null)
                    {
                        photo.Visibility = message.IsLast ? Visibility.Visible : Visibility.Collapsed;
                    }

                    content = content.FindName("Bubble") as FrameworkElement;
                }
                else if (content is StackPanel panel && !(content is MessageBubble))
                {
                    content = panel.FindName("Service") as FrameworkElement;
                }

                if (content is MessageBubble bubble)
                {
                    bubble.UpdateAttach(message);
                    bubble.UpdateMessageHeader(message);
                }
                else if (content is MessageService service)
                {
                    //service.UpdateAttach(item);
                }
            }
        }

        private void OnPropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName.Equals("Reply"))
            {
                CheckMessageBoxEmpty();
            }
            else if (e.PropertyName.Equals("Search"))
            {
                if (ViewModel.Search != null)
                {
                    EnsureSearchMaskLoaded();
                }

                if (SearchMask != null)
                {
                    SearchMask.Update(ViewModel.Search);
                }
            } else if (TextField.IsFormattingVisible != ViewModel.Settings.IsTextFormattingVisible)
            {
                TextField.IsFormattingVisible = ViewModel.Settings.IsTextFormattingVisible;
            }
        }

        private void List_SelectionModeChanged(DependencyObject sender, DependencyProperty dp)
        {
            if (ViewModel.SelectionMode == ListViewSelectionMode.None)
            {
                ShowHideManagePanel(false);
            }
            else
            {
                ShowHideManagePanel(true);
            }
        }

        private void ShowHideManagePanel(bool show)
        {
            var manage = ElementCompositionPreview.GetElementVisual(ManagePanel);
            var info = ElementCompositionPreview.GetElementVisual(InfoPanel);

            manage.StopAnimation("Offset");
            manage.StopAnimation("Opacity");
            info.StopAnimation("Offset");
            info.StopAnimation("Opacity");

            if ((show && InfoPanel.Visibility == Visibility.Collapsed) || (!show && ManagePanel.Visibility == Visibility.Collapsed))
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
                    InfoPanel.Visibility = Visibility.Collapsed;
                    ManagePanel.Visibility = Visibility.Visible;
                }
                else
                {
                    InfoPanel.Visibility = Visibility.Visible;
                    ManagePanel.Visibility = Visibility.Collapsed;

                    ViewModel.SelectedItems = new List<MessageViewModel>();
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
                InfoPanel.Visibility = Visibility.Visible;
            }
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

        private async void Photo_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            if (chat.Type is ChatTypePrivate || chat.Type is ChatTypeSecret)
            {
                var user = ViewModel.ProtoService.GetUser(chat);
                if (user == null || user.ProfilePhoto == null)
                {
                    return;
                }

                var userFull = ViewModel.ProtoService.GetUserFull(user.Id);
                if (userFull?.Photo == null)
                {
                    return;
                }

                var viewModel = new UserPhotosViewModel(ViewModel.ProtoService, ViewModel.Aggregator, user, userFull);
                await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => Photo);
            }
            else if (chat.Type is ChatTypeBasicGroup)
            {
                var basicGroupFull = ViewModel.ProtoService.GetBasicGroupFull(chat);
                if (basicGroupFull?.Photo == null)
                {
                    return;
                }

                var viewModel = new ChatPhotosViewModel(ViewModel.ProtoService, ViewModel.Aggregator, chat, basicGroupFull.Photo);
                await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => Photo);
            }
            else if (chat.Type is ChatTypeSupergroup)
            {
                var supergroupFull = ViewModel.ProtoService.GetSupergroupFull(chat);
                if (supergroupFull?.Photo == null)
                {
                    return;
                }

                var viewModel = new ChatPhotosViewModel(ViewModel.ProtoService, ViewModel.Aggregator, chat, supergroupFull.Photo);
                await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => Photo);
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var loadedTimer = System.Diagnostics.Stopwatch.StartNew();
            Amugram.Common.StartupDiagnostics.Stage("ChatView.loaded.begin");
#endif
            _isLoaded = true;
#if DEBUG || AMUGRAM_DIAGNOSTICS
            BeginDiagnosticRenderObservation();
#endif
            if (btnVoiceMessage.IsRecording)
            {
                _elapsedTimer.Start();
            }

            if (UpdateSlowModeCountdown())
            {
                _slowModeTimer.Start();
            }

            StartModernTranslations();
            DesktopPowerSavingPolicy.Changed -= OnDesktopPowerSavingChanged;
            DesktopPowerSavingPolicy.Changed += OnDesktopPowerSavingChanged;
            //Bindings.StopTracking();
            //Bindings.Update();

            InputPane.GetForCurrentView().Showing += InputPane_Showing;
            InputPane.GetForCurrentView().Hiding += InputPane_Hiding;

            Window.Current.Activated += Window_Activated;
            Window.Current.VisibilityChanged += Window_VisibilityChanged;

            Window.Current.CoreWindow.CharacterReceived += OnCharacterReceived;
            WindowContext.GetForCurrentView().AcceleratorKeyActivated += Dispatcher_AcceleratorKeyActivated;

            ViewModel.GroupCallStateChanged -= OnGroupCallStateChanged;
            ViewModel.GroupCallStateChanged += OnGroupCallStateChanged;

            UnloadVisibleMessages();
            ViewVisibleMessages(false);

#if DEBUG || AMUGRAM_DIAGNOSTICS
            Amugram.Common.StartupDiagnostics.Stage("ChatView.loaded.visibleMedia.done ms=" + loadedTimer.ElapsedMilliseconds);
#endif



            TextField.Focus(FocusState.Programmatic);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            StartupDiagnostics.Trace("chat.view.loaded.totalMs=" + loadedTimer.ElapsedMilliseconds);
#endif
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            EndDiagnosticRenderObservation();
            Amugram.Common.StartupDiagnostics.Stage("ChatView.unloaded.begin");
            _firstVisibleChatPassId = 0;
#endif
            if (VideoReviewPanel != null && VideoReviewPanel.Visibility == Visibility.Visible)
            {
                CloseVideoReview();
                btnVoiceMessage.CancelPendingRecording();
            }
            EndVideoSendTransition(false);
            _isLoaded = false;
            _scrollVisibility?.Cancel();
            _lastReportedVisibleChatId = 0;
            _lastReportedVisibleMessageIds = null;
            _dateHeaderTimer?.Stop();
            _stickersTimer?.Stop();
            _elapsedTimer.Stop();
            _slowModeTimer.Stop();
            DesktopPowerSavingPolicy.Changed -= OnDesktopPowerSavingChanged;
            KeyboardPlaceholder.Height = new GridLength(1, GridUnitType.Auto);
            StopModernTranslations();
            //Bindings.StopTracking();

            UnloadVisibleMessages();

            InputPane.GetForCurrentView().Showing -= InputPane_Showing;
            InputPane.GetForCurrentView().Hiding -= InputPane_Hiding;

            Window.Current.Activated -= Window_Activated;
            Window.Current.VisibilityChanged -= Window_VisibilityChanged;

            Window.Current.CoreWindow.CharacterReceived -= OnCharacterReceived;
            WindowContext.GetForCurrentView().AcceleratorKeyActivated -= Dispatcher_AcceleratorKeyActivated;

            ViewModel.GroupCallStateChanged -= OnGroupCallStateChanged;
        }

        private async void OnGroupCallStateChanged(object sender, EventArgs e)
        {
            await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (GroupCallPanel != null &&
                    GroupCallPanel.Visibility == Visibility.Visible)
                {
                    RefreshGroupCallParticipantsList();
                }
            });
        }

        private void InputPane_Showing(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            if (SearchTextBoxHasPointerFocus()) return;

            args.EnsuredFocusedElementInView = FocusManager.GetFocusedElement() is ChatTextBox;
            KeyboardPlaceholder.Height = new GridLength(args.OccludedRect.Height);
            if (StickersPanel != null)
            {
                StickersPanel.Height = args.OccludedRect.Height;
            }
            ReplyMarkupPanel.MaxHeight = args.OccludedRect.Height;
            //ReplyMarkupViewer.MaxHeight = args.OccludedRect.Height;

            LastKnownKeyboardHeight = Math.Max(262, args.OccludedRect.Height);

            Collapse_Click(null, null);
            CollapseMarkup(false);
        }

        private void InputPane_Hiding(InputPane sender, InputPaneVisibilityEventArgs args)
        {
            //args.EnsuredFocusedElementInView = false;
            KeyboardPlaceholder.Height = new GridLength(1, GridUnitType.Auto);
        }

        private void Window_Activated(object sender, WindowActivatedEventArgs e)
        {
            if ((ApiInfo.IsUniversalApiContract5Present && Window.Current.CoreWindow.ActivationMode == CoreWindowActivationMode.ActivatedInForeground) ||
                (!ApiInfo.IsUniversalApiContract5Present && e.WindowActivationState != CoreWindowActivationState.Deactivated))
            {
                ViewVisibleMessages(false);
                StickersPanel?.LoadVisibleItems();

                var popups = VisualTreeHelper.GetOpenPopups(Window.Current);
                if (popups.Count > 0)
                {
                    return;
                }

                TextField.Focus(FocusState.Programmatic);
            }
            else
            {
                UnloadVisibleMessages();
                StickersPanel?.UnloadVisibleItems();
            }
        }

        private void Window_VisibilityChanged(object sender, VisibilityChangedEventArgs e)
        {
            // Hiding can be skipped while Windows suspends the view. Reconcile
            // the layout with the actual input pane when the view returns.
            var pane = InputPane.GetForCurrentView();
            KeyboardPlaceholder.Height = e.Visible && pane.OccludedRect.Height > 0
                ? new GridLength(pane.OccludedRect.Height) : new GridLength(1, GridUnitType.Auto);
            if (e.Visible)
            {
                _ = ReconcileKeyboardLayoutAsync();
                var popups = VisualTreeHelper.GetOpenPopups(Window.Current);
                if (popups.Count > 0)
                {
                    return;
                }

                TextField.Focus(FocusState.Programmatic);
            }
        }

        private async System.Threading.Tasks.Task ReconcileKeyboardLayoutAsync()
        {
            try
            {
                // Visibility can arrive before InputPane's occluded rectangle is
                // updated. Read it once more after pending system layout events.
                await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                {
                    if (Window.Current?.Visible != true) return;
                    var height = InputPane.GetForCurrentView().OccludedRect.Height;
                    KeyboardPlaceholder.Height = height > 0
                        ? new GridLength(height) : new GridLength(1, GridUnitType.Auto);
                });
            }
            catch (Exception error) { StartupDiagnostics.Failure(error, "Keyboard resume layout"); }
        }

        public void Search()
        {
            ViewModel.SearchCommand.Execute();
        }

        private void OnCharacterReceived(CoreWindow sender, CharacterReceivedEventArgs args)
        {
            var character = Encoding.UTF32.GetString(BitConverter.GetBytes(args.KeyCode));
            if (character.Length == 0 || (char.IsControl(character[0]) && character != "\u0016") || char.IsWhiteSpace(character[0]))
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

                TextField.Focus(FocusState.Keyboard);

                // For some reason, this is paste
                if (character == "\u0016")
                {
                    TextField.Document.Selection.Paste(0);
                }
                else
                {
                    TextField.InsertText(character);
                }

                args.Handled = true;
            }
        }

        private void Dispatcher_AcceleratorKeyActivated(CoreDispatcher sender, AcceleratorKeyEventArgs args)
        {
            if (args.EventType != CoreAcceleratorKeyEventType.KeyDown && args.EventType != CoreAcceleratorKeyEventType.SystemKeyDown)
            {
                return;
            }

            var alt = Window.Current.CoreWindow.GetKeyState(Windows.System.VirtualKey.Menu).HasFlag(CoreVirtualKeyStates.Down);
            var ctrl = Window.Current.CoreWindow.GetKeyState(Windows.System.VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down);
            var shift = Window.Current.CoreWindow.GetKeyState(Windows.System.VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down);

            if (args.VirtualKey == Windows.System.VirtualKey.Delete && ViewModel.SelectionMode != ListViewSelectionMode.None && ViewModel.SelectedItems != null && ViewModel.SelectedItems.Count > 0)
            {
                ViewModel.MessagesDeleteCommand.Execute();
                args.Handled = true;
            }
            else if (args.VirtualKey == Windows.System.VirtualKey.C && ctrl && !alt && !shift && ViewModel.SelectionMode != ListViewSelectionMode.None && ViewModel.SelectedItems != null && ViewModel.SelectedItems.Count > 0)
            {
                ViewModel.MessagesCopyCommand.Execute();
                args.Handled = true;
            }
            else if (args.VirtualKey == Windows.System.VirtualKey.R && ctrl && !alt && !shift)
            {
                btnVoiceMessage.ToggleRecording();
                args.Handled = true;
            }
            else if (args.VirtualKey == Windows.System.VirtualKey.D && ctrl && !alt && !shift)
            {
                btnVoiceMessage.CancelRecording();
                args.Handled = true;
            }
            else if (args.VirtualKey == Windows.System.VirtualKey.Escape && !ctrl && !alt && !shift)
            {
                if (ViewModel.ComposerHeader != null && ViewModel.ComposerHeader.ReplyToMessage != null)
                {
                    ViewModel.ClearReplyCommand.Execute(null);
                    args.Handled = true;
                }
            }
            else if ((args.VirtualKey == Windows.System.VirtualKey.PageUp) && !ctrl && !alt && !shift && TextField.Document.Selection.StartPosition == 0 && ViewModel.Autocomplete == null)
            {
                var popups = VisualTreeHelper.GetOpenPopups(Window.Current);
                if (popups.Count > 0)
                {
                    return;
                }

                var focused = FocusManager.GetFocusedElement();
                if (focused is Selector || focused is SelectorItem || focused is Microsoft.UI.Xaml.Controls.ItemsRepeater || focused is ChatCell)
                {
                    return;
                }

                if (args.VirtualKey == Windows.System.VirtualKey.Up && (focused is TextBox || focused is RichEditBox))
                {
                    return;
                }

                var panel = Messages.ItemsPanelRoot as ItemsStackPanel;
                if (panel == null)
                {
                    return;
                }

                SelectorItem target;
                if (args.VirtualKey == Windows.System.VirtualKey.PageUp)
                {
                    target = Messages.ContainerFromIndex(panel.FirstVisibleIndex) as SelectorItem;
                }
                else
                {
                    target = Messages.ContainerFromIndex(panel.LastVisibleIndex) as SelectorItem;
                }

                if (target == null)
                {
                    return;
                }

                target.Focus(FocusState.Keyboard);
                args.Handled = true;
            }
            else if ((args.VirtualKey == Windows.System.VirtualKey.PageDown || args.VirtualKey == Windows.System.VirtualKey.Down) && !ctrl && !alt && !shift && TextField.Document.Selection.StartPosition == TextField.Text?.TrimEnd('\r', '\v').Length && ViewModel.Autocomplete == null)
            {
                var popups = VisualTreeHelper.GetOpenPopups(Window.Current);
                if (popups.Count > 0)
                {
                    return;
                }

                var focused = FocusManager.GetFocusedElement();
                if (focused is Selector || focused is SelectorItem || focused is Microsoft.UI.Xaml.Controls.ItemsRepeater || focused is ChatCell)
                {
                    return;
                }

                if (args.VirtualKey == Windows.System.VirtualKey.Down && (focused is TextBox || focused is RichEditBox))
                {
                    return;
                }

                var panel = Messages.ItemsPanelRoot as ItemsStackPanel;
                if (panel == null)
                {
                    return;
                }

                SelectorItem target;
                if (args.VirtualKey == Windows.System.VirtualKey.PageUp)
                {
                    target = Messages.ContainerFromIndex(panel.FirstVisibleIndex) as SelectorItem;
                }
                else
                {
                    target = Messages.ContainerFromIndex(panel.LastVisibleIndex) as SelectorItem;
                }

                if (target == null)
                {
                    return;
                }

                target.Focus(FocusState.Keyboard);
                args.Handled = true;
            }
        }

        public void OnBackRequested(HandledRoutedEventArgs args)
        {
            if (ViewModel.Search != null)
            {
                if (EnsureSearchMaskLoaded())
                {
                    args.Handled = SearchMask.OnBackRequested();
                }
            }

            if (ReplyMarkupPanel.Visibility == Visibility.Visible && ButtonMarkup.Visibility == Visibility.Visible)
            {
                CollapseMarkup(false);
                args.Handled = true;
            }

            if (StickersPanel != null && StickersPanel.Visibility == Visibility.Visible)
            {
                Stickers_Click(null, null as RoutedEventArgs); //Close StickersPanel
                args.Handled = true;
            }

            if (ViewModel.SelectionMode != ListViewSelectionMode.None)
            {
                ViewModel.SelectionMode = ListViewSelectionMode.None;
                args.Handled = true;
            }

            if (ViewModel.ComposerHeader != null && ViewModel.ComposerHeader.EditingMessage != null)
            {
                ViewModel.ClearReplyCommand.Execute(null);
                args.Handled = true;
            }

            if (args.Handled)
            {
                Focus(FocusState.Programmatic);
                TextField.Focus(FocusState.Programmatic);
            }
        }

        //private bool _isAlreadyLoading;
        //private bool _isAlreadyCalled;

        private bool _oldEmpty = true;
        private bool _oldEditing;

        private void CheckButtonsVisibility()
        {
            var editing = ViewModel.ComposerHeader?.EditingMessage != null;
            var empty = TextField.IsEmpty;

            FrameworkElement elementHide = null;
            FrameworkElement elementShow = null;

            if (empty != _oldEmpty && !editing)
            {
                if (empty)
                {
                    if (_oldEditing)
                    {
                        elementHide = btnEdit;
                        btnSendMessage.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        elementHide = btnSendMessage;
                        btnEdit.Visibility = Visibility.Collapsed;
                    }

                    elementShow = ButtonRecord;
                }
                else
                {
                    if (_oldEditing)
                    {
                        elementHide = btnEdit;
                        ButtonRecord.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        elementHide = ButtonRecord;
                        btnEdit.Visibility = Visibility.Collapsed;
                    }

                    elementShow = btnSendMessage;
                }
            }
            else if (editing != _oldEditing)
            {
                if (editing)
                {
                    if (_oldEmpty)
                    {
                        elementHide = ButtonRecord;
                        btnSendMessage.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        elementHide = btnSendMessage;
                        ButtonRecord.Visibility = Visibility.Collapsed;
                    }

                    elementShow = btnEdit;
                }
                else
                {
                    if (empty)
                    {
                        elementShow = ButtonRecord;
                        btnSendMessage.Visibility = Visibility.Collapsed;
                    }
                    else
                    {
                        elementShow = btnSendMessage;
                        ButtonRecord.Visibility = Visibility.Collapsed;
                    }

                    elementHide = btnEdit;
                }
            }
            //else
            //{
            //    btnSendMessage.Visibility = empty || editing ? Visibility.Collapsed : Visibility.Visible;
            //    btnEdit.Visibility = editing ? Visibility.Visible : Visibility.Collapsed;
            //    ButtonRecord.Visibility = empty && !editing ? Visibility.Visible : Visibility.Collapsed;
            //}

            if (elementHide == null || elementShow == null)
            {
                return;
            }

            //elementShow.Visibility = Visibility.Visible;
            //elementHide.Visibility = Visibility.Collapsed;

            var visualHide = ElementCompositionPreview.GetElementVisual(elementHide);
            var visualShow = ElementCompositionPreview.GetElementVisual(elementShow);

            visualHide.CenterPoint = new Vector3(24);
            visualShow.CenterPoint = new Vector3(24);

            var batch = visualShow.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                elementHide.Visibility = Visibility.Collapsed;
                elementShow.Visibility = Visibility.Visible;

                visualHide.Scale = visualShow.Scale = new Vector3(1);
                visualHide.Opacity = visualShow.Opacity = 1;
            };

            var hide1 = visualShow.Compositor.CreateVector3KeyFrameAnimation();
            hide1.InsertKeyFrame(0, new Vector3(1));
            hide1.InsertKeyFrame(1, new Vector3(0));

            var hide2 = visualShow.Compositor.CreateScalarKeyFrameAnimation();
            hide2.InsertKeyFrame(0, 1);
            hide2.InsertKeyFrame(1, 0);

            visualHide.StartAnimation("Scale", hide1);
            visualHide.StartAnimation("Opacity", hide2);

            elementShow.Visibility = Visibility.Visible;

            var show1 = visualShow.Compositor.CreateVector3KeyFrameAnimation();
            show1.InsertKeyFrame(1, new Vector3(1));
            show1.InsertKeyFrame(0, new Vector3(0));

            var show2 = visualShow.Compositor.CreateScalarKeyFrameAnimation();
            show2.InsertKeyFrame(1, 1);
            show2.InsertKeyFrame(0, 0);

            visualShow.StartAnimation("Scale", show1);
            visualShow.StartAnimation("Opacity", show2);

            batch.End();

            if (editing && editing != _oldEditing || empty != _oldEmpty)
            {
                var scheduled = ElementCompositionPreview.GetElementVisual(btnScheduled);
                var commands = ElementCompositionPreview.GetElementVisual(btnCommands);
                var markup = ElementCompositionPreview.GetElementVisual(btnMarkup);

                scheduled.CenterPoint = new Vector3(24);
                commands.CenterPoint = new Vector3(24);
                markup.CenterPoint = new Vector3(24);

                var show = empty && !editing;
                if (show)
                {
                    btnScheduled.Visibility = Visibility.Visible;
                    btnCommands.Visibility = Visibility.Visible;
                    btnMarkup.Visibility = Visibility.Visible;

                    batch = commands.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                    batch.Completed += (s, args) =>
                    {
                        btnScheduled.Visibility = Visibility.Visible;
                        btnCommands.Visibility = Visibility.Visible;
                        btnMarkup.Visibility = Visibility.Visible;

                        scheduled.Scale = commands.Scale = markup.Scale = new Vector3(1);
                        scheduled.Opacity = commands.Opacity = markup.Opacity = 1;
                    };

                    scheduled.StartAnimation("Scale", show1);
                    scheduled.StartAnimation("Opacity", show2);

                    commands.StartAnimation("Scale", show1);
                    commands.StartAnimation("Opacity", show2);

                    markup.StartAnimation("Scale", show1);
                    markup.StartAnimation("Opacity", show2);

                    batch.End();
                }
                else
                {
                    batch = commands.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                    batch.Completed += (s, args) =>
                    {
                        btnScheduled.Visibility = Visibility.Collapsed;
                        btnCommands.Visibility = Visibility.Collapsed;
                        btnMarkup.Visibility = Visibility.Collapsed;

                        scheduled.Scale = commands.Scale = markup.Scale = new Vector3(1);
                        scheduled.Opacity = commands.Opacity = markup.Opacity = 1;
                    };

                    scheduled.StartAnimation("Scale", hide1);
                    scheduled.StartAnimation("Opacity", hide2);

                    commands.StartAnimation("Scale", hide1);
                    commands.StartAnimation("Opacity", hide2);

                    markup.StartAnimation("Scale", hide1);
                    markup.StartAnimation("Opacity", hide2);

                    batch.End();
                }
            }

            _oldEmpty = empty;
            _oldEditing = editing;
        }

        private void CheckMessageBoxEmpty()
        {
            if (ReplyMarkupPanel.Visibility == Visibility.Visible && ButtonMarkup.Visibility == Visibility.Visible)
            {
                CollapseMarkup(false);
            }

            CheckButtonsVisibility();

            var viewModel = ViewModel;
            if (viewModel == null || viewModel.DisableWebPagePreview)
            {
                return;
            }

            var text = viewModel.GetText(TextGetOptions.None);
            var embedded = viewModel.ComposerHeader;

            TryGetWebPagePreview(viewModel.ProtoService, viewModel.Chat, text, result =>
            {
                this.BeginOnUIThread(() =>
                {
                    if (!string.Equals(text, viewModel.GetText(TextGetOptions.None)))
                    {
                        return;
                    }

                    if (result is LinkPreview LinkPreview)
                    {
                        if (embedded == null)
                        {
                            viewModel.ComposerHeader = new MessageComposerHeader { WebPagePreview = LinkPreview, WebPageUrl = LinkPreview.Url };
                        }
                        else
                        {
                            viewModel.ComposerHeader = new MessageComposerHeader { EditingMessage = embedded.EditingMessage, ReplyToMessage = embedded.ReplyToMessage, ReplyToQuote = embedded.ReplyToQuote, WebPagePreview = LinkPreview, WebPageUrl = LinkPreview.Url };
                        }
                    }
                    else if (embedded != null)
                    {
                        if (embedded.IsEmpty)
                        {
                            viewModel.ComposerHeader = null;
                        }
                        else if (embedded.WebPagePreview != null)
                        {
                            viewModel.ComposerHeader = new MessageComposerHeader { EditingMessage = embedded.EditingMessage, ReplyToMessage = embedded.ReplyToMessage, ReplyToQuote = embedded.ReplyToQuote, WebPagePreview = null };
                        }
                    }
                });
            });
        }

        private void TryGetWebPagePreview(IProtoService protoService, Chat chat, string text, Action<BaseObject> result)
        {
            if (chat == null)
            {
                result(null);
                return;
            }

            if (chat.Type is ChatTypeSecret)
            {
                var response = Client.Execute(new GetTextEntities(text));
                if (response is TextEntities entities)
                {
                    var urls = string.Empty;

                    foreach (var entity in entities.Entities)
                    {
                        if (entity.Type is TextEntityTypeUrl)
                        {
                            if (urls.Length > 0)
                            {
                                urls += " ";
                            }

                            urls += text.Substring(entity.Offset, entity.Length);
                        }
                    }

                    if (string.IsNullOrEmpty(urls))
                    {
                        result(null);
                        return;
                    }

                    protoService.Send(new GetLinkPreview(new FormattedText(urls, new TextEntity[0]), null), result);
                }
                else
                {
                    result(null);
                }
            }
            else
            {
                protoService.Send(new GetLinkPreview(new FormattedText(text.Format(), new TextEntity[0]), null), result);
            }
        }

        private void TextField_TextChanged(object sender, RoutedEventArgs e)
        {
            CheckMessageBoxEmpty();
        }

        private async void btnSendMessage_Click(object sender, RoutedEventArgs e)
        {
            await TextField.SendAsync();
        }

        private void Profile_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            if (ViewModel.CacheService.IsSavedMessages(chat))
            {
                ViewModel.NavigationService.Navigate(typeof(ChatSharedMediaPage), chat.Id, infoOverride: ApiInfo.CanUseDirectComposition ? new SlideNavigationTransitionInfo { Effect = SlideNavigationTransitionEffect.FromRight } : null);
            }
            else
            {
                if (ViewModel.CacheService.IsRepliesChat(chat))
                {
                    return;
                }

                ViewModel.NavigationService.Navigate(typeof(ProfilePage), "current-chat:" + chat.Id, infoOverride: ApiInfo.CanUseDirectComposition ? new SlideNavigationTransitionInfo { Effect = SlideNavigationTransitionEffect.FromRight } : null);
            }
        }

        private async void Attach_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            // The attachment flyout and the mobile sticker/emoji panel occupy
            // the same composer area. Close the panel without focusing the
            // text field, which would bring the keyboard back up.
            if (StickersPanel != null && (_stickersMode == StickersPanelMode.Overlay || _stickersMode == StickersPanelMode.Mobile))
            {
                Collapse_Click(StickersPanel, null);
            }

            var premium = CanUsePremiumComposerFeatures();
            AttachChecklist.Visibility = !premium || chat.Type is ChatTypeSecret || (chat.Type is ChatTypeSupergroup channel && channel.IsChannel)
                ? Visibility.Collapsed : Visibility.Visible;
            AttachGift.Visibility = chat.Type is ChatTypePrivate && !ViewModel.ProtoService.IsSavedMessages(chat)
                ? Visibility.Visible : Visibility.Collapsed;
            AttachQuickReplies.Visibility = premium && chat.Type is ChatTypePrivate && !ViewModel.ProtoService.IsSavedMessages(chat)
                ? Visibility.Visible : Visibility.Collapsed;

            var pane = InputPane.GetForCurrentView();
            if (pane.OccludedRect != Rect.Empty)
            {
                pane.TryHide();

                // TODO: Can't find any better solution
                await Task.Delay(200);
            }

            if (FlyoutBase.GetAttachedFlyout(ButtonAttach) is MenuFlyout flyout)
            {
                flyout.ShowAt(SettingsService.Current.ShowRecentFiles ? FlyoutArea : btnAttach);
            }
        }

        private void AttachPickerFlyout_ItemClick(object sender, MediaSelectedEventArgs e)
        {
            if (FlyoutBase.GetAttachedFlyout(ButtonAttach) is MenuFlyout flyout)
            {
                flyout.Hide();
            }

            ViewModel.SendStorageMediaCommand.Execute(new List<Entities.StorageMedia> { e.Item });
        }

        private void AttachPickerFlyout_ItemSelectionChanged(object sender, MediaSelectedItemsEventArgs e)
        {
            AttachMedia.Text = ConvertSelectedCount(e.SelectedItems.Count, true);
            AttachDocument.Text = ConvertSelectedCount(e.SelectedItems.Count, false);

            if (e.SelectedItems.Count == 0)
            {
                AttachMedia.Command = ViewModel.SendMediaCommand;
                AttachMedia.CommandParameter = null;
                AttachDocument.Command = ViewModel.SendDocumentCommand;
                AttachDocument.CommandParameter = null;
                AttachLocation.IsEnabled = true;
                AttachPoll.IsEnabled = true;
                AttachContact.IsEnabled = true;
            } else
            {
                AttachMedia.Command = ViewModel.SendStorageMediaCommand;
                AttachMedia.CommandParameter = e.SelectedItems;
                AttachDocument.Command = ViewModel.SendStorageFileCommand;
                AttachDocument.CommandParameter = e.SelectedItems;
                AttachLocation.IsEnabled = false;
                AttachPoll.IsEnabled = false;
                AttachContact.IsEnabled = false;
            }
        }

        private void InlineBotResults_ItemClick(object sender, ItemClickEventArgs e)
        {
            var collection = ViewModel.InlineBotResults;
            if (collection == null)
            {
                return;
            }

            var result = e.ClickedItem as InlineQueryResult;
            if (result == null)
            {
                return;
            }

            ViewModel.SendBotInlineResult(result, collection.GetQueryId(result));
        }

#region Drag & Drop

        private void OnDragOver(object sender, DragEventArgs e)
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
        }

        private async void OnDrop(object sender, DragEventArgs e)
        {
            await ViewModel.HandlePackageAsync(e.DataView);
        }
        //gridLoading.Visibility = Visibility.Visible;

#endregion

        private async void Reply_Click(object sender, RoutedEventArgs e)
        {
            if (sender is MessageReferenceBase referenceBase)
            {
                var message = referenceBase.MessageId;
                if (message != 0)
                {
                    await ViewModel.LoadMessageSliceAsync(null, message);

                    ViewModel.LockedPinnedMessageId = message;
                    UpdatePinnedMessage();
                }
            }
            else
            {
                var reference = sender as MessageReference;
                var message = reference.MessageId;

                if (message != 0)
                {
                    await ViewModel.LoadMessageSliceAsync(null, message);
                }
            }
        }

        private void ReplyMarkup_ButtonClick(object sender, ReplyMarkupButtonClickEventArgs e)
        {
            var panel = sender as ReplyMarkupPanel;
            if (panel != null)
            {
                ViewModel.KeyboardButtonExecute(panel.DataContext as MessageViewModel, e.Button);
            }
        }

        private StickersPanelMode CurrentPanelMode
        {
            get
            {

                if (ApiInfo.IsFullExperience)
                {
                    return ActualWidth >= SIDEBAR_MIN_WIDTH
                       && SettingsService.Current.Stickers.IsSidebarEnabled
                           ? StickersPanelMode.Sidebar
                           : StickersPanelMode.Overlay;
                }

                return ActualWidth >= SIDEBAR_MIN_WIDTH
                    && SettingsService.Current.Stickers.IsSidebarEnabled
                    ? StickersPanelMode.Sidebar
                    : StickersPanelMode.Mobile;
            }
        }

        public double LastKnownKeyboardHeight {
            get => _lastKnownKeyboardHeight < 1 ? SettingsService.Current.Appearance.LastKnownHorizontalKeyboardHeight : _lastKnownKeyboardHeight;
            set {
                _lastKnownKeyboardHeight = value;
                if (value > 200 &&
                    Windows.Graphics.Display.DisplayInformation.GetForCurrentView().CurrentOrientation is Windows.Graphics.Display.DisplayOrientations orientation &&
                    (orientation != Windows.Graphics.Display.DisplayOrientations.Landscape || orientation != Windows.Graphics.Display.DisplayOrientations.LandscapeFlipped))
                    SettingsService.Current.Appearance.LastKnownHorizontalKeyboardHeight = value;
            }
        }

        private void Stickers_Click(object sender, RoutedEventArgs e)
        {
            switch (CurrentPanelMode)
            {
                case StickersPanelMode.Overlay:
                    Stickers_Click(sender, null as PointerRoutedEventArgs);
                    break;
                case StickersPanelMode.Sidebar:
                    ShowHideDockedStickersPanel(true);
                    break;
                case StickersPanelMode.Mobile:
                    ShowHideDockedStickersPanel(false);
                    break;
            }
        }

        private void ShowHideDockedStickersPanel(bool sidebar, bool? show = null)
        {
            if (show == false && StickersPanel == null)
            {
                return;
            }

            var stickersPanel = EnsureStickersPanel();
            if (stickersPanel == null)
            {
                return;
            }

            VisualStateManager.GoToState(this, sidebar ? "SidebarState" : "NarrowState", false);
            stickersPanel.SetView(sidebar ? StickersPanelMode.Sidebar : StickersPanelMode.Mobile);

            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            if (StickersPanel.Visibility == Visibility.Collapsed || _stickersMode == StickersPanelMode.Overlay)
            {
                if (show == false)
                {
                    return;
                }

                _stickersMode = sidebar ? StickersPanelMode.Sidebar : StickersPanelMode.Mobile;
                ButtonStickers.IsChecked = true;
                SettingsService.Current.IsSidebarOpen = sidebar;

                Focus(FocusState.Programmatic);
                TextField.Focus(FocusState.Programmatic);

                InputPane.GetForCurrentView().TryHide();

                if (!sidebar)
                {
                    StickersPanel.MaxHeight = Math.Max(StickersPanel.MinHeight, LastKnownKeyboardHeight);
                    StickersPanel.Height = LastKnownKeyboardHeight;
                }

                StickersPanel.Visibility = Visibility.Visible;
                StickersPanel.Refresh();

                ViewModel.OpenStickersCommand.Execute(null);

                if (ApiInfo.IsFullExperience)
                {
                    _stickersPanel.StopAnimation("Opacity");
                    _stickersPanel.Clip?.StopAnimation("LeftInset");
                    _stickersPanel.Clip?.StopAnimation("TopInset");

                    _stickersPanel.Opacity = 1;
                    _stickersPanel.Clip = Window.Current.Compositor.CreateInsetClip();
                }
            }
            else
            {
                if (show == true)
                {
                    return;
                }

                Focus(FocusState.Programmatic);
                TextField.Focus(FocusState.Keyboard);

                // Do not collapse if keyboard is shown:
                if (UIViewSettings.GetForCurrentView().UserInteractionMode == UserInteractionMode.Mouse)
                    Collapse_Click(StickersPanel, null);
                else if (StickersPanel.Height.Equals(double.NaN))
                    StickersPanel_ExpandButtonClicked(null, false); // regular size animation
            }
        }

        private bool HasBotMenuOrCommands()
        {
            var chat = ViewModel.Chat;
            return ViewModel.HasBotCommands || (chat?.Type is ChatTypePrivate peer && ViewModel.ProtoService.GetUser(peer.UserId)?.Type is UserTypeBot);
        }

        private async void OpenBotMainApp_Click(object sender, RoutedEventArgs e)
        {
            var chatId = ViewModel.Chat?.Id;
            var service = ViewModel.ProtoService;
            if (_composerBotMenu != null && await ViewModel.OpenBotMenuWebAppAsync()) return;
            if (ViewModel.Chat?.Id != chatId || !ReferenceEquals(service, ViewModel.ProtoService)) return;
            await ViewModel.OpenBotMainWebAppAsync();
        }

        private object _composerBotMenuService;
        private long _composerBotMenuUserId;
        private BotMenuButton _composerBotMenu;
        private int _composerBotMenuGeneration;

        private async void UpdateBotMainAppButton(Chat chat, User user = null, UserFullInfo fullInfo = null)
        {
            if (chat?.Id != ViewModel.Chat?.Id) return;
            var service = ViewModel.ProtoService;
            var peer = chat?.Type as ChatTypePrivate;
            user = peer == null ? null : user?.Id == peer.UserId ? user : service.GetUser(peer.UserId);
            var bot = user?.Type as UserTypeBot;
            var userId = bot == null ? 0 : user.Id;
            if (fullInfo == null && ReferenceEquals(_composerBotMenuService, service) && _composerBotMenuUserId == userId)
            {
                ButtonOpenBotMainApp.Visibility = bot != null && (bot.HasMainWebApp || _composerBotMenu != null)
                    ? Visibility.Visible : Visibility.Collapsed;
                return;
            }
            var generation = ++_composerBotMenuGeneration;
            _composerBotMenuService = service;
            _composerBotMenuUserId = userId;
            _composerBotMenu = null;
            BotMainAppIcon.Visibility = Visibility.Visible;
            BotMenuWebAppIcon.Visibility = Visibility.Collapsed;
            ButtonOpenBotMainAppText.Text = Strings.Resources.Open;
            UpdateComposerBotButtonLayout(TextFieldPanel.ActualWidth);
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(ButtonOpenBotMainApp, Strings.Resources.Open);
            ButtonOpenBotMainApp.Visibility = bot?.HasMainWebApp == true ? Visibility.Visible : Visibility.Collapsed;
            if (bot == null) return;
            try
            {
                var menu = fullInfo != null ? fullInfo.BotInfo?.MenuButton :
                    await MessageHelper.GetBotWebAppMenuAsync(service, userId);
                if (generation != _composerBotMenuGeneration || ViewModel.Chat?.Id != chat.Id ||
                    !ReferenceEquals(service, ViewModel.ProtoService)) return;
                if (!MessageHelper.TryGetBotMenuWebAppUri(menu, out _)) return;
                _composerBotMenu = menu;
                BotMainAppIcon.Visibility = Visibility.Collapsed;
                BotMenuWebAppIcon.Visibility = Visibility.Visible;
                ButtonOpenBotMainAppText.Text = string.IsNullOrWhiteSpace(menu.Text) ? Strings.Resources.Open : menu.Text;
                UpdateComposerBotButtonLayout(TextFieldPanel.ActualWidth);
                Windows.UI.Xaml.Automation.AutomationProperties.SetName(ButtonOpenBotMainApp, ButtonOpenBotMainAppText.Text);
                ButtonOpenBotMainApp.Visibility = Visibility.Visible;
            }
            catch (Exception error)
            {
                if (generation == _composerBotMenuGeneration) _composerBotMenuService = null;
                StartupDiagnostics.Trace("miniapp.bot_menu.lookup.failed type=" + error.GetType().Name);
            }
        }
        private async void Commands_Click(object sender, RoutedEventArgs e)
        {
            if (await ViewModel.OpenBotMenuWebAppAsync()) return;
            TextField.SetText("/", null);
            TextField.Focus(FocusState.Keyboard);
        }

        private void Markup_Click(object sender, RoutedEventArgs e)
        {
            if (ReplyMarkupPanel.Visibility == Visibility.Visible)
            {
                CollapseMarkup(true);
            }
            else
            {
                ShowMarkup();
            }
        }

        private void CollapseMarkup(bool keyboard)
        {
            ReplyMarkupPanel.Visibility = Visibility.Collapsed;

            ButtonMarkup.Glyph = "\uE90F";
            Automation.SetToolTip(ButtonMarkup, Strings.Resources.AccDescrBotCommands);

            if (keyboard)
            {
                Focus(FocusState.Programmatic);
                TextField.Focus(FocusState.Keyboard);

                InputPane.GetForCurrentView().TryShow();
            }
        }

        public void ShowMarkup()
        {
            ReplyMarkupPanel.Visibility = Visibility.Visible;

            ButtonMarkup.Glyph = "\uE910";
            Automation.SetToolTip(ButtonMarkup, Strings.Resources.AccDescrShowKeyboard);

            Focus(FocusState.Programmatic);
            TextField.Focus(FocusState.Programmatic);

            InputPane.GetForCurrentView().TryHide();
        }

        private void TextField_Tapped(object sender, TappedRoutedEventArgs e)
        {
            if (ReplyMarkupPanel.Visibility == Visibility.Visible && ButtonMarkup.Visibility == Visibility.Visible)
            {
                CollapseMarkup(false);
            }

            InputPane.GetForCurrentView().TryShow();
        }

        private void Participant_Click(object sender, RoutedEventArgs e)
        {
            var control = sender as FrameworkElement;

            var message = control.Tag as MessageViewModel;
            if (message == null)
            {
                return;
            }

            if (message.IsSaved())
            {
                if (message.ForwardInfo?.Origin is MessageOriginUser fromUser)
                {
                    ViewModel.OpenUser(fromUser.SenderUserId);
                }
                else if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
                {
                    ViewModel.OpenChat(fromChat.SenderChatId, true);
                }
                else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
                {
                    // TODO: verify if this is sufficient
                    ViewModel.OpenChat(fromChannel.ChatId);
                }
                else if (message.ForwardInfo?.Origin is MessageOriginHiddenUser)
                {
                    Window.Current.ShowTeachingTip(sender as FrameworkElement, Strings.Resources.HidAccount);
                    //await MessagePopup.ShowAsync(Strings.Resources.HidAccount, Strings.Resources.AppName, Strings.Resources.OK);
                }
            }
            if (ViewModel.CacheService.TryGetChat(message.SenderId, out Chat senderChat))
            {
                if (senderChat.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel)
                {
                    ViewModel.OpenChat(senderChat.Id);
                }
                else
                {
                    ViewModel.OpenChat(senderChat.Id, true);
                }
            }
            else if (message.SenderId is MessageSenderUser senderUser)
            {
                ViewModel.OpenUser(senderUser.UserId);
            }
        }

        private void Action_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            var message = button.Tag as MessageViewModel;

            if (message == null)
            {
                return;
            }

            if (message.IsSaved())
            {
                if (message.ForwardInfo?.Origin is MessageOriginUser || message.ForwardInfo?.Origin is MessageOriginChat)
                {
                    ViewModel.NavigationService.NavigateToChat(message.ForwardInfo.GetFromChatIdCompat(), message.ForwardInfo.GetFromMessageIdCompat());
                }
                else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
                {
                    ViewModel.NavigationService.NavigateToChat(fromChannel.ChatId, fromChannel.MessageId);
                }
            }
            else
            {
                ViewModel.MessageShareCommand.Execute(message);
            }
        }

        private void List_ItemClick(object sender, ItemClickEventArgs e)
        {
            _selectionFromItemClick = true;
        }

        private void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (ViewModel.SelectionMode == ListViewSelectionMode.Multiple)
            {
                ViewModel.ExpandSelection(Messages.SelectedItems.Cast<MessageViewModel>());

                //if (ViewModel.SelectedItems.IsEmpty())
                //{
                //    ViewModel.SelectionMode = ListViewSelectionMode.None;
                //}
            }

            if (_selectionFromItemClick && Messages.SelectedItems.Count < 1)
            {
                ViewModel.SelectionMode = ListViewSelectionMode.None;
            }

            _selectionFromItemClick = false;
        }

#region Context menu

        private void Menu_ContextRequested(object sender, RoutedEventArgs e)
        {
            var flyout = new MenuFlyout();

            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            //var user = chat.Type is ChatTypePrivate privata ? ViewModel.ProtoService.GetUser(privata.UserId) : null;
            var user = ViewModel.CacheService.GetUser(chat);
            var secret = chat.Type is ChatTypeSecret;
            var basicGroup = chat.Type is ChatTypeBasicGroup basicGroupType ? ViewModel.ProtoService.GetBasicGroup(basicGroupType.BasicGroupId) : null;
            var supergroup = chat.Type is ChatTypeSupergroup supergroupType ? ViewModel.ProtoService.GetSupergroup(supergroupType.SupergroupId) : null;

            // Search already has a dedicated button in the chat header.
            if (!secret && (DesktopTranslationPreferences.Chats(ViewModel.ProtoService)
                || Windows.Storage.ApplicationData.Current.LocalSettings.Values[ChatTranslationPopup.Key(ViewModel.ProtoService, chat.Id)] is string))
            {
                var translation = new MenuFlyoutItem
                {
                    Text = TranslateMessagePopup.Label("TranslateChat", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText456"), "Translate chat"),
                    Icon = new SymbolIcon(Symbol.World)
                };
                translation.Click += ModernTranslation_Click;
                flyout.Items.Add(translation);
            }


            if (supergroup != null && !(supergroup.Status is ChatMemberStatusCreator) && (supergroup.IsChannel || !string.IsNullOrEmpty(supergroup.GetActiveUsername())))
            {
                flyout.CreateFlyoutItem(ViewModel.ReportCommand, Strings.Resources.ReportChat, new FontIcon { Glyph = Icons.Report });
            }
            if (user != null && user.Id != ViewModel.CacheService.Options.MyId)
            {
                if (!user.IsContact)
                {
                    if (!string.IsNullOrEmpty(user.PhoneNumber))
                    {
                        flyout.CreateFlyoutItem(ViewModel.AddContactCommand, Strings.Resources.AddToContacts, new FontIcon { Glyph = Icons.AddUser });
                    }
                    else
                    {
                        flyout.CreateFlyoutItem(ViewModel.ShareContactCommand, Strings.Resources.ShareMyContactInfo, new FontIcon { Glyph = Icons.Share });
                    }
                }
            }
            //if (secret)
            {
                flyout.CreateFlyoutItem(ViewModel.SetTimerCommand, Strings.Resources.SetTimer, new FontIcon { Glyph = Icons.Timer });
            }
            if (user != null || basicGroup != null || (supergroup != null && !supergroup.IsChannel && string.IsNullOrEmpty(supergroup.GetActiveUsername())))
            {
                flyout.CreateFlyoutItem(ViewModel.ChatClearCommand, Strings.Resources.ClearHistory, new FontIcon { Glyph = Icons.Clear });
            }
            if (user != null)
            {
                flyout.CreateFlyoutItem(ViewModel.ChatDeleteCommand, Strings.Resources.DeleteChatUser, new FontIcon { Glyph = Icons.Delete });
            }
            if (basicGroup != null)
            {
                flyout.CreateFlyoutItem(ViewModel.ChatDeleteCommand, Strings.Resources.DeleteAndExit, new FontIcon { Glyph = Icons.Delete });
            }
            if ((user != null && user.Id != ViewModel.CacheService.Options.MyId) || basicGroup != null || (supergroup != null && !supergroup.IsChannel))
            {
                var muted = ViewModel.CacheService.GetNotificationSettingsMuteFor(chat) > 0;
                flyout.CreateFlyoutItem(
                    muted ? ViewModel.UnmuteCommand : ViewModel.MuteCommand,
                    muted ? Strings.Resources.UnmuteNotifications : Strings.Resources.MuteNotifications,
                    new FontIcon { Glyph = muted ? Icons.Unmute : Icons.Mute });
            }

            //if (currentUser == null || !currentUser.IsSelf)
            //{
            //    this.muteItem = this.headerItem.addSubItem(18, null);
            //}
            //else if (currentUser.IsSelf)
            //{
            //    CreateFlyoutItem(ref flyout, null, Strings.Resources.AddShortcut);
            //}
            if (user != null && user.Type is UserTypeBot)
            {
                var fullInfo = ViewModel.ProtoService.GetUserFull(user.Id);
                if (fullInfo != null)
                {
                    if (fullInfo.GetCommandsCompat().Any(x => x.Command.Equals("Settings")))
                    {
                        flyout.CreateFlyoutItem(null, Strings.Resources.BotSettings);
                    }

                    if (fullInfo.GetCommandsCompat().Any(x => x.Command.Equals("help")))
                    {
                        flyout.CreateFlyoutItem(null, Strings.Resources.BotHelp);
                    }
                }
            }

            var hidden = ViewModel.Settings.GetChatPinnedMessage(chat.Id);
            if (hidden != 0)
            {
                flyout.CreateFlyoutItem(ViewModel.PinnedShowCommand, Strings.Resources.PinnedMessages, new FontIcon { Glyph = Icons.Pin });
            }

            if (flyout.Items.Count > 0)
            {
                if (ApiInfo.CanUseNewFlyoutPlacementMode)
                {
                    flyout.Placement = FlyoutPlacementMode.BottomEdgeAlignedRight;
                }

                flyout.ShowAt((Button)sender);
            }
        }

        private void Send_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            if (ViewModel.Type != DialogType.History)
            {
                return;
            }

            var self = ViewModel.CacheService.IsSavedMessages(chat);

            var flyout = new MenuFlyout();
            flyout.CreateFlyoutItem(new RelayCommand(async () => await TextField.SendAsync(true)), Strings.Resources.SendWithoutSound, new FontIcon { Glyph = Icons.Mute });
            flyout.CreateFlyoutItem(new RelayCommand(async () => await TextField.ScheduleAsync()), self ? Strings.Resources.SetReminder : Strings.Resources.ScheduleMessage, new FontIcon { Glyph = Icons.Schedule });

            if (ApiInfo.CanUseNewFlyoutPlacementMode)
            {
                flyout.ShowAt(sender, new FlyoutShowOptions { Placement = FlyoutPlacementMode.TopEdgeAlignedRight });
            }
            else
            {
                flyout.ShowAt(sender as FrameworkElement);
            }
        }

        private async void Message_ContextRequested(UIElement sender, ContextRequestedEventArgs args)
        {
            var flyout = new MenuFlyout();

            var element = sender as FrameworkElement;
            var message = element.Tag as MessageViewModel;
            if (message == null && sender is SelectorItem selector && selector.ContentTemplateRoot is FrameworkElement content)
            {
                element = content;
                message = content.Tag as MessageViewModel;

                if (content is MessageBubble == false)
                {
                    element = content.FindName("Bubble") as FrameworkElement;
                }
                else if (content is StackPanel panel && !(content is MessageBubble))
                {
                    element = panel.FindName("Service") as FrameworkElement;
                }
            }

            if (message == null || message.Id == 0)
            {
                return;
            }

            var chat = message.GetChat();
            if (chat == null)
            {
                return;
            }

            if (args.TryGetPosition(Window.Current.Content as FrameworkElement, out Point point))
            {
                var children = VisualTreeHelper.FindElementsInHostCoordinates(point, element);
                var textBlock = children.FirstOrDefault(x => x is RichTextBlock) as RichTextBlock;
                if (textBlock != null)
                {
                    MessageHelper.Hyperlink_ContextRequested(message, textBlock, args);

                    if (args.Handled)
                    {
                        return;
                    }
                }

                var button = children.FirstOrDefault(x => x is Button inline && inline.Tag is InlineKeyboardButton) as Button;
                if (button != null && button.Tag is InlineKeyboardButton inlineButton && inlineButton.Type is InlineKeyboardButtonTypeUrl url)
                {
                    MessageHelper.Hyperlink_ContextRequested(button, url.Url, args);

                    if (args.Handled)
                    {
                        return;
                    }
                }

                if (message.Content is MessageAlbum album)
                {
                    var child = children.FirstOrDefault(x => x is IContent) as IContent;
                    if (child != null)
                    {
                        message = child.Message;
                    }
                    else
                    {
                        message = album.Messages.FirstOrDefault() ?? message;
                    }
                }
            }

            var response = await ViewModel.ProtoService.SendAsync(new GetMessage(message.ChatId, message.Id));
            if (response is Message refreshed)
            {
                message.Replace(refreshed);
            }

            // In current TDLib the action flags live in MessageProperties.
            // GetMessageProperties is asynchronous, so Client.Execute can't be
            // used for these predicates. Refresh it every time the context menu
            // is opened and cache it for DeleteMessagesPopup as well.
            var properties = await ViewModel.ProtoService.SendAsync(new GetMessageProperties(message.ChatId, message.Id)) as MessageProperties;
            if (properties != null)
            {
                message.Get().SetPropertiesCompat(properties);
            }

            if (message.SendingState is MessageSendingStateFailed || message.SendingState is MessageSendingStatePending)
            {
                if (message.SendingState is MessageSendingStateFailed)
                {
                    var failed = message.SendingState as MessageSendingStateFailed;
                    var failure = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText457") };
                    failure.Click += async (s, e) => await MessagePopup.ShowAsync(failed.Error?.Message ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText458"), Amugram.Services.LocaleService.Current.GetString("Additional.BackportText457"), Strings.Resources.OK);
                    flyout.Items.Add(failure);
                    flyout.CreateFlyoutItem(MessageRetry_Loaded, ViewModel.MessageRetryCommand, message, Strings.Resources.Retry, new FontIcon { Glyph = Icons.Retry });
                }

                flyout.CreateFlyoutItem(MessageCopy_Loaded, ViewModel.MessageCopyCommand, message, Strings.Resources.Copy, new FontIcon { Glyph = Icons.Copy });
                flyout.CreateFlyoutItem(MessageDelete_Loaded, ViewModel.MessageDeleteCommand, message, Strings.Resources.Delete, new FontIcon { Glyph = Icons.Delete });
            }
            else
            {
                // Scheduled
                flyout.CreateFlyoutItem(MessageSendNow_Loaded, ViewModel.MessageSendNowCommand, message, Strings.Resources.MessageScheduleSend, new FontIcon { Glyph = Icons.Send, FontFamily = new FontFamily("ms-appx:///Assets/Fonts/Telegram.ttf#Telegram") });
                flyout.CreateFlyoutItem(MessageReschedule_Loaded, ViewModel.MessageRescheduleCommand, message, Strings.Resources.MessageScheduleEditTime, new FontIcon { Glyph = Icons.Schedule });

                // Quick reactions. UWP MenuFlyout can't host the modern desktop
                // horizontal reaction strip, so expose the same fast choices as the
                // first submenu instead of hiding reaction controls completely.
                await AddQuickReactionMenuAsync(flyout, message);

                // Manual server translation is available for text and media captions.
                // Secret chats must never send their locally decrypted text for translation.
                if (DesktopTranslationPreferences.Messages(ViewModel.ProtoService) && !(chat.Type is ChatTypeSecret) && message.SchedulingState == null
                    && !string.IsNullOrWhiteSpace(message.Content.GetCaption()?.Text))
                {
                    var translate = new MenuFlyoutItem
                    {
                        Text = TranslateMessagePopup.Label("TranslateMessage", Amugram.Services.LocaleService.Current.GetString("Additional.BackportText377"), "Translate"),
                        Icon = new SymbolIcon(Symbol.World)
                    };
                    var translationMessage = message;
                    translate.Click += async (s, e) => await new TranslateMessagePopup(
                        ViewModel.ProtoService, translationMessage.ChatId, translationMessage.Id,
                        chat.HasProtectedContent || !translationMessage.CanBeSaved).ShowQueuedAsync(ViewModel.NavigationService);
                    flyout.Items.Add(translate);
                }

                if (message.IsOutgoing && message.EphemeralContent != null)
                {
                    flyout.CreateFlyoutSeparator();
                    flyout.CreateFlyoutItem(
                        new RelayCommand(() => ViewModel.RevertMessage(message)),
                        Strings.Resources.Undo,
                        new FontIcon { Glyph = Icons.Undo });
                }

                // Generic
                AddModernMessageFeatures(flyout, message, properties);
                flyout.CreateFlyoutItem(MessageReply_Loaded, ViewModel.MessageReplyCommand, message, Strings.Resources.Reply, new FontIcon { Glyph = Icons.Reply });
                flyout.CreateFlyoutItem(MessageEdit_Loaded, ViewModel.MessageEditCommand, message, Strings.Resources.Edit, new FontIcon { Glyph = Icons.Edit });
                flyout.CreateFlyoutItem(MessageThread_Loaded, ViewModel.MessageThreadCommand, message, message.InteractionInfo?.ReplyInfo?.ReplyCount > 0 ? Locale.Declension("ViewReplies", message.InteractionInfo.ReplyInfo.ReplyCount) : Strings.Resources.ViewThread, new FontIcon { Glyph = Icons.Thread, FontFamily = new FontFamily("ms-appx:///Assets/Fonts/Telegram.ttf#Telegram") });

                if (message.Get().CanGetViewersCompat())
                {
                    var readBy = new MenuFlyoutItem
                    {
                        Text = Strings.Resources.AccDescrMsgRead,
                        Icon = new FontIcon
                        {
                            Glyph = Icons.MarkAsRead,
                            FontFamily = App.Current.Resources["TelegramThemeFontFamily"] as FontFamily
                        }
                    };
                    readBy.Click += async (s, e) => await ShowMessageViewersAsync(message);
                    flyout.Items.Add(readBy);
                }

                flyout.CreateFlyoutSeparator();

                // Manage
                flyout.CreateFlyoutItem(MessagePin_Loaded, ViewModel.MessagePinCommand, message, message.IsPinned ? Strings.Resources.UnpinMessage : Strings.Resources.PinMessage, new FontIcon { Glyph = message.IsPinned ? Icons.Unpin : Icons.Pin });

                flyout.CreateFlyoutItem(MessageForward_Loaded, ViewModel.MessageForwardCommand, message, Strings.Resources.Forward, new FontIcon { Glyph = Icons.Forward });
                flyout.CreateFlyoutItem(MessageReport_Loaded, ViewModel.MessageReportCommand, message, Strings.Resources.ReportChat, new FontIcon { Glyph = Icons.Report });
                flyout.CreateFlyoutItem(MessageDelete_Loaded, ViewModel.MessageDeleteCommand, message, Strings.Resources.Delete, new FontIcon { Glyph = Icons.Delete });
                flyout.CreateFlyoutItem(MessageSelect_Loaded, ViewModel.MessageSelectCommand, message, Strings.Additional.Select, new FontIcon { Glyph = Icons.Select });

                flyout.CreateFlyoutSeparator();

                // Copy
                flyout.CreateFlyoutItem(MessageCopy_Loaded, ViewModel.MessageCopyCommand, message, Strings.Resources.Copy, new FontIcon { Glyph = Icons.Copy });
                flyout.CreateFlyoutItem(MessageCopyLink_Loaded, ViewModel.MessageCopyLinkCommand, message, Strings.Resources.CopyLink, new FontIcon { Glyph = Icons.CopyLink });
                flyout.CreateFlyoutItem(MessageCopyMedia_Loaded, ViewModel.MessageCopyMediaCommand, message, Strings.Additional.CopyImage, new FontIcon { Glyph = Icons.CopyImage });

                flyout.CreateFlyoutSeparator();

                // Stickers
                flyout.CreateFlyoutItem(MessageAddSticker_Loaded, ViewModel.MessageAddStickerCommand, message, Strings.Resources.AddToStickers, new FontIcon { Glyph = Icons.Stickers, FontFamily = Constants.SymbolThemeFontFamily });
                flyout.CreateFlyoutItem(MessageFaveSticker_Loaded, ViewModel.MessageFaveStickerCommand, message, Strings.Resources.AddToFavorites, new FontIcon { Glyph = Icons.Favorite });
                flyout.CreateFlyoutItem(MessageUnfaveSticker_Loaded, ViewModel.MessageUnfaveStickerCommand, message, Strings.Resources.DeleteFromFavorites, new FontIcon { Glyph = Icons.Unfavorite });

                flyout.CreateFlyoutSeparator();

                // Files
                flyout.CreateFlyoutItem(MessageSaveAnimation_Loaded, ViewModel.MessageSaveAnimationCommand, message, Strings.Resources.SaveToGIFs, new FontIcon { Glyph = Icons.Animations, FontFamily = Constants.SymbolThemeFontFamily });
                flyout.CreateFlyoutItem(MessageSaveMedia_Loaded, ViewModel.MessageSaveMediaCommand, message, Strings.Additional.SaveAs, new FontIcon { Glyph = Icons.SaveAs });
                flyout.CreateFlyoutItem(MessageSaveMedia_Loaded, ViewModel.MessageOpenWithCommand, message, Strings.Resources.OpenInExternalApp, new FontIcon { Glyph = Icons.OpenIn });
                if (SettingsService.Current.Diagnostics.ShowOpenWithVlc && message?.Content is MessageVideo)
                    flyout.CreateFlyoutItem(MessageSaveMedia_Loaded, ViewModel.MessageOpenWithVlcCommand, message, Strings.Resources.OpenInExternalApp + " VLC", new FontIcon { Glyph = Icons.Play });
                if (SettingsService.Current.Diagnostics.ShowFilesInFolder)
                flyout.CreateFlyoutItem(MessageSaveMedia_Loaded, ViewModel.MessageOpenFolderCommand, message, Strings.Additional.ShowInFolder, new FontIcon { Glyph = Icons.Folder });

                // Contacts
                flyout.CreateFlyoutItem(MessageAddContact_Loaded, ViewModel.MessageAddContactCommand, message, Strings.Resources.AddContactTitle, new FontIcon { Glyph = Icons.Contact });
                //CreateFlyoutItem(ref flyout, MessageSaveDownload_Loaded, ViewModel.MessageSaveDownloadCommand, messageCommon, Strings.Resources.SaveToDownloads);

                // Polls
                flyout.CreateFlyoutItem(MessageUnvotePoll_Loaded, ViewModel.MessageUnvotePollCommand, message, Strings.Resources.Unvote, new FontIcon { Glyph = Icons.Undo });
                flyout.CreateFlyoutItem(MessageStopPoll_Loaded, ViewModel.MessageStopPollCommand, message, Strings.Resources.StopPoll, new FontIcon { Glyph = Icons.Restricted });

                // The old DEBUG-only "Delete from disk" command deleted only
                // TDLib's cached media file and looked like message deletion.
                // Keep the real Delete action above and don't expose the cache
                // maintenance command in the message context menu.
            }

            //sender.ContextFlyout = menu;

            if (flyout.Items.Count > 0 && flyout.Items[flyout.Items.Count - 1] is MenuFlyoutSeparator)
            {
                flyout.Items.RemoveAt(flyout.Items.Count - 1);
            }

            args.ShowAt(flyout, sender as FrameworkElement);
        }

        private async Task AddQuickReactionMenuAsync(MenuFlyout flyout, MessageViewModel message)
        {
            if (flyout == null || message == null || message.Id == 0) return;

            var reactions = await GetAvailableQuickReactionsAsync(message);
            if (reactions == null || reactions.Count == 0) return;

            var keyboardWasOpen = InputPane.GetForCurrentView().OccludedRect.Height > 0;
            var bar = new MenuFlyoutReactionsBar();
            bar.SetReactions(reactions, message.ProtoService);
            bar.ReactionSelected += (sender, reaction) =>
            {
                if (!keyboardWasOpen)
                {
                    EventHandler<object> closed = null;
                    closed = async (s, e) =>
                    {
                        flyout.Closed -= closed;
                        await Dispatcher.RunAsync(CoreDispatcherPriority.Low, () =>
                        {
                            Messages.Focus(FocusState.Programmatic);
                            InputPane.GetForCurrentView().TryHide();
                        });
                    };
                    flyout.Closed += closed;
                }
                flyout.Hide();
                var chosen = message.InteractionInfo?.Reactions?.Reactions?
                    .Any(x => x?.IsChosen == true && SameReaction(x.Type, reaction)) == true;
                if (chosen)
                    ViewModel.ProtoService.Send(new RemoveMessageReaction(message.ChatId, message.Id, reaction));
                else
                    ViewModel.ProtoService.Send(new AddMessageReaction(message.ChatId, message.Id, reaction, false, true));
            };

            flyout.Items.Add(bar);
            flyout.Items.Add(new MenuFlyoutSeparator());
        }

        private async Task<IList<ReactionType>> GetAvailableQuickReactionsAsync(MessageViewModel message)
        {
            var chat = ViewModel?.ProtoService?.GetChat(message.ChatId);
            if (chat == null || ViewModel.ProtoService.IsSavedMessages(chat)) return null;

            var response = await ViewModel.ProtoService.SendAsync(
                new GetMessageAvailableReactions(message.ChatId, message.Id, 7));
            if (!(response is AvailableReactions available) ||
                available.UnavailabilityReason != null || available.AreTags)
                return null;

            var result = new List<ReactionType>();
            var added = new HashSet<string>();
            AppendAvailableReactions(result, added, available.TopReactions);
            AppendAvailableReactions(result, added, available.RecentReactions);
            return result;
        }

        private static void AppendAvailableReactions(IList<ReactionType> result, HashSet<string> added, IList<AvailableReaction> source)
        {
            if (source == null) return;
            foreach (var item in source)
            {
                if (result.Count >= 16) return;
                if (item == null || item.NeedsPremium || !(item.Type is ReactionTypeEmoji emoji)) continue;
                if (added.Add(emoji.Emoji ?? string.Empty)) result.Add(item.Type);
            }
        }

        private static bool SameReaction(ReactionType first, ReactionType second)
        {
            if (first is ReactionTypeEmoji a && second is ReactionTypeEmoji b)
                return string.Equals(a.Emoji, b.Emoji, StringComparison.Ordinal);
            if (first is ReactionTypeCustomEmoji ca && second is ReactionTypeCustomEmoji cb)
                return ca.CustomEmojiId == cb.CustomEmojiId;
            return first?.GetType() == second?.GetType();
        }

        private static bool CanGetAddedReactions(MessageViewModel message)
        {
            try
            {
                var reactions = message?.InteractionInfo?.Reactions;
                if (reactions == null) return false;
                var property = reactions.GetType().GetRuntimeProperty("CanGetAddedReactions");
                return property != null && property.GetValue(reactions) is bool value && value;
            }
            catch { return false; }
        }

        private sealed class ViewerReactionRow
        {
            public long UserId;
            public int Date;
            public ReactionType Reaction;
        }

        private async Task ShowMessageViewersAsync(MessageViewModel message)
        {
            if (message == null || message.ChatId == 0 || message.Id == 0) return;

            var viewersTask = ViewModel.ProtoService.SendAsync(new GetMessageViewers(message.ChatId, message.Id));
            Task<BaseObject> reactionsTask = CanGetAddedReactions(message)
                ? ViewModel.ProtoService.SendAsync(new GetMessageAddedReactions(message.ChatId, message.Id, null, string.Empty, 100))
                : Task.FromResult<BaseObject>(null);
            await Task.WhenAll(viewersTask, reactionsTask);

            var merged = new Dictionary<long, ViewerReactionRow>();
            if (viewersTask.Result is MessageViewers viewers && viewers.Viewers != null)
            {
                foreach (var viewer in viewers.Viewers)
                    merged[viewer.UserId] = new ViewerReactionRow { UserId = viewer.UserId, Date = viewer.ViewDate };
            }
            if (reactionsTask.Result is AddedReactions added && added.Reactions != null)
            {
                foreach (var reaction in added.Reactions)
                {
                    if (!(reaction?.SenderId is MessageSenderUser sender)) continue;
                    if (!merged.TryGetValue(sender.UserId, out var item))
                    {
                        item = new ViewerReactionRow { UserId = sender.UserId };
                        merged[sender.UserId] = item;
                    }
                    item.Reaction = reaction.Type;
                    item.Date = Math.Max(item.Date, reaction.Date);
                }
            }

            var panel = new StackPanel { MinWidth = 288, Margin = new Thickness(4, 2, 4, 2) };
            if (merged.Count == 0)
            {
                panel.Children.Add(new TextBlock
                {
                    Text = Strings.Resources.AccDescrMsgUnread,
                    Margin = new Thickness(0, 8, 0, 8),
                    TextWrapping = TextWrapping.Wrap
                });
            }
            else
            {
                foreach (var viewer in merged.Values.OrderByDescending(x => x.Date))
                {
                    var user = ViewModel.ProtoService.GetUser(viewer.UserId)
                        ?? await ViewModel.ProtoService.SendAsync(new GetUser(viewer.UserId)) as User;
                    if (user == null) continue;

                    var row = new Grid { Margin = new Thickness(4, 5, 4, 5), MinHeight = 50 };
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                    var photo = new ProfilePicture
                    {
                        Width = 42, Height = 42, Margin = new Thickness(2, 0, 14, 0),
                        HorizontalAlignment = HorizontalAlignment.Left,
                        VerticalAlignment = VerticalAlignment.Center,
                        IsEnabled = false,
                        Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 42) ?? PlaceholderHelper.GetUser(user, 42)
                    };
                    Grid.SetColumn(photo, 0);
                    row.Children.Add(photo);
                    _ = LoadViewerAvatarAsync(photo, user);

                    var text = new StackPanel { Margin = new Thickness(0, 1, 4, 0), VerticalAlignment = VerticalAlignment.Center };
                    Grid.SetColumn(text, 1);
                    text.Children.Add(new TextBlock
                    {
                        Text = user.GetFullName(),
                        FontWeight = Windows.UI.Text.FontWeights.SemiBold,
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                    if (viewer.Date > 0)
                    {
                        var at = Utils.UnixTimestampToDateTime(viewer.Date);
                        text.Children.Add(new TextBlock
                        {
                            Text = string.Format("{0} {1}", BindConvert.Current.ShortDate.Format(at), BindConvert.Current.ShortTime.Format(at)),
                            Opacity = 0.65, FontSize = 12, Margin = new Thickness(0, 2, 0, 0)
                        });
                    }
                    row.Children.Add(text);

                    if (viewer.Reaction != null)
                    {
                        var reaction = new TextBlock
                        {
                            Text = viewer.Reaction is ReactionTypeEmoji emoji ? emoji.Emoji : "✦",
                            FontFamily = App.Current.Resources["SelectedEmojiFontFamily"] as FontFamily,
                            FontSize = 22,
                            Margin = new Thickness(8, 0, 4, 0),
                            VerticalAlignment = VerticalAlignment.Center
                        };
                        Grid.SetColumn(reaction, 2);
                        row.Children.Add(reaction);
                    }
                    panel.Children.Add(row);
                }
            }

            var popup = new ContentPopup
            {
                Title = merged.Values.Any(x => x.Reaction != null) ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText459") : Strings.Resources.AccDescrMsgRead,
                PrimaryButtonText = Strings.Resources.OK,
                Content = new ScrollViewer { Content = panel, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }
            };
            await popup.ShowQueuedAsync();
        }

        private async Task LoadViewerAvatarAsync(ProfilePicture picture, User user)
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
                        // Use the File returned by DownloadFile directly. UpdateFile may
                        // reach the cached User slightly later on W10M, so resolving the
                        // avatar through user.ProfilePhoto here could still return initials.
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
                // The initials placeholder is already visible.
            }
        }

        private bool MessageSendNow_Loaded(MessageViewModel message)
        {
            return message.SchedulingState != null;
        }

        private bool MessageReschedule_Loaded(MessageViewModel message)
        {
            return message.SchedulingState != null;
        }

        private bool MessageReply_Loaded(MessageViewModel message)
        {
            if (message.SchedulingState != null || (ViewModel.Type != DialogType.History && ViewModel.Type != DialogType.Thread))
            {
                return false;
            }

            var chat = message.GetChat();
            if (chat != null && chat.Type is ChatTypeSupergroup supergroupType)
            {
                var supergroup = ViewModel.ProtoService.GetSupergroup(supergroupType.SupergroupId);
                if (supergroup.IsChannel)
                {
                    return supergroup.Status is ChatMemberStatusCreator || supergroup.Status is ChatMemberStatusAdministrator;
                }
                else if (supergroup.Status is ChatMemberStatusRestricted restricted)
                {
                    return restricted.Permissions.CanSendBasicMessages;
                }
            }
            else if (chat != null && chat.Id == ViewModel.CacheService.Options.RepliesBotChatId)
            {
                return false;
            }

            return true;
        }

        private bool MessagePin_Loaded(MessageViewModel message)
        {
            if (ViewModel.Type != DialogType.History && ViewModel.Type != DialogType.Pinned)
            {
                return false;
            }

            if (message.SchedulingState != null || message.IsService())
            {
                return false;
            }

            var chat = message.GetChat();
            if (chat != null && chat.Type is ChatTypeSupergroup supergroupType)
            {
                var supergroup = ViewModel.ProtoService.GetSupergroup(supergroupType.SupergroupId);
                if (supergroup == null)
                {
                    return false;
                }

                if (supergroup.Status is ChatMemberStatusCreator || (supergroup.Status is ChatMemberStatusAdministrator admin && (admin.Rights.CanPinMessages || supergroup.IsChannel && admin.Rights.CanEditMessages)))
                {
                    return true;
                }
                else if (supergroup.Status is ChatMemberStatusRestricted restricted)
                {
                    return restricted.Permissions.CanPinMessages;
                }
            }
            else if (chat != null && chat.Type is ChatTypeBasicGroup basicGroupType)
            {
                var basicGroup = ViewModel.ProtoService.GetBasicGroup(basicGroupType.BasicGroupId);
                if (basicGroup == null)
                {
                    return false;
                }

                if (basicGroup.Status is ChatMemberStatusCreator || (basicGroup.Status is ChatMemberStatusAdministrator admin && admin.Rights.CanPinMessages))
                {
                    return true;
                }
            }
            else if (chat != null && chat.Type is ChatTypePrivate privata)
            {
                return true;
            }

            if (chat != null)
            {
                return chat.Permissions.CanPinMessages;
            }

            return false;
        }

        private bool MessageEdit_Loaded(MessageViewModel message)
        {
            if (message.Content is MessagePoll || message.Content is MessageLocation)
            {
                return false;
            }

            return message.CanBeEdited;
        }

        private bool MessageThread_Loaded(MessageViewModel message)
        {
            if (ViewModel.Type != DialogType.History && ViewModel.Type != DialogType.Pinned)
            {
                return false;
            }

            if (message.InteractionInfo?.ReplyInfo == null || message.InteractionInfo?.ReplyInfo?.ReplyCount > 0)
            {
                return message.CanGetMessageThread && !message.IsChannelPost;
            }

            return false;
        }

        private bool MessageDelete_Loaded(MessageViewModel message)
        {
            return message.CanBeDeletedOnlyForSelf || message.CanBeDeletedForAllUsers;
        }

        private bool MessageForward_Loaded(MessageViewModel message)
        {
            return message.CanBeForwarded;
        }

        private bool MessageUnvotePoll_Loaded(MessageViewModel message)
        {
            if ((ViewModel.Type == DialogType.History || ViewModel.Type == DialogType.Thread) && message.Content is MessagePoll poll && poll.Poll.Type is PollTypeRegular)
            {
                return poll.Poll.AllowsRevoting && poll.Poll.Options.Any(x => x.IsChosen) && !poll.Poll.IsClosed;
            }

            return false;
        }

        private bool MessageStopPoll_Loaded(MessageViewModel message)
        {
            if (message.Content is MessagePoll poll)
            {
                return message.CanBeEdited;
            }

            return false;
        }

        private bool MessageReport_Loaded(MessageViewModel message)
        {
            var chat = ViewModel.Chat;
            if (chat == null || !chat.CanBeReported)
            {
                return false;
            }

            if (message.IsService())
            {
                return false;
            }

            var myId = ViewModel.CacheService.Options.MyId;
            if (message.SenderId is MessageSenderUser senderUser)
            {
                return senderUser.UserId != myId;
            }

            return true;
        }

        private bool MessageRetry_Loaded(MessageViewModel message)
        {
            if (message.SendingState is MessageSendingStateFailed failed)
            {
                return failed.CanRetry;
            }

            return false;
        }

        private bool MessageCopy_Loaded(MessageViewModel message)
        {
            if (message.Content is MessageText text)
            {
                return !string.IsNullOrEmpty(text.Text.Text);
            }
            else if (message.Content is MessageContact)
            {
                return true;
            }

            return message.Content.HasCaption();
        }

        private bool MessageCopyMedia_Loaded(MessageViewModel message)
        {
            if (message.Ttl > 0)
            {
                return false;
            }

            if (message.Content is MessagePhoto)
            {
                return true;
            }
            else if (message.Content is MessageInvoice invoice)
            {
                return invoice.ProductInfo?.Photo != null;
            }
            else if (message.Content is MessageText text)
            {
                return text.LinkPreview != null && text.LinkPreview.IsPhoto();
            }

            return false;
        }

        private bool MessageCopyLink_Loaded(MessageViewModel message)
        {
            var chat = message.GetChat();
            if (chat != null && chat.Type is ChatTypeSupergroup supergroupType)
            {
                //var supergroup = ViewModel.ProtoService.GetSupergroup(supergroupType.SupergroupId);
                //return !string.IsNullOrEmpty(supergroup.GetActiveUsername());
                return ViewModel.Type == DialogType.History || ViewModel.Type == DialogType.Thread;
            }

            return false;
        }

        private bool MessageSelect_Loaded(MessageViewModel message)
        {
            if (_myPeople || ViewModel.Type == DialogType.EventLog || message.IsService())
            {
                return false;
            }

            return true;
        }

        private bool MessageAddSticker_Loaded(MessageViewModel message)
        {
            if (message.Content is MessageSticker sticker && sticker.Sticker.SetId != 0)
            {
                return !ViewModel.ProtoService.IsStickerSetInstalled(sticker.Sticker.SetId);
            }
            else if (message.Content is MessageText text && text.LinkPreview?.GetSticker() != null && text.LinkPreview.GetSticker().SetId != 0)
            {
                return !ViewModel.ProtoService.IsStickerSetInstalled(text.LinkPreview.GetSticker().SetId);
            }

            return false;
        }

        private bool MessageFaveSticker_Loaded(MessageViewModel message)
        {
            if (message.Content is MessageSticker sticker && sticker.Sticker.SetId != 0)
            {
                return !ViewModel.ProtoService.IsStickerFavorite(sticker.Sticker.StickerValue.Id);
            }

            return false;
        }

        private bool MessageUnfaveSticker_Loaded(MessageViewModel message)
        {
            if (message.Content is MessageSticker sticker && sticker.Sticker.SetId != 0)
            {
                return ViewModel.ProtoService.IsStickerFavorite(sticker.Sticker.StickerValue.Id);
            }

            return false;
        }

        private bool MessageSaveMedia_Loaded(MessageViewModel message)
        {
            if (message.Ttl > 0)
            {
                return false;
            }

            var file = message.Get().GetFileAndName(true);
            if (file.File != null && file.File.Local.IsDownloadingCompleted)
            {
                return true;
            }

            return false;
        }

        private bool MessageSaveDownload_Loaded(MessageViewModel messageCommon)
        {
            return false;
        }

        private bool MessageSaveAnimation_Loaded(MessageViewModel message)
        {
            if (message.Content is MessageText text)
            {
                return text.LinkPreview != null && text.LinkPreview.GetAnimation() != null;
            }
            else if (message.Content is MessageAnimation)
            {
                return true;
            }

            return false;
        }

        private bool MessageCallAgain_Loaded(MessageViewModel message)
        {
            if (message.Content is MessageCall)
            {
                return true;
            }

            return false;
        }

        private bool MessageAddContact_Loaded(MessageViewModel message)
        {
            if (message.Content is MessageContact contact)
            {
                var user = ViewModel.ProtoService.GetUser(contact.Contact.UserId);
                if (user == null)
                {
                    return false;
                }

                if (user.IsContact)
                {
                    return false;
                }
                else
                {
                    return true;
                }
            }

            return false;
        }

#endregion

        private async void Emojis_ItemClick(string emoji)
        {
            TextField.InsertText(emoji);

            await Task.Delay(100);
            TextField.Focus(FocusState.Programmatic);
        }

        private async void CustomEmoji_ItemClick(long customEmojiId, string emoji)
        {
            var value = string.IsNullOrEmpty(emoji) ? "🙂" : emoji;
            TextField.InsertText(value, new List<TextEntity>
            {
                new TextEntity(0, value.Length, new TextEntityTypeCustomEmoji(customEmojiId))
            });

            // Match normal emoji insertion: let the popup selection finish
            // before returning focus to the editor. InsertText keeps the
            // custom-emoji entity on the fallback text for TDLib sending.
            await Task.Delay(100);
            TextField.Focus(FocusState.Programmatic);
        }

        private void Stickers_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (e.ClickedItem is Sticker sticker)
            {
                Stickers_ItemClick(sticker);
            }
        }

        public async void Stickers_ItemClick(Sticker sticker)
        {
            ViewModel.StickerSendCommand.Execute(sticker);

            if (_stickersMode == StickersPanelMode.Overlay || _stickersMode == StickersPanelMode.Mobile)
            {
                Collapse_Click(null, null);
            }

            await Task.Delay(100);
            TextField.Focus(FocusState.Programmatic);
        }

        public async void Animations_ItemClick(Animation animation)
        {
            ViewModel.AnimationSendCommand.Execute(animation);

            if (_stickersMode == StickersPanelMode.Overlay || _stickersMode == StickersPanelMode.Mobile)
            {
                Collapse_Click(null, null);
            }

            await Task.Delay(100);
            TextField.Focus(FocusState.Programmatic);
        }

        private void InlinePanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            _textShadowVisual.IsVisible = e.NewSize.Height > 0;
        }

        private void TextArea_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            _textShadowVisual.Size = e.NewSize.ToVector2();
            _rootVisual.Size = e.NewSize.ToVector2();
        }

        private void ComposerWaveBackdrop_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateComposerWaveGeometry(e.NewSize.Width, e.NewSize.Height);
        }

        private void UpdateComposerWaveGeometry(double width, double height)
        {
            if (width <= 0 || height <= 0 || TextRoot == null ||
                ComposerWaveLight == null || ComposerWaveMiddle == null || ComposerWaveFront == null)
                return;

            // The wave is stretched to the composer width. Compensate for that
            // stretch so its bottom corners follow the actual composer radius.
            var radius = Math.Min(TextRoot.CornerRadius.BottomLeft, Math.Min(width / 2, height / 2));
            var rx = radius * 720 / width;
            var ry = radius * 96 / height;
            ComposerWaveLight.Data = CreateComposerWaveGeometry(rx, ry,
                72,58,122,75,184,66, 248,58,278,38,344,42, 409,46,435,74,496,72, 565,70,616,52,720,48);
            ComposerWaveMiddle.Data = CreateComposerWaveGeometry(rx, ry,
                84,56,130,72,198,68, 258,64,286,48,348,52, 414,56,446,76,506,74, 576,72,622,54,720,48);
            ComposerWaveFront.Data = CreateComposerWaveGeometry(rx, ry,
                90,54,140,68,208,66, 270,64,300,54,360,56, 424,58,460,72,520,72, 590,72,636,52,720,48);
        }

        private static PathGeometry CreateComposerWaveGeometry(double rx, double ry, params double[] points)
        {
            const double k = 0.5522847498;
            var figure = new PathFigure { StartPoint = new Point(0, 48), IsClosed = true };
            for (var i = 0; i < points.Length; i += 6)
            {
                figure.Segments.Add(new BezierSegment
                {
                    Point1 = new Point(points[i], points[i + 1]),
                    Point2 = new Point(points[i + 2], points[i + 3]),
                    Point3 = new Point(points[i + 4], points[i + 5])
                });
            }
            figure.Segments.Add(new LineSegment { Point = new Point(720, 96 - ry) });
            figure.Segments.Add(new BezierSegment
            {
                Point1 = new Point(720, 96 - ry + k * ry),
                Point2 = new Point(720 - rx + k * rx, 96),
                Point3 = new Point(720 - rx, 96)
            });
            figure.Segments.Add(new LineSegment { Point = new Point(rx, 96) });
            figure.Segments.Add(new BezierSegment
            {
                Point1 = new Point(rx - k * rx, 96),
                Point2 = new Point(0, 96 - ry + k * ry),
                Point3 = new Point(0, 96 - ry)
            });
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            return geometry;
        }

        private void TextFieldPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            UpdateComposerBotButtonLayout(e.NewSize.Width);
        }

        private void UpdateComposerBotButtonLayout(double panelWidth)
        {
            // Reserve room for the message placeholder. On a narrow phone the
            // bot action uses its app icon, with the full name available to
            // accessibility and the tooltip.
            const double attachWidth = 48;
            const double textReserve = 100;
            const double buttonMargin = 4;
            const double minimumButtonWidth = 48;
            if (TextRoot.ActualWidth <= 0 || panelWidth <= 0) return;
            var available = panelWidth - attachWidth - textReserve - buttonMargin;
            var measure = new TextBlock
            {
                Text = ButtonOpenBotMainAppText.Text,
                FontFamily = ButtonOpenBotMainAppText.FontFamily,
                FontSize = ButtonOpenBotMainAppText.FontSize,
                FontWeight = ButtonOpenBotMainAppText.FontWeight
            };
            measure.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            // Icon, padding and spacing occupy 40 pixels of the pill.
            var labelWidth = Math.Max(minimumButtonWidth, measure.DesiredSize.Width + 40);
            var compact = available < labelWidth;
            // Balance the visible gaps between attachment, badge and editor.
            BotBadgeOffset.X = compact ? -6 : 0;
            var attachmentWidth = compact ? 40 : 48;
            ComposerAttachmentColumn.Width = new GridLength(attachmentWidth);
            ComposerAttachmentSpacer.Width = new GridLength(attachmentWidth);
            ButtonAttach.MinWidth = attachmentWidth;
            var minimum = compact ? 40 : minimumButtonWidth;
            var maximum = compact ? minimum : Math.Max(minimumButtonWidth, available);
            var visibility = compact ? Visibility.Collapsed : Visibility.Visible;
            if (ButtonOpenBotMainAppText.Visibility != visibility)
                ButtonOpenBotMainAppText.Visibility = visibility;
            var badgeWidth = compact ? 32 : double.NaN;
            if (!ButtonOpenBotMainAppBadge.Width.Equals(badgeWidth))
                ButtonOpenBotMainAppBadge.Width = badgeWidth;
            var padding = compact ? new Thickness(6, 0, 6, 0) : new Thickness(8, 0, 8, 0);
            if (!ButtonOpenBotMainAppBadge.Padding.Equals(padding))
                ButtonOpenBotMainAppBadge.Padding = padding;
            var badgeAlignment = compact ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
            if (ButtonOpenBotMainAppBadge.HorizontalAlignment != badgeAlignment)
                ButtonOpenBotMainAppBadge.HorizontalAlignment = badgeAlignment;
            var margin = compact ? new Thickness(0) : new Thickness(0, 0, 4, 0);
            if (!ButtonOpenBotMainApp.Margin.Equals(margin))
                ButtonOpenBotMainApp.Margin = margin;
            if (ButtonOpenBotMainApp.MinWidth != minimum)
                ButtonOpenBotMainApp.MinWidth = minimum;
            if (ButtonOpenBotMainApp.MaxWidth != maximum)
                ButtonOpenBotMainApp.MaxWidth = maximum;
        }

        private void ElapsedPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var point = _elapsedVisual.Offset;
            point.X = (float)-e.NewSize.Width;

            _elapsedVisual.Offset = point;
            _elapsedVisual.Size = e.NewSize.ToVector2();
        }

        private void SlidePanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            var point = _slideVisual.Offset;
            point.X = (float)e.NewSize.Width + 36;

            _slideVisual.Opacity = 0;
            _slideVisual.Offset = point;
            _slideVisual.Size = e.NewSize.ToVector2();
        }

        private void PositionRecordingUI(bool isFormattingVisible)
        {
            if (SlidePanel.Parent is Border slidePanelBorder)
                Grid.SetRow(slidePanelBorder, isFormattingVisible ? 2 : 1);
            Grid.SetRow(ButtonCancelRecording, isFormattingVisible ? 2 : 1);
            if (ElapsedPanel.Parent is Border elapsedBorder)
                elapsedBorder.Margin = new Thickness(0, 0, isFormattingVisible ? 0 : 48, 0);
        }

        private void VoiceButton_RecordingStarted(object sender, EventArgs e)
        {
            EndVideoSendTransition(false);
            UpdateCameraSwitchVisibility();
            // Android keeps the explicit cancel action hidden while the
            // recording is held. It appears only after the upward swipe locks
            // recording, when the user can safely release the record button.
            ButtonCancelRecording.Visibility = Visibility.Collapsed;
            _contextMenuVisibilityBeforeRecording = ContextMenu.Visibility;
            _stickerVisibilityBeforeRecording = ButtonStickers.Visibility;
            ContextMenu.Visibility = Visibility.Collapsed;
            ButtonStickers.Visibility = Visibility.Collapsed;
            btnAttach.Visibility = Visibility.Collapsed;
            var slideWidth = (float)SlidePanel.ActualWidth;
            var elapsedWidth = (float)ElapsedPanel.ActualWidth;

            _slideVisual.Opacity = 1;

            var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);

            var messageAnimation = _compositor.CreateScalarKeyFrameAnimation();
            messageAnimation.InsertKeyFrame(0, 0);
            messageAnimation.InsertKeyFrame(1, TextField.IsFormattingVisible ? 96 : 48);
            messageAnimation.Duration = TimeSpan.FromMilliseconds(300);

            AttachTextAreaExpression();

            var slideAnimation = _compositor.CreateScalarKeyFrameAnimation();
            slideAnimation.InsertKeyFrame(0, slideWidth + 36);
            slideAnimation.InsertKeyFrame(1, 0);
            slideAnimation.Duration = TimeSpan.FromMilliseconds(300);

            var elapsedAnimation = _compositor.CreateScalarKeyFrameAnimation();
            elapsedAnimation.InsertKeyFrame(0, -elapsedWidth);
            elapsedAnimation.InsertKeyFrame(1, 0);
            elapsedAnimation.Duration = TimeSpan.FromMilliseconds(300);

            var ellipseAnimation = _compositor.CreateVector3KeyFrameAnimation();
            ellipseAnimation.InsertKeyFrame(0, new Vector3(0.82f));
            ellipseAnimation.InsertKeyFrame(1, new Vector3(1));
            ellipseAnimation.Duration = TimeSpan.FromMilliseconds(200);

            _messageVisual.StartAnimation("Offset.Y", messageAnimation);
            _slideVisual.StartAnimation("Offset.X", slideAnimation);
            _elapsedVisual.StartAnimation("Offset.X", elapsedAnimation);
            _ellipseVisual.StartAnimation("Scale", ellipseAnimation);

            batch.Completed += (s, args) =>
            {
                if (_isLoaded && btnVoiceMessage.IsRecording)
                {
                    _elapsedTimer.Start();
                }

                AttachExpression();
                //DetachTextAreaExpression();
            };
            batch.End();

            ViewModel.ChatActionManager.SetTyping(btnVoiceMessage.IsChecked.Value ? (ChatAction)new ChatActionRecordingVideoNote() : new ChatActionRecordingVoiceNote());
            PositionRecordingUI(TextField.IsFormattingVisible);
            Grid.SetColumnSpan(TextFieldPanel, 4);
        }

        private void VoiceButton_RecordingStopped(object sender, EventArgs e)
        {
            UpdateCameraSwitchVisibility();
            AttachExpression();
            AttachTextAreaExpression();

            var slidePosition = (float)(LayoutRoot.ActualWidth - 48 - 36);
            var difference = (float)(slidePosition - ElapsedPanel.ActualWidth);

            var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);

            var slideAnimation = _compositor.CreateScalarKeyFrameAnimation();
            slideAnimation.InsertKeyFrame(0, _slideVisual.Offset.X);
            slideAnimation.InsertKeyFrame(1, -slidePosition);
            slideAnimation.Duration = TimeSpan.FromMilliseconds(200);

            var messageAnimation = _compositor.CreateScalarKeyFrameAnimation();
            messageAnimation.InsertKeyFrame(0, TextField.IsFormattingVisible ? 96 : 48);
            messageAnimation.InsertKeyFrame(1, 0);
            messageAnimation.Duration = TimeSpan.FromMilliseconds(200);

            var ellipseAnimation = _compositor.CreateVector3KeyFrameAnimation();
            ellipseAnimation.InsertKeyFrame(0, _ellipseVisual.Scale);
            ellipseAnimation.InsertKeyFrame(1, Vector3.Zero);
            ellipseAnimation.Duration = TimeSpan.FromMilliseconds(200);

            _slideVisual.StartAnimation("Offset.X", slideAnimation);
            _messageVisual.StartAnimation("Offset.Y", messageAnimation);
            _ellipseVisual.StartAnimation("Scale", ellipseAnimation);

            batch.Completed += (s, args) =>
            {
                _elapsedTimer.Stop();

                DetachExpression();
                _ellipseVisual.Scale = Vector3.Zero;
                //DetachTextAreaExpression();

                ButtonCancelRecording.Visibility = Visibility.Collapsed;
                ElapsedLabel.Text = "0:00,0";
                ContextMenu.Visibility = _contextMenuVisibilityBeforeRecording;
                ButtonStickers.Visibility = _stickerVisibilityBeforeRecording;
                if (!btnVoiceMessage.IsRecording)
                {
                    RestoreAttachButtonOffset();
                }
                // Completion can arrive after review opened or another recording
                // started. Restore the idle paperclip from current state.
                RestoreComposerAttachmentVisibility();

                var point = _slideVisual.Offset;
                point.X = _slideVisual.Size.X + 36;

                _slideVisual.Opacity = 0;
                _slideVisual.Offset = point;

                point = _elapsedVisual.Offset;
                point.X = -_elapsedVisual.Size.X;

                _elapsedVisual.Offset = point;

                point = _recordVisual.Offset;
                point.Y = 0;

                _recordVisual.Offset = point;
            };
            batch.End();

            PositionRecordingUI(TextField.IsFormattingVisible);
            Grid.SetColumnSpan(TextFieldPanel, TextField.IsFormattingVisible ? 4 : 2);

            ViewModel.ChatActionManager.CancelTyping();

            TextField.Focus(FocusState.Programmatic);
        }

        private void VoiceButton_ModeChanged(object sender, EventArgs e)
        {
            UpdateCameraSwitchVisibility();
        }

        private void UpdateCameraSwitchVisibility()
        {
            if (ButtonCameraSwitch == null || btnVoiceMessage == null) return;
            ButtonCameraSwitch.Visibility = btnVoiceMessage.Mode == ChatRecordMode.Video && btnVoiceMessage.IsRecording
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void CameraSwitch_Click(object sender, RoutedEventArgs e)
        {
            btnVoiceMessage.ToggleCameraFacing();
        }

        private bool EnsureVideoReviewUiLoaded()
        {
            return VideoReviewPanel != null || FindName(nameof(VideoReviewPanel)) is Grid;
        }

        private bool EnsureVideoRecordingPreviewUiLoaded()
        {
            return VideoRecordingPreviewPanel != null || FindName(nameof(VideoRecordingPreviewPanel)) is Grid;
        }

        private bool EnsureSearchMaskLoaded()
        {
            return SearchMask != null || FindName(nameof(SearchMask)) is ChatSearchBar;
        }

        private async void VoiceButton_RecordingReadyForReview(object sender, RecordingReviewEventArgs e)
        {
            if (e?.File == null)
            {
                return;
            }

            EndVideoSendTransition(false);
            if (!EnsureVideoReviewUiLoaded()) return;

            var generation = ++_videoReviewGeneration;
            VideoReviewPanel.Visibility = Visibility.Visible;
            TextFieldPanel.Visibility = Visibility.Collapsed;
            btnAttach.Visibility = Visibility.Collapsed;
            ButtonsPanel.Visibility = Visibility.Collapsed;
            VideoReviewDuration.Text = e.Duration.ToString("m\\:ss");
            try
            {
                VideoReviewPoster.Source = null;
                VideoReviewPlayer.Opacity = 0;
                try
                {
                    var clip = await MediaClip.CreateFromFileAsync(e.File);
                    var composition = new MediaComposition();
                    composition.Clips.Add(clip);
                    var props = clip.GetVideoEncodingProperties();
                    var frameWidth = props.Width >= props.Height ? 192 : Math.Max(96, (int)(192d * props.Width / Math.Max(1u, props.Height)));
                    var frameHeight = props.Height >= props.Width ? 192 : Math.Max(96, (int)(192d * props.Height / Math.Max(1u, props.Width)));
                    using (var thumbnail = await composition.GetThumbnailAsync(TimeSpan.FromMilliseconds(100), frameWidth, frameHeight, VideoFramePrecision.NearestKeyFrame))
                    {
                        if (generation != _videoReviewGeneration || VideoReviewPanel.Visibility != Visibility.Visible)
                            return;
                        var poster = new BitmapImage { DecodePixelWidth = frameWidth, DecodePixelHeight = frameHeight };
                        await poster.SetSourceAsync(thumbnail);
                        if (generation == _videoReviewGeneration && VideoReviewPanel.Visibility == Visibility.Visible)
                            VideoReviewPoster.Source = poster;
                    }
                }
                catch (Exception posterError)
                {
                    // Poster extraction is an enhancement only. Still open the
                    // recorded clip if this codec cannot produce a keyframe.
                    StartupDiagnostics.Trace("record.review poster failed type=" + posterError.GetType().Name + " hresult=0x" + posterError.HResult.ToString("X8"));
                    VideoReviewPlayer.Opacity = 1;
                }

                if (_videoReviewStream != null)
                {
                    _videoReviewStream.Dispose();
                    _videoReviewStream = null;
                }

                _videoReviewStream = await e.File.OpenAsync(FileAccessMode.Read);
                if (generation != _videoReviewGeneration || VideoReviewPanel.Visibility != Visibility.Visible)
                {
                    _videoReviewStream.Dispose();
                    _videoReviewStream = null;
                    return;
                }
                VideoReviewPlayer.SetSource(_videoReviewStream, "video/mp4");
                VideoReviewPlayer.Play();
            }
            catch (Exception ex)
            {
                StartupDiagnostics.Trace("record.review preview failed type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8"));
            }
        }

        private async void VoiceButton_VideoPreviewStarting(object sender, RecordingPreviewEventArgs e)
        {
            try
            {
                if (!EnsureVideoRecordingPreviewUiLoaded())
                {
                    e.Complete();
                    return;
                }

                _liveVideoPreviewGeneration++;
                _liveVideoPreviewCapture = e.Capture;
                _liveVideoPreviewRotation = e.Rotation;
                _liveVideoPreviewFramePresented = false;
                _liveVideoPreviewConsecutiveFailures = 0;
                VideoRecordingPreviewFallbackBorder.Visibility = Visibility.Collapsed;
                VideoRecordingPreviewPanel.Visibility = Visibility.Visible;
                VideoPreviewSink.Source = e.Capture;
                await e.Capture.StartPreviewAsync();
                if (_videoPreviewTimer == null)
                {
                    _videoPreviewTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
                    _videoPreviewTimer.Tick += VideoPreviewTimer_Tick;
                }
                _videoPreviewTimer.Start();
                StartupDiagnostics.Trace("record.preview live-ready");
                e.Complete();
                _ = UpdateLiveVideoPreviewAsync();
            }
            catch (Exception ex)
            {
                VideoPreviewSink.Source = null;
                StopLiveVideoPreviewFrames();
                ShowLiveVideoPreviewFallback(ex);
                StartupDiagnostics.Trace("record.preview start failed type=" + ex.GetType().Name + " hresult=0x" + ex.HResult.ToString("X8"));
                // A preview failure must not block video-note recording.
                e.Complete();
            }
        }

        private async void VideoPreviewTimer_Tick(object sender, object e)
        {
            await UpdateLiveVideoPreviewAsync();
        }

        private async Task UpdateLiveVideoPreviewAsync()
        {
            var capture = _liveVideoPreviewCapture;
            if (capture == null || _liveVideoPreviewFramePending) return;
            _liveVideoPreviewFramePending = true;
            var generation = _liveVideoPreviewGeneration;
            try
            {
                // Wrap the native surface when the driver permits GPU access.
                // Copy through a software bitmap only for incompatible drivers.
                using (var frame = await capture.GetPreviewFrameAsync())
                {
                    if (frame == null) return;
                    SoftwareBitmap copied = null;
                    SoftwareBitmap converted = null;
                    CanvasBitmap image = null;
                    try
                    {
                        if (generation != _liveVideoPreviewGeneration || !ReferenceEquals(capture, _liveVideoPreviewCapture)) return;
                        var device = CanvasDevice.GetSharedDevice();
                        var bitmap = frame.SoftwareBitmap;
                        if (bitmap == null && frame.Direct3DSurface != null)
                        {
                            try { image = CanvasBitmap.CreateFromDirect3D11Surface(device, frame.Direct3DSurface); }
                            catch (Exception) { /* Some Lumia surfaces cannot be sampled by Win2D. */ }
                        }
                        if (image == null && bitmap == null && frame.Direct3DSurface != null)
                            bitmap = copied = await SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Direct3DSurface);
                        if (image == null)
                        {
                            if (bitmap == null) throw new InvalidOperationException("Preview frame has no readable bitmap.");
                            if (bitmap.BitmapPixelFormat != BitmapPixelFormat.Bgra8 || bitmap.BitmapAlphaMode != BitmapAlphaMode.Premultiplied)
                                bitmap = converted = SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
                            image = CanvasBitmap.CreateFromSoftwareBitmap(device, bitmap);
                        }
                        if (generation != _liveVideoPreviewGeneration || !ReferenceEquals(capture, _liveVideoPreviewCapture)) return;
                        // Keep one small GPU render target. The camera frame is
                        // returned to the driver as soon as this draw completes.
                        var target = _liveVideoPreviewBitmap as CanvasRenderTarget;
                        if (target == null)
                        {
                            _liveVideoPreviewBitmap?.Dispose();
                            target = new CanvasRenderTarget(device, 256, 256, 96);
                            _liveVideoPreviewBitmap = target;
                        }
                        var w = image.Size.Width;
                        var h = image.Size.Height;
                        var side = Math.Min(w, h);
                        if (side <= 0) return;
                        using (var drawing = target.CreateDrawingSession())
                        {
                            drawing.Clear(Windows.UI.Colors.Transparent);
                            drawing.DrawImage(image, new Rect(0, 0, 256, 256),
                                new Rect((w - side) / 2, (h - side) / 2, side, side));
                        }
                        VideoRecordingCanvas.Invalidate();
                        _liveVideoPreviewConsecutiveFailures = 0;
                        VideoRecordingPreviewFallbackBorder.Visibility = Visibility.Collapsed;
                        if (!_liveVideoPreviewFramePresented)
                        {
                            _liveVideoPreviewFramePresented = true;
                            StartupDiagnostics.Trace("record.preview frame-presented");
                        }
                    }
                    finally { image?.Dispose(); converted?.Dispose(); copied?.Dispose(); }
                }
            }
            catch (Exception ex)
            {
                RegisterLiveVideoPreviewFrameFailure(ex);
                StartupDiagnostics.Trace("record.preview frame failed hresult=0x" + ex.HResult.ToString("X8"));
            }
            finally { _liveVideoPreviewFramePending = false; }
        }

        private void RegisterLiveVideoPreviewFrameFailure(Exception error)
        {
            _liveVideoPreviewConsecutiveFailures++;
            if (error != null && _liveVideoPreviewConsecutiveFailures == 1)
                StartupDiagnostics.Trace("record.preview BGRA frame failed hresult=0x" + error.HResult.ToString("X8"));
            if (_liveVideoPreviewConsecutiveFailures >= 5 && !_liveVideoPreviewFramePresented)
                ShowLiveVideoPreviewFallback(error);
        }

        private void ShowLiveVideoPreviewFallback(Exception error)
        {
            if (!EnsureVideoRecordingPreviewUiLoaded()) return;
            VideoRecordingPreviewPanel.Visibility = Visibility.Visible;
            if (VideoRecordingPreviewFallbackBorder.Visibility == Visibility.Visible) return;
            VideoRecordingPreviewFallbackBorder.Visibility = Visibility.Visible;
            if (error != null)
                StartupDiagnostics.Trace("record.preview fallback shown hresult=0x" + error.HResult.ToString("X8"));
        }

        private void VideoRecordingCanvas_Draw(CanvasControl sender, CanvasDrawEventArgs e)
        {
            var bitmap = _liveVideoPreviewBitmap;
            var width = sender.ActualWidth;
            var height = sender.ActualHeight;
            if (bitmap == null || width <= 0 || height <= 0) return;

            var size = Math.Min(width, height);
            var center = new Vector2((float)(width / 2.0), (float)(height / 2.0));
            var radius = (float)(size / 2.0);
            var sourceWidth = bitmap.Size.Width;
            var sourceHeight = bitmap.Size.Height;
            var cropSize = Math.Min(sourceWidth, sourceHeight);
            var source = new Rect((sourceWidth - cropSize) / 2.0, (sourceHeight - cropSize) / 2.0, cropSize, cropSize);
            using (var circle = CanvasGeometry.CreateCircle(sender, center, radius))
            using (e.DrawingSession.CreateLayer(1, circle))
            {
                var previous = e.DrawingSession.Transform;
                try
                {
                    e.DrawingSession.Transform = Matrix3x2.CreateRotation(
                        (float)(_liveVideoPreviewRotation * Math.PI / 180), center) * previous;
                    e.DrawingSession.DrawImage(bitmap, new Rect((width - size) / 2.0, (height - size) / 2.0, size, size), source);
                }
                finally
                {
                    e.DrawingSession.Transform = previous;
                }
            }
        }

        private void BeginVideoSendTransition()
        {
            if (_videoSendTransitionActive || VideoRecordingPreviewPanel == null || _liveVideoPreviewBitmap == null) return;
            _videoSendTransitionVersion++;
            _videoSendTransitionActive = true;
            var visual = ElementCompositionPreview.GetElementVisual(VideoRecordingPreviewPanel);
            _videoSendOriginalOffset = visual.Offset;
            visual.CenterPoint = new Vector3(104, 104, 0);
            visual.Opacity = 1;
            VideoRecordingPreviewPanel.Visibility = Visibility.Visible;
            VideoSendProgress.Visibility = Visibility.Visible;
            VideoSendProgress.IsActive = true;
            var scale = _compositor.CreateVector3KeyFrameAnimation();
            scale.InsertKeyFrame(0, Vector3.One);
            scale.InsertKeyFrame(1, new Vector3(0.78f, 0.78f, 1));
            scale.Duration = TimeSpan.FromMilliseconds(280);
            var offset = _compositor.CreateVector3KeyFrameAnimation();
            offset.InsertKeyFrame(0, _videoSendOriginalOffset);
            offset.InsertKeyFrame(1, _videoSendOriginalOffset + new Vector3(
                (float)Math.Max(0, (LayoutRoot.ActualWidth - 208) / 2 - 16), 12, 0));
            offset.Duration = scale.Duration;
            if (new UISettings().AnimationsEnabled)
            {
                visual.StartAnimation("Scale", scale);
                visual.StartAnimation("Offset", offset);
            }
            else
            {
                visual.Scale = new Vector3(0.78f, 0.78f, 1);
                visual.Offset = _videoSendOriginalOffset + new Vector3(
                    (float)Math.Max(0, (LayoutRoot.ActualWidth - 208) / 2 - 16), 12, 0);
            }
            VideoRecordingCanvas.Invalidate();
        }

        private void EndVideoSendTransition(bool animate)
        {
            var version = ++_videoSendTransitionVersion;
            if (!_videoSendTransitionActive || VideoRecordingPreviewPanel == null) return;
            VideoSendProgress.IsActive = false;
            VideoSendProgress.Visibility = Visibility.Collapsed;
            var visual = ElementCompositionPreview.GetElementVisual(VideoRecordingPreviewPanel);
            Action reset = () =>
            {
                if (version != _videoSendTransitionVersion) return;
                _videoSendTransitionActive = false;
                visual.StopAnimation("Scale");
                visual.StopAnimation("Offset");
                visual.StopAnimation("Opacity");
                visual.Scale = Vector3.One;
                visual.Offset = _videoSendOriginalOffset;
                visual.Opacity = 1;
                VideoRecordingPreviewPanel.Visibility = Visibility.Collapsed;
                if (_liveVideoPreviewCapture == null)
                {
                    _liveVideoPreviewBitmap?.Dispose();
                    _liveVideoPreviewBitmap = null;
                }
            };
            if (!animate || !_isLoaded || !new UISettings().AnimationsEnabled) { reset(); return; }
            var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            var opacity = _compositor.CreateScalarKeyFrameAnimation();
            opacity.InsertKeyFrame(1, 0);
            opacity.Duration = TimeSpan.FromMilliseconds(160);
            visual.StartAnimation("Opacity", opacity);
            batch.Completed += (s, e) => reset();
            batch.End();
        }

        private void StopLiveVideoPreviewFrames(bool retainLastFrame = false)
        {
            _liveVideoPreviewGeneration++;
            _liveVideoPreviewCapture = null;
            _liveVideoPreviewFramePresented = false;
            _liveVideoPreviewConsecutiveFailures = 0;
            _videoPreviewTimer?.Stop();
            if (!retainLastFrame)
            {
                var bitmap = _liveVideoPreviewBitmap;
                _liveVideoPreviewBitmap = null;
                bitmap?.Dispose();
            }
            VideoRecordingCanvas?.Invalidate();
        }

        private async void VoiceButton_VideoPreviewStopping(object sender, RecordingPreviewEventArgs e)
        {
            // Stopping a camera preview must not instantiate its visual tree.
            // If preview UI was created by the start event, clean it up here.
            var previewUiAvailable = VideoRecordingPreviewPanel != null;
            try
            {
                var sending = e.IsSending && _isLoaded && !btnVoiceMessage.IsRecording && _liveVideoPreviewBitmap != null;
                StopLiveVideoPreviewFrames(sending);
                if (sending) BeginVideoSendTransition();
                await e.Capture.StopPreviewAsync();
            }
            catch { }
            finally
            {
                if (previewUiAvailable)
                {
                    VideoPreviewSink.Source = null;
                    if (!_videoSendTransitionActive)
                        VideoRecordingPreviewPanel.Visibility = Visibility.Collapsed;
                }
                e.Complete();
            }
        }

        private void VideoReviewPlayer_MediaOpened(object sender, RoutedEventArgs e)
        {
            // Keep the sharp extracted first frame visible until the player has
            // actually opened the recorded clip; failed/slow codecs must not
            // leave a black rectangle in the review panel.
            if (VideoReviewPlayer.NaturalVideoWidth > 0 && VideoReviewPlayer.NaturalVideoHeight > 0)
            {
                VideoReviewPlayer.Opacity = 1;
                VideoReviewPoster.Source = null;
            }
        }

        private void VideoReviewPlayer_MediaEnded(object sender, RoutedEventArgs e)
        {
            try
            {
                VideoReviewPlayer.Position = TimeSpan.Zero;
                VideoReviewPlayer.Play();
            }
            catch { }
        }

        private void VideoReviewCancel_Click(object sender, RoutedEventArgs e)
        {
            CloseVideoReview();
            btnVoiceMessage.CancelPendingRecording();
        }

        private void VideoReviewSend_Click(object sender, RoutedEventArgs e)
        {
            // Release the decoder and file stream before export opens the recording.
            CloseVideoReview();
            btnVoiceMessage.SendPendingRecording(sent =>
            {
                if (sent)
                {
                    CloseVideoReview();
                }
                else if (VideoReviewPanel.Visibility == Visibility.Visible)
                {
                    VideoReviewSend.IsEnabled = true;
                }
            });
        }

        private void CloseVideoReview()
        {
            _videoReviewGeneration++;
            VideoReviewPlayer.Stop();
            VideoReviewPlayer.Source = null;
            VideoReviewPlayer.Opacity = 0;
            VideoReviewPoster.Source = null;
            if (_videoReviewStream != null)
            {
                _videoReviewStream.Dispose();
                _videoReviewStream = null;
            }

            VideoReviewPanel.Visibility = Visibility.Collapsed;
            VideoReviewSend.IsEnabled = true;
            TextFieldPanel.Visibility = Visibility.Visible;
            RestoreComposerAttachmentVisibility();
            ButtonsPanel.Visibility = Visibility.Visible;
            CheckButtonsVisibility();
        }

        private void RestoreComposerAttachmentVisibility()
        {
            btnAttach.Visibility = btnVoiceMessage.IsRecording ||
                (VideoReviewPanel != null && VideoReviewPanel.Visibility == Visibility.Visible)
                ? Visibility.Collapsed : Visibility.Visible;
        }

        private void VoiceButton_RecordingSendCompleted(object sender, EventArgs e)
        {
            EndVideoSendTransition(true);
            UpdateCameraSwitchVisibility();
            StartupDiagnostics.Trace("record.composer terminal-reset");
            _elapsedTimer.Stop();
            DetachExpression();

            if (_isLoaded)
            {
                _slideVisual.StopAnimation("Offset.X");
                _messageVisual.StopAnimation("Offset.Y");
                _elapsedVisual.StopAnimation("Offset.X");
                _recordVisual.StopAnimation("Offset.Y");
                _ellipseVisual.StopAnimation("Scale");
                _ellipseVisual.Scale = Vector3.Zero;

                var slideOffset = _slideVisual.Offset;
                slideOffset.X = _slideVisual.Size.X + 36;
                _slideVisual.Offset = slideOffset;
                _slideVisual.Opacity = 0;

                var elapsedOffset = _elapsedVisual.Offset;
                elapsedOffset.X = -_elapsedVisual.Size.X;
                _elapsedVisual.Offset = elapsedOffset;

                var recordOffset = _recordVisual.Offset;
                recordOffset.Y = 0;
                _recordVisual.Offset = recordOffset;

                var messageOffset = _messageVisual.Offset;
                messageOffset.Y = 0;
                _messageVisual.Offset = messageOffset;

                ButtonCancelRecording.Visibility = Visibility.Collapsed;
                ElapsedLabel.Text = "0:00,0";
                PositionRecordingUI(TextField.IsFormattingVisible);
                Grid.SetColumnSpan(TextFieldPanel, TextField.IsFormattingVisible ? 4 : 2);
            }

            ContextMenu.Visibility = _contextMenuVisibilityBeforeRecording;
            ButtonStickers.Visibility = _stickerVisibilityBeforeRecording;
            if (!btnVoiceMessage.IsRecording)
            {
                RestoreAttachButtonOffset();
            }
            // Recording/review can temporarily hide the normal composer surface.
            // Restore the complete idle row even when the capture or send path
            // exits through a non-review terminal callback.
            TextFieldPanel.Visibility = Visibility.Visible;
            RestoreComposerAttachmentVisibility();
            ButtonsPanel.Visibility = Visibility.Visible;
            CheckButtonsVisibility();
        }

        private void VoiceButton_RecordingLocked(object sender, EventArgs e)
        {
            DetachExpression();

            var ellipseAnimation = _compositor.CreateScalarKeyFrameAnimation();
            ellipseAnimation.InsertKeyFrame(0, -57);
            ellipseAnimation.InsertKeyFrame(1, 0);

            _recordVisual.StartAnimation("Offset.Y", ellipseAnimation);

            ButtonCancelRecording.Visibility = Visibility.Visible;
            btnVoiceMessage.Focus(FocusState.Programmatic);

            var point = _slideVisual.Offset;
            point.X = _slideVisual.Size.X + 36;

            _slideVisual.Opacity = 0;
            _slideVisual.Offset = point;

            point = _elapsedVisual.Offset;
            point.Y = 0;
            _elapsedVisual.Offset = point;
        }

        private void VoiceButton_ManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
        {
            Vector3 point;
            if (btnVoiceMessage.IsLocked || !btnVoiceMessage.IsRecording)
            {
                point = _slideVisual.Offset;
                point.X = 0;

                _slideVisual.Offset = point;

                point = _recordVisual.Offset;
                point.Y = 0;

                _recordVisual.Offset = point;

                return;
            }

            var cumulative = e.Cumulative.Translation.ToVector2();
            point = _slideVisual.Offset;
            point.X = Math.Min(0, cumulative.X);

            _slideVisual.Offset = point;

            if (point.X < -80)
            {
                e.Complete();
                btnVoiceMessage.CancelRecording();
                return;
            }

            point = _recordVisual.Offset;
            point.Y = Math.Min(0, cumulative.Y);

            _recordVisual.Offset = point;

            if (point.Y < -57)
            {
                e.Complete();
                btnVoiceMessage.LockRecording();
            }
        }

        private void ButtonCancelRecording_Click(object sender, RoutedEventArgs e)
        {
            btnVoiceMessage.CancelRecording();
        }

        private void AttachExpression()
        {
            var elapsedExpression = _compositor.CreateExpressionAnimation("min(0, slide.Offset.X + ((root.Size.X - 48 - 36 - slide.Size.X) - elapsed.Size.X))");
            elapsedExpression.SetReferenceParameter("slide", _slideVisual);
            elapsedExpression.SetReferenceParameter("elapsed", _elapsedVisual);
            elapsedExpression.SetReferenceParameter("root", _rootVisual);

            var ellipseExpression = _compositor.CreateExpressionAnimation("Vector3(max(0, 1 + slide.Offset.X / (root.Size.X - 48 - 36)), max(0, 1 + slide.Offset.X / (root.Size.X - 48 - 36)), 1)");
            ellipseExpression.SetReferenceParameter("slide", _slideVisual);
            ellipseExpression.SetReferenceParameter("elapsed", _elapsedVisual);
            ellipseExpression.SetReferenceParameter("root", _rootVisual);

            _elapsedVisual.StopAnimation("Offset.X");
            _elapsedVisual.StartAnimation("Offset.X", elapsedExpression);

            _ellipseVisual.StopAnimation("Scale");
            _ellipseVisual.StartAnimation("Scale", ellipseExpression);
        }

        private void DetachExpression()
        {
            _elapsedVisual.StopAnimation("Offset.X");
            _ellipseVisual.StopAnimation("Scale");
        }

        private void AttachTextAreaExpression()
        {
            if (!_attachButtonOffsetBeforeRecording.HasValue)
            {
                _attachButtonOffsetBeforeRecording = ElementCompositionPreview.GetElementVisual(ButtonAttach).Offset.Y;
            }
            AttachTextAreaExpression(ButtonAttach);
            AttachTextAreaExpression(FormattingViewer);
            AttachTextAreaExpression(SecondaryButtonsPanel);
            AttachTextAreaExpression(ButtonStickers);
            AttachTextAreaExpression(btnSendMessage);
        }

        private void RestoreAttachButtonOffset()
        {
            if (!_attachButtonOffsetBeforeRecording.HasValue) return;

            var visual = ElementCompositionPreview.GetElementVisual(ButtonAttach);
            visual.StopAnimation("Offset.Y");
            var offset = visual.Offset;
            offset.Y = _attachButtonOffsetBeforeRecording.Value;
            visual.Offset = offset;
            _attachButtonOffsetBeforeRecording = null;
        }

        private void AttachTextAreaExpression(FrameworkElement element)
        {
            var visual = ElementCompositionPreview.GetElementVisual(element);

            var expression = _compositor.CreateExpressionAnimation("visual.Offset.Y");
            expression.SetReferenceParameter("visual", _messageVisual);

            visual.StopAnimation("Offset.Y");
            visual.StartAnimation("Offset.Y", expression);
        }

        private void Autocomplete_ItemClick(object sender, ItemClickEventArgs e)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            TextField.Document.GetText(TextGetOptions.None, out string hidden);
            TextField.Document.GetText(TextGetOptions.NoHidden, out string text);

            if (e.ClickedItem is User user && ChatTextBox.SearchByUsername(text.Substring(0, Math.Min(TextField.Document.Selection.EndPosition, text.Length)), out string username, out int index))
            {
                var insert = string.Empty;
                var adjust = 0;

                if (string.IsNullOrEmpty(user.GetActiveUsername()))
                {
                    insert = string.IsNullOrEmpty(user.FirstName) ? user.LastName : user.FirstName;
                    adjust = 1;
                }
                else
                {
                    insert = user.GetActiveUsername();
                }

                var range = TextField.Document.GetRange(TextField.Document.Selection.StartPosition - username.Length - adjust, TextField.Document.Selection.StartPosition);
                range.SetText(TextSetOptions.None, insert);

                if (string.IsNullOrEmpty(user.GetActiveUsername()))
                {
                    range.Link = $"\"tg-user://{user.Id}\"";
                }

                TextField.Document.GetRange(range.EndPosition, range.EndPosition).SetText(TextSetOptions.None, " ");
                TextField.Document.Selection.StartPosition = range.EndPosition + 1;

                if (index == 0 && user.Type is UserTypeBot bot && bot.IsInline)
                {
                    ViewModel.ResolveInlineBot(user.GetActiveUsername());
                }
            }
            else if (e.ClickedItem is UserCommand command)
            {
                var insert = $"/{command.Item.Command}";
                if (chat.Type is ChatTypeSupergroup || chat.Type is ChatTypeBasicGroup)
                {
                    var bot = ViewModel.ProtoService.GetUser(command.UserId);
                    if (bot != null && bot.GetActiveUsername().Length > 0)
                    {
                        insert += $"@{bot.GetActiveUsername()}";
                    }
                }

                TextField.SetText(null, null);
                ViewModel.SendCommand.Execute(insert);
            }
            else if (e.ClickedItem is string hashtag && ChatTextBox.SearchByHashtag(text.Substring(0, Math.Min(TextField.Document.Selection.EndPosition, text.Length)), out string initial, out int index2))
            {
                var insert = $"{hashtag} ";
                var start = TextField.Document.Selection.StartPosition - 1 - initial.Length + insert.Length;
                var range = TextField.Document.GetRange(TextField.Document.Selection.StartPosition - 1 - initial.Length, TextField.Document.Selection.StartPosition);
                range.SetText(TextSetOptions.None, insert);

                //TextField.Document.GetRange(start, start).SetText(TextSetOptions.None, " ");
                //TextField.Document.Selection.StartPosition = start + 1;
                TextField.Document.Selection.StartPosition = start;
            }
            else if (e.ClickedItem is EmojiData emoji && ChatTextBox.SearchByEmoji(text.Substring(0, Math.Min(TextField.Document.Selection.EndPosition, text.Length)), out string replacement))
            {
                var insert = $"{emoji.Value} ";
                var start = TextField.Document.Selection.StartPosition - 1 - replacement.Length + insert.Length;
                var range = TextField.Document.GetRange(TextField.Document.Selection.StartPosition - 1 - replacement.Length, TextField.Document.Selection.StartPosition);
                range.SetText(TextSetOptions.None, insert);

                //TextField.Document.GetRange(start, start).SetText(TextSetOptions.None, " ");
                //TextField.Document.Selection.StartPosition = start + 1;
                TextField.Document.Selection.StartPosition = start;
            }
            else if (e.ClickedItem is Sticker sticker)
            {
                TextField.SetText(null, null);
                ViewModel.StickerSendCommand.Execute(sticker);

                if (_stickersMode == StickersPanelMode.Overlay || _stickersMode == StickersPanelMode.Mobile)
                {
                    Collapse_Click(null, null);
                }
            }

            ViewModel.Autocomplete = null;
        }

#region Binding

        //public Visibility ConvertBotInfo(TLBotInfo info, bool last)
        //{
        //    return info != null && !string.IsNullOrEmpty(info.Description) && last ? Visibility.Visible : Visibility.Collapsed;
        //}

        private Visibility ConvertShadowVisibility(Visibility inline, object stickers, object autocomplete)
        {
            _textShadowVisual.IsVisible = inline == Visibility.Visible || stickers != null || autocomplete != null;
            return Visibility.Visible;
        }

        public Visibility ConvertIsEmpty(bool empty, bool self, bool bot, bool should)
        {
            if (should)
            {
                return empty && self ? Visibility.Visible : Visibility.Collapsed;
            }

            return empty && !self && !bot ? Visibility.Visible : Visibility.Collapsed;
        }

        public string ConvertEmptyText(long userId)
        {
            return userId != 777000 && userId != 429000 && userId != 4244000 && (userId / 1000 == 333 || userId % 1000 == 0) ? Strings.Resources.GotAQuestion : Strings.Resources.NoMessages;
        }

        private string ConvertMessagesAutomationName(DialogType type)
        {
            return type == DialogType.Pinned ? Strings.Resources.PinnedMessages : Strings.Resources.ChatHistory;
        }

        // Avoid constructing the scroll viewer and formatted bot description for ordinary chats.
        private bool IsBotIntroVisible(Visibility visibility) => visibility == Visibility.Visible;

        private Visibility ConvertPinnedHeaderVisibility(DialogType type)
        {
            return type == DialogType.Pinned ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool IsPinnedEmptyVisible(DialogType type, int itemCount, bool isLoading)
        {
            return type == DialogType.Pinned && itemCount == 0 && !isLoading;
        }

        private bool IsPinnedLoadingVisible(DialogType type, int itemCount, bool isLoading)
        {
            return type == DialogType.Pinned && itemCount == 0 && isLoading;
        }

        private bool IsScheduledEmptyVisible(DialogType type, int itemCount, bool isLoading, bool? isLastSliceLoaded)
        {
            return type == DialogType.ScheduledMessages && itemCount == 0 && !isLoading && isLastSliceLoaded == true;
        }

        private bool IsScheduledLoadingVisible(DialogType type, int itemCount, bool isLoading)
        {
            return type == DialogType.ScheduledMessages && itemCount == 0 && isLoading;
        }

        public string ConvertSelectedCount(int count, bool items)
        {
            if (items)
            {
                // TODO: Send 1 Photo/Video
                return count > 0 ? string.Format(Strings.Resources.SendItems, count) : Strings.Resources.ChatGallery;
            }
            else
            {
                return count > 0 ? count > 1 ? Strings.Resources.SendAsFiles : Strings.Resources.SendAsFile : Strings.Resources.ChatDocument;
            }
        }

        private bool ConvertClickEnabled(ListViewSelectionMode mode)
        {
            return mode == ListViewSelectionMode.Multiple;
        }

#endregion

        private void Share_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as FrameworkElement;
            if (button.Tag is MessageViewModel message)
            {
                ViewModel.MessageShareCommand.Execute(message);
            }
        }

        private async void Date_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button.CommandParameter is int messageDate)
            {
                var date = BindConvert.Current.DateTime(messageDate);

                var dialog = new CalendarPopup();
                dialog.MaxDate = DateTimeOffset.Now.Date;
                dialog.SelectedDates.Add(date);

                var confirm = await dialog.ShowQueuedAsync();
                if (confirm == ContentDialogResult.Primary && dialog.SelectedDates.Count > 0)
                {
                    var first = dialog.SelectedDates.FirstOrDefault();
                    var offset = first.Date.ToTimestamp();

                    await ViewModel.LoadDateSliceAsync(offset);
                }
            }
        }

        private void StickersPanel_ExpandButtonClicked(object sender, bool expand)
        {
            if (StickersPanel == null)
            {
                return;
            }

            if (expand)
            {
                StickersPanel.MaxHeight = ActualHeight - 24 - TextArea.ActualHeight;
                StickersPanel.Height = double.NaN;
            }
            else
            {
                StickersPanel.MaxHeight = Math.Max(StickersPanel.MinHeight, LastKnownKeyboardHeight);
                StickersPanel.Height = LastKnownKeyboardHeight;
            }
        }

        private void Collapse_Click(object sender, RoutedEventArgs e)
        {
            if (StickersPanel == null)
            {
                _stickersMode = StickersPanelMode.Collapsed;
                ButtonStickers.IsChecked = false;
                return;
            }

            if (ApiInfo.IsFullExperience)
            {
                if (StickersPanel.Visibility == Visibility.Collapsed || _stickersMode == StickersPanelMode.Collapsed)
                {
                    return;
                }

                _stickersMode = StickersPanelMode.Collapsed;
                SettingsService.Current.IsSidebarOpen = false;

                var batch = _compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
                batch.Completed += (s, args) =>
                {
                    StickersPanel.Visibility = Visibility.Collapsed;
                    StickersPanel.Deactivate();
                };

                var opacity = _compositor.CreateScalarKeyFrameAnimation();
                opacity.InsertKeyFrame(0, 1);
                opacity.InsertKeyFrame(1, 0);

                var clip = _compositor.CreateScalarKeyFrameAnimation();
                clip.InsertKeyFrame(0, 0);
                clip.InsertKeyFrame(1, 48);

                _stickersPanel.StartAnimation("Opacity", opacity);
                _stickersPanel.Clip.StartAnimation("LeftInset", clip);
                _stickersPanel.Clip.StartAnimation("TopInset", clip);

                batch.End();
            }
            else
            {
                _stickersMode = StickersPanelMode.Collapsed;
                SettingsService.Current.IsSidebarOpen = false;

                StickersPanel.MaxHeight = Math.Max(StickersPanel.MinHeight, LastKnownKeyboardHeight);
                StickersPanel.Height = LastKnownKeyboardHeight;

                StickersPanel.Deactivate();
                StickersPanel.Visibility = Visibility.Collapsed;
            }

            ButtonStickers.IsChecked = false;

            //switch (ViewModel.Settings.Stickers.SelectedTab)
            //{
            //    case Services.Settings.StickersTab.Emoji:
            //        ButtonStickers.Glyph = "\uE76E";
            //        break;
            //    case Services.Settings.StickersTab.Animations:
            //        ButtonStickers.Glyph = "\uF4A9";
            //        break;
            //    case Services.Settings.StickersTab.Stickers:
            //        ButtonStickers.Glyph = "\uF4AA";
            //        break;
            //}
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.NewSize.Width > e.PreviousSize.Width && e.NewSize.Width >= SIDEBAR_MIN_WIDTH && e.PreviousSize.Width < SIDEBAR_MIN_WIDTH)
            {
                if (_stickersModeWide == StickersPanelMode.Sidebar)
                {
                    ShowHideDockedStickersPanel(true, ApiInfo.IsFullExperience || (StickersPanel != null && StickersPanel.Visibility == Visibility.Visible));
                }
                else
                {
                    Collapse_Click(null, null);
                }
            }
            else if (e.NewSize.Width < e.PreviousSize.Width && e.NewSize.Width < SIDEBAR_MIN_WIDTH && e.PreviousSize.Width >= SIDEBAR_MIN_WIDTH)
            {
                if (_stickersMode == StickersPanelMode.Sidebar || _stickersMode == StickersPanelMode.Mobile)
                {
                    _stickersModeWide = StickersPanelMode.Sidebar;
                    Collapse_Click(null, null);
                }
                else
                {
                    _stickersModeWide = StickersPanelMode.Collapsed;
                }
            }
        }

        private void ContentPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (BotIntroCard != null && ViewModel != null)
                BotIntroCard.Width = ViewModel.GetBotIntroWidth(e.NewSize.Width);
            ListInline.MaxHeight = Math.Min(320, Math.Max(e.NewSize.Height - 48, 0));
            if (ListAutocomplete != null) ListAutocomplete.MaxHeight = ListInline.MaxHeight;
        }

        private void Arrow_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            ElementCompositionPreview.GetElementVisual(sender as UIElement).CenterPoint = new Vector3((float)e.NewSize.Width / 2f, (float)e.NewSize.Height - (float)e.NewSize.Width / 2f, 0);
        }

        private void DateHeaderPanel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            ElementCompositionPreview.GetElementVisual(sender as UIElement).CenterPoint = new Vector3((float)e.NewSize.Width / 2f, (float)e.NewSize.Height / 2f, 0);
        }

        private void Mentions_RightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            ViewModel.ReadMentionsCommand.Execute();
        }

        private void ItemsStackPanel_Loading(FrameworkElement sender, object args)
        {
#if !MOBILE
            if (sender is ItemsStackPanel panel) panel.CacheLength = 4;
#endif
            sender.MaxWidth = SettingsService.Current.IsAdaptiveWideEnabled ? 664 : double.PositiveInfinity;
            Messages.SetScrollMode();
        }

        private void ServiceMessage_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as FrameworkElement;
            var message = button.Tag as MessageViewModel;

            if (message == null)
            {
                return;
            }

            ViewModel.MessageServiceCommand.Execute(message);
        }

        private void Autocomplete_ChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            if (args.ItemContainer == null)
            {
                args.ItemContainer = new GridViewItem();
                args.ItemContainer.Style = sender.ItemContainerStyle;

                _autocompleteZoomer.ElementPrepared(args.ItemContainer);
            }

            args.ItemContainer.ContentTemplate = sender.ItemTemplateSelector.SelectTemplate(args.Item, args.ItemContainer);
            args.IsContainerPrepared = true;
        }

        private void Autocomplete_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            if (args.InRecycleQueue)
            {
                return;
            }

            if (args.Item is UserCommand userCommand)
            {
                var content = args.ItemContainer.ContentTemplateRoot as Grid;

                var photo = content.Children[0] as ProfilePicture;
                var title = content.Children[1] as TextBlock;

                var command = title.Inlines[0] as Run;
                var description = title.Inlines[1] as Run;

                command.Text = $"/{userCommand.Item.Command} ";
                description.Text = userCommand.Item.Description;

                var user = ViewModel.ProtoService.GetUser(userCommand.UserId);
                if (user == null)
                {
                    return;
                }

                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);
            }
            else if (args.Item is User user)
            {
                var content = args.ItemContainer.ContentTemplateRoot as Grid;

                var photo = content.Children[0] as ProfilePicture;
                var title = content.Children[1] as TextBlock;

                var name = title.Inlines[0] as Run;
                var username = title.Inlines[1] as Run;

                name.Text = user.GetFullName();
                username.Text = string.IsNullOrEmpty(user.GetActiveUsername()) ? string.Empty : $" @{user.GetActiveUsername()}";

                photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 36);
            }
            else if (args.Item is string hashtag)
            {
                var content = args.ItemContainer.ContentTemplateRoot as Grid;

                var title = content.Children[0] as TextBlock;

                title.Text = hashtag;
            }
            else if (args.Item is Sticker sticker)
            {
                var content = args.ItemContainer.ContentTemplateRoot as Grid;
                var photo = content.Children[0] as Image;

                while (content.Children.Count > 1)
                {
                    content.Children.RemoveAt(1);
                }

                photo.Opacity = 1;

                if (sticker == null || sticker.Thumbnail == null)
                {
                    photo.Source = null;
                    return;
                }

                var file = sticker.Thumbnail.File;
                if (file.Local.IsDownloadingCompleted)
                {
                    photo.Source = PlaceholderHelper.GetWebPFrame(file.Local.Path);
                }
                else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
                {
                    //DownloadFile(file.Id, sticker);
                    photo.Source = null;
                    ViewModel.ProtoService.DownloadFile(file.Id, 1);
                }
            }
        }

        private void ShowAction(string content, bool enabled)
        {
            ButtonAction.WaveVisibility = content == Strings.Resources.ChannelUnmute || content == Strings.Resources.ChannelMute || content == Strings.Resources.BotStart
                ? Visibility.Visible : Visibility.Collapsed;
            LabelAction.Text = content;
            ButtonAction.IsEnabled = enabled;
            ButtonAction.Visibility = Visibility.Visible;
            ChatFooter.Visibility = Visibility.Visible;
            TextArea.Visibility = Visibility.Collapsed;

            // Avoid flashing a system focus adorner above the wave footer on Mobile.
            if (ButtonAction.WaveVisibility != Visibility.Visible)
                ButtonAction.Focus(FocusState.Programmatic);
        }

        private void ShowArea()
        {
            UpdateModernChatTools();
            ButtonAction.IsEnabled = false;
            ButtonAction.Visibility = Visibility.Collapsed;
            ChatFooter.Visibility = Visibility.Collapsed;
            TextArea.Visibility = Visibility.Visible;

            TextField.Focus(FocusState.Programmatic);
        }

        private bool StillValid(Chat chat)
        {
            return chat?.Id == ViewModel?.Chat?.Id;
        }

        private async void GroupCall_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel?.Chat;
            if (chat?.VideoChat == null || chat.VideoChat.GroupCallId == 0)
            {
                if (!CanStartGroupCall(chat)) return;
                if (sender != GroupCall || chat == null)
                {
                    return;
                }

                GroupCall.IsEnabled = false;
                try
                {
                    var createdCallId = await ViewModel.CreateGroupVoiceChatAsync();
                    if (!StillValid(chat))
                    {
                        return;
                    }

                    GroupCall.IsEnabled = true;
                    chat = ViewModel.Chat;
                    if (createdCallId != 0 &&
                        chat?.VideoChat?.GroupCallId == createdCallId)
                    {
                        UpdateChatVideoChat(chat, chat.VideoChat);
                        OpenGroupCallPanel(chat);
                    }
                }
                finally
                {
                    GroupCall.IsEnabled = true;
                }

                return;
            }

            // The header phone/video-chat icon opens the modern call surface.
            // The compact banner's explicit "Войти" button still joins immediately.
            if (sender != GroupCallJoinButton)
            {
                OpenGroupCallPanel(chat);
                return;
            }

            GroupCallJoinButton.IsEnabled = false;
            GroupCallBannerSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText410");

            await ViewModel.JoinGroupCallAsync();

            if (!StillValid(chat))
            {
                return;
            }

            GroupCallJoinButton.IsEnabled = true;
            UpdateGroupCallButtons(chat);

            if (ViewModel.ActiveGroupCallId == chat.VideoChat.GroupCallId)
            {
                GroupCallBannerSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText460");
                _ = LoadGroupCallParticipantsAsync(chat.VideoChat.GroupCallId, true);
            }
            else
            {
                GroupCallBannerSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText461");
            }
        }

        private void GroupCallBannerInfo_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var chat = ViewModel?.Chat;
            if (chat?.VideoChat == null || chat.VideoChat.GroupCallId == 0)
            {
                return;
            }

            OpenGroupCallPanel(chat);
            e.Handled = true;
        }

        public void OpenActiveGroupCallPanel()
        {
            var chat = ViewModel?.Chat;
            if (chat?.VideoChat == null ||
                chat.VideoChat.GroupCallId == 0 ||
                ViewModel.ActiveGroupCallId != chat.VideoChat.GroupCallId)
            {
                return;
            }

            OpenGroupCallPanel(chat);
        }

        private void OpenGroupCallPanel(Chat chat)
        {
            if (chat?.VideoChat == null || chat.VideoChat.GroupCallId == 0)
            {
                return;
            }

            // Phase22.5c: the call surface belongs to MainPage, not this ChatView.
            // This lets it open from the header/banner without navigating back to the
            // source chat and also removes the stale local bottom "Выйти" layout.
            if (GroupCallPanel != null)
            {
                GroupCallPanel.Visibility = Visibility.Collapsed;
            }

            MainPage.Current?.OpenGlobalGroupCallPanel(chat, _groupCallPanelState);
        }

        private void CloseGroupCallPanel()
        {
            if (GroupCallPanel != null)
            {
                GroupCallPanel.Visibility = Visibility.Collapsed;
            }
        }

        private void GroupCallPanelCollapse_Click(object sender, RoutedEventArgs e)
        {
            CloseGroupCallPanel();
        }

        private void GroupCallPanelLeave_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.LeaveGroupCall();

            var chat = ViewModel?.Chat;
            if (chat != null)
            {
                GroupCallBannerSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText462");
                UpdateGroupCallButtons(chat);
                UpdateGroupCallPanelControls(chat);
            }

            _groupCallParticipants.Clear();

            if (GroupCallParticipantsList != null)
            {
                GroupCallParticipantsList.Items.Clear();
                RefreshGroupCallParticipantsList();
            }

            CloseGroupCallPanel();
        }

        private async void GroupCallPanelPrimary_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel?.Chat;
            if (chat?.VideoChat == null || chat.VideoChat.GroupCallId == 0)
            {
                return;
            }

            var groupCallId = chat.VideoChat.GroupCallId;
            var joined = ViewModel.ActiveGroupCallId == groupCallId;

            GroupCallPanelPrimaryButton.IsEnabled = false;

            if (!joined)
            {
                GroupCallPanelSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText410");
                GroupCallPanelPrimaryLabel.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText455");

                await ViewModel.JoinGroupCallAsync();

                if (!StillValid(chat))
                {
                    return;
                }

                joined = ViewModel.ActiveGroupCallId == groupCallId;
                if (joined)
                {
                    _ = LoadGroupCallParticipantsAsync(groupCallId, true);
                }
            }
            else
            {
                var newMuted = !ViewModel.IsGroupCallMuted;
                await ViewModel.SetGroupCallMutedAsync(newMuted);
            }

            GroupCallPanelPrimaryButton.IsEnabled = true;

            if (StillValid(chat))
            {
                UpdateGroupCallButtons(chat);
                UpdateGroupCallPanelControls(chat);
                RefreshGroupCallParticipantsList();
            }
        }

        private async Task RefreshGroupCallPanelAsync(Chat chat, int groupCallId)
        {
            var response = await ViewModel.ProtoService.SendAsync(new GetGroupCall(groupCallId));
            if (!StillValid(chat) ||
                chat.VideoChat == null ||
                chat.VideoChat.GroupCallId != groupCallId)
            {
                return;
            }

            if (response is GroupCall groupCall)
            {
                UpdateGroupCall(chat, groupCall);
            }
        }

        private async Task LoadGroupCallParticipantsAsync(int groupCallId, bool retry)
        {
            if (groupCallId == 0 || _groupCallParticipantsLoadPending)
            {
                return;
            }

            _groupCallParticipantsLoadPending = true;

            try
            {
                // TDLib sends loaded participants through UpdateGroupCallParticipant.
                // Just after JoinVideoChat there can be a short window where paging is
                // still rejected, so retry a few times on the first join.
                var attempts = retry ? 4 : 1;
                for (var i = 0; i < attempts; i++)
                {
                    if (ViewModel.ActiveGroupCallId != groupCallId)
                    {
                        return;
                    }

                    if (i > 0)
                    {
                        await Task.Delay(650);
                    }

                    var response = await ViewModel.ProtoService.SendAsync(
                        new LoadGroupCallParticipants(groupCallId, 100));

                    if (!(response is Error))
                    {
                        return;
                    }
                }
            }
            catch
            {
                // Participant list is supplementary; never break the working call.
            }
            finally
            {
                _groupCallParticipantsLoadPending = false;
            }
        }

        private static string GetGroupCallParticipantKey(MessageSender sender)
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

        private string GetGroupCallParticipantName(GroupCallParticipant participant)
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

        private bool IsGroupCallParticipantSpeaking(GroupCallParticipant participant)
        {
            var speaker = ViewModel.ActiveGroupSpeaker;
            if (participant == null || speaker == null)
            {
                return false;
            }

            return GetGroupCallParticipantKey(participant.ParticipantId) ==
                GetGroupCallParticipantKey(speaker.ParticipantId);
        }

        private FrameworkElement CreateGroupCallParticipantRow(GroupCallParticipant participant)
        {
            var isSpeaking = participant != null &&
                (participant.IsSpeaking || IsGroupCallParticipantSpeaking(participant));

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
                    _ = LoadViewerAvatarAsync(photo, user);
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

            var text = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center
            };

            text.Children.Add(new TextBlock
            {
                Text = GetGroupCallParticipantName(participant),
                Foreground = new SolidColorBrush(Colors.White),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap
            });

            var muted =
                participant.IsMutedForAllUsers ||
                participant.IsMutedForCurrentUser;

            var stateText = isSpeaking
                ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText438")
                : muted
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText439")
                    : participant.IsCurrentUser
                        ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText440")
                        : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText441");

            text.Children.Add(new TextBlock
            {
                Text = stateText,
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

        private void RefreshGroupCallParticipantsList()
        {
            if (GroupCallParticipantsList == null)
            {
                return;
            }

            GroupCallParticipantsList.Items.Clear();

            var participants = _groupCallParticipants.Values
                .Where(x => x != null && !string.IsNullOrEmpty(x.Order))
                .OrderByDescending(x => x.Order, StringComparer.Ordinal)
                .ToList();

            var activeSpeaker = ViewModel.ActiveGroupSpeaker;

            foreach (var participant in participants)
            {
                GroupCallParticipantsList.Items.Add(
                    CreateGroupCallParticipantRow(participant));
            }

            GroupCallParticipantsEmpty.Visibility = participants.Count == 0
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (participants.Count == 0)
            {
                GroupCallParticipantsEmptyText.Text =
                    ViewModel.ActiveGroupCallId == _groupCallPanelId
                        ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText454")
                        : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText452");
            }

            if (activeSpeaker != null)
            {
                GroupCallPanelNowSpeaking.Text =
                    Amugram.Services.LocaleService.Current.GetString("Additional.BackportText450") + GetGroupCallParticipantName(activeSpeaker);
            }
            else
            {
                GroupCallPanelNowSpeaking.Text =
                    participants.Count > 0
                        ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText451")
                        : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText463");
            }

            var chat = ViewModel?.Chat;
            if (chat != null)
            {
                UpdateGroupCallPanelControls(chat);
            }
        }

        private void UpdateGroupCallPanelControls(Chat chat)
        {
            if (GroupCallPanel == null ||
                chat?.VideoChat == null ||
                chat.VideoChat.GroupCallId == 0)
            {
                return;
            }

            var groupCallId = chat.VideoChat.GroupCallId;
            var joined = ViewModel.ActiveGroupCallId == groupCallId;
            var muted = !joined || ViewModel.IsGroupCallMuted;

            GroupCallPanelLeaveButton.Visibility = joined
                ? Visibility.Visible
                : Visibility.Collapsed;

            GroupCallPanelPrimaryLabel.Text = joined
                ? muted ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText446") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText447")
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText448");

            GroupCallPanelPrimaryButton.Background = new SolidColorBrush(
                joined && !muted
                    ? Color.FromArgb(0xFF, 0x33, 0xC6, 0x59)
                    : Color.FromArgb(0xFF, 0x33, 0x90, 0xEC));

            var count = _groupCallPanelState?.ParticipantCount ?? 0;
            var countText = count > 0
                ? count + (count == 1 ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText442") : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText443"))
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText464");

            if (joined)
            {
                GroupCallPanelSubtitle.Text =
                    countText + (muted
                        ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText435")
                        : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText436"));
            }
            else
            {
                GroupCallPanelSubtitle.Text = countText + Amugram.Services.LocaleService.Current.GetString("Additional.BackportText445");
            }
        }

        private async void GroupCallMute_Click(object sender, RoutedEventArgs e)
        {
            var chat = ViewModel?.Chat;
            if (chat?.VideoChat == null ||
                chat.VideoChat.GroupCallId == 0 ||
                ViewModel.ActiveGroupCallId != chat.VideoChat.GroupCallId)
            {
                return;
            }

            var newMuted = !ViewModel.IsGroupCallMuted;

            GroupCallMuteButton.IsEnabled = false;
            var changed = await ViewModel.SetGroupCallMutedAsync(newMuted);
            GroupCallMuteButton.IsEnabled = true;

            if (!StillValid(chat))
            {
                return;
            }

            if (changed)
            {
                GroupCallBannerSubtitle.Text = newMuted
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText465")
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText466");
            }

            UpdateGroupCallButtons(chat);
        }

        private void GroupCallLeave_Click(object sender, RoutedEventArgs e)
        {
            ViewModel?.LeaveGroupCall();

            var chat = ViewModel?.Chat;
            if (chat != null)
            {
                GroupCallBannerSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText462");
                UpdateGroupCallButtons(chat);
                UpdateGroupCallPanelControls(chat);
            }

            _groupCallParticipants.Clear();

            if (GroupCallParticipantsList != null)
            {
                GroupCallParticipantsList.Items.Clear();
                RefreshGroupCallParticipantsList();
            }

            CloseGroupCallPanel();
        }

        private void UpdateGroupCallButtons(Chat chat)
        {
            var groupCallId = chat?.VideoChat?.GroupCallId ?? 0;
            var joined = groupCallId != 0 && ViewModel.ActiveGroupCallId == groupCallId;

            GroupCallJoinButton.Visibility = joined
                ? Visibility.Collapsed
                : Visibility.Visible;

            GroupCallMuteButton.Visibility = joined
                ? Visibility.Visible
                : Visibility.Collapsed;

            GroupCallLeaveButton.Visibility = joined
                ? Visibility.Visible
                : Visibility.Collapsed;

            if (joined)
            {
                GroupCallMicIcon.Foreground = new SolidColorBrush(ViewModel.IsGroupCallMuted
                    ? Windows.UI.Color.FromArgb(255, 227, 77, 85)
                    : Windows.UI.Color.FromArgb(255, 22, 139, 210));
                GroupCallMicSlash.Visibility = ViewModel.IsGroupCallMuted ? Visibility.Visible : Visibility.Collapsed;
                var microphoneLabel = ViewModel.IsGroupCallMuted
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText446")
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText447");
                Windows.UI.Xaml.Automation.AutomationProperties.SetName(GroupCallMuteButton, microphoneLabel);
            }

            if (GroupCallPanel != null &&
                GroupCallPanel.Visibility == Visibility.Visible)
            {
                UpdateGroupCallPanelControls(chat);
            }
        }

#region UI delegate

        public void UpdateChat(Chat chat)
        {
            UpdateBotMainAppButton(chat);
            UpdateModernChatTools();
            UpdateChatTitle(chat);
            UpdateChatPhoto(chat);

            UpdateChatActionBar(chat);

            UpdateChatUnreadMentionCount(chat, chat.UnreadMentionCount);
            UpdateChatDefaultDisableNotification(chat, chat.DefaultDisableNotification);

            TypeIcon.Text = chat.Type is ChatTypeSecret ? Icons.Secret : string.Empty;
            TypeIcon.Visibility = chat.Type is ChatTypeSecret ? Visibility.Visible : Visibility.Collapsed;

            Report.Visibility = chat.CanBeReported ? Visibility.Visible : Visibility.Collapsed;

            ButtonScheduled.Visibility = chat.HasScheduledMessages && ViewModel.Type == DialogType.History ? Visibility.Visible : Visibility.Collapsed;
            ButtonTimer.Visibility = chat.Type is ChatTypeSecret ? Visibility.Visible : Visibility.Collapsed;
            ButtonSilent.Visibility = chat.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel ? Visibility.Visible : Visibility.Collapsed;
            ButtonSilent.IsChecked = chat.DefaultDisableNotification;

            Call.Visibility = Visibility.Collapsed;

            UpdateChatVideoChat(chat, chat.VideoChat);

            UpdateChatPermissions(chat);
        }

        private bool CanStartGroupCall(Chat chat)
        {
            if (chat == null || ViewModel?.ProtoService == null) return false;
            ChatMemberStatus status = null;
            if (chat.Type is ChatTypeBasicGroup basic)
                status = ViewModel.ProtoService.GetBasicGroup(basic.BasicGroupId)?.Status;
            else if (chat.Type is ChatTypeSupergroup super && !super.IsChannel)
                status = ViewModel.ProtoService.GetSupergroup(super.SupergroupId)?.Status;

            return status is ChatMemberStatusCreator ||
                status is ChatMemberStatusAdministrator admin && admin.Rights?.CanManageVideoChats == true;
        }

        public async void UpdateChatVideoChat(Chat chat, VideoChat videoChat)
        {
            var canStart = CanStartGroupCall(chat);

            var active =
                ViewModel.Type == DialogType.History &&
                videoChat != null &&
                videoChat.GroupCallId != 0;

            GroupCall.Visibility = ViewModel.Type == DialogType.History && (active || canStart)
                ? Visibility.Visible
                : Visibility.Collapsed;
            GroupCall.IsEnabled = true;
            GroupCallBanner.Visibility = Visibility.Collapsed;
            MainPage.Current?.UpdateGlobalGroupCallBar();

            if (!active)
            {
                GroupCallBannerTitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415");
                GroupCallBannerSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText462");
                GroupCallJoinButton.Visibility = Visibility.Visible;
                GroupCallMuteButton.Visibility = Visibility.Collapsed;
                GroupCallLeaveButton.Visibility = Visibility.Collapsed;

                _groupCallPanelState = null;
                _groupCallPanelId = 0;
                _groupCallParticipants.Clear();

                if (GroupCallParticipantsList != null)
                {
                    GroupCallParticipantsList.Items.Clear();
                }

                if (GroupCallPanel != null)
                {
                    GroupCallPanel.Visibility = Visibility.Collapsed;
                }

                return;
            }

            UpdateGroupCallButtons(chat);

            if (ViewModel.ActiveGroupCallId == videoChat.GroupCallId)
            {
                GroupCallBannerSubtitle.Text = ViewModel.IsGroupCallMuted
                    ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText465")
                    : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText466");
            }
            else
            {
                GroupCallBannerSubtitle.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText463");
            }

            var response = await ViewModel.ProtoService.SendAsync(
                new GetGroupCall(videoChat.GroupCallId));

            if (!StillValid(chat) ||
                chat.VideoChat == null ||
                chat.VideoChat.GroupCallId != videoChat.GroupCallId)
            {
                return;
            }

            if (response is GroupCall groupCall)
            {
                UpdateGroupCall(chat, groupCall);
            }
        }

        public void UpdateGroupCall(Chat chat, GroupCall groupCall)
        {
            if (!StillValid(chat) ||
                chat.VideoChat == null ||
                chat.VideoChat.GroupCallId == 0 ||
                groupCall == null ||
                chat.VideoChat.GroupCallId != groupCall.Id)
            {
                return;
            }

            GroupCall.Visibility = Visibility.Visible;
            GroupCallBanner.Visibility = groupCall.ParticipantCount > 0 || ViewModel.ActiveGroupCallId == groupCall.Id
                ? Visibility.Visible
                : Visibility.Collapsed;
            MainPage.Current?.UpdateGlobalGroupCallBar();

            GroupCallBannerTitle.Text = string.IsNullOrWhiteSpace(groupCall.Title)
                ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415")
                : groupCall.Title;

            _groupCallPanelState = groupCall;
            _groupCallPanelId = groupCall.Id;
            if (GroupCallPanel != null)
            {
                GroupCallPanelTitle.Text = string.IsNullOrWhiteSpace(groupCall.Title)
                    ? chat.Title ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText415")
                    : groupCall.Title;
            }

            var participants = groupCall.ParticipantCount > 0
                ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText416") + groupCall.ParticipantCount
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText463");

            if (ViewModel.ActiveGroupCallId == groupCall.Id)
            {
                GroupCallBannerSubtitle.Text =
                    (ViewModel.IsGroupCallMuted
                        ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText467")
                        : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText468"))
                    + participants;
            }
            else
            {
                GroupCallBannerSubtitle.Text = participants;
            }

            UpdateGroupCallButtons(chat);

            if (GroupCallPanel != null && GroupCallPanel.Visibility == Visibility.Visible)
            {
                UpdateGroupCallPanelControls(chat);
                RefreshGroupCallParticipantsList();
            }
        }

        public void UpdateGroupCallParticipant(
            Chat chat,
            int groupCallId,
            GroupCallParticipant participant)
        {
            if (!StillValid(chat) ||
                chat.VideoChat == null ||
                chat.VideoChat.GroupCallId == 0 ||
                chat.VideoChat.GroupCallId != groupCallId ||
                participant == null)
            {
                return;
            }

            var key = GetGroupCallParticipantKey(participant.ParticipantId);
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            if (string.IsNullOrEmpty(participant.Order))
            {
                _groupCallParticipants.Remove(key);
            }
            else
            {
                _groupCallParticipants[key] = participant;
            }

            RefreshGroupCallParticipantsList();
        }

        public void UpdateChatPermissions(Chat chat)
        {
            StickersPanel?.UpdateChatPermissions(ViewModel.CacheService, chat);
            ListInline.UpdateChatPermissions(chat);
        }

        public void UpdateChatTitle(Chat chat)
        {
            if (ViewModel.Type == DialogType.Thread)
            {
                if (ViewModel.IsForumTopic)
                {
                    SetChatTitle(chat, string.IsNullOrEmpty(ViewModel.ForumTopicName)
                        ? ViewModel.CacheService.GetTitle(chat)
                        : ViewModel.ForumTopicName);
                    return;
                }

                var message = ViewModel.Thread?.Messages.LastOrDefault();
                if (message == null || message.InteractionInfo?.ReplyInfo == null)
                {
                    return;
                }

                if (message.SenderId is MessageSenderUser)
                {
                    SetChatTitle(chat, Locale.Declension("Replies", message.InteractionInfo.ReplyInfo.ReplyCount));
                }
                else if (ViewModel.CacheService.TryGetChat(message.SenderId, out Chat senderChat))
                {
                    if (senderChat.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel)
                    {
                        SetChatTitle(chat, Locale.Declension("Comments", message.InteractionInfo.ReplyInfo.ReplyCount));
                    }
                    else
                    {
                        SetChatTitle(chat, Locale.Declension("Replies", message.InteractionInfo.ReplyInfo.ReplyCount));
                    }
                }
            }
            else if (ViewModel.Type == DialogType.ScheduledMessages)
            {
                SetChatTitle(chat, ViewModel.CacheService.IsSavedMessages(chat) ? Strings.Resources.Reminders : Strings.Resources.ScheduledMessages);
            }
            else
            {
                SetChatTitle(chat, ViewModel.CacheService.GetTitle(chat));
            }
        }

        private void SetChatTitle(Chat chat, string text)
        {
            if (Title == null)
            {
                return;
            }

            var title = text ?? string.Empty;
            long customEmojiId = 0;
            if (chat != null && ViewModel != null && ViewModel.Type == DialogType.History &&
                chat.Type is ChatTypePrivate privateChat && !ViewModel.CacheService.IsSavedMessages(chat))
            {
                var user = ViewModel.ProtoService.GetUser(privateChat.UserId);
                customEmojiId = CustomEmojiInlineHelper.GetEmojiStatusCustomEmojiId(user);
            }

            // UpdateChat and UpdateUser both publish the same header during
            // navigation. Preserve the existing inlines and pending emoji load
            // when neither the title nor its status has changed.
            if (_hasRenderedChatTitle && _chatTitleText == title && _renderedTitleEmojiId == customEmojiId)
                return;

            _chatTitleText = title;
            _renderedTitleEmojiId = customEmojiId;
            _hasRenderedChatTitle = true;
            TitleParagraph.Inlines.Clear();
            EmojiFontFallback.AppendSelectedEmojiInlines(TitleParagraph.Inlines, title);

            if (customEmojiId != 0)
            {
                var holder = CustomEmojiInlineHelper.CreatePlaceholder(string.Empty, 18);
                holder.Tag = customEmojiId;

                TitleParagraph.Inlines.Add(new Run { Text = "\u00A0" });
                TitleParagraph.Inlines.Add(new InlineUIContainer { Child = holder });

                var targets = new Dictionary<long, List<ContentControl>>
                {
                    { customEmojiId, new List<ContentControl> { holder } }
                };
                CustomEmojiInlineHelper.LoadAsync(ViewModel.ProtoService, targets, 18);
            }

            // RichTextBlock has no Text property; refresh the accessibility name
            // after rebuilding its paragraph, including the inline status.
            OnHeaderContentChanged(Title, null);
        }

        public void UpdateChatPhoto(Chat chat)
        {
            if (ViewModel.Type == DialogType.Thread)
            {
                // Icons.Thread (E93D) isn't present in the Segoe MDL2 font on
                // Windows 10 Mobile and renders as a tofu rectangle. Use the
                // supported message glyph for forum topics instead.
                Photo.Source = PlaceholderHelper.GetGlyph(ViewModel.IsForumTopic ? Icons.Message : Icons.Reply, 5, (int)Photo.Width);
            }
            else
            {
                Photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, (int)Photo.Width);
            }
        }

        public void UpdateChatHasScheduledMessages(Chat chat)
        {
            ButtonScheduled.Visibility = chat.HasScheduledMessages && ViewModel.Type == DialogType.History ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateChatActionBar(Chat chat)
        {
            Button CreateButton(string text, ICommand command, object commandParameter = null, int column = 0)
            {
                var label = new TextBlock();
                label.Style = App.Current.Resources["CaptionTextBlockStyle"] as Style;
                label.Foreground = App.Current.Resources["SystemControlHighlightAccentBrush"] as Brush;
                label.Text = text;

                var button = new Button();
                button.Style = App.Current.Resources["EmptyButtonStyle"] as Style;
                button.HorizontalContentAlignment = HorizontalAlignment.Center;
                button.VerticalContentAlignment = VerticalAlignment.Center;
                button.Content = label;
                button.Command = command;
                button.CommandParameter = commandParameter;

                ActionBarRoot.ColumnDefinitions.Add(new ColumnDefinition());
                Grid.SetColumn(button, column);

                return button;
            }

            ActionBarRoot.ColumnDefinitions.Clear();
            ActionBarRoot.Children.Clear();

            if (chat.ActionBar is ChatActionBarAddContact)
            {
                var user = ViewModel.CacheService.GetUser(chat);
                if (user != null)
                {
                    ActionBarRoot.Children.Add(CreateButton(string.Format(Strings.Resources.AddContactFullChat, user.FirstName.ToUpper()), ViewModel.AddContactCommand));
                }
                else
                {
                    ActionBarRoot.Children.Add(CreateButton(Strings.Resources.AddContactChat, ViewModel.AddContactCommand));
                }
            }
            else if (chat.ActionBar is ChatActionBarReportAddBlock)
            {
                ActionBarRoot.Children.Add(CreateButton(Strings.Resources.ReportSpamUser, ViewModel.ReportSpamCommand));
                ActionBarRoot.Children.Add(CreateButton(Strings.Resources.AddContactChat, ViewModel.AddContactCommand, column: 1));
            }
            else if (chat.ActionBar is ChatActionBarReportSpam)
            {
                var user = ViewModel.CacheService.GetUser(chat);
                if (user != null)
                {
                    ActionBarRoot.Children.Add(CreateButton(Strings.Resources.ReportSpamUser, ViewModel.ReportSpamCommand));
                }
                else
                {
                    ActionBarRoot.Children.Add(CreateButton(Strings.Resources.ReportSpamAndLeave, ViewModel.ReportSpamCommand, new ReportReasonSpam()));
                }
            }
            else if (chat.ActionBar is ChatActionBarSharePhoneNumber)
            {
                ActionBarRoot.Children.Add(CreateButton(Strings.Resources.ShareMyPhone, ViewModel.ShareContactCommand));
            }

            ActionBar.Visibility = ActionBarRoot.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateChatDefaultDisableNotification(Chat chat, bool defaultDisableNotification)
        {
            if (chat?.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel)
            {
                ButtonSilent.IsChecked = defaultDisableNotification;
                Automation.SetToolTip(ButtonSilent, defaultDisableNotification ? Strings.Resources.AccDescrChanSilentOn : Strings.Resources.AccDescrChanSilentOff);

                TextField.PlaceholderText = chat.DefaultDisableNotification
                    ? Strings.Resources.ChannelSilentBroadcast
                    : Strings.Resources.ChannelBroadcast;
            }
        }

        public void UpdateChatActions(Chat chat, IDictionary<MessageSender, ChatAction> actions)
        {
            if (chat.Type is ChatTypePrivate privata && privata.UserId == ViewModel.CacheService.Options.MyId)
            {
                ChatActionIndicator.UpdateAction(null);
                ChatActionPanel.Visibility = Visibility.Collapsed;
                Subtitle.Opacity = 1;
                return;
            }

            if (actions != null && actions.Count > 0)
            {
                ChatActionLabel.Text = InputChatActionManager.GetTypingString(chat, actions, ViewModel.CacheService.GetUser, ViewModel.CacheService.GetChat, out ChatAction commonAction);
                ChatActionIndicator.UpdateAction(commonAction);
                ChatActionPanel.Visibility = Visibility.Visible;
                Subtitle.Opacity = 0;
            }
            else
            {
                ChatActionLabel.Text = string.Empty;
                ChatActionIndicator.UpdateAction(null);
                ChatActionPanel.Visibility = Visibility.Collapsed;
                Subtitle.Opacity = 1;
            }

            //var peer = FrameworkElementAutomationPeer.FromElement(ChatActionLabel);
            //peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }


        public void UpdateChatNotificationSettings(Chat chat)
        {
            if (chat.Type is ChatTypeSupergroup super && super.IsChannel)
            {
                var group = ViewModel.ProtoService.GetSupergroup(super.SupergroupId);
                if (group == null)
                {
                    return;
                }

                if (group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator administrator && administrator.Rights.CanPostMessages)
                {
                }
                else if (group.Status is ChatMemberStatusLeft)
                {
                }
                else
                {
                    ShowAction(ViewModel.CacheService.GetNotificationSettingsMuteFor(chat) > 0 ? Strings.Resources.ChannelUnmute : Strings.Resources.ChannelMute, true);
                }
            }
        }

        public void UpdateChatOnlineMemberCount(Chat chat, int count)
        {
            if (count > 1)
            {
                ViewModel.OnlineCount = Locale.Declension("OnlineCount", count);
            }
            else
            {
                ViewModel.OnlineCount = null;
            }
        }



        public void UpdateChatUnreadMentionCount(Chat chat, int count)
        {
            if (ViewModel.Type == DialogType.History && count > 0)
            {
                MentionsPanel.Visibility = Visibility.Visible;
                Mentions.Text = count.ToString();
            }
            else
            {
                MentionsPanel.Visibility = Visibility.Collapsed;
            }
        }

        public void UpdateChatReplyMarkup(Chat chat, MessageViewModel message)
        {
            if (message?.ReplyMarkup is ReplyMarkupForceReply forceReply && forceReply.IsPersonal)
            {
                ViewModel.ReplyToMessage(message);

                TextField.PlaceholderText = forceReply.InputFieldPlaceholder;

                ButtonMarkup.Visibility = Visibility.Collapsed;
                ButtonCommands.Visibility = HasBotMenuOrCommands() ? Visibility.Visible : Visibility.Collapsed;
                CollapseMarkup(false);
            }
            else
            {
                string GetPlaceholder()
                {
                    if (ViewModel.CacheService.TryGetSupergroup(chat, out Supergroup supergroup))
                    {
                        if (supergroup.IsChannel)
                        {
                            return chat.DefaultDisableNotification
                                ? Strings.Resources.ChannelSilentBroadcast
                                : Strings.Resources.ChannelBroadcast;
                        }
                        else if (supergroup.Status is ChatMemberStatusCreator creator && creator.IsAnonymous || supergroup.Status is ChatMemberStatusAdministrator administrator && administrator.Rights.IsAnonymous)
                        {
                            return Strings.Resources.SendAnonymously;
                        }
                    }

                    return Strings.Resources.TypeMessage;
                }

                var updated = ReplyMarkup.Update(message, message?.ReplyMarkup, false);
                if (updated)
                {
                    if (message.ReplyMarkup is ReplyMarkupShowKeyboard showKeyboard)
                    {
                        TextField.PlaceholderText = showKeyboard.InputFieldPlaceholder;
                    }
                    else
                    {
                        TextField.PlaceholderText = GetPlaceholder();
                    }

                    ButtonMarkup.Visibility = Visibility.Visible;
                    ButtonCommands.Visibility = Visibility.Collapsed;
                    ShowMarkup();
                }
                else
                {
                    TextField.PlaceholderText = GetPlaceholder();

                    ButtonMarkup.Visibility = Visibility.Collapsed;
                    ButtonCommands.Visibility = HasBotMenuOrCommands() ? Visibility.Visible : Visibility.Collapsed;
                    CollapseMarkup(false);
                }
            }
        }

        public void UpdatePinnedMessage(Chat chat, bool known)
        {
            PinnedMessage.UpdateMessage(chat, null, known, 0, 1, false);
        }

        public void UpdateCallbackQueryAnswer(Chat chat, MessageViewModel message)
        {
            if (message == null)
            {
                if (CallbackQueryAnswerPanel != null)
                    CallbackQueryAnswerPanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                if (CallbackQueryAnswerPanel == null) FindName("CallbackQueryAnswerPanel");
                CallbackQueryAnswerPanel.Visibility = Visibility.Visible;
                CallbackQueryAnswer.UpdateMessage(message, false, null);
            }
        }

        public void UpdateComposerHeader(Chat chat, MessageComposerHeader header)
        {
            if (header == null)
            {
                // Let's reset
                //ComposerHeader.Visibility = Visibility.Collapsed;
                ShowHideComposerHeader(false);
                ComposerHeaderReference.Message = null;

                //AttachMedia.Command = ViewModel.SendMediaCommand;
                //AttachDocument.Command = ViewModel.SendDocumentCommand;

                var rights = ViewModel.VerifyRights(chat, x => x.CanSendMediaMessagesCompat(), Strings.Resources.GlobalAttachMediaRestricted, Strings.Resources.AttachMediaRestrictedForever, Strings.Resources.AttachMediaRestricted, out string label);
                var pollsRights = ViewModel.VerifyRights(chat, x => x.CanSendPolls, Strings.Resources.GlobalAttachMediaRestricted, Strings.Resources.AttachMediaRestrictedForever, Strings.Resources.AttachMediaRestricted, out string pollsLabel);

                var pollsAllowed = chat.Type is ChatTypeSupergroup || chat.Type is ChatTypeBasicGroup;
                if (!pollsAllowed && ViewModel.CacheService.TryGetUser(chat, out User user))
                {
                    pollsAllowed = user.Type is UserTypeBot;
                }

                AttachRestriction.Tag = label ?? string.Empty;
                AttachRestriction.Visibility = rights ? Visibility.Visible : Visibility.Collapsed;
                AttachMedia.Visibility = rights ? Visibility.Collapsed : Visibility.Visible;
                AttachDocument.Visibility = rights ? Visibility.Collapsed : Visibility.Visible;
                AttachLocation.Visibility = Visibility.Visible;
                AttachPoll.Visibility = pollsAllowed && !pollsRights ? Visibility.Visible : Visibility.Collapsed;
                AttachContact.Visibility = Visibility.Visible;
                AttachCurrent.Visibility = Visibility.Collapsed;

                ButtonAttach.Glyph = ReplyInfoToGlyphConverter.AttachGlyph;
                ButtonAttach.IsEnabled = true;

                SecondaryButtonsPanel.Visibility = Visibility.Visible;
                //ButtonRecord.Visibility = Visibility.Visible;

                //CheckButtonsVisibility();
            }
            else
            {
                //ComposerHeader.Visibility = Visibility.Visible;
                ShowHideComposerHeader(true);
                ComposerHeaderReference.Message = header;

                TextField.Reply = header;

                var editing = header.EditingMessage;
                if (editing != null)
                {
                    switch (editing.Content)
                    {
                        case MessageAnimation animation:
                        case MessageAudio audio:
                        case MessageDocument document:
                            ButtonAttach.Glyph = ReplyInfoToGlyphConverter.AttachEditGlyph;
                            ButtonAttach.IsEnabled = true;
                            break;
                        case MessagePhoto photo:
                            ButtonAttach.Glyph = !photo.IsSecret ? ReplyInfoToGlyphConverter.AttachEditGlyph : ReplyInfoToGlyphConverter.AttachGlyph;
                            ButtonAttach.IsEnabled = !photo.IsSecret;
                            break;
                        case MessageVideo video:
                            ButtonAttach.Glyph = !video.IsSecret ? ReplyInfoToGlyphConverter.AttachEditGlyph : ReplyInfoToGlyphConverter.AttachGlyph;
                            ButtonAttach.IsEnabled = !video.IsSecret;
                            break;
                        default:
                            ButtonAttach.Glyph = ReplyInfoToGlyphConverter.AttachGlyph;
                            ButtonAttach.IsEnabled = false;
                            break;
                    }

                    //AttachMedia.Command = ViewModel.EditMediaCommand;
                    //AttachDocument.Command = ViewModel.EditDocumentCommand;

                    AttachRestriction.Visibility = Visibility.Collapsed;
                    AttachMedia.Visibility = Visibility.Visible;
                    AttachDocument.Visibility = Visibility.Visible;
                    AttachLocation.Visibility = Visibility.Collapsed;
                    AttachPoll.Visibility = Visibility.Collapsed;
                    AttachContact.Visibility = Visibility.Collapsed;
                    AttachCurrent.Visibility = editing.Content is MessagePhoto || editing.Content is MessageVideo ? Visibility.Visible : Visibility.Collapsed;

                    ComposerHeaderGlyph.Glyph = ReplyInfoToGlyphConverter.EditGlyph;

                    Automation.SetToolTip(ComposerHeaderCancel, Strings.Resources.AccDescrCancelEdit);

                    SecondaryButtonsPanel.Visibility = Visibility.Collapsed;
                    //ButtonRecord.Visibility = Visibility.Collapsed;

                    //CheckButtonsVisibility();
                }
                else
                {
                    //AttachMedia.Command = ViewModel.SendMediaCommand;
                    //AttachDocument.Command = ViewModel.SendDocumentCommand;

                    var rights = ViewModel.VerifyRights(chat, x => x.CanSendMediaMessagesCompat(), Strings.Resources.GlobalAttachMediaRestricted, Strings.Resources.AttachMediaRestrictedForever, Strings.Resources.AttachMediaRestricted, out string label);
                    var pollsRights = ViewModel.VerifyRights(chat, x => x.CanSendPolls, Strings.Resources.GlobalAttachMediaRestricted, Strings.Resources.AttachMediaRestrictedForever, Strings.Resources.AttachMediaRestricted, out string pollsLabel);

                    AttachRestriction.Tag = label ?? string.Empty;
                    AttachRestriction.Visibility = rights ? Visibility.Visible : Visibility.Collapsed;
                    AttachMedia.Visibility = rights ? Visibility.Collapsed : Visibility.Visible;
                    AttachDocument.Visibility = rights ? Visibility.Collapsed : Visibility.Visible;
                    AttachLocation.Visibility = Visibility.Visible;
                    AttachPoll.Visibility = (chat.Type is ChatTypeSupergroup || chat.Type is ChatTypeBasicGroup) && !pollsRights ? Visibility.Visible : Visibility.Collapsed;
                    AttachContact.Visibility = Visibility.Visible;
                    AttachCurrent.Visibility = Visibility.Collapsed;

                    ButtonAttach.Glyph = ReplyInfoToGlyphConverter.AttachGlyph;
                    ButtonAttach.IsEnabled = true;

                    if (header.WebPagePreview != null)
                    {
                        ComposerHeaderGlyph.Glyph = ReplyInfoToGlyphConverter.GlobeGlyph;
                    }
                    else if (header.ReplyToMessage != null)
                    {
                        ComposerHeaderGlyph.Glyph = ReplyInfoToGlyphConverter.ReplyGlyph;
                    }
                    else
                    {
                        ComposerHeaderGlyph.Glyph = ReplyInfoToGlyphConverter.LoadingGlyph;
                    }

                    Automation.SetToolTip(ComposerHeaderCancel, Strings.Resources.AccDescrCancelReply);

                    SecondaryButtonsPanel.Visibility = Visibility.Visible;
                    //ButtonRecord.Visibility = Visibility.Visible;

                    //CheckButtonsVisibility();
                }
            }
        }

        private bool _composerHeaderCollapsed = false;
        private bool _textFormattingCollapsed = false;

        private void ShowHideComposerHeader(bool show)
        {
            if (ButtonAction.Visibility == Visibility.Visible)
            {
                _composerHeaderCollapsed = true;
                ComposerHeader.Visibility = Visibility.Collapsed;

                return;
            }

            var composer = ElementCompositionPreview.GetElementVisual(ComposerHeader);
            var messages = ElementCompositionPreview.GetElementVisual(Messages);
            var textArea = ElementCompositionPreview.GetElementVisual(TextArea);

            //textArea.Clip?.StopAnimation("TopInset");
            //messages.Clip?.StopAnimation("TopInset");
            //composer.Clip?.StopAnimation("BottomInset");
            //messages.StopAnimation("Offset");
            //composer.StopAnimation("Offset");

            if ((show && ComposerHeader.Visibility == Visibility.Visible) || (!show && (ComposerHeader.Visibility == Visibility.Collapsed || _composerHeaderCollapsed)))
            {
                return;
            }

            var value = show ? 48 : 0;

            if (ApiInfo.CanCreateGeometricClip)
            {
                var rect = textArea.Compositor.CreateRoundedRectangleGeometry();
                rect.CornerRadius = new Vector2(SettingsService.Current.Appearance.BubbleRadius);
                rect.Size = new Vector2((float)TextArea.ActualWidth, 144);
                rect.Offset = new Vector2(0, value);

                textArea.Clip = textArea.Compositor.CreateGeometricClip(rect);

                var animClip3 = textArea.Compositor.CreateVector2KeyFrameAnimation();
                animClip3.InsertKeyFrame(0, new Vector2(0, show ? 48 : 0));
                animClip3.InsertKeyFrame(1, new Vector2(0, show ? 0 : 48));

                rect.StartAnimation("Offset", animClip3);
            }
            else
            {
                textArea.Clip = textArea.Compositor.CreateInsetClip(0, value, 0, 0);

                var animClip3 = textArea.Compositor.CreateScalarKeyFrameAnimation();
                animClip3.InsertKeyFrame(0, show ? 48 : 0);
                animClip3.InsertKeyFrame(1, show ? 0 : 48);
                animClip3.Duration = TimeSpan.FromMilliseconds(150);

                textArea.Clip.StartAnimation("TopInset", animClip3);
            }

            messages.Clip = textArea.Compositor.CreateInsetClip(0, value, 0, 0);
            composer.Clip = textArea.Compositor.CreateInsetClip(0, 0, 0, value);

            var batch = composer.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                textArea.Clip = null;
                composer.Clip = null;
                messages.Clip = null;
                composer.Offset = new Vector3();
                messages.Offset = new Vector3();

                ContentPanel.Margin = new Thickness();

                if (show)
                {
                    _composerHeaderCollapsed = false;
                }
                else
                {
                    ComposerHeader.Visibility = Visibility.Collapsed;
                }

                UpdateTextAreaRadius();
            };

            var animClip = textArea.Compositor.CreateScalarKeyFrameAnimation();
            animClip.InsertKeyFrame(0, show ? 48 : 0);
            animClip.InsertKeyFrame(1, show ? 0 : 48);
            animClip.Duration = TimeSpan.FromMilliseconds(150);

            var animClip2 = textArea.Compositor.CreateScalarKeyFrameAnimation();
            animClip2.InsertKeyFrame(0, show ? 0 : 48);
            animClip2.InsertKeyFrame(1, show ? 48 : 0);
            animClip2.Duration = TimeSpan.FromMilliseconds(150);

            var anim1 = textArea.Compositor.CreateVector3KeyFrameAnimation();
            anim1.InsertKeyFrame(0, new Vector3(0, show ? 48 : 0, 0));
            anim1.InsertKeyFrame(1, new Vector3(0, show ? 0 : 48, 0));
            anim1.Duration = TimeSpan.FromMilliseconds(150);

            //textArea.Clip.StartAnimation("TopInset", animClip);
            messages.Clip.StartAnimation("TopInset", animClip2);
            composer.Clip.StartAnimation("BottomInset", animClip);
            messages.StartAnimation("Offset", anim1);
            composer.StartAnimation("Offset", anim1);

            batch.End();



            ContentPanel.Margin = new Thickness(0, -48, 0, 0);

            if (show)
            {
                _composerHeaderCollapsed = false;
                ComposerHeader.Visibility = Visibility.Visible;
            }
            else
            {
                _composerHeaderCollapsed = true;
            }
        }

        private void ShowHideTextFormatting(bool show)
        {
            //if (ButtonAction.Visibility == Visibility.Visible)
            //{
            //    _composerHeaderCollapsed = true;
            //    ComposerHeader.Visibility = Visibility.Collapsed;

            //    return;
            //}

            var composer = ElementCompositionPreview.GetElementVisual(ComposerHeader);
            var messages = ElementCompositionPreview.GetElementVisual(Messages);
            var textArea = ElementCompositionPreview.GetElementVisual(TextArea);
            var textField = ElementCompositionPreview.GetElementVisual(TextField);
            var textFormatting = ElementCompositionPreview.GetElementVisual(TextFormatting);
            var textBackground = ElementCompositionPreview.GetElementVisual(TextBackground);

            ////textArea.Clip?.StopAnimation("TopInset");
            ////messages.Clip?.StopAnimation("TopInset");
            ////composer.Clip?.StopAnimation("BottomInset");
            ////messages.StopAnimation("Offset");
            ////composer.StopAnimation("Offset");

            if ((show && TextFormatting.Visibility == Visibility.Visible) || (!show && (TextFormatting.Visibility == Visibility.Collapsed || _textFormattingCollapsed)))
            {
                return;
            }

            var value = show ? 48 : 0;

            if (ApiInfo.CanCreateGeometricClip)
            {
                var rect = textArea.Compositor.CreateRoundedRectangleGeometry();
                rect.CornerRadius = new Vector2(SettingsService.Current.Appearance.BubbleRadius);
                rect.Size = new Vector2((float)TextArea.ActualWidth, 144);
                rect.Offset = new Vector2(0, value);

                textArea.Clip = textArea.Compositor.CreateGeometricClip(rect);

                var animClip3 = textArea.Compositor.CreateVector2KeyFrameAnimation();
                animClip3.InsertKeyFrame(0, new Vector2(0, show ? 48 : 0));
                animClip3.InsertKeyFrame(1, new Vector2(0, show ? 0 : 48));

                rect.StartAnimation("Offset", animClip3);
            }
            else
            {
                textArea.Clip = textArea.Compositor.CreateInsetClip(0, value, 0, 0);

                var animClip3 = textArea.Compositor.CreateScalarKeyFrameAnimation();
                animClip3.InsertKeyFrame(0, show ? 48 : 0);
                animClip3.InsertKeyFrame(1, show ? 0 : 48);
                animClip3.Duration = TimeSpan.FromMilliseconds(150);

                textArea.Clip.StartAnimation("TopInset", animClip3);
            }

            messages.Clip = textArea.Compositor.CreateInsetClip(0, value, 0, 0);

            var batch = composer.Compositor.CreateScopedBatch(CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                textArea.Clip = null;
                messages.Clip = null;
                composer.Offset = new Vector3();
                messages.Offset = new Vector3();
                textField.Offset = new Vector3();
                textFormatting.Offset = new Vector3();
                textBackground.Offset = new Vector3();

                ContentPanel.Margin = new Thickness();

                if (show)
                {
                    _textFormattingCollapsed = false;
                }
                else
                {
                    FormattingViewer.Visibility = Visibility.Collapsed;
                    TextFormatting.Visibility = Visibility.Collapsed;
                    TextBackground.Visibility = Visibility.Collapsed;

                    Grid.SetRow(btnAttach, 1);
                    Grid.SetRow(ButtonsPanel, 1);
                    Grid.SetColumnSpan(TextFieldPanel, 2);
                    TextField.Padding = new Thickness(48, 4, 0, 6);
                }

                UpdateTextAreaRadius();
                PositionRecordingUI(show);
            };

            var animClip2 = textArea.Compositor.CreateScalarKeyFrameAnimation();
            animClip2.InsertKeyFrame(0, show ? 0 : 48);
            animClip2.InsertKeyFrame(1, show ? 48 : 0);
            animClip2.Duration = TimeSpan.FromMilliseconds(150);

            var anim1 = textArea.Compositor.CreateVector3KeyFrameAnimation();
            anim1.InsertKeyFrame(0, new Vector3(0, show ? 48 : 0, 0));
            anim1.InsertKeyFrame(1, new Vector3(0, show ? 0 : 48, 0));
            anim1.Duration = TimeSpan.FromMilliseconds(150);

            //textArea.Clip.StartAnimation("TopInset", animClip);
            messages.Clip.StartAnimation("TopInset", animClip2);
            messages.StartAnimation("Offset", anim1);
            composer.StartAnimation("Offset", anim1);
            textField.StartAnimation("Offset", anim1);
            textFormatting.StartAnimation("Offset", anim1);
            textBackground.StartAnimation("Offset", anim1);

            batch.End();



            ContentPanel.Margin = new Thickness(0, -48, 0, 0);

            if (show)
            {
                TextField.Padding = new Thickness(10, 4, 10, 6);
                _textFormattingCollapsed = false;
                FormattingViewer.Visibility = Visibility.Visible;
                TextFormatting.Visibility = Visibility.Visible;
                TextBackground.Visibility = Visibility.Visible;

                Grid.SetRow(btnAttach, 2);
                Grid.SetRow(ButtonsPanel, 2);
                Grid.SetColumnSpan(TextFieldPanel, 4);
            }
            else
            {
                _textFormattingCollapsed = true;
            }
            PositionRecordingUI(show);
        }

        private void UpdateTextAreaRadius()
        {
            var radius = SettingsService.Current.Appearance.BubbleRadius;
            var min = Math.Max(4, radius - 2);
            var max = ComposerHeader.Visibility == Visibility.Visible
                || TextFormatting.Visibility == Visibility.Visible ? 4 : min;

            ButtonAttach.Radius = new CornerRadius(max, 4, 4, min);
            btnVoiceMessage.Radius = new CornerRadius(4, max, min, 4);
            btnSendMessage.Radius = new CornerRadius(4, max, min, 4);
            btnEdit.Radius = new CornerRadius(4, max, min, 4);

            ComposerHeaderCancel.Radius = new CornerRadius(4, min, 4, 4);
            TextRoot.CornerRadius = ChatFooter.CornerRadius = new CornerRadius(radius);
            if (ComposerWaveBackdrop != null)
                UpdateComposerWaveGeometry(ComposerWaveBackdrop.ActualWidth, ComposerWaveBackdrop.ActualHeight);

            InlinePanel.CornerRadius = new CornerRadius(radius, radius, 0, 0);
            if (ListAutocomplete != null) ListAutocomplete.Padding = new Thickness(0, 0, 0, radius);
            ListInline.UpdateCornerRadius(radius);

            if (radius > 0)
            {
                TextArea.MaxWidth = ChatFooter.MaxWidth = InlinePanel.MaxWidth = Separator.MaxWidth =
                    SettingsService.Current.IsAdaptiveWideEnabled ? 640 : double.PositiveInfinity;
                TextArea.Margin = ChatFooter.Margin = new Thickness(12, 0, 12, 8);
                InlinePanel.Margin = new Thickness(12, 0, 12, -radius);
            }
            else
            {
                TextArea.MaxWidth = ChatFooter.MaxWidth = InlinePanel.MaxWidth = Separator.MaxWidth =
                    SettingsService.Current.IsAdaptiveWideEnabled ? 664 : double.PositiveInfinity;
                TextArea.Margin = ChatFooter.Margin = new Thickness();
                InlinePanel.Margin = new Thickness();
            }

            Messages.Margin = new Thickness(0, 0, 0, -radius);
            Messages.Padding = new Thickness(0, 0, 0, radius + 6);
        }

        private void EnsureAutocomplete()
        {
            if (ListAutocomplete != null) return;
            FindName(nameof(ListAutocomplete));
            if (ListAutocomplete == null) return;
            ListAutocomplete.MaxHeight = ListInline.MaxHeight;
            ListAutocomplete.Padding = new Thickness(0, 0, 0, InlinePanel.CornerRadius.TopLeft);
            _autocompleteHandler = new AnimatedListHandler<Sticker>(ListAutocomplete);
            _autocompleteHandler.DownloadFile = (id, sticker) => _viewModel?.ProtoService.DownloadFile(id, 1);
            _autocompleteZoomer = new ZoomableListHandler(ListAutocomplete);
            _autocompleteZoomer.Opening = _autocompleteHandler.UnloadVisibleItems;
            _autocompleteZoomer.Closing = _autocompleteHandler.ThrottleVisibleItems;
            _autocompleteZoomer.DownloadFile = fileId => ViewModel.ProtoService.DownloadFile(fileId, 32);
            _autocompleteZoomer.GetEmojisAsync = fileId => ViewModel.ProtoService.SendAsync(new GetStickerEmojis(new InputFileId(fileId)));
        }
        public void UpdateAutocomplete(Chat chat, IAutocompleteCollection collection)
        {
            if (collection != null)
            {
                EnsureAutocomplete();
                if (ListAutocomplete == null) return;
                ListAutocomplete.ItemsSource = collection;
                ListAutocomplete.Orientation = collection.Orientation;
                ListAutocomplete.Visibility = Visibility.Visible;
            }
            else if (ListAutocomplete != null)
            {
                ListAutocomplete.Visibility = Visibility.Collapsed;
                ListAutocomplete.ItemsSource = null;

                //var diff = (float)ListAutocomplete.ActualHeight;
                //var visual = ElementCompositionPreview.GetElementVisual(ListAutocomplete);

                //var anim = Window.Current.Compositor.CreateSpringVector3Animation();
                //anim.InitialValue = new Vector3();
                //anim.FinalValue = new Vector3(0, diff, 0);

                //visual.StartAnimation("Offset", anim);
            }
        }

        public void UpdateSearchMask(Chat chat, ChatSearchViewModel search)
        {

        }



        public void UpdateUser(Chat chat, User user, bool secret)
        {
            if (!StillValid(chat))
            {
                return;
            }

            UpdateBotMainAppButton(chat, user);
            UpdateChatTitle(chat);
            UpdateChatPhoto(chat);

            if (user == null)
            {
                ViewModel.LastSeen = null;
                return;
            }

            btnSendMessage.SlowModeDelay = 0;
            btnSendMessage.SlowModeDelayExpiresIn = 0;

            if (user.Type is UserTypeDeleted)
            {
                ShowAction(Strings.Resources.HiddenName, false);
                TextField.PlaceholderText = Strings.Resources.HiddenName;
                ViewModel.LastSeen = Strings.Resources.HiddenName;
                return;
            }

            if (!secret)
            {
                ShowArea();
            }

            TextField.PlaceholderText = Strings.Resources.TypeMessage;
            UpdateUserStatus(chat, user);
        }

        public void UpdateUserFullInfo(Chat chat, User user, UserFullInfo fullInfo, bool secret, bool accessToken)
        {
            if (user == null || fullInfo == null)
            {
                return;
            }

            if (!secret) UpdateBotMainAppButton(chat, user, fullInfo);

            if (user.Type is UserTypeDeleted)
            {
                ShowAction(Strings.Resources.HiddenName, false);
                TextField.PlaceholderText = Strings.Resources.HiddenName;
                ViewModel.LastSeen = Strings.Resources.HiddenName;
                Call.Visibility = Visibility.Collapsed;
                return;
            }

            if (ViewModel.Type == DialogType.Pinned)
            {
                ShowAction(Strings.Resources.UnpinAllMessages, true);
            }
            else if (ViewModel.ProtoService.IsRepliesChat(chat))
            {
                ShowAction(ViewModel.CacheService.GetNotificationSettingsMuteFor(chat) > 0 ? Strings.Resources.ChannelUnmute : Strings.Resources.ChannelMute, true);
            }
            else if (chat.IsBlockedCompat())
            {
                ShowAction(user.Type is UserTypeBot ? Strings.Resources.BotUnblock : Strings.Resources.Unblock, true);
            }
            else if (user.Type is UserTypeBot && (accessToken || chat?.LastMessage == null))
            {
                ShowAction(Strings.Resources.BotStart, true);
            }
            else if (!secret)
            {
                ShowArea();
            }

            if (fullInfo.GetCommandsCompat().Count > 0)
            {
                ViewModel.BotCommands = fullInfo.GetCommandsCompat().Select(x => new UserCommand(user.Id, x)).ToList();
                ViewModel.HasBotCommands = ViewModel.BotCommands.Count > 0;
                ///ShowHideBotCommands(true); //TODO: Test
            }
            else
            {
                ViewModel.BotCommands = null;
                ViewModel.HasBotCommands = false;
            }

            Call.Visibility = /*!secret &&*/ fullInfo.CanBeCalled ? Visibility.Visible : Visibility.Collapsed;
            UpdateModernChatTools();
        }

        public void UpdateUserStatus(Chat chat, User user)
        {
            if (user?.Type is UserTypeDeleted)
            {
                ViewModel.LastSeen = Strings.Resources.HiddenName;
            }
            else if (ViewModel.CacheService.IsSavedMessages(user))
            {
                ViewModel.LastSeen = null;
            }
            else if (ViewModel.CacheService.IsRepliesChat(chat))
            {
                ViewModel.LastSeen = null;
            }
            else if (ViewModel.Type == DialogType.ScheduledMessages)
            {
                ViewModel.LastSeen = null;
            }
            else
            {
                ViewModel.LastSeen = LastSeenConverter.GetLabel(user, true);
            }
        }



        public void UpdateSecretChat(Chat chat, SecretChat secretChat)
        {
            if (secretChat == null)
            {
                return;
            }

            if (secretChat.State is SecretChatStateReady)
            {
                ShowArea();
            }
            else if (secretChat.State is SecretChatStatePending)
            {
                ShowAction(string.Format(Strings.Resources.AwaitingEncryption, ViewModel.ProtoService.GetTitle(chat)), false);
            }
            else if (secretChat.State is SecretChatStateClosed)
            {
                ShowAction(Strings.Resources.EncryptionRejected, false);
            }
        }



        public void UpdateBasicGroup(Chat chat, BasicGroup group)
        {
            if (group == null)
            {
                ViewModel.LastSeen = null;
                ShowArea();
                return;
            }

            if (group.Status is ChatMemberStatusLeft || group.Status is ChatMemberStatusBanned)
            {
                ShowAction(Strings.Resources.DeleteThisGroup, true);

                ViewModel.LastSeen = Strings.Resources.YouLeft;
            }
            else if (group.Status is ChatMemberStatusCreator creator && !creator.IsMember)
            {
                ShowAction(Strings.Resources.ChannelJoin, true);
            }
            else
            {
                if (ViewModel.Type == DialogType.Pinned)
                {
                    if (group.CanPinMessages())
                    {
                        ShowAction(Strings.Resources.UnpinAllMessages, true);
                    }
                    else
                    {
                        ShowAction(Strings.Resources.HidePinnedMessages, true);
                    }
                }
                else
                {
                    ShowArea();
                }

                TextField.PlaceholderText = Strings.Resources.TypeMessage;

                ViewModel.LastSeen = Locale.Declension("Members", group.MemberCount);
            }
        }

        public void UpdateBasicGroupFullInfo(Chat chat, BasicGroup group, BasicGroupFullInfo fullInfo)
        {
            if (group == null || fullInfo == null)
            {
                return;
            }

            ViewModel.LastSeen = Locale.Declension("Members", fullInfo.Members.Count);

            btnSendMessage.SlowModeDelay = 0;
            btnSendMessage.SlowModeDelayExpiresIn = 0;

            var commands = new List<UserCommand>();

            foreach (var command in fullInfo.BotCommands)
            {
                commands.AddRange(command.Commands.Select(x => new UserCommand(command.BotUserId, x)));
            }

            ViewModel.BotCommands = commands;
            ViewModel.HasBotCommands = commands.Count > 0;
        }



        private static bool CanManageForumTopics(Supergroup group)
        {
            if (group?.Status is ChatMemberStatusCreator)
            {
                return true;
            }

            return group?.Status is ChatMemberStatusAdministrator administrator
                && administrator.Rights != null
                && administrator.Rights.CanManageTopics;
        }

        public async void UpdateSupergroup(Chat chat, Supergroup group)
        {
            if (group == null)
            {
                ViewModel.LastSeen = null;
                ShowArea();
                return;
            }

            if (ViewModel.Type == DialogType.EventLog)
            {
                ShowAction(Strings.Resources.Settings, true);
                return;
            }

            if (ViewModel.Type == DialogType.Pinned)
            {
                if (group.CanPinMessages())
                {
                    ShowAction(Strings.Resources.UnpinAllMessages, true);
                }
                else
                {
                    ShowAction(Strings.Resources.HidePinnedMessages, true);
                }
            }
            else if (ViewModel.IsForumTopic && ViewModel.IsForumTopicClosed && !CanManageForumTopics(group))
            {
                // A closed topic is read-only for ordinary members. Hiding the
                // composer also blocks attachments/stickers, instead of leaving
                // a text field that TDLib will reject on send.
                ShowAction(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText469"), false);
            }
            else if (group.IsChannel || group.IsBroadcastGroup)
            {
                if ((group.Status is ChatMemberStatusLeft && (group.GetActiveUsername().Length > 0 || ViewModel.CacheService.IsChatAccessible(chat))) || (group.Status is ChatMemberStatusCreator creator && !creator.IsMember))
                {
                    ShowAction(Strings.Resources.ChannelJoin, true);
                }
                else if (group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator administrator && administrator.Rights.CanPostMessages)
                {
                    ShowArea();
                }
                else if (group.Status is ChatMemberStatusLeft || group.Status is ChatMemberStatusBanned)
                {
                    ShowAction(Strings.Resources.DeleteChat, true);
                }
                else
                {
                    ShowAction(ViewModel.CacheService.GetNotificationSettingsMuteFor(chat) > 0 ? Strings.Resources.ChannelUnmute : Strings.Resources.ChannelMute, true);
                }
            }
            else
            {
                if ((group.Status is ChatMemberStatusLeft && (group.GetActiveUsername().Length > 0 || group.HasLocation || group.HasLinkedChat || ViewModel.CacheService.IsChatAccessible(chat))) || (group.Status is ChatMemberStatusCreator creator && !creator.IsMember))
                {
                    if (ViewModel.Type == DialogType.Thread)
                    {
                        ShowArea();
                    }
                    else
                    {
                        ShowAction(Strings.Resources.ChannelJoin, true);
                    }
                }
                else if (group.Status is ChatMemberStatusCreator || group.Status is ChatMemberStatusAdministrator administrator)
                {
                    ShowArea();
                }
                else if (group.Status is ChatMemberStatusRestricted restrictedSend)
                {
                    if (!restrictedSend.IsMember && group.GetActiveUsername().Length > 0)
                    {
                        ShowAction(Strings.Resources.ChannelJoin, true);
                    }
                    else if (!restrictedSend.Permissions.CanSendBasicMessages)
                    {
                        if (restrictedSend.IsForever())
                        {
                            ShowAction(Strings.Resources.SendMessageRestrictedForever, false);
                        }
                        else
                        {
                            ShowAction(string.Format(Strings.Resources.SendMessageRestricted, BindConvert.Current.BannedUntil(restrictedSend.RestrictedUntilDate)), false);
                        }
                    }
                    else
                    {
                        ShowArea();
                    }
                }
                else if (group.Status is ChatMemberStatusLeft || group.Status is ChatMemberStatusBanned)
                {
                    ShowAction(Strings.Resources.DeleteChat, true);
                }
                else if (!chat.Permissions.CanSendBasicMessages)
                {
                    ShowAction(Strings.Resources.GlobalSendMessageRestricted, false);
                }
                else
                {
                    ShowArea();
                }
            }

            if (group.IsChannel)
            {
                TextField.PlaceholderText = chat.DefaultDisableNotification
                    ? Strings.Resources.ChannelSilentBroadcast
                    : Strings.Resources.ChannelBroadcast;
            }
            else if (group.Status is ChatMemberStatusCreator creator && creator.IsAnonymous || group.Status is ChatMemberStatusAdministrator administrator && administrator.Rights.IsAnonymous)
            {
                TextField.PlaceholderText = Strings.Resources.SendAnonymously;
            }
            else
            {
                TextField.PlaceholderText = Strings.Resources.TypeMessage;
            }

            if (ViewModel.Type == DialogType.History)
            {
                ViewModel.LastSeen = Locale.Declension(group.IsChannel ? "Subscribers" : "Members", group.MemberCount);
            }
            else
            {
                ViewModel.LastSeen = null;
            }

            if (group.IsChannel)
            {
                return;
            }

            UpdateComposerHeader(chat, ViewModel.ComposerHeader);
            UpdateChatPermissions(chat);
        }

        public void UpdateSupergroupFullInfo(Chat chat, Supergroup group, SupergroupFullInfo fullInfo)
        {
            if (group == null || fullInfo == null)
            {
                return;
            }

            if (ViewModel.Type == DialogType.History)
            {
                ViewModel.LastSeen = Locale.Declension(group.IsChannel ? "Subscribers" : "Members", fullInfo.MemberCount);
            }
            else
            {
                ViewModel.LastSeen = null;
            }

            btnSendMessage.SlowModeDelay = fullInfo.SlowModeDelay;
            btnSendMessage.SlowModeDelayExpiresIn = fullInfo.SlowModeDelayExpiresIn;

            if (fullInfo.SlowModeDelayExpiresIn > 0)
            {
                _slowModeExpiresAtUtc = DateTime.UtcNow.AddSeconds(fullInfo.SlowModeDelayExpiresIn);
                if (_isLoaded)
                {
                    _slowModeTimer.Stop();
                    _slowModeTimer.Start();
                }
                else
                {
                    _slowModeTimer.Stop();
                }
            }
            else
            {
                _slowModeExpiresAtUtc = DateTime.MinValue;
                _slowModeTimer.Stop();
            }

            var commands = new List<UserCommand>();

            foreach (var command in fullInfo.BotCommands)
            {
                commands.AddRange(command.Commands.Select(x => new UserCommand(command.BotUserId, x)));
            }

            ViewModel.BotCommands = commands;
            ViewModel.HasBotCommands = commands.Count > 0;
            //ShowHideBotCommands(false); //TODO. Test
        }

        private bool UpdateSlowModeCountdown()
        {
            var fullInfo = ViewModel.CacheService.GetSupergroupFull(ViewModel.Chat);
            if (fullInfo == null)
            {
                _slowModeExpiresAtUtc = DateTime.MinValue;
                return false;
            }

            if (_slowModeExpiresAtUtc == DateTime.MinValue && fullInfo.SlowModeDelayExpiresIn > 0)
            {
                _slowModeExpiresAtUtc = DateTime.UtcNow.AddSeconds(fullInfo.SlowModeDelayExpiresIn);
            }

            var remaining = Math.Max((int)Math.Ceiling((_slowModeExpiresAtUtc - DateTime.UtcNow).TotalSeconds), 0);
            fullInfo.SlowModeDelayExpiresIn = remaining;
            btnSendMessage.SlowModeDelay = fullInfo.SlowModeDelay;
            btnSendMessage.SlowModeDelayExpiresIn = remaining;

            if (remaining == 0)
            {
                _slowModeExpiresAtUtc = DateTime.MinValue;
                return false;
            }

            return true;
        }



        public void UpdateFile(File file)
        {
            if (file == null || _viewModel == null)
            {
                return;
            }

            if (_viewModel.TryGetMessagesForFileId(file.Id, out IList<MessageViewModel> messages))
            {
                foreach (var message in messages)
                {
                    message.UpdateFile(file);
                    message.GeneratedContentUnread = true;

                    var container = Messages.ContainerFromItem(message) as ListViewItem;
                    if (container == null)
                    {
                        continue;
                    }

                    var element = container.ContentTemplateRoot as FrameworkElement;
                    if (element is Grid)
                    {
                        element = element.FindName("Bubble") as FrameworkElement;
                    }

                    if (element is MessageBubble bubble)
                    {
                        bubble.UpdateFile(message, file);
                    }
                    else if (element != null && message.Content is MessageChatChangePhoto && file.Local.IsDownloadingCompleted)
                    {
                        var photo = element.FindName("Photo") as Image;
                        if (photo != null)
                        {
                            photo.Source = new BitmapImage(new Uri("file:///" + file.Local.Path)) { DecodePixelWidth = 120, DecodePixelHeight = 120, DecodePixelType = DecodePixelType.Logical };
                        }
                    }

                    var content = message.GeneratedContent ?? message.Content;
                    if (content is MessageAnimation animation && animation.Animation.AnimationValue.Id == file.Id && file.Local.IsDownloadingCompleted)
                    {
                        ViewVisibleMessages(false);
                    }
                    else if (content is MessageVideoNote videoNote && videoNote.VideoNote.Video.Id == file.Id && file.Local.IsDownloadingCompleted)
                    {
                        ViewVisibleMessages(false);
                    }
                    else if (content is MessageSticker sticker && sticker.Sticker.IsAnimatedOrVideoCompat() && sticker.Sticker.StickerValue.Id == file.Id && file.Local.IsDownloadingCompleted)
                    {
                        ViewVisibleMessages(false);
                    }
                    else if (content is MessageDice && message.IsAnimatedStickerDownloadCompleted())
                    {
                        ViewVisibleMessages(false);
                    }
                    else if (content is MessageText text && text.LinkPreview != null && file.Local.IsDownloadingCompleted)
                    {
                        if (text.LinkPreview.GetAnimation()?.AnimationValue.Id == file.Id || text.LinkPreview.GetVideoNote()?.Video.Id == file.Id)
                        {
                            ViewVisibleMessages(false);
                        }
                        else if (text.LinkPreview.GetSticker()?.StickerValue.Id == file.Id && text.LinkPreview.GetSticker().IsAnimatedOrVideoCompat())
                        {
                            ViewVisibleMessages(false);
                        }
                    }
                }

                //if (file.Local.IsDownloadingCompleted && file.Remote.IsUploadingCompleted)
                //{
                //    messages.Clear();
                //}
            }

            if (file.Local.IsDownloadingCompleted && _viewModel.TryGetMessagesForPhotoId(file.Id, out IList<MessageViewModel> photos))
            {
                foreach (var message in photos)
                {
                    var container = Messages.ContainerFromItem(message) as ListViewItem;
                    if (container == null)
                    {
                        continue;
                    }

                    var content = container.ContentTemplateRoot as FrameworkElement;
                    if (content != null && content is MessageBubble == false)
                    {
                        var photo = content.FindName("Photo") as ProfilePicture;
                        if (photo != null)
                        {
                            if (message.IsSaved())
                            {
                                if (message.ForwardInfo?.Origin is MessageOriginUser fromUser)
                                {
                                    var user = message.ProtoService.GetUser(fromUser.SenderUserId);
                                    if (user != null)
                                    {
                                        photo.Source = PlaceholderHelper.GetUser(null, user, 32);
                                    }
                                }
                                else if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
                                {
                                    var originChat = message.ProtoService.GetChat(fromChat.SenderChatId);
                                    if (originChat != null)
                                    {
                                        photo.Source = PlaceholderHelper.GetChat(null, originChat, 32);
                                    }
                                }
                                else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
                                {
                                    var originChannel = message.ProtoService.GetChat(fromChannel.ChatId);
                                    if (originChannel != null)
                                    {
                                        photo.Source = PlaceholderHelper.GetChat(null, originChannel, 32);
                                    }
                                }
                            }
                            else if (message.ProtoService.TryGetUser(message.SenderId, out User senderUser))
                            {
                                photo.Source = PlaceholderHelper.GetUser(null, senderUser, 30);
                            }
                            else if (message.ProtoService.TryGetChat(message.SenderId, out Chat senderChat))
                            {
                                photo.Source = PlaceholderHelper.GetChat(null, senderChat, 30);
                            }
                        }
                    }
                }

                photos.Clear();
            }

            var chat = ViewModel.Chat;
            if (chat != null && chat.UpdateFile(file))
            {
                if (chat.Type is ChatTypePrivate privata && privata.UserId == ViewModel.CacheService.Options.MyId)
                {
                    Photo.Source = PlaceholderHelper.GetSavedMessages(privata.UserId, (int)Photo.Width);
                }
                else
                {
                    Photo.Source = PlaceholderHelper.GetChat(null, chat, (int)Photo.Width);
                }
            }

            if (ListInline != null && ListInline.Visibility == Visibility.Visible)
            {
                ListInline.UpdateFile(file);
            }

            if (StickersPanel != null && StickersPanel.Visibility == Visibility.Visible)
            {
                StickersPanel.UpdateFile(file);
            }

            UpdateFileFyloutPreview(file);

            var autocompleteItems = ListAutocomplete?.Visibility == Visibility.Visible
                ? ListAutocomplete.Items.ToArray()
                : new object[0];

            foreach (var item in autocompleteItems)
            {
                if (item is UserCommand command)
                {
                    var user = ViewModel.ProtoService.GetUser(command.UserId);
                    if (user != null && user.UpdateFile(file))
                    {
                        var container = ListAutocomplete.ContainerFromItem(command) as ListViewItem;
                        if (container == null)
                        {
                            continue;
                        }

                        var content = container.ContentTemplateRoot as Grid;
                        if (content == null)
                        {
                            continue;
                        }

                        var photo = content.Children.Count > 0 ? content.Children[0] as ProfilePicture : null;
                        if (photo != null)
                        {
                            photo.Source = PlaceholderHelper.GetUser(null, user, 36);
                        }
                    }
                }
                else if (item is User user)
                {
                    if (user.UpdateFile(file))
                    {
                        var container = ListAutocomplete.ContainerFromItem(user) as ListViewItem;
                        if (container == null)
                        {
                            continue;
                        }

                        var content = container.ContentTemplateRoot as Grid;
                        if (content == null)
                        {
                            continue;
                        }

                        var photo = content.Children.Count > 0 ? content.Children[0] as ProfilePicture : null;
                        if (photo != null)
                        {
                            photo.Source = PlaceholderHelper.GetUser(null, user, 36);
                        }
                    }
                }
                else if (item is Sticker sticker)
                {
                    if (sticker.UpdateFile(file) && file.Local.IsDownloadingCompleted)
                    {
                        if (file.Id == sticker.Thumbnail?.File.Id)
                        {
                            var container = ListAutocomplete.ContainerFromItem(sticker) as SelectorItem;
                            if (container == null)
                            {
                                continue;
                            }

                            var content = container.ContentTemplateRoot as Grid;
                            var photo = content?.Children[0] as Image;

                            if (photo == null)
                            {
                                continue;
                            }

                            photo.Source = PlaceholderHelper.GetWebPFrame(file.Local.Path);
                        }
                        else if (file.Id == sticker.StickerValue.Id)
                        {
                            _autocompleteHandler.ThrottleVisibleItems();
                            _autocompleteZoomer.UpdateFile(file);
                        }
                    }
                }
            }

            var header = ViewModel.ComposerHeader;
            if (header?.EditingMessageFileId == file.Id)
            {
                var size = Math.Max(file.Size, file.ExpectedSize);
                if (size > 0 && ComposerHeaderUpload != null)
                {
                    ComposerHeaderUpload.Value = (double)file.Remote.UploadedSize / size;
                }
            }
        }

#endregion

        private void TextField_Formatting(FormattedTextBox sender, EventArgs args)
        {
            ViewModel.Settings.IsTextFormattingVisible = sender.IsFormattingVisible;
            ShowHideTextFormatting(sender.IsFormattingVisible);
        }

        private void Autocomplete_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.NewSize.Height > e.PreviousSize.Height)
            {
                var diff = (float)e.NewSize.Height - (float)e.PreviousSize.Height;
                var visual = ElementCompositionPreview.GetElementVisual(ListAutocomplete);

                var anim = Window.Current.Compositor.CreateSpringVector3Animation();
                anim.InitialValue = new Vector3(0, diff, 0);
                anim.FinalValue = new Vector3();

                visual.StartAnimation("Offset", anim);
            }
        }

        private void TextField_Sending(object sender, EventArgs e)
        {
            if (_stickersMode == StickersPanelMode.Overlay || _stickersMode == StickersPanelMode.Mobile)
            {
                Collapse_Click(StickersPanel, null);
            }
        }

        private void StickersPanel_DeleteLast(object sender, TappedRoutedEventArgs e)
        {
            TextField.DeleteLast();
            TextField.Focus(FocusState.Programmatic);
        }

        private void ContextMenu_Tapped(object sender, TappedRoutedEventArgs e)
        {
            var flyout = new MenuFlyout();

            flyout.CreateFlyoutItem(
                new RelayCommand(() => {
                    TextField.IsFormattingVisible = !TextField.IsFormattingVisible;
                }),
                TextField.IsFormattingVisible ? Strings.Additional.FormattingHide : Strings.Additional.FormattingShow,
                new FontIcon { Glyph = "\uE8D2" }
            );

            // Ref: Send_ContextRequested
            if (btnSendMessage.Visibility == Visibility.Visible &&
                ViewModel.Chat != null && ViewModel.Type == DialogType.History)
            {
                flyout.Items.Add(new MenuFlyoutSeparator());
                var self = ViewModel.CacheService.IsSavedMessages(ViewModel.Chat);

                flyout.CreateFlyoutItem(new RelayCommand(async () => await TextField.SendAsync(true)), Strings.Resources.SendWithoutSound, new FontIcon { Glyph = Icons.Mute });
                flyout.CreateFlyoutItem(new RelayCommand(async () => await TextField.ScheduleAsync()), self ? Strings.Resources.SetReminder : Strings.Resources.ScheduleMessage, new FontIcon { Glyph = Icons.Schedule });
            }

            if (ApiInfo.CanUseNewFlyoutPlacementMode)
            {
                flyout.ShowAt((FrameworkElement) sender, new FlyoutShowOptions { Placement = FlyoutPlacementMode.TopEdgeAlignedRight });
            }
            else
            {
                flyout.ShowAt(sender as FrameworkElement);
            }
        }
    }

    public enum StickersPanelMode
    {
        Mobile,
        Collapsed,
        Overlay,
        Sidebar
    }
}
