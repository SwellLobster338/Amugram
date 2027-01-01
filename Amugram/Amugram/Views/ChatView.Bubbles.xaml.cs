using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reactive.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Chats;
using Amugram.Controls.Gallery;
using Amugram.Controls.Messages;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.ViewModels.Chats;
using Amugram.ViewModels.Gallery;
using Windows.Foundation;
using Windows.UI.Composition;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Point = Windows.Foundation.Point;

namespace Amugram.Views
{
    public partial class ChatView
    {
        private bool _headerDateUpdatePending;
        private bool _headerDateUpdateIntermediate;
        private ScrollVisibilityCoalescer _scrollVisibility;
        private long _lastReportedVisibleChatId;
        private List<long> _lastReportedVisibleMessageIds;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private long _firstVisibleChatPassId;
#endif

        private void OnViewSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (Messages.ScrollingHost.ScrollableHeight > 0)
            {
                return;
            }

            Arrow.Visibility = Visibility.Collapsed;
            //VisualUtilities.SetIsVisible(Arrow, false);

            ViewVisibleMessages(false);
            UpdateHeaderDate(false);
        }

        private void OnViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            if (Messages.ScrollingHost.ScrollableHeight - Messages.ScrollingHost.VerticalOffset < 120 && ViewModel.IsFirstSliceLoaded != false)
            {
                Arrow.Visibility = Visibility.Collapsed;
                //VisualUtilities.SetIsVisible(Arrow, false);
            }
            else if (ViewModel.Type == DialogType.History || ViewModel.Type == DialogType.Thread)
            {
                Arrow.Visibility = Visibility.Visible;
                //VisualUtilities.SetIsVisible(Arrow, true);
            }

            if (_scrollVisibility == null)
            {
                _scrollVisibility = new ScrollVisibilityCoalescer(action =>
                {
                    _ = Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
                }, ViewVisibleMessages);
            }
            _scrollVisibility.Request(e.IsIntermediate);
            ScheduleHeaderDateUpdate(e.IsIntermediate);
        }

        private void ScheduleHeaderDateUpdate(bool intermediate)
        {
            // Keep read receipts and automatic media handling synchronous for
            // every scroll event above, but collapse repeated date/pinned-header
            // layout walks queued in the same dispatcher turn. The callback reads
            // the current ItemsStackPanel, so it always uses the latest visible range.
            _headerDateUpdateIntermediate = intermediate;
            if (_headerDateUpdatePending)
            {
                return;
            }

            _headerDateUpdatePending = true;
            try
            {
                _ = Window.Current.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                {
                    _headerDateUpdatePending = false;
                    UpdateHeaderDate(_headerDateUpdateIntermediate);
                });
            }
            catch
            {
                _headerDateUpdatePending = false;
                UpdateHeaderDate(_headerDateUpdateIntermediate);
            }
        }

        public void ViewVisibleMessages(bool intermediate)
        {
            var chat = ViewModel.Chat;
            if (chat == null)
            {
                return;
            }

            var panel = Messages.ItemsPanelRoot as ItemsStackPanel;
            if (panel == null || panel.FirstVisibleIndex < 0)
            {
                return;
            }

#if DEBUG || AMUGRAM_DIAGNOSTICS
            var measureFirstVisiblePass = _firstVisibleChatPassId != chat.Id;
            var firstVisiblePassTimer = measureFirstVisiblePass ? System.Diagnostics.Stopwatch.StartNew() : null;
#endif

            var messages = new List<long>(panel.LastVisibleIndex - panel.FirstVisibleIndex);
            var animations = intermediate ? null : new List<MessageViewModel>(panel.LastVisibleIndex - panel.FirstVisibleIndex);

            for (int i = panel.FirstVisibleIndex; i <= panel.LastVisibleIndex; i++)
            {
                var container = Messages.ContainerFromIndex(i) as SelectorItem;
                if (container == null)
                {
                    continue;
                }

                var message = Messages.ItemFromContainer(container) as MessageViewModel;
                if (message == null || message.Id == 0)
                {
                    continue;
                }

                if (message.ContainsUnreadMention)
                {
                    ViewModel.SetLastViewedMention(message.Id);
                }

                if (message.Content is MessageAlbum album)
                {
                    messages.AddRange(album.Messages.Keys);
                }
                else if (message.SendingState is MessageSendingStatePending == false)
                {
                    messages.Add(message.Id);
                    if (!intermediate)
                    {
                        animations.Add(message);
                    }
                }
            }

            if (messages.Count > 0 && _windowContext.ActivationMode == CoreWindowActivationMode.ActivatedInForeground)
            {
                var sameChat = _lastReportedVisibleChatId == chat.Id;
                var sameMessages = sameChat && _lastReportedVisibleMessageIds != null
                    && messages.SequenceEqual(_lastReportedVisibleMessageIds);
                if (!sameMessages)
                {
                    ViewModel.ProtoService.Send(Amugram.Common.TdExtensions.CreateLegacyViewMessages(chat.Id, ViewModel.ThreadId, messages, false));
                    _lastReportedVisibleChatId = chat.Id;
                    _lastReportedVisibleMessageIds = new List<long>(messages);
                }
            }
            else if (_windowContext.ActivationMode != CoreWindowActivationMode.ActivatedInForeground)
            {
                _lastReportedVisibleChatId = 0;
                _lastReportedVisibleMessageIds = null;
            }

            if (!intermediate && animations.Count > 0)
            {
                PlayAutomaticMedia(animations);
            }

#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measureFirstVisiblePass)
            {
                _firstVisibleChatPassId = chat.Id;
                Amugram.Common.StartupDiagnostics.Stage("ChatView.firstVisible.complete chat=" + chat.Id
                    + " first=" + panel.FirstVisibleIndex + " last=" + panel.LastVisibleIndex
                    + " messages=" + messages.Count + " animations=" + (animations?.Count ?? 0)
                    + " ms=" + firstVisiblePassTimer.ElapsedMilliseconds);
            }
#endif
        }

        private void UnloadVisibleMessages()
        {
            foreach (var item in _old.Values)
            {
                if (item.MediaPlayerPresenter?.MediaPlayer != null)
                {
                    try
                    {
                        item.MediaPlayerPresenter.MediaPlayer.Dispose();
                        item.MediaPlayerPresenter.MediaPlayer = null;
                    }
                    catch { }
                }
                var presenter = item.Presenter;
                if (presenter != null /*&& presenter.MediaPlayer != null*/)
                {
                    //try
                    //{
                    //    presenter.MediaPlayer.Dispose();
                    //    presenter.MediaPlayer = null;
                    //}
                    //catch { }

                    try
                    {
                        item.Container.Children.Remove(presenter);
                    }
                    catch { }
                }
                if (item.MediaPlayerPresenter != null)
                {
                    try
                    {
                        item.Container.Children.Remove(item.MediaPlayerPresenter);
                    }
                    catch { }
                }
            }

            foreach (var item in _oldStickers.Values)
            {
                var presenter = item.Player;
                if (presenter != null)
                {
                    try
                    {
                        presenter.Pause();
                    }
                    catch { }
                }
            }

            _old.Clear();
            _oldStickers.Clear();
        }

        public void UpdatePinnedMessage()
        {
            // GetChatPinnedMessage may complete before SearchChatMessages fills the
            // PinnedMessages collection. Do not keep the banner hidden in that gap.
            var chat = ViewModel.Chat;
            var lastPinned = ViewModel.LastPinnedMessage;

            if (chat != null && ViewModel.Type == DialogType.History &&
                ViewModel.PinnedMessages.Count == 0 && lastPinned != null)
            {
                PinnedMessage.UpdateMessage(chat, lastPinned, false, 0, 1, false);
            }

            UpdateHeaderDate(false);
        }

        private void UpdateHeaderDate(bool intermediate)
        {
            var panel = Messages.ItemsPanelRoot as ItemsStackPanel;
            if (panel == null || panel.FirstVisibleIndex < 0)
            {
                return;
            }

            var firstVisibleId = 0L;
            var lastVisibleId = 0L;

            var minItem = true;
            var minDate = true;
            var minDateIndex = panel.FirstVisibleIndex;

            for (int i = panel.FirstVisibleIndex; i <= panel.LastVisibleIndex; i++)
            {
                var container = Messages.ContainerFromIndex(i) as SelectorItem;
                if (container == null)
                {
                    continue;
                }

                var message = Messages.ItemFromContainer(container) as MessageViewModel;
                if (message == null)
                {
                    continue;
                }

                if (message.Id != 0)
                {
                    if (firstVisibleId == 0)
                    {
                        firstVisibleId = message.Id;
                    }

                    // Keep this valid even if there is only one visible real message.
                    lastVisibleId = message.Id;
                }

                if (minItem && i >= panel.FirstVisibleIndex)
                {
                    var transform = container.TransformToVisual(DateHeaderRelative);
                    var point = transform.TransformPoint(new Point());

                    if (point.Y + container.ActualHeight >= 0)
                    {
                        minItem = false;

                        if (message.SchedulingState is MessageSchedulingStateSendAtDate sendAtDate)
                        {
                            DateHeader.CommandParameter = null;
                            DateHeaderLabel.Text = string.Format(Strings.Resources.MessageScheduledOn, BindConvert.DayGrouping(Utils.UnixTimestampToDateTime(sendAtDate.SendDate)));
                        }
                        else if (message.SchedulingState is MessageSchedulingStateSendWhenOnline)
                        {
                            DateHeader.CommandParameter = null;
                            DateHeaderLabel.Text = Strings.Resources.MessageScheduledUntilOnline;
                        }
                        else
                        {
                            DateHeader.CommandParameter = message.Date;
                            DateHeaderLabel.Text = BindConvert.DayGrouping(Utils.UnixTimestampToDateTime(message.Date));
                        }
                    }
                }

                if (message.Content is MessageHeaderDate && minDate && i >= panel.FirstVisibleIndex)
                {
                    var transform = container.TransformToVisual(DateHeaderRelative);
                    var point = transform.TransformPoint(new Point());
                    var height = (float)DateHeader.ActualHeight;
                    var offset = (float)point.Y + height;

                    minDate = false;

                    if (/*offset >= 0 &&*/ offset < height)
                    {
                        container.Opacity = 0;
                        minDateIndex = int.MaxValue; // Force show
                    }
                    else
                    {
                        container.Opacity = 1;
                        minDateIndex = i;
                    }

                    if (offset >= height && offset < height * 2)
                    {
                        _dateHeader.Offset = new Vector3(0, -height * 2 + offset, 0);
                    }
                    else
                    {
                        _dateHeader.Offset = Vector3.Zero;
                    }
                }
                else
                {
                    container.Opacity = 1;
                }
            }

            _dateHeaderTimer.Stop();
            _dateHeaderTimer.Start();
            ShowHideDateHeader(minDateIndex > 0, minDateIndex > 0 && minDateIndex < int.MaxValue);

            // Read and play messages logic:
            //TODO:
            //if (messages.Count > 0 && _windowContext.ActivationMode == CoreWindowActivationMode.ActivatedInForeground)
            //{
            //    ViewModel.ProtoService.Send(new ViewMessages(chat.Id, ViewModel.ThreadId, messages, false));
            //}

            //if (animations.Count > 0 && !intermediate)
            //{
            //    Play(animations, ViewModel.Settings.IsAutoPlayAnimationsEnabled, false);
            //}

            // Pinned banner
            if (firstVisibleId == 0 || lastVisibleId == 0)
            {
                return;
            }

            if (ViewModel.LockedPinnedMessageId < firstVisibleId)
            {
                ViewModel.LockedPinnedMessageId = 0;
            }

            var thread = ViewModel.Thread;
            if (thread != null)
            {
                var message = thread.Messages.LastOrDefault();
                if (message == null || (firstVisibleId <= message.Id && lastVisibleId >= message.Id))
                {
                    PinnedMessage.UpdateMessage(ViewModel.Chat, null, false, 0, 1, false);
                }
                else
                {
                    PinnedMessage.UpdateMessage(ViewModel.Chat, ViewModel.CreateMessage(message), false, 0, 1, false);
                }
            }
            else if (ViewModel.PinnedMessages.Count > 0)
            {
                // This runs during scrolling. Find the last matching pin from
                // the end and keep its index for the banner, avoiding repeated
                // LINQ enumeration and a second IndexOf scan.
                var pins = ViewModel.PinnedMessages;
                var locked = ViewModel.LockedPinnedMessageId != 0;
                int pinIndex = pins.Count - 1;
                while (pinIndex >= 0)
                {
                    var pin = pins[pinIndex];
                    if (locked ? pin.Id < firstVisibleId : pin.Id <= lastVisibleId)
                        break;
                    pinIndex--;
                }
                if (pinIndex < 0)
                    pinIndex = locked ? pins.Count - 1 : 0;
                var currentPinned = pins[pinIndex];
                if (currentPinned != null)
                {
                    //PinnedMessage.UpdateIndex(ViewModel.PinnedMessages.IndexOf(currentPinned), ViewModel.PinnedMessages.Count, intermediate);
                    PinnedMessage.UpdateMessage(ViewModel.Chat, currentPinned, false,
                        pinIndex, pins.Count, intermediate);
                }
                else
                {
                    PinnedMessage.UpdateMessage(ViewModel.Chat, null, false, 0, 1, false);
                }
            }
        }

        private bool _dateHeaderCollapsed = true;

        private void ShowHideDateHeader(bool show, bool animate)
        {
            if ((show && DateHeaderPanel.Visibility == Visibility.Visible) || (!show && (DateHeaderPanel.Visibility == Visibility.Collapsed || _dateHeaderCollapsed)))
            {
                return;
            }

            if (show)
            {
                _dateHeaderCollapsed = false;
            }
            else
            {
                _dateHeaderCollapsed = true;
            }

            if (!animate)
            {
                DateHeaderPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
                return;
            }

            DateHeaderPanel.Visibility = Visibility.Visible;

            var batch = _dateHeaderPanel.Compositor.CreateScopedBatch(Windows.UI.Composition.CompositionBatchTypes.Animation);
            batch.Completed += (s, args) =>
            {
                if (show)
                {
                    _dateHeaderCollapsed = false;
                }
                else
                {
                    DateHeaderPanel.Visibility = Visibility.Collapsed;
                }
            };

            var opacity = _dateHeaderPanel.Compositor.CreateScalarKeyFrameAnimation();
            opacity.InsertKeyFrame(0, show ? 0 : 1);
            opacity.InsertKeyFrame(1, show ? 1 : 0);

            _dateHeaderPanel.StartAnimation("Opacity", opacity);

            batch.End();
        }

        class MediaPlayerItem
        {
            public File File { get; set; }
            public Grid Container { get; set; }
            public AnimationView Presenter { get; set; }
            public MediaPlayerView MediaPlayerPresenter { get; set; }
            public bool Watermark { get; set; }
            public bool Clip { get; set; }
        }

        class LottieViewItem
        {
            public IPlayerView Player { get; set; }
        }

        private Dictionary<long, MediaPlayerItem> _old = new Dictionary<long, MediaPlayerItem>();
        private Dictionary<long, LottieViewItem> _oldStickers = new Dictionary<long, LottieViewItem>();

        public async void PlayMessage(MessageViewModel message, FrameworkElement target)
        {
            var text = message.Content as MessageText;

            // If autoplay is enabled and the message contains a video note, then we want a different behavior
            if (ViewModel.Settings.IsAutoPlayAnimationsEnabled && (message.Content is MessageVideoNote || text?.LinkPreview?.GetVideoNote() != null))
            {
                if (SettingsService.Current.Diagnostics.SoftwareDecoderEnabled) //TODO: Make audio and video playable like in other clients: together & control on top...
                ViewModel.PlaybackService.Enqueue(message.Get());
                //if (_old.TryGetValue(message.Id, out MediaPlayerItem item))
                //{
                //    if (item.Presenter == null || item.Presenter.MediaPlayer == null)
                //    {
                //        return;
                //    }

                //    // If the video player is muted, then let's play the video again with audio turned on
                //    if (item.Presenter.MediaPlayer.IsMuted)
                //    {
                //        TypedEventHandler<MediaPlayer, object> handler = null;
                //        handler = (player, args) =>
                //        {
                //            player.MediaEnded -= handler;
                //            player.IsMuted = true;
                //            player.IsLoopingEnabled = true;
                //            player.Play();
                //        };

                //        item.Presenter.MediaPlayer.MediaEnded += handler;
                //        item.Presenter.MediaPlayer.IsMuted = false;
                //        item.Presenter.MediaPlayer.IsLoopingEnabled = false;
                //        item.Presenter.MediaPlayer.PlaybackSession.Position = TimeSpan.Zero;

                //        // Mark it as viewed if needed
                //        if (message.Content is MessageVideoNote videoNote && !message.IsOutgoing && !videoNote.IsViewed)
                //        {
                //            ViewModel.ProtoService.Send(new OpenMessageContent(message.ChatId, message.Id));
                //        }
                //    }
                //    // If the video player is paused, then resume playback
                //    else if (item.Presenter.MediaPlayer.PlaybackSession.PlaybackState == MediaPlaybackState.Paused)
                //    {
                //        item.Presenter.MediaPlayer.Play();
                //    }
                //    // And last, if the video player can be pause, then pause it
                //    else if (item.Presenter.MediaPlayer.PlaybackSession.CanPause)
                //    {
                //        item.Presenter.MediaPlayer.Pause();
                //    }
                //}
                // Inline media players are stored by AnimationHash() in Play().
                // Using message.Id here made video-note taps a no-op.
                if (_old.TryGetValue(message.AnimationHash(), out MediaPlayerItem item))
                {
                    if (item.MediaPlayerPresenter?.MediaPlayer == null)
                    {
                        return;
                    }

                    // If the video player is muted, then let's play the video again with audio turned on
                    if (item.MediaPlayerPresenter.MediaPlayer.IsMuted)
                    {
                        item.MediaPlayerPresenter.MediaPlayer.IsMuted = false;
                        item.MediaPlayerPresenter.MediaPlayer.IsLoopingEnabled = false;
                        item.MediaPlayerPresenter.MediaPlayer.PlaybackSession.Position = TimeSpan.Zero;
                        PauseAllOtherVideoNotes(message.AnimationHash());

                        // Mark it as viewed if needed
                        if (message.Content is MessageVideoNote videoNote && !message.IsOutgoing && !videoNote.IsViewed)
                        {
                            ViewModel.ProtoService.Send(new OpenMessageContent(message.ChatId, message.Id));
                        }

                        if (item.Container.FindName("Progress") is RadialProgressBar progress)
                        {
                            progress.Maximum = item.MediaPlayerPresenter.MediaPlayer.PlaybackSession.NaturalDuration.TotalSeconds;
                            async void ProgressHandler(Windows.Media.Playback.MediaPlaybackSession session, object args)
                            {
                                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                                {
                                    progress.Value = session.Position.TotalSeconds;
                                });
                            }
                            item.MediaPlayerPresenter.MediaPlayer.PlaybackSession.PositionChanged -= ProgressHandler;
                            item.MediaPlayerPresenter.MediaPlayer.PlaybackSession.PositionChanged += ProgressHandler;
                        }
                        // MediaEnded
                        if (item.Container.FindName("MutedIcon") is StackPanel mutedIcon)
                        {
                            mutedIcon.Visibility = Visibility.Collapsed;
                            async void MediaEndedHandler(Windows.Media.Playback.MediaPlayer player, object args)
                            {
                                player.IsMuted = true;
                                if (player.PlaybackSession.CanPause)
                                    player.Pause();
                                await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                                {
                                    mutedIcon.Visibility = Visibility.Visible;
                                });
                                //TODO: Play next media content and scroll to that one
                            }
                            item.MediaPlayerPresenter.MediaPlayer.MediaEnded -= MediaEndedHandler;
                            item.MediaPlayerPresenter.MediaPlayer.MediaEnded += MediaEndedHandler;
                        }

                        if (item.MediaPlayerPresenter.MediaPlayer.PlaybackSession.PlaybackState == Windows.Media.Playback.MediaPlaybackState.Paused)
                            item.MediaPlayerPresenter.MediaPlayer.Play();
                    }
                    // If the video player is paused, then resume playback
                    else if (item.MediaPlayerPresenter.MediaPlayer.PlaybackSession.PlaybackState == Windows.Media.Playback.MediaPlaybackState.Paused)
                    {
                        item.MediaPlayerPresenter.MediaPlayer.IsMuted = false;
                        item.MediaPlayerPresenter.MediaPlayer.Play();
                        PauseAllOtherVideoNotes(message.AnimationHash());
                        if (item.Container.FindName("MutedIcon") is StackPanel mutedIcon)
                            mutedIcon.Visibility = Visibility.Collapsed;
                    }
                    // And last, if the video player can be pause, then pause it
                    else if (item.MediaPlayerPresenter.MediaPlayer.PlaybackSession.CanPause)
                    {
                        item.MediaPlayerPresenter.MediaPlayer.Pause();
                        // Note: UWP has no event or public player state property, so it gets hardcoded:
                        if (item.Container.FindName("MutedIcon") is StackPanel mutedIcon)
                            mutedIcon.Visibility = Visibility.Visible;
                    }
                }
            }
            else if (ViewModel.Settings.IsAutoPlayAnimationsEnabled && (message.Content is MessageAnimation || (text?.LinkPreview != null && text.LinkPreview.GetAnimation() != null) || (message.Content is MessageGame game && game.Game.Animation != null)))
            {
                if (_old.TryGetValue(message.AnimationHash(), out MediaPlayerItem item))
                {
                    GalleryViewModelBase viewModel;
                    if (message.Content is MessageAnimation)
                    {
                        viewModel = new ChatGalleryViewModel(ViewModel.ProtoService, ViewModel.Aggregator, message.ChatId, ViewModel.ThreadId, message.Get());
                    }
                    else
                    {
                        viewModel = new SingleGalleryViewModel(ViewModel.ProtoService, ViewModel.Aggregator, new GalleryMessage(ViewModel.ProtoService, message.Get()));
                    }

                    await GalleryView.GetForCurrentView().ShowAsync(viewModel, () => target);
                }
                else
                {
                    ViewVisibleMessages(false);
                }
            }
            else
            {
                if (_old.ContainsKey(message.AnimationHash()))
                {
                    Play(new MessageViewModel[0], false, false);
                }
                else
                {
                    Play(new[] { message }, true, true);
                }
            }
        }

        private void PauseAllOtherVideoNotes(long currentAnimationHash)
        {
            foreach (var item in _old)
            {
                if (item.Key == currentAnimationHash ||
                    !(item.Value.MediaPlayerPresenter?.MediaPlayer is Windows.Media.Playback.MediaPlayer player) ||
                    !(item.Value.Container.FindName("MutedIcon") is StackPanel mutedIcon)) continue;
                player.IsMuted = true;
                if (player.PlaybackSession.CanPause) player.Pause();
                mutedIcon.Visibility = Visibility.Visible;
            }
        }

        public void Play(IEnumerable<MessageViewModel> items, bool auto, bool audio)
        {
            PlayCore(items, auto, audio, false);
        }

        private void PlayAutomaticMedia(IEnumerable<MessageViewModel> items) => PlayCore(items, true, false, true);
        private void OnDesktopPowerSavingChanged(object sender, EventArgs args) => ViewVisibleMessages(false);

        // On phones with a small app quota, keep chat media static until the
        // user opens it. Mini App rendering uses a separate host.
        private static bool UseStaticChatMedia
        {
            get
            {
                var limit = Windows.System.MemoryManager.AppMemoryUsageLimit;
                return limit > 0 && limit <= 512UL * 1024 * 1024;
            }
        }

        private void PlayCore(IEnumerable<MessageViewModel> items, bool auto, bool audio, bool respectPowerSaving)
        {
            PlayStickers(items);

            var next = new Dictionary<long, MediaPlayerItem>();
            var staticMedia = respectPowerSaving && UseStaticChatMedia;

            foreach (var message in items)
            {
                if (staticMedia) continue;

                var animation = message.GetAnimation();
                if (animation == null || !animation.Local.IsDownloadingCompleted)
                {
                    continue;
                }

                if (respectPowerSaving)
                {
                    var preview = (message.Content as MessageText)?.LinkPreview;
                    var video = message.Content is MessageVideoNote || message.Content is MessageVideo
                        || preview?.GetVideoNote() != null || preview?.GetVideo() != null;
                    if (video ? !DesktopPowerSavingPolicy.AutoPlayVideos : !DesktopPowerSavingPolicy.AutoPlayAnimations) continue;
                }
                var container = Messages.ContainerFromItem(message) as ListViewItem;
                if (container == null)
                {
                    continue;
                }

                var root = container.ContentTemplateRoot as FrameworkElement;
                if (root == null)
                {
                    continue;
                }

                if (root is MessageBubble == false)
                {
                    root = root.FindName("Bubble") as FrameworkElement;
                }

                if (root == null)
                {
                    continue;
                }

                var target = message.Content as object;
                var media = root.FindName("Media") as Border;
                var panel = media.Child as Panel;

                if (target is MessageText messageText && messageText.LinkPreview != null)
                {
                    if (messageText.LinkPreview.GetAnimation() != null)
                    {
                        target = messageText.LinkPreview.GetAnimation();
                    }
                    else if (messageText.LinkPreview.GetAudio() != null)
                    {
                        target = messageText.LinkPreview.GetAudio();
                    }
                    else if (messageText.LinkPreview.GetDocument() != null)
                    {
                        target = messageText.LinkPreview.GetDocument();
                    }
                    else if (messageText.LinkPreview.GetSticker() != null)
                    {
                        target = messageText.LinkPreview.GetSticker();
                    }
                    else if (messageText.LinkPreview.GetVideo() != null)
                    {
                        target = messageText.LinkPreview.GetVideo();
                    }
                    else if (messageText.LinkPreview.GetVideoNote() != null)
                    {
                        target = messageText.LinkPreview.GetVideoNote();
                    }
                    else if (messageText.LinkPreview.GetVoiceNote() != null)
                    {
                        target = messageText.LinkPreview.GetVoiceNote();
                    }
                    else if (messageText.LinkPreview.GetPhoto() != null)
                    {
                        // Photo at last: web page preview might have both a file and a thumbnail
                        target = messageText.LinkPreview.GetPhoto();
                    }

                    media = panel?.FindName("Media") as Border;
                    panel = media?.Child as Panel;
                }
                else if (target is MessageGame)
                {
                    media = panel?.FindName("Media") as Border;
                    panel = media?.Child as Panel;
                }
                else if (target is MessageVideoNote messageVideoNote)
                {
                    target = messageVideoNote.VideoNote;
                }

                if (target is VideoNote)
                {
                    panel = panel?.FindName("Presenter") as Panel;
                }

                if (panel is Grid final)
                {
                    final.Tag = message;
                    next[message.AnimationHash()] = new MediaPlayerItem { File = animation, Container = final, Watermark = message.Content is MessageGame, Clip = target is VideoNote };
                }
            }

            foreach (var item in _old.Keys.Except(next.Keys).ToList())
            {
                var presenter = _old[item].Presenter;
                if (_old[item].MediaPlayerPresenter?.MediaPlayer != null)
                {
                    _old[item].MediaPlayerPresenter.MediaPlayer.Dispose();
                    _old[item].MediaPlayerPresenter.MediaPlayer = null;
                }

                var container = _old[item].Container;
                if (container != null && presenter != null)
                {
                    container.Children.Remove(presenter);
                }
                if (container != null && _old[item].MediaPlayerPresenter != null)
                {
                    container.Children.Remove(_old[item].MediaPlayerPresenter);
                }

                _old.Remove(item);
            }

            if (!auto)
            {
                return;
            }

            foreach (var item in next.Keys.Except(_old.Keys).ToList())
            {
                if (_old.ContainsKey(item))
                {
                    continue;
                }

                if (next.TryGetValue(item, out MediaPlayerItem data) && data.Container != null && data.Container.Children.Count < 5)
                {
                    // Video notes need the MediaPlayer composition surface to
                    // apply the circular mask. The software animation presenter
                    // renders a rectangular frame on Windows Mobile.
                    if (SettingsService.Current.Diagnostics.SoftwareDecoderEnabled && !data.Clip)
                    {
                    var presenter = new AnimationView();
                    presenter.AutoPlay = true;
                    presenter.IsLoopingEnabled = true;
                    presenter.IsHitTestVisible = false;
                    presenter.Source = UriEx.GetLocal(data.File.Local.Path);

                    //if (data.Clip && ApiInformation.IsTypePresent("Windows.UI.Composition.CompositionGeometricClip"))
                    //{
                    //    var ellipse = Window.Current.Compositor.CreateEllipseGeometry();
                    //    ellipse.Center = new Vector2(100, 100);
                    //    ellipse.Radius = new Vector2(100, 100);

                    //    var clip = ellipse.Compositor.CreateGeometricClip();
                    //    clip.ViewBox = ellipse.Compositor.CreateViewBox();
                    //    clip.ViewBox.Size = new Vector2(200, 200);
                    //    clip.ViewBox.Stretch = CompositionStretch.UniformToFill;
                    //    clip.Geometry = ellipse;

                    //    var visual = ElementCompositionPreview.GetElementVisual(presenter);
                    //    visual.Clip = clip;
                    //}

                    data.Presenter = presenter;
                    //container.Children.Insert(news[item].Watermark ? 2 : 2, presenter);
                    //container.Children.Add(presenter);

                    data.Container.Children.Add(presenter);
                    }
                    else
                    {
                        var player = new Windows.Media.Playback.MediaPlayer
                        {
                            AutoPlay = true,
                            IsMuted = !audio,
                            IsLoopingEnabled = true,
                            Source = Windows.Media.Core.MediaSource.CreateFromUri(UriEx.GetLocal(data.File.Local.Path))
                        };
                        player.CommandManager.IsEnabled = false;

                        var presenter = new MediaPlayerView
                        {
                            MediaPlayer = player,
                            Constraint = data.Clip ? data.Container.Tag : null,
                            HorizontalAlignment = data.Clip ? HorizontalAlignment.Center : HorizontalAlignment.Stretch,
                            VerticalAlignment = data.Clip ? VerticalAlignment.Center : VerticalAlignment.Stretch
                        };

                        data.MediaPlayerPresenter = presenter;
                        data.Container.Children.Add(presenter);

                        if (data.Container.FindName("MutedIcon") is StackPanel mutedIcon)
                            mutedIcon.Visibility = Visibility.Visible;
                        if (data.Container.FindName("Progress") is RadialProgressBar progress)
                            progress.Value = 0;
                    }
                }

                _old[item] = next[item];
            }
        }

        public void PlayStickers(IEnumerable<MessageViewModel> items)
        {
            var stickersAllowed = !UseStaticChatMedia && SettingsService.Current.Stickers.PlayStickers && DesktopPowerSavingPolicy.AutoPlayStickersInChats;
            var emojiAllowed = !UseStaticChatMedia && SettingsService.Current.Stickers.PlayStickers && DesktopPowerSavingPolicy.AutoPlayEmojiInChats;
            if (!stickersAllowed && !emojiAllowed)
            {
                foreach (var old in _oldStickers.Values) old.Player?.Pause();
                _oldStickers.Clear();
                return;
            }
            var next = new Dictionary<long, LottieViewItem>();
            var prev = new HashSet<long>();

            foreach (var message in items)
            {
                if (message.Content is MessageAnimatedEmoji ? !emojiAllowed : !stickersAllowed) continue;
                // Animated sticker controls already register with InlineEmojiPlayback.
                // Starting them here bypasses its visibility and decoder budget.
                // Dice retain their one-shot playback path below.
                if (message.Content is MessageSticker || message.Content is MessageAnimatedEmoji ||
                    (message.Content is MessageText text && text.LinkPreview?.GetSticker() != null))
                {
                    continue;
                }
                var animation = message.IsAnimatedStickerDownloadCompleted();
                if (animation == false)
                {
                    continue;
                }

                if (message.Content is MessageDice dice)
                {
                    if (message.GeneratedContentUnread)
                    {
                        message.GeneratedContentUnread = dice.IsInitialState();
                    }
                    else
                    {
                        // We don't want to start already played dices
                        // but we don't even want to stop them if they're already playing.
                        prev.Add(message.AnimationHash());
                        continue;
                    }
                }

                var container = Messages.ContainerFromItem(message) as ListViewItem;
                if (container == null)
                {
                    continue;
                }

                var root = container.ContentTemplateRoot as FrameworkElement;
                if (root == null)
                {
                    continue;
                }

                if (root is MessageBubble == false)
                {
                    root = root.FindName("Bubble") as FrameworkElement;
                }

                if (root == null)
                {
                    continue;
                }

                var target = message.Content as object;
                var media = root.FindName("Media") as Border;
                var panel = media?.Child as FrameworkElement;

                if (target is MessageText messageText && messageText.LinkPreview != null)
                {
                    media = panel?.FindName("Media") as Border;
                    panel = media?.Child as FrameworkElement;
                }

                var lottie = panel?.FindName("Player") as IPlayerView;
                if (lottie != null)
                {
                    lottie.Tag = message;
                    next[message.AnimationHash()] = new LottieViewItem { Player = lottie };
                }
            }

            foreach (var item in _oldStickers.Keys.Except(next.Keys.Union(prev)).ToList())
            {
                var presenter = _oldStickers[item].Player;
                if (presenter != null && presenter.IsLoopingEnabled)
                {
                    presenter.Pause();
                }

                _oldStickers.Remove(item);
            }

            foreach (var item in next.Keys.ToList())
            {
                if (_oldStickers.TryGetValue(item, out var old) && ReferenceEquals(old.Player, next[item].Player))
                {
                    // A recycled player may have paused or lost its pending play
                    // while retaining the same message hash and control instance.
                    // Do not restart completed one-shot dice animations.
                    if (old.Player is LottieView lottie && lottie.IsLoopingEnabled && !lottie.IsPlaybackRequested)
                        lottie.Play();
                    else if (old.Player is AnimationView video && video.IsLoopingEnabled && !video.IsPlaybackRequested)
                        video.Play();
                    continue;
                }

                old?.Player?.Pause();

                if (next.TryGetValue(item, out LottieViewItem data) && data.Player != null)
                {
                    data.Player.Play();
                }

                _oldStickers[item] = next[item];
            }
        }













        private Dictionary<string, DataTemplate> _typeToTemplateMapping = new Dictionary<string, DataTemplate>();
        private Dictionary<string, HashSet<SelectorItem>> _typeToItemHashSetMapping = new Dictionary<string, HashSet<SelectorItem>>();

        private void OnChoosingItemContainer(ListViewBase sender, ChoosingItemContainerEventArgs args)
        {
            var typeName = SelectTemplateCore(args.Item);
            var relevantHashSet = _typeToItemHashSetMapping[typeName];

            // args.ItemContainer is used to indicate whether the ListView is proposing an
            // ItemContainer (ListViewItem) to use. If args.Itemcontainer != null, then there was a
            // recycled ItemContainer available to be reused.
            if (args.ItemContainer != null)
            {
                if (args.ItemContainer.Tag.Equals(typeName))
                {
                    // Suggestion matches what we want, so remove it from the recycle queue
                    relevantHashSet.Remove(args.ItemContainer);
                }
                else
                {
                    // The ItemContainer's datatemplate does not match the needed
                    // datatemplate.
                    // Don't remove it from the recycle queue, since XAML will resuggest it later
                    args.ItemContainer = null;
                }
            }

            // If there was no suggested container or XAML's suggestion was a miss, pick one up from the recycle queue
            // or create a new one
            if (args.ItemContainer == null)
            {
                // See if we can fetch from the correct list.
                if (relevantHashSet.Count > 0)
                {
                    // Unfortunately have to resort to LINQ here. There's no efficient way of getting an arbitrary
                    // item from a hashset without knowing the item. Queue isn't usable for this scenario
                    // because you can't remove a specific element (which is needed in the block above).
                    args.ItemContainer = relevantHashSet.First();
                    relevantHashSet.Remove(args.ItemContainer);
                }
                else
                {
                    // There aren't any (recycled) ItemContainers available. So a new one
                    // needs to be created.
                    var item = CreateSelectorItem(typeName);
                    item.Style = Messages.ItemContainerStyleSelector.SelectStyle(args.Item, item);
                    args.ItemContainer = item;
                }
            }

            // Indicate to XAML that we picked a container for it
            args.IsContainerPrepared = true;
        }

#if DEBUG || AMUGRAM_DIAGNOSTICS
        private long _diagnosticContainerNavigation;
        private long _diagnosticContainerTicks;
        private long _diagnosticContainerMaxTicks;
        private long _diagnosticBubbleTicks;
        private long _diagnosticBubbleMaxTicks;
        private int _diagnosticContainerCount;
        private int _diagnosticBubbleCount;

        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
        {
            var navigation = ViewModel?.DiagnosticNavigationStarted ?? 0;
            if (navigation == 0 || args.InRecycleQueue)
            {
                OnContainerContentChangingCore(sender, args);
                return;
            }

            if (_diagnosticContainerNavigation != navigation)
            {
                _diagnosticContainerNavigation = navigation;
                _diagnosticContainerTicks = _diagnosticContainerMaxTicks = 0;
                _diagnosticBubbleTicks = _diagnosticBubbleMaxTicks = 0;
                _diagnosticContainerCount = _diagnosticBubbleCount = 0;
            }

            var started = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
                OnContainerContentChangingCore(sender, args);
            }
            finally
            {
                var elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - started;
                _diagnosticContainerCount++;
                _diagnosticContainerTicks += elapsed;
                _diagnosticContainerMaxTicks = Math.Max(_diagnosticContainerMaxTicks, elapsed);
            }
        }

        private string DiagnosticContainerSummary(long navigation)
        {
            if (_diagnosticContainerNavigation != navigation) return " containers=0";
            var frequency = System.Diagnostics.Stopwatch.Frequency;
            return " containers=" + _diagnosticContainerCount
                + " containerMs=" + (_diagnosticContainerTicks * 1000L / frequency)
                + " containerMaxMs=" + (_diagnosticContainerMaxTicks * 1000L / frequency)
                + " bubbles=" + _diagnosticBubbleCount
                + " bubbleMs=" + (_diagnosticBubbleTicks * 1000L / frequency)
                + " bubbleMaxMs=" + (_diagnosticBubbleMaxTicks * 1000L / frequency);
        }

        private void OnContainerContentChangingCore(ListViewBase sender, ContainerContentChangingEventArgs args)
#else
        private void OnContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args)
#endif
        {
            if (args.InRecycleQueue == true)
            {
                var test = args.ItemContainer.ContentTemplateRoot as FrameworkElement;
                if (test is Grid grudd)
                {
                    // ChatFriendMessageTemplate is heavily recycled. A Saved Messages
                    // item without ForwardInfo used to inherit the avatar/action from
                    // the chat item that occupied this container before it.
                    var recycledPhoto = grudd.FindName("Photo") as ProfilePicture;
                    if (recycledPhoto != null)
                    {
                        recycledPhoto.Source = null;
                        recycledPhoto.Tag = null;
                        recycledPhoto.Visibility = Visibility.Collapsed;
                    }

                    var recycledAction = grudd.FindName("Action") as Border;
                    if (recycledAction != null)
                    {
                        recycledAction.Visibility = Visibility.Collapsed;

                        if (recycledAction.Child is GlyphButton recycledButton)
                        {
                            recycledButton.Tag = null;
                        }
                    }

                    test = grudd.FindName("Bubble") as FrameworkElement;
                }

                if (test is MessageBubble bubbu)
                {
                    bubbu.UpdateMessage(null);
                }

                // XAML has indicated that the item is no longer being shown, so add it to the recycle queue
                var tag = args.ItemContainer.Tag as string;
                var added = _typeToItemHashSetMapping[tag].Add(args.ItemContainer);

                return;
            }

            var message = args.Item as MessageViewModel;

            var content = args.ItemContainer.ContentTemplateRoot as FrameworkElement;
            if (content == null)
            {
                return;
            }

            content.Tag = message;

            if (args.ItemContainer is ChatListViewItem selector)
            {
                selector.PrepareForItemOverride(message);
            }

            if (content is Grid grid)
            {
                var photo = grid.FindName("Photo") as ProfilePicture;
                if (photo != null)
                {
                    // Reset first. Some Saved Messages have no forwarding origin
                    // (plain notes to self), so none of the branches below assign a
                    // new Source. Without this reset a recycled avatar stays visible.
                    photo.Source = null;
                    photo.Visibility = Visibility.Collapsed;
                    photo.Tag = message;

                    // Grouped messages without a visible avatar need no image lookup.
                    if (message.IsLast)
                    {
                        if (message.IsSaved())
                        {
                            if (message.ForwardInfo?.Origin is MessageOriginUser fromUser)
                            {
                                var user = message.ProtoService.GetUser(fromUser.SenderUserId);
                                if (user != null)
                                {
                                    photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 30);
                                }
                            }
                            else if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
                            {
                                var chat = message.ProtoService.GetChat(fromChat.SenderChatId);
                                if (chat != null)
                                {
                                    photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 30);
                                }
                            }
                            else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
                            {
                                var chat = message.ProtoService.GetChat(fromChannel.ChatId);
                                if (chat != null)
                                {
                                    photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 30);
                                }
                            }
                            else if (message.ForwardInfo?.Origin is MessageOriginHiddenUser fromHiddenUser)
                            {
                                photo.Source = PlaceholderHelper.GetNameForUser(fromHiddenUser.SenderName, 30);
                            }
                        }
                        else if (message.ProtoService.TryGetUser(message.SenderId, out User senderUser))
                        {
                            photo.Source = PlaceholderHelper.GetUser(ViewModel.ProtoService, senderUser, 30);
                        }
                        else if (message.ProtoService.TryGetChat(message.SenderId, out Chat senderChat))
                        {
                            photo.Source = PlaceholderHelper.GetChat(ViewModel.ProtoService, senderChat, 30);
                        }

                    }
                    photo.Visibility = message.IsLast && photo.Source != null
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                }

                var action = grid.FindName("Action") as Border;
                if (action != null)
                {
                    var button = action.Child as GlyphButton;
                    button.Tag = message;

                    if (message.IsSaved())
                    {
                        if (message.ForwardInfo == null ||
                            message.ImportInfo != null ||
                            message.ForwardInfo?.Origin is MessageOriginHiddenUser)
                        {
                            action.Visibility = Visibility.Collapsed;
                        }
                        else
                        {
                            button.Glyph = "\uE72A";
                            action.Visibility = Visibility.Visible;

                            Automation.SetToolTip(button, Strings.Resources.AccDescrOpenChat);
                        }
                    }
                    else if (message.IsShareable())
                    {
                        button.Glyph = "\uE72D";
                        action.Visibility = Visibility.Visible;

                        Automation.SetToolTip(button, Strings.Resources.ShareFile);
                    }
                    else
                    {
                        action.Visibility = Visibility.Collapsed;
                    }
                }

                content = grid.FindName("Bubble") as FrameworkElement;
            }
            else if (content is StackPanel panel && !(content is MessageBubble))
            {
                content = panel.FindName("Service") as FrameworkElement;

                if (message.Content is MessageChatChangePhoto chatChangePhoto)
                {
                    var photo = panel.FindName("Photo") as Image;
                    if (photo != null)
                    {
                        var file = chatChangePhoto.Photo.GetSmall();
                        if (file != null)
                        {
                            if (file.Photo.Local.IsDownloadingCompleted)
                            {
                                photo.Source = new BitmapImage(new Uri("file:///" + file.Photo.Local.Path)) { DecodePixelWidth = 120, DecodePixelHeight = 120, DecodePixelType = DecodePixelType.Logical };
                            }
                            else if (file.Photo.Local.CanBeDownloaded && !file.Photo.Local.IsDownloadingActive)
                            {
                                photo.Source = null;
                                ViewModel.ProtoService.DownloadFile(file.Photo.Id, 1);
                            }
                        }
                    }
                }
            }

            if (content is MessageBubble bubble)
            {
                bubble.UpdateQuery(ViewModel.Search?.Query);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                var bubbleStarted = System.Diagnostics.Stopwatch.GetTimestamp();
                try
                {
                    bubble.UpdateMessage(args.Item as MessageViewModel);
                }
                finally
                {
                    var elapsed = System.Diagnostics.Stopwatch.GetTimestamp() - bubbleStarted;
                    _diagnosticBubbleCount++;
                    _diagnosticBubbleTicks += elapsed;
                    _diagnosticBubbleMaxTicks = Math.Max(_diagnosticBubbleMaxTicks, elapsed);
                }
#else
                bubble.UpdateMessage(args.Item as MessageViewModel);
#endif
                args.Handled = true;
            }
            else if (content is MessageService service)
            {
                if (args.Item is MessageViewModel viewModel && (viewModel.Content is MessageChatUpgradeFrom || viewModel.Content is MessageChatUpgradeTo))
                {
                    service.Visibility = Visibility.Collapsed;
                }
                else
                {
                    service.Visibility = Visibility.Visible;
                }

                service.UpdateMessage(args.Item as MessageViewModel);
                args.Handled = true;
            }
        }

        private TypedEventHandler<UIElement, ContextRequestedEventArgs> _contextRequestedHandler;

        private SelectorItem CreateSelectorItem(string typeName)
        {
            SelectorItem item = new ChatListViewItem(Messages);
            if (!_typeToTemplateMapping.TryGetValue(typeName, out var template))
            {
                template = Resources[typeName] as DataTemplate;
                _typeToTemplateMapping.Add(typeName, template);
            }
            item.ContentTemplate = template;
            item.Tag = typeName;

            // For some reason the event is available since Anniversary Update,
            // but the property has been added in April Update.
            if (ApiInfo.CanAddContextRequestedEvent)
            {
                item.AddHandler(ContextRequestedEvent, _contextRequestedHandler = _contextRequestedHandler ?? new TypedEventHandler<UIElement, ContextRequestedEventArgs>(Message_ContextRequested), true);
            }
            else
            {
                item.ContextRequested += _contextRequestedHandler = _contextRequestedHandler ?? new TypedEventHandler<UIElement, ContextRequestedEventArgs>(Message_ContextRequested);
            }

            return item;
        }

        private string SelectTemplateCore(object item)
        {
            var message = item as MessageViewModel;
            if (message == null)
            {
                return "EmptyMessageTemplate";
            }

            if (message.IsService())
            {
                if (message.Content is MessageChatChangePhoto)
                {
                    return "ServiceMessagePhotoTemplate";
                }
                else if (message.Content is MessageHeaderUnread)
                {
                    return "ServiceMessageUnreadTemplate";
                }

                return "ServiceMessageTemplate";
            }

            // Current-message direction is independent from forwarding origin.
            // This mirrors TDLib/official-client semantics: ForwardInfo only tells
            // us where the content came from; IsOutgoing decides the bubble side.
            if (message.IsOutgoing && !message.IsChannelPost && !message.IsSaved())
            {
                return "UserMessageTemplate";
            }
            else if (message.IsChannelPost)
            {
                return "FriendMessageTemplate";
            }
            else if (message.IsSaved())
            {
                return "ChatFriendMessageTemplate";
            }

            var chat = message.GetChat();
            if (chat != null && chat.Type is ChatTypeSupergroup || chat.Type is ChatTypeBasicGroup)
            {
                return "ChatFriendMessageTemplate";
            }

            return "FriendMessageTemplate";
        }
    }

    public interface IGifPlayback
    {
        void Play(MessageViewModel message);
        void Play(IEnumerable<MessageViewModel> items, bool auto);
    }

    public interface IPlayerView
    {
        void Play();
        void Pause();

        bool IsLoopingEnabled { get; }

        object Tag { get; set; }
    }
}
