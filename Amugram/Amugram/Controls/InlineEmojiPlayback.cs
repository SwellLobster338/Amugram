using System;
using System.Collections.Generic;
using System.Threading;
using Amugram.Common;
using Amugram.Services;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    // One visibility poll for loaded custom emoji, never a decoder per hidden row.
    internal static class InlineEmojiPlayback
    {
        private sealed class Entry
        {
            internal FrameworkElement View;
            internal Action Play, Pause;
            internal Func<bool> ReleaseDecoder;
            internal Func<bool> CanPlay;
            internal bool Playing;
            internal bool StickerPlayback;
            internal bool DecoderReleased;
            internal DateTime? OutsideViewportSince;
            internal List<ScrollViewer> ScrollViewers;
            internal FrameworkElement LayoutOwner;
            internal bool ChatListOnly;
#if DEBUG || AMUGRAM_DIAGNOSTICS
            internal bool PlaybackTraceInitialized;
            internal bool LastTraceChatListActive;
            internal bool LastTracePlaying;
#endif
        }
        private sealed class LayoutWatch
        {
            internal int References;
            internal EventHandler<object> Handler;
        }
        private sealed class ScrollWatch
        {
            internal int References;
            internal EventHandler<ScrollViewerViewChangedEventArgs> Handler;
        }
        // Recycled rows often share a parent. Subscribe once per parent.
        private static readonly Dictionary<FrameworkElement, LayoutWatch> LayoutWatches = new Dictionary<FrameworkElement, LayoutWatch>();
        private static readonly Dictionary<ScrollViewer, ScrollWatch> ScrollWatches = new Dictionary<ScrollViewer, ScrollWatch>();
        private static readonly List<Entry> Entries = new List<Entry>();
        // Entries and visibility callbacks belong to the XAML UI thread. Keep an
        // immutable snapshot so callbacks may change registrations during a scan.
        private static Entry[] _snapshot;
        private static int _entryCount;
        private static int _playingCount;
        private static int _playingStickerCount;
        private const int MaxConcurrentStickerPlayers = 2;
        private static readonly TimeSpan DecoderReleaseDelay = TimeSpan.FromSeconds(3);
        private static int _chatListActive = 1;
        private static int _miniAppSuspensions;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private static int _visibilityScanCount;
        private static int _layoutUpdateCount;
        private const int UpdateDurationSampleWindow = 20;
        private static int _updateDurationSamples;
        private static long _updateDurationTotalTicks;
        private static long _updateDurationMaxTicks;
        private static int _updateDurationOver16Ms;
        private static int _updateDurationOver50Ms;
#endif
        private sealed class MiniAppSuspension : IDisposable
        {
            private bool _disposed;
            public void Dispose()
            {
                if (_disposed) return;
                _disposed = true;
                _miniAppSuspensions--;
                Update();
            }
        }

        // XAML UI thread only. Keep chat-list visibility independent of this
        // temporary suspension so the current navigation state survives it.
        internal static IDisposable SuspendForMiniApp()
        {
            _miniAppSuspensions++;
            Update();
            return new MiniAppSuspension();
        }
        internal static int EntryCount => Volatile.Read(ref _entryCount);
        internal static int PlayingCount => Volatile.Read(ref _playingCount);
        internal static int StickerPlayingCount => Volatile.Read(ref _playingStickerCount);
#if DEBUG || AMUGRAM_DIAGNOSTICS
        internal static int VisibilityScanCount => Volatile.Read(ref _visibilityScanCount);
        internal static int LayoutUpdateCount => Volatile.Read(ref _layoutUpdateCount);
#endif
        internal static bool ChatListActive => Volatile.Read(ref _chatListActive) != 0;
        internal static void Refresh()
        {
            if (Entries.Count != 0) ScheduleUpdate();
        }
        private static DispatcherTimer _timer;
        private static DispatcherTimer _updateTimer;
        private static DispatcherTimer _releaseTimer;
        private static Window _window;
        internal static void Attach(FrameworkElement view, Action play, Action pause, bool chatListOnly = false,
            bool stickerPlayback = false, Func<bool> canPlay = null, Func<bool> releaseDecoder = null)
        {
            var entry = new Entry
            {
                View = view,
                Play = play,
                Pause = pause,
                ChatListOnly = chatListOnly,
                StickerPlayback = stickerPlayback,
                CanPlay = canPlay,
                ReleaseDecoder = releaseDecoder
            };
            view.Loaded += (s, e) =>
            {
                if (!Entries.Contains(entry))
                {
                    Entries.Add(entry);
                    _snapshot = null;
                    Interlocked.Increment(ref _entryCount);
                }
                AttachVisibilityEvents(entry);
                if (_timer == null)
                {
                    _window = Window.Current;
                    _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
                    _timer.Tick += (sender, args) => Update();
                    DesktopPowerSavingPolicy.Changed += (sender, args) => Update();
                    _window.VisibilityChanged += (sender, args) =>
                    {
                        Update();
                    };
                }
                Update();
            };
            view.Unloaded += (s, e) =>
            {
                DetachVisibilityEvents(entry);
                entry.Pause();
                if (entry.Playing)
                {
                    entry.Playing = false;
                    Interlocked.Decrement(ref _playingCount);
                    if (entry.StickerPlayback) Interlocked.Decrement(ref _playingStickerCount);
                }
                if (Entries.Remove(entry))
                {
                    _snapshot = null;
                    Interlocked.Decrement(ref _entryCount);
                }
                if (Entries.Count == 0)
                {
                    _timer?.Stop();
                    _updateTimer?.Stop();
                    _releaseTimer?.Stop();
                }
            };
        }
        internal static bool IntersectsViewport(Rect bounds, double width, double height) =>
            bounds.Width > 0 && bounds.Height > 0 && width > 0 && height > 0
            && bounds.X < width && bounds.Y < height && bounds.X + bounds.Width > 0 && bounds.Y + bounds.Height > 0;

        internal static void SetChatListActive(bool active)
        {
            var value = active ? 1 : 0;
            if (Interlocked.Exchange(ref _chatListActive, value) == value || Entries.Count == 0)
            {
                return;
            }

            ScheduleUpdate();
        }

        private static void AttachVisibilityEvents(Entry entry)
        {
            DetachVisibilityEvents(entry);

            for (DependencyObject parent = VisualTreeHelper.GetParent(entry.View); parent != null; parent = VisualTreeHelper.GetParent(parent))
            {
                if (entry.LayoutOwner == null)
                {
                    entry.LayoutOwner = parent as FrameworkElement;
                    if (entry.LayoutOwner != null)
                    {
                        if (!LayoutWatches.TryGetValue(entry.LayoutOwner, out var watch))
                        {
                            watch = new LayoutWatch { Handler = OnLayoutUpdated };
                            LayoutWatches.Add(entry.LayoutOwner, watch);
                            entry.LayoutOwner.LayoutUpdated += watch.Handler;
                        }
                        watch.References++;
                    }
                }

                var scrollViewer = parent as ScrollViewer;
                if (scrollViewer != null)
                {
                    if (entry.ScrollViewers == null) entry.ScrollViewers = new List<ScrollViewer>();
                    entry.ScrollViewers.Add(scrollViewer);
                    if (!ScrollWatches.TryGetValue(scrollViewer, out var watch))
                    {
                        watch = new ScrollWatch { Handler = OnScrollViewChanged };
                        ScrollWatches.Add(scrollViewer, watch);
                        scrollViewer.ViewChanged += watch.Handler;
                    }
                    watch.References++;
                }
            }
        }

        private static void OnScrollViewChanged(object sender, ScrollViewerViewChangedEventArgs args)
        {
            // A single subscription per scroller avoids a callback for every
            // loaded emoji on each intermediate scroll event. The active timer
            // handles playback during a gesture; completion checks re-entry.
            if (!args.IsIntermediate) ScheduleUpdate();
        }

        private static void DetachVisibilityEvents(Entry entry)
        {
            if (entry.ScrollViewers != null)
            {
                foreach (var scrollViewer in entry.ScrollViewers)
                {
                    if (ScrollWatches.TryGetValue(scrollViewer, out var scrollWatch) && --scrollWatch.References == 0)
                    {
                        scrollViewer.ViewChanged -= scrollWatch.Handler;
                        ScrollWatches.Remove(scrollViewer);
                    }
                }
            }
            if (entry.LayoutOwner != null && LayoutWatches.TryGetValue(entry.LayoutOwner, out var watch))
            {
                if (--watch.References == 0)
                {
                    entry.LayoutOwner.LayoutUpdated -= watch.Handler;
                    LayoutWatches.Remove(entry.LayoutOwner);
                }
            }

            entry.ScrollViewers = null;
            entry.LayoutOwner = null;
        }

        private static void OnLayoutUpdated(object sender, object args)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            _layoutUpdateCount++;
#endif
            // While anything is playing the 500-ms visibility timer already
            // observes layout changes. LayoutUpdated is raised for the whole
            // XAML tree, including unrelated animations, so do not queue an
            // additional full-tree scan for each layout pass.
            if (_timer?.IsEnabled == true || _miniAppSuspensions != 0 ||
                _window == null || !_window.Visible || !DesktopPowerSavingPolicy.AutoPlayEmojiInChats)
            {
                return;
            }

            ScheduleUpdate();
        }

        private static void ScheduleUpdate()
        {
            if (_updateTimer == null)
            {
                _updateTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
                _updateTimer.Tick += (sender, args) =>
                {
                    _updateTimer.Stop();
                    Update();
                };
            }

            // LayoutUpdated can fire once per recycled row in one UI pass.
            // Keep the first pending scan instead of repeatedly restarting
            // the same 100-ms timer for every row notification.
            if (!_updateTimer.IsEnabled)
            {
                _updateTimer.Start();
            }
        }

        private static void ScheduleDecoderReleaseCheck()
        {
            if (_releaseTimer == null)
            {
                _releaseTimer = new DispatcherTimer { Interval = DecoderReleaseDelay };
                _releaseTimer.Tick += (sender, args) =>
                {
                    _releaseTimer.Stop();
                    Update();
                };
            }

            if (!_releaseTimer.IsEnabled) _releaseTimer.Start();
        }

        private static void Update()
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var updateStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            try
            {
#endif
#if DEBUG || AMUGRAM_DIAGNOSTICS
            _visibilityScanCount++;
#endif
            var snapshot = _snapshot ?? (_snapshot = Entries.ToArray());
            Dictionary<ScrollViewer, Rect> scrollViewports = null;
            var visibleStickerCount = 0;
            var hasPendingDecoderRelease = false;
            foreach (var entry in snapshot)
            {
                bool visible = false;
                bool inViewport = false;
                try
                {
                    var playbackAllowed = entry.CanPlay == null
                        ? DesktopPowerSavingPolicy.AutoPlayEmojiInChats
                        : entry.CanPlay();
                    var chatListActive = ChatListActive;
                    inViewport = _window != null && _window.Visible;
                    for (DependencyObject parent = entry.View; inViewport && parent != null; parent = VisualTreeHelper.GetParent(parent))
                        if (parent is UIElement element && (element.Visibility != Visibility.Visible || element.Opacity <= 0)) inViewport = false;
                    if (inViewport)
                    {
                        var bounds = entry.View.TransformToVisual(_window.Content).TransformBounds(new Rect(0, 0, entry.View.ActualWidth, entry.View.ActualHeight));
                        inViewport = TryIntersect(bounds, new Rect(0, 0, _window.Bounds.Width, _window.Bounds.Height), out var clipped);
                        // Window bounds alone include rows hidden behind the chat
                        // header or composer. Clip against every enclosing scroll
                        // viewport, including nested scrollers. Cache each root-
                        // space viewport once for the whole visibility scan.
                        for (DependencyObject parent = VisualTreeHelper.GetParent(entry.View);
                            inViewport && parent != null; parent = VisualTreeHelper.GetParent(parent))
                        {
                            if (!(parent is ScrollViewer scroll)) continue;
                            if (scrollViewports == null) scrollViewports = new Dictionary<ScrollViewer, Rect>();
                            if (!scrollViewports.TryGetValue(scroll, out var viewport))
                            {
                                var width = Math.Min(scroll.ActualWidth, scroll.ViewportWidth);
                                var height = Math.Min(scroll.ActualHeight, scroll.ViewportHeight);
                                if (!(width > 0 && height > 0)) { inViewport = false; break; }
                                viewport = scroll.TransformToVisual(_window.Content).TransformBounds(new Rect(0, 0, width, height));
                                scrollViewports.Add(scroll, viewport);
                            }
                            inViewport = TryIntersect(clipped, viewport, out clipped);
                        }
                    }
                    visible = inViewport && _miniAppSuspensions == 0 && playbackAllowed
                        && (!entry.ChatListOnly || chatListActive);
                    // Bound expensive TGS/WebM decoders on ARM phones. Entries
                    // outside the cap keep their thumbnail and are reconsidered
                    // on the next coalesced visibility scan.
                    var limitedByStickerCap = false;
                    if (visible && entry.StickerPlayback)
                    {
                        if (visibleStickerCount >= MaxConcurrentStickerPlayers)
                        {
                            visible = false;
                            limitedByStickerCap = true;
                        }
                        else visibleStickerCount++;
                    }
                    if (entry.Playing != visible && visible)
                    {
                        entry.Play();
                        entry.DecoderReleased = false;
                        entry.Playing = true;
                        Interlocked.Increment(ref _playingCount);
                        if (entry.StickerPlayback) Interlocked.Increment(ref _playingStickerCount);
                    }
                    else if (entry.Playing != visible)
                    {
                        entry.Pause();
                        entry.Playing = false;
                        Interlocked.Decrement(ref _playingCount);
                        if (entry.StickerPlayback) Interlocked.Decrement(ref _playingStickerCount);
                    }

                    // WebM decoders retain sizable native surfaces after Pause.
                    // Release them after a stable period when playback cannot be
                    // used, including while a Mini App covers the chat and when
                    // the sticker-player cap excludes this entry. Restore the
                    // cached URI through the normal Play path when it is needed.
                    var releaseRequested = ShouldReleaseDecoder(inViewport, playbackAllowed,
                        entry.ChatListOnly, chatListActive, _miniAppSuspensions != 0, limitedByStickerCap);
                    if (entry.ReleaseDecoder != null && releaseRequested && !entry.DecoderReleased)
                    {
                        if (entry.OutsideViewportSince == null)
                            entry.OutsideViewportSince = DateTime.UtcNow;
                        if (!entry.Playing && DateTime.UtcNow - entry.OutsideViewportSince.Value >= DecoderReleaseDelay)
                        {
                            if (entry.ReleaseDecoder())
                            {
                                entry.DecoderReleased = true;
                                entry.OutsideViewportSince = null;
                            }
                            else
                            {
                                hasPendingDecoderRelease = true;
                            }
                        }
                        else
                        {
                            hasPendingDecoderRelease = true;
                        }
                    }
                    else if (!releaseRequested)
                    {
                        entry.OutsideViewportSince = null;
                    }

#if DEBUG || AMUGRAM_DIAGNOSTICS
                    // A visible animated row can be scanned twice per second for
                    // hours. Record transitions only, so diagnostic builds don't
                    // format and enqueue identical messages on every idle tick.
                    if (entry.ChatListOnly && (!entry.PlaybackTraceInitialized ||
                        entry.LastTraceChatListActive != chatListActive || entry.LastTracePlaying != visible))
                    {
                        entry.PlaybackTraceInitialized = true;
                        entry.LastTraceChatListActive = chatListActive;
                        entry.LastTracePlaying = visible;
                        MediaTrace.Write("emoji.chatList.playback",
                            "active=" + chatListActive + ":playing=" + visible
                            + ":entries=" + EntryCount + ":playingCount=" + PlayingCount);
                    }
#endif
                }
                catch (Exception error)
                {
                    entry.Pause();
                    if (entry.Playing)
                    {
                        entry.Playing = false;
                        Interlocked.Decrement(ref _playingCount);
                        if (entry.StickerPlayback) Interlocked.Decrement(ref _playingStickerCount);
                    }
                    MediaTrace.Write("emoji.visibility", error.GetType().Name);
                }
            }

            if (hasPendingDecoderRelease) ScheduleDecoderReleaseCheck();
            else _releaseTimer?.Stop();

            if (_timer == null) return;
            var needsVisibilityTimer = _window != null && _window.Visible && Entries.Exists(entry => entry.Playing);
            if (needsVisibilityTimer && !_timer.IsEnabled) _timer.Start();
            else if (!needsVisibilityTimer && _timer.IsEnabled) _timer.Stop();
#if DEBUG || AMUGRAM_DIAGNOSTICS
            }
            finally
            {
                RecordUpdateDuration(System.Diagnostics.Stopwatch.GetTimestamp() - updateStarted);
            }
#endif
        }

#if DEBUG || AMUGRAM_DIAGNOSTICS
        private static void RecordUpdateDuration(long elapsedTicks)
        {
            _updateDurationSamples++;
            _updateDurationTotalTicks += elapsedTicks;
            if (elapsedTicks > _updateDurationMaxTicks) _updateDurationMaxTicks = elapsedTicks;
            if (elapsedTicks > System.Diagnostics.Stopwatch.Frequency * 16 / 1000) _updateDurationOver16Ms++;
            if (elapsedTicks > System.Diagnostics.Stopwatch.Frequency * 50 / 1000) _updateDurationOver50Ms++;

            if (_updateDurationSamples < UpdateDurationSampleWindow) return;

            MediaTrace.Write("emoji.update.duration",
                "scans=" + _updateDurationSamples
                + ":totalMs=" + (_updateDurationTotalTicks * 1000 / System.Diagnostics.Stopwatch.Frequency)
                + ":maxMs=" + (_updateDurationMaxTicks * 1000 / System.Diagnostics.Stopwatch.Frequency)
                + ":over16ms=" + _updateDurationOver16Ms
                + ":over50ms=" + _updateDurationOver50Ms
                + ":entries=" + EntryCount
                + ":playing=" + PlayingCount);

            _updateDurationSamples = 0;
            _updateDurationTotalTicks = 0;
            _updateDurationMaxTicks = 0;
            _updateDurationOver16Ms = 0;
            _updateDurationOver50Ms = 0;
        }
#endif

        internal static bool ShouldReleaseDecoder(bool inViewport, bool playbackAllowed, bool chatListOnly,
            bool chatListActive, bool miniAppSuspended, bool limitedByStickerCap)
        {
            return !inViewport || !playbackAllowed || miniAppSuspended ||
                (chatListOnly && !chatListActive) || limitedByStickerCap;
        }

        internal static bool TryIntersect(Rect first, Rect second, out Rect intersection)
        {
            var left = Math.Max(first.X, second.X);
            var top = Math.Max(first.Y, second.Y);
            var right = Math.Min(first.X + first.Width, second.X + second.Width);
            var bottom = Math.Min(first.Y + first.Height, second.Y + second.Height);
            if (!(right > left && bottom > top))
            {
                intersection = default(Rect);
                return false;
            }
            intersection = new Rect(left, top, right - left, bottom - top);
            return true;
        }
    }
}
