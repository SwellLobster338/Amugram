using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.ViewModels.Drawers;
using Amugram.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Amugram.Common;

namespace Amugram.Common
{
    public class AnimatedListHandler<T>
    {
        private readonly ListViewBase _listView;
        private readonly DispatcherTimer _throttler;
        private Window _window;

        public AnimatedListHandler(ListViewBase listView)
        {
            _listView = listView;
            _listView.Loaded += OnLoaded;
            _listView.Unloaded += OnUnloaded;

            _throttler = new DispatcherTimer();
            _throttler.Interval = TimeSpan.FromMilliseconds(Constants.AnimatedThrottle);
            _throttler.Tick += (s, args) =>
            {
                _throttler.Stop();
                LoadVisibleItems(/*e.IsIntermediate*/ false);
            };
        }

        public Action<int, T> DownloadFile { get; set; }

        public Action<FrameworkElement, LottieView> LoadView { get; set; }
        public Action<FrameworkElement, LottieView> UnloadView { get; set; }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            DesktopPowerSavingPolicy.Changed -= OnPowerSavingChanged;
            DesktopPowerSavingPolicy.Changed += OnPowerSavingChanged;
            _window = Window.Current;
            _window.VisibilityChanged -= OnWindowVisibilityChanged;
            _window.VisibilityChanged += OnWindowVisibilityChanged;
            var scrollViewer = _listView.GetScrollViewer();
            if (scrollViewer != null)
            {
                scrollViewer.ViewChanged -= OnViewChanged;
                scrollViewer.ViewChanged += OnViewChanged;
            }

            var panel = _listView.ItemsPanelRoot;
            if (panel != null)
            {
                panel.SizeChanged -= OnSizeChanged;
                panel.SizeChanged += OnSizeChanged;
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            DesktopPowerSavingPolicy.Changed -= OnPowerSavingChanged;
            if (_window != null) _window.VisibilityChanged -= OnWindowVisibilityChanged;
            var scrollViewer = _listView.GetScrollViewer();
            if (scrollViewer != null) scrollViewer.ViewChanged -= OnViewChanged;
            var panel = _listView.ItemsPanelRoot;
            if (panel != null) panel.SizeChanged -= OnSizeChanged;
            _throttler.Stop();
            UnloadVisibleItems();
        }

        private void OnPowerSavingChanged(object sender, EventArgs args)
        {
            UnloadVisibleItems();
            if (DesktopMediaVisibility.IsVisible(_listView)) LoadVisibleItems(false);
        }
        private void OnWindowVisibilityChanged(object sender, Windows.UI.Core.VisibilityChangedEventArgs args)
        {
            _throttler.Stop(); UnloadVisibleItems();
            if (args.Visible && DesktopMediaVisibility.IsVisible(_listView)) LoadVisibleItems(false);
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (e.PreviousSize.Width < _listView.ActualWidth || e.PreviousSize.Height < _listView.ActualHeight)
            {
                _throttler.Stop();
                _throttler.Start();
            }
        }

        private void OnViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            LoadVisibleItems(true);

            _throttler.Stop();
            _throttler.Start();
            return;

            if (e.IsIntermediate)
            {
                _throttler.Start();
            }
            else
            {
                LoadVisibleItems(false);
            }

            //LoadVisibleItems(/*e.IsIntermediate*/ false);
        }

        public void ThrottleVisibleItems()
        {
            _throttler.Stop();
            _throttler.Start();
        }

        public void LoadVisibleItems(bool intermediate)
        {
            if (!Services.SettingsService.Current.Stickers.PlayStickers) return;
            if (intermediate && _old.Count < 1)
            {
                return;
            }

            int lastVisibleIndex;
            int firstVisibleIndex;

            if (_listView.ItemsPanelRoot is ItemsStackPanel stack)
            {
                lastVisibleIndex = stack.LastVisibleIndex;
                firstVisibleIndex = stack.FirstVisibleIndex;
            }
            else if (_listView.ItemsPanelRoot is ItemsWrapGrid wrap)
            {
                lastVisibleIndex = wrap.LastVisibleIndex;
                firstVisibleIndex = wrap.FirstVisibleIndex;
            }
            else
            {
                return;
            }

            if (lastVisibleIndex < firstVisibleIndex || firstVisibleIndex < 0)
            {
                UnloadVisibleItems();
                return;
            }

            var animations = new List<(SelectorItem, T)>(lastVisibleIndex - firstVisibleIndex);

            for (int i = firstVisibleIndex; i <= lastVisibleIndex; i++)
            {
                var container = _listView.ContainerFromIndex(i) as SelectorItem;
                if (container == null)
                {
                    continue;
                }

                var item = _listView.ItemFromContainer(container);
                if (item is StickerViewModel viewModel && viewModel.IsAnimated)
                {
                    animations.Add((container, (T)(object)viewModel));
                }
                else if (item is StickerSetViewModel setViewModel && setViewModel.IsAnimated)
                {
                    animations.Add((container, (T)(object)setViewModel));
                }
                else if (item is Sticker sticker && sticker.IsAnimatedOrVideoCompat())
                {
                    animations.Add((container, (T)(object)sticker));
                }
                else if (item is StickerSetInfo set && set.IsAnimatedOrVideoCompat())
                {
                    animations.Add((container, (T)(object)set));
                }
            }

            // An empty viewport still needs to retire players from the previous
            // viewport, particularly when containers have been recycled.
            Play(animations, !intermediate);
        }

        public void UnloadVisibleItems()
        {
            foreach (var item in _old.Values)
            {
                var presenter = item.Presenter;
                if (presenter != null)
                {
                    try
                    {
                        presenter.Pause();
                    }
                    catch { }

                    try
                    {
                        item.Container.Children[0].Opacity = 1;
                        item.Container.Children.Remove(item.PresenterElement);
                    }
                    catch { }
                }
            }

            _old.Clear();
        }

        class MediaPlayerItem
        {
            public File File { get; set; }
            public Grid Container { get; set; }
            public IPlayerView Presenter { get; set; }
            public FrameworkElement PresenterElement { get; set; }
            public bool IsVideo { get; set; }
        }

        private Dictionary<long, MediaPlayerItem> _old = new Dictionary<long, MediaPlayerItem>();

        private void Play(IEnumerable<(SelectorItem Contaner, T Sticker)> items, bool auto)
        {
            if (!DesktopPowerSavingPolicy.AutoPlayStickers || !DesktopMediaVisibility.IsVisible(_listView)) { UnloadVisibleItems(); return; }
            var news = new Dictionary<long, MediaPlayerItem>();

            foreach (var item in items)
            {
                File animation;
                var isVideo = false;
                if (item.Sticker is StickerViewModel viewModel)
                {
                    animation = viewModel.StickerValue;
                    isVideo = viewModel.IsVideo;
                }
                else if (item.Sticker is StickerSetViewModel setViewModel)
                {
                    var coverSticker = setViewModel.Covers.FirstOrDefault();
                    animation = coverSticker?.StickerValue ?? setViewModel.Thumbnail?.File ?? coverSticker?.Thumbnail?.File;
                    isVideo = coverSticker?.IsVideoStickerCompat() ?? false;
                }
                else if (item.Sticker is Sticker sticker)
                {
                    animation = sticker.StickerValue;
                    isVideo = sticker.IsVideoStickerCompat();
                }
                else if (item.Sticker is StickerSetInfo set)
                {
                    var coverSticker = set.Covers.FirstOrDefault();
                    animation = coverSticker?.StickerValue ?? set.Thumbnail?.File ?? coverSticker?.Thumbnail?.File;
                    isVideo = coverSticker?.IsVideoStickerCompat() ?? false;
                }
                else
                {
                    continue;
                }

                if (animation == null || animation.Local == null)
                {
                    continue;
                }

                if (animation.Local.IsDownloadingCompleted)
                {
                    var panel = item.Contaner.ContentTemplateRoot as Grid;
                    if (panel is Grid final)
                    {
                        final.Tag = item.Sticker;
                        news[item.Sticker.GetHashCode()] = new MediaPlayerItem
                        {
                            File = animation,
                            Container = final,
                            IsVideo = isVideo
                        };
                    }
                }
                else if (animation.Local.CanBeDownloaded && !animation.Local.IsDownloadingActive)
                {
                    DownloadFile?.Invoke(animation.Id, item.Sticker);
                }
            }

            foreach (var item in _old.Keys.Where(key => !news.ContainsKey(key) ||
                !ReferenceEquals(_old[key].Container, news[key].Container)).ToList())
            {
                var presenter = _old[item].Presenter;
                if (presenter != null)
                {
                    //presenter.Dispose();
                }

                var container = _old[item].Container;
                if (container != null && presenter != null)
                {
                    if (container.Children.Count > 0) container.Children[0].Opacity = 1;
                    try { presenter.Pause(); } catch { }
                    container.Children.Remove(_old[item].PresenterElement);
                }

                _old.Remove(item);
            }

            if (!auto)
            {
                return;
            }

            foreach (var item in news.Keys.Except(_old.Keys).ToList())
            {
                if (_old.ContainsKey(item))
                {
                    continue;
                }

                if (news.TryGetValue(item, out MediaPlayerItem data) && data.Container != null && data.Container.Children.Count < 5)
                {
                    FrameworkElement presenterElement;
                    IPlayerView presenter;

                    if (data.IsVideo)
                    {
                        var video = new AnimationView
                        {
                            AutoPlay = true,
                            IsLoopingEnabled = true,
                            Source = UriEx.GetLocal(data.File.Local.Path)
                        };

                        if (data.Container.Children[0] is Image img)
                        {
                            video.Thumbnail = img.Source;
                        }

                        presenter = video;
                        presenterElement = video;
                    }
                    else
                    {
                        var lottie = new LottieView(false)
                        {
                            AutoPlay = true,
                            IsLoopingEnabled = true,
                            Source = UriEx.GetLocal(data.File.Local.Path)
                        };

                        if (data.Container.Children[0] is Image img)
                        {
                            lottie.Thumbnail = img.Source;
                        }

                        presenter = lottie;
                        presenterElement = lottie;
                    }

                    data.Presenter = presenter;
                    data.PresenterElement = presenterElement;

                    data.Container.Children[0].Opacity = 0;
                    data.Container.Children.Insert(1, presenterElement);
                }

                _old[item] = news[item];
            }
        }
    }
}
