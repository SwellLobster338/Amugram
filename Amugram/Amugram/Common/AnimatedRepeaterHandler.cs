using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Controls;
using Amugram.ViewModels.Drawers;
using Amugram.Views;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Amugram.Common;

namespace Amugram.Common
{
    public class AnimatedRepeaterHandler<T>
    {
        private readonly ItemsRepeater _listView;
        private readonly ScrollViewer _scrollingHost;
        private readonly DispatcherTimer _throttler;
        private Window _window;

        public AnimatedRepeaterHandler(ItemsRepeater listView, ScrollViewer scrollingHost)
        {
            _listView = listView;
            _listView.Loaded += OnLoaded;
            _listView.Unloaded += OnUnloaded;

            _scrollingHost = scrollingHost;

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

        // GIF search results in the composer use their own preview surface. Keep
        // the diagnostics switch for other animation surfaces, but allow this
        // drawer to follow the user's normal autoplay preference.
        public bool IgnoreGifPreviewSetting { get; set; }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            DesktopPowerSavingPolicy.Changed -= OnPowerSavingChanged;
            DesktopPowerSavingPolicy.Changed += OnPowerSavingChanged;
            _listView.SizeChanged -= OnSizeChanged; _listView.SizeChanged += OnSizeChanged;
            _scrollingHost.ViewChanged -= OnViewChanged; _scrollingHost.ViewChanged += OnViewChanged;
            _window = Window.Current;
            _window.VisibilityChanged -= OnWindowVisibilityChanged;
            _window.VisibilityChanged += OnWindowVisibilityChanged;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            DesktopPowerSavingPolicy.Changed -= OnPowerSavingChanged;
            _listView.SizeChanged -= OnSizeChanged;
            _scrollingHost.ViewChanged -= OnViewChanged;
            if (_window != null) _window.VisibilityChanged -= OnWindowVisibilityChanged;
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
            if (intermediate && _old.Count < 1)
            {
                return;
            }

            int lastVisibleIndex;
            int firstVisibleIndex;

            if (_listView.Layout is MosaicLayout mosaic)
            {
                lastVisibleIndex = mosaic.GetLastVisibleIndex(_scrollingHost);
                firstVisibleIndex = mosaic.GetFirstVisibleIndex(_scrollingHost);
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

            var animations = new List<(Button, T)>(lastVisibleIndex - firstVisibleIndex);

            for (int i = firstVisibleIndex; i <= lastVisibleIndex; i++)
            {
                var container = _listView.TryGetElement(i) as Button;
                if (container == null)
                {
                    continue;
                }

                var item = container.DataContext;
                if (item is StickerViewModel viewModel && viewModel.IsAnimated)
                {
                    animations.Add((container, (T)(object)viewModel));
                }
                else if (item is StickerSetViewModel setViewModel && setViewModel.IsAnimated)
                {
                    animations.Add((container, (T)(object)setViewModel));
                }
                else if (item is Sticker sticker && sticker.IsAnimatedCompat())
                {
                    animations.Add((container, (T)(object)sticker));
                }
                else if (item is StickerSetInfo set && set.IsAnimatedCompat())
                {
                    animations.Add((container, (T)(object)set));
                }
                else if (item is Animation animation)
                {
                    animations.Add((container, (T)(object)animation));
                }
                else if (item is InlineQueryResultAnimation inlineQueryResultAnimation)
                {
                    animations.Add((container, (T)(object)inlineQueryResultAnimation));
                }
            }

            // Also reconcile an empty viewport so recycled players are released.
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
                        (presenter as IPlayerView)?.Pause();
                    }
                    catch { }

                    try
                    {
                        item.Container.Children.Remove(presenter);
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
            public FrameworkElement Presenter { get; set; }
            public bool IsVideo { get; set; }
        }

        private Dictionary<long, MediaPlayerItem> _old = new Dictionary<long, MediaPlayerItem>();

        private void Play(IEnumerable<(Button Contaner, T Sticker)> items, bool auto)
        {
            if (!DesktopPowerSavingPolicy.AutoPlayAnimations || !DesktopMediaVisibility.IsVisible(_listView)) { UnloadVisibleItems(); return; }
            var news = new Dictionary<long, MediaPlayerItem>();

            foreach (var item in items)
            {
                File file;
                var isVideo = false;
                if (item.Sticker is StickerViewModel viewModel)
                {
                    file = viewModel.StickerValue;
                    isVideo = viewModel.IsVideo;
                }
                else if (item.Sticker is StickerSetViewModel setViewModel)
                {
                    var cover = setViewModel.Covers.FirstOrDefault();
                    file = cover?.StickerValue;
                    isVideo = cover?.IsVideoStickerCompat() ?? false;
                }
                else if (item.Sticker is Sticker sticker)
                {
                    file = sticker.StickerValue;
                    isVideo = sticker.IsVideoStickerCompat();
                }
                else if (item.Sticker is StickerSetInfo set)
                {
                    var cover = set.Covers.FirstOrDefault();
                    file = cover?.StickerValue;
                    isVideo = cover?.IsVideoStickerCompat() ?? false;
                }
                else if (item.Sticker is Animation animation)
                {
                    file = animation.AnimationValue;
                    isVideo = true;
                }
                else if (item.Sticker is InlineQueryResultAnimation inlineQueryResultAnimation)
                {
                    file = inlineQueryResultAnimation.Animation?.AnimationValue;
                    isVideo = true;
                }
                else
                {
                    continue;
                }

                if (file?.Local == null) continue;
                if (file.Local.IsDownloadingCompleted)
                {
                    var panel = item.Contaner.ContentTemplateRoot as Grid;
                    if (panel is Grid final)
                    {
                        final.Tag = item.Sticker;
                        news[item.Sticker.GetHashCode()] = new MediaPlayerItem
                        {
                            File = file,
                            Container = final,
                            IsVideo = isVideo
                        };
                    }
                }
                else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
                {
                    DownloadFile?.Invoke(file.Id, item.Sticker);
                }
            }

            foreach (var item in _old.Keys.Where(key => !news.ContainsKey(key) ||
                !ReferenceEquals(_old[key].Container, news[key].Container)).ToList())
            {
                var presenter = _old[item].Presenter;
                if (presenter != null)
                {
                    (presenter as IPlayerView)?.Pause();
                }

                var container = _old[item].Container;
                if (container != null && presenter != null)
                {
                    container.Children.Remove(presenter);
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

                if (news.TryGetValue(item, out MediaPlayerItem data) && data.Container != null && data.Container.Children.Count < 2)
                {
                    var source = UriEx.GetLocal(data.File.Local.Path);
                    FrameworkElement presenter;
                    if (data.IsVideo)
                    {
                        presenter = new AnimationView
                        {
                            AutoPlay = DesktopPowerSavingPolicy.AutoPlayAnimations &&
                                (IgnoreGifPreviewSetting || Services.SettingsService.Current.Diagnostics.PlayGifPreview),
                            IsLoopingEnabled = true,
                            Source = source
                        };
                    }
                    else
                    {
                        presenter = new LottieView(false) { AutoPlay = true, IsLoopingEnabled = true, Source = source };
                    }

                    data.Presenter = presenter;
                    data.Container.Children.Insert(1, presenter);
                }

                _old[item] = news[item];
            }
        }
    }
}
