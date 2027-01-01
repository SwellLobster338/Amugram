using LinqToVisualTree;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls.Messages;
using Amugram.ViewModels;
using Windows.Foundation;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Controls.Chats
{
    public class ChatListView : PaddedListView
    {
        public DialogViewModel ViewModel => DataContext as DialogViewModel;

        public ScrollViewer ScrollingHost { get; private set; }
        public ItemsStackPanel ItemsStack { get; private set; }

        private DisposableMutex _loadMoreLock = new DisposableMutex();
        private bool _loadingMore = false;
        private bool _viewportLoaded;
        private bool _viewportFillScheduled;

        public ChatListView()
        {
            DefaultStyleKey = typeof(ListView);

            Loaded += OnLoaded;
            Unloaded += OnUnloaded;
        }

        protected override void OnDoubleTapped(SelectorItem selector)
        {
            if (selector.ContentTemplateRoot is FrameworkElement root && root.Tag is MessageViewModel message)
            {
                ViewModel.ReplyToMessage(message);
            }
        }

        public void ScrollToBottom()
        {
            if (ScrollingHost != null)
            {
                // The down button should respond immediately even while media
                // realization is keeping the UI thread busy.
                ScrollingHost.ChangeView(null, ScrollingHost.ScrollableHeight, null, true);
            }
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _viewportLoaded = true;
            SetItemsStack(ItemsPanelRoot as ItemsStackPanel);
            if (ItemsStack != null)
            {
                SetScrollMode();
            }

            QueueViewportFill();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _viewportLoaded = false;
            Windows.UI.Xaml.Media.CompositionTarget.Rendering -= OnViewportRendering;
            _viewportFillScheduled = false;
        }

        private void QueueViewportFill()
        {
            if (!_viewportLoaded || _viewportFillScheduled) return;
            _viewportFillScheduled = true;
            // ScrollableHeight is often zero before the initial history has
            // been measured. Let the initial rows reach a render opportunity
            // before deciding that another history page is necessary.
            Windows.UI.Xaml.Media.CompositionTarget.Rendering += OnViewportRendering;
        }

        private void OnViewportRendering(object sender, object args)
        {
            Windows.UI.Xaml.Media.CompositionTarget.Rendering -= OnViewportRendering;
            _ = Dispatcher.RunAsync(CoreDispatcherPriority.Low, async () =>
            {
                _viewportFillScheduled = false;
                await FillViewportAsync();
            });
        }

        private async Task FillViewportAsync()
        {
            var viewModel = ViewModel;
            if (!_viewportLoaded || _loadingMore || viewModel == null ||
                ScrollingHost == null || ItemsStack == null ||
                ScrollingHost.ViewportHeight <= 0 || ItemsStack.ActualHeight <= 0 ||
                Items.Count == 0 || ScrollingHost.ScrollableHeight >= 200)
                return;

            _loadingMore = true;
            try
            {
                using (await _loadMoreLock.WaitAsync())
                {
                    if (!_viewportLoaded || !ReferenceEquals(ViewModel, viewModel)) return;
                    if (viewModel.IsLastSliceLoaded != true)
                        await viewModel.LoadNextSliceAsync(false, true);
                    if (_viewportLoaded && ReferenceEquals(ViewModel, viewModel) &&
                        viewModel.IsFirstSliceLoaded != true)
                        await viewModel.LoadPreviousSliceAsync(false, true);
                }
            }
            finally { _loadingMore = false; }
        }

        protected override void OnApplyTemplate()
        {
            base.OnApplyTemplate();

            SetScrollingHost(GetTemplateChild("ScrollViewer") as ScrollViewer);
        }

        private void SetItemsStack(ItemsStackPanel itemsStack)
        {
            if (ReferenceEquals(ItemsStack, itemsStack))
            {
                return;
            }

            if (ItemsStack != null)
            {
                ItemsStack.SizeChanged -= Panel_SizeChanged;
            }

            ItemsStack = itemsStack;

            if (ItemsStack != null)
            {
                ItemsStack.SizeChanged += Panel_SizeChanged;
            }
        }

        private void SetScrollingHost(ScrollViewer scrollingHost)
        {
            if (ReferenceEquals(ScrollingHost, scrollingHost))
            {
                return;
            }

            if (ScrollingHost != null)
            {
                ScrollingHost.ViewChanged -= ScrollingHost_ViewChanged;
            }

            ScrollingHost = scrollingHost;

            if (ScrollingHost != null)
            {
                ScrollingHost.ViewChanged += ScrollingHost_ViewChanged;
            }
        }

        private void Panel_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            QueueViewportFill();
        }

        private async void ScrollingHost_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            var viewModel = ViewModel;
            var panel = ItemsStack;
            if (ScrollingHost == null || panel == null || viewModel == null || _loadingMore)
            {
                return;
            }

            // Most scroll notifications are in the middle of the loaded
            // history. Avoid acquiring the async mutex on every frame.
            if (!(panel.FirstCacheIndex == 0 && viewModel.IsLastSliceLoaded != true))
            {
                if (!(panel.LastCacheIndex >= 0 && panel.LastCacheIndex == viewModel.Items.Count - 1)) return;
                // At the loaded end, the scroll mode is usually already set.
                // Repeated ViewChanged events then have no work to perform.
                if (viewModel.IsFirstSliceLoaded == true &&
                    panel.ItemsUpdatingScrollMode == ItemsUpdatingScrollMode.KeepLastItemInView) return;
            }

            _loadingMore = true;
            try
            {
                using (await _loadMoreLock.WaitAsync())
                {
                    if (!ReferenceEquals(ViewModel, viewModel) || !ReferenceEquals(ItemsStack, panel)) return;
                    if (panel.FirstCacheIndex == 0 && viewModel.IsLastSliceLoaded != true)
                    {
                        await viewModel.LoadNextSliceAsync(true);
                    }
                    else if (panel.LastCacheIndex >= 0 && panel.LastCacheIndex == viewModel.Items.Count - 1)
                    {
                        if (viewModel.IsFirstSliceLoaded != true)
                        {
                            await viewModel.LoadPreviousSliceAsync(true);
                        }
                        else
                        {
                            SetScrollMode(ItemsUpdatingScrollMode.KeepLastItemInView, true);
                        }
                    }
                }
            }
            finally
            {
                _loadingMore = false;
            }
        }
        private ItemsUpdatingScrollMode? _pendingMode;
        private bool? _pendingForce;

        public void SetScrollMode()
        {
            if (_pendingMode is ItemsUpdatingScrollMode mode && _pendingForce is bool force)
            {
                _pendingMode = null;
                _pendingForce = null;

                SetScrollMode(mode, force);
            }
        }

        public void SetScrollMode(ItemsUpdatingScrollMode mode, bool force)
        {
            var panel = ItemsPanelRoot as ItemsStackPanel;
            if (panel == null)
            {
                _pendingMode = mode;
                _pendingForce = force;

                return;
            }

            var scroll = ScrollingHost;
            if (scroll == null)
            {
                _pendingMode = mode;
                _pendingForce = force;

                return;
            }

            if (mode == ItemsUpdatingScrollMode.KeepItemsInView && (force || scroll.VerticalOffset < 200))
            {
                if (panel.ItemsUpdatingScrollMode != ItemsUpdatingScrollMode.KeepItemsInView)
                {
                    panel.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepItemsInView;
                }
            }
            else if (mode == ItemsUpdatingScrollMode.KeepLastItemInView && (force || scroll.ScrollableHeight - scroll.VerticalOffset < 200))
            {
                if (panel.ItemsUpdatingScrollMode != ItemsUpdatingScrollMode.KeepLastItemInView)
                {
                    panel.ItemsUpdatingScrollMode = ItemsUpdatingScrollMode.KeepLastItemInView;
                }
            }
        }

        protected override DependencyObject GetContainerForItemOverride()
        {
            return new ChatListViewItem(this);
        }

        protected override bool CantSelect(object item)
        {
            return item is MessageViewModel message && message.IsService();
        }

        protected override long IdFromContainer(DependencyObject container)
        {
            var item = ItemFromContainer(container) as MessageViewModel;
            if (item != null)
            {
                return item.Id;
            }

            return -1;
        }

        public async Task ScrollToItem(object item, VerticalAlignment alignment, bool highlight, double? pixel = null, ScrollIntoViewAlignment direction = ScrollIntoViewAlignment.Leading, bool? disableAnimation = null)
        {
            var scrollViewer = ScrollingHost;
            if (scrollViewer == null)
            {
                Logs.Logger.Debug(Logs.Target.Chat, "ScrollingHost == null");

                return;
            }

            // We are going to try two times, as the first one seem to fail sometimes
            // leading the chat to the wrong scrolling position
            var iter = 2;

            var selectorItem = ContainerFromItem(item) as SelectorItem;
            while (selectorItem == null && iter > 0)
            {
                Logs.Logger.Debug(Logs.Target.Chat, string.Format("selectorItem == null, {0} try", iter + 1));

                // call task-based ScrollIntoViewAsync to realize the item
                await this.ScrollIntoViewAsync(item, direction);

                // this time the item shouldn't be null again
                selectorItem = (SelectorItem)ContainerFromItem(item);
                iter--;
            }

            if (selectorItem == null)
            {
                Logs.Logger.Debug(Logs.Target.Chat, "selectorItem == null, abort");
                return;
            }

            // calculate the position object in order to know how much to scroll to
            var transform = selectorItem.TransformToVisual((UIElement)scrollViewer.Content);
            var position = transform.TransformPoint(new Point(0, 0));

            if (alignment == VerticalAlignment.Top)
            {
                if (pixel is double adjust)
                {
                    position.Y -= adjust;
                }
            }
            else if (alignment == VerticalAlignment.Center)
            {
                if (selectorItem.ActualHeight < ActualHeight - 48)
                {
                    position.Y -= (ActualHeight - selectorItem.ActualHeight) / 2d;
                }
                else
                {
                    position.Y -= 48 + 4;
                }
            }
            else if (alignment == VerticalAlignment.Bottom)
            {
                position.Y -= ActualHeight - selectorItem.ActualHeight;

                if (pixel is double adjust)
                {
                    position.Y += adjust;
                }
            }

            // scroll to desired position with animation!
            scrollViewer.ChangeView(null, position.Y, null, disableAnimation ?? alignment != VerticalAlignment.Center);

            if (highlight)
            {
                var bubble = selectorItem.Descendants<MessageBubble>().FirstOrDefault() as MessageBubble;
                if (bubble == null)
                {
                    return;
                }

                bubble.Highlight();
            }
        }
    }
}
