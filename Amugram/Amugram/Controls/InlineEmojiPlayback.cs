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
            internal bool Playing;
            internal ScrollViewer ScrollViewer;
            internal EventHandler<ScrollViewerViewChangedEventArgs> ViewChanged;
            internal FrameworkElement LayoutOwner;
            internal EventHandler<object> LayoutUpdated;
            internal bool ChatListOnly;
        }
        private static readonly List<Entry> Entries = new List<Entry>();
        private static int _entryCount;
        private static int _playingCount;
        private static int _chatListActive = 1;
        internal static int EntryCount => Volatile.Read(ref _entryCount);
        internal static int PlayingCount => Volatile.Read(ref _playingCount);
        internal static bool ChatListActive => Volatile.Read(ref _chatListActive) != 0;
        private static DispatcherTimer _timer;
        private static DispatcherTimer _updateTimer;
        private static Window _window;
        internal static void Attach(FrameworkElement view, Action play, Action pause, bool chatListOnly = false)
        {
            var entry = new Entry { View = view, Play = play, Pause = pause, ChatListOnly = chatListOnly };
            view.Loaded += (s, e) =>
            {
                if (!Entries.Contains(entry))
                {
                    Entries.Add(entry);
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
                }
                if (Entries.Remove(entry)) Interlocked.Decrement(ref _entryCount);
                if (Entries.Count == 0)
                {
                    _timer?.Stop();
                    _updateTimer?.Stop();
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
                        entry.LayoutUpdated = (sender, args) => ScheduleUpdate();
                        entry.LayoutOwner.LayoutUpdated += entry.LayoutUpdated;
                    }
                }

                var scrollViewer = parent as ScrollViewer;
                if (scrollViewer != null)
                {
                    entry.ScrollViewer = scrollViewer;
                    entry.ViewChanged = (sender, args) =>
                    {
                        // Keep the 500-ms poll while playback is active. At the
                        // end of a gesture, do one coalesced scan for re-entry.
                        if (!args.IsIntermediate) ScheduleUpdate();
                    };
                    scrollViewer.ViewChanged += entry.ViewChanged;
                    return;
                }
            }
        }

        private static void DetachVisibilityEvents(Entry entry)
        {
            if (entry.ScrollViewer != null && entry.ViewChanged != null)
            {
                entry.ScrollViewer.ViewChanged -= entry.ViewChanged;
            }
            if (entry.LayoutOwner != null && entry.LayoutUpdated != null)
            {
                entry.LayoutOwner.LayoutUpdated -= entry.LayoutUpdated;
            }

            entry.ScrollViewer = null;
            entry.ViewChanged = null;
            entry.LayoutOwner = null;
            entry.LayoutUpdated = null;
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

        private static void Update()
        {
            foreach (var entry in Entries.ToArray())
            {
                bool visible = false;
                try
                {
                    visible = _window.Visible && DesktopPowerSavingPolicy.AutoPlayEmojiInChats
                        && (!entry.ChatListOnly || ChatListActive);
                    for (DependencyObject parent = entry.View; visible && parent != null; parent = VisualTreeHelper.GetParent(parent))
                        if (parent is UIElement element && (element.Visibility != Visibility.Visible || element.Opacity <= 0)) visible = false;
                    if (visible)
                    {
                        var bounds = entry.View.TransformToVisual(_window.Content).TransformBounds(new Rect(0, 0, entry.View.ActualWidth, entry.View.ActualHeight));
                        visible = IntersectsViewport(bounds, _window.Bounds.Width, _window.Bounds.Height);
                    }
                    if (entry.Playing == visible) continue;
                    if (visible)
                    {
                        entry.Play();
                        entry.Playing = true;
                        Interlocked.Increment(ref _playingCount);
                    }
                    else
                    {
                        entry.Pause();
                        entry.Playing = false;
                        Interlocked.Decrement(ref _playingCount);
                    }

                    if (entry.ChatListOnly)
                    {
                        MediaTrace.Write("emoji.chatList.playback",
                            "active=" + ChatListActive + ":playing=" + visible
                            + ":entries=" + EntryCount + ":playingCount=" + PlayingCount);
                    }
                }
                catch (Exception error)
                {
                    entry.Pause();
                    if (entry.Playing)
                    {
                        entry.Playing = false;
                        Interlocked.Decrement(ref _playingCount);
                    }
                    MediaTrace.Write("emoji.visibility", error.GetType().Name);
                }
            }

            if (_timer == null) return;
            if (_window != null && _window.Visible && Entries.Exists(entry => entry.Playing)) _timer.Start();
            else _timer.Stop();
        }
    }
}
