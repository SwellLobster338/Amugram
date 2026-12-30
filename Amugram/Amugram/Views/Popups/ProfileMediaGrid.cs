using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Markup;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Views.Popups
{
    [Bindable]
    public sealed class ProfileMediaTile : INotifyPropertyChanged
    {
        public object Item { get; set; }
        public string Title { get; set; }
        public string Badge { get; set; }
        public string Icon { get; set; }
        public Visibility BadgeVisibility => string.IsNullOrEmpty(Badge) ? Visibility.Collapsed : Visibility.Visible;
        public ImageSource Avatar { get; set; }
        public Visibility AvatarVisibility => Avatar == null ? Visibility.Collapsed : Visibility.Visible;
        public File File { get; set; }
        public int DownloadPriority { get; set; } = 16;
        public bool Webp { get; set; }
        public bool Lottie { get; set; }
        public bool Requested { get; set; }
        public bool Visible { get; set; }
        private ImageSource _preview;
        public ImageSource Preview
        {
            get => _preview;
            set
            {
                if (ReferenceEquals(_preview, value)) return;
                _preview = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Preview)));
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PreviewVisibility)));
            }
        }
        public Visibility PreviewVisibility => Preview == null ? Visibility.Visible : Visibility.Collapsed;
        public event PropertyChangedEventHandler PropertyChanged;
    }

    // GridView virtualizes thumbnails; only visible cells request media, with bounded downloads.
    public abstract class ProfileMediaGrid : ModernFeaturePopup
    {
        protected readonly ObservableCollection<ProfileMediaTile> Tiles = new ObservableCollection<ProfileMediaTile>();
        private readonly GridView _grid;
        private readonly StackPanel _emptyState;
        private readonly TextBlock _emptyStateText;
        private readonly Button _retryButton;
        private readonly StackPanel _retryPanel;
        private readonly SemaphoreSlim _downloads = new SemaphoreSlim(3);
        private readonly Dictionary<int, Task<ImageSource>> _previews = new Dictionary<int, Task<ImageSource>>();
        private ScrollViewer _viewer;
        private readonly bool _gifts;
        private readonly bool _catalog;
        private bool _fillQueued, _gridVisible, _paginationError;
        private bool _showEmptyState;
        protected bool Loading;
        protected bool End;
        public override ScrollViewer ScrollViewer => _viewer;
        protected override Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size availableSize)
        {
            try { return base.MeasureOverride(availableSize); }
            catch { Controls.MasterDetailPanel.RecordLayoutFailure(GetType().Name + ".Measure", this, availableSize); throw; }
        }

        protected override Windows.Foundation.Size ArrangeOverride(Windows.Foundation.Size finalSize)
        {
            try { return base.ArrangeOverride(finalSize); }
            catch { Controls.MasterDetailPanel.RecordLayoutFailure(GetType().Name + ".Arrange", this, finalSize); throw; }
        }

        protected ProfileMediaGrid(IProtoService service, string title, bool gifts, bool catalog = false) : base(service, title)
        {
            _gifts = gifts;
            _catalog = catalog;
            _retryButton = new Button
            {
                Content = Strings.Resources.Retry,
                MinHeight = 44,
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _retryButton.Click += async (s, e) =>
            {
                if (_paginationError && !Loading && !IsClosed)
                    await LoadMoreSafelyAsync();
            };
            _retryPanel = new StackPanel
            {
                Margin = new Thickness(12),
                Visibility = Visibility.Collapsed
            };
            _retryPanel.Children.Add(new TextBlock
            {
                Text = Strings.Resources.UnknownError,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 0, 8)
            });
            _retryPanel.Children.Add(_retryButton);
            var emptyIcon = new Border
            {
                Width = 64,
                Height = 64,
                CornerRadius = new CornerRadius(32),
                HorizontalAlignment = HorizontalAlignment.Center,
                // The platform chrome brush can merge into the modal canvas. The
                // accent-tinted mobile token keeps this empty-state surface visible.
                Background = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["AmugramMobilePressedBrush"],
                Child = new FontIcon
                {
                    Glyph = "\uE91B",
                    FontFamily = new FontFamily("Segoe MDL2 Assets"),
                    FontSize = 26,
                    Foreground = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlForegroundAccentBrush"],
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            _emptyStateText = new TextBlock
            {
                Margin = new Thickness(0, 12, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 280,
                FontSize = 15,
                Foreground = (Windows.UI.Xaml.Media.Brush)Application.Current.Resources["SystemControlForegroundBaseMediumBrush"],
            };
            _emptyState = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                MaxWidth = 300,
                Margin = new Thickness(24),
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _emptyState.Children.Add(emptyIcon);
            _emptyState.Children.Add(_emptyStateText);
            Tiles.CollectionChanged += (s, e) => UpdateEmptyState();
            Panel.Margin = new Thickness(12);
            // The base form owns Panel through its ScrollViewer. Detach it before
            // reusing it as a GridView header; W10M fails during Measure otherwise.
            if (Content is ScrollViewer previous) previous.Content = null;
            Content = null;
            _grid = new GridView { ItemsSource = Tiles, SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true, Header = Panel, Padding = new Thickness(4), HorizontalAlignment = HorizontalAlignment.Stretch };
            _grid.Footer = _retryPanel;
            _grid.ItemsPanel = (ItemsPanelTemplate)XamlReader.Load("<ItemsPanelTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><ItemsWrapGrid Orientation='Horizontal' ItemWidth='96' ItemHeight='120'/></ItemsPanelTemplate>");
            _grid.ItemTemplate = (DataTemplate)XamlReader.Load(@"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
<Border Background='{ThemeResource ApplicationPageBackgroundThemeBrush}' CornerRadius='12'>
 <Grid>
  <Image Source='{Binding Preview}' Stretch='UniformToFill'/>
  <Border HorizontalAlignment='Left' VerticalAlignment='Top' Margin='4' Width='24' Height='24' CornerRadius='12' Visibility='{Binding AvatarVisibility}'><Border.Background><ImageBrush ImageSource='{Binding Avatar}' Stretch='UniformToFill'/></Border.Background></Border>
  <TextBlock Text='{Binding Badge}' Foreground='White' FontSize='12' Margin='4' VerticalAlignment='Bottom'/>
 </Grid>
</Border></DataTemplate>");
            if (catalog) _grid.ItemTemplate = (DataTemplate)XamlReader.Load(@"<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
<Border Background='{ThemeResource PageSubHeaderBackgroundBrush}' CornerRadius='12' Padding='8'>
 <Grid><Grid.RowDefinitions><RowDefinition/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
  <Image Source='{Binding Preview}' Stretch='Uniform' Margin='4'/>
  <StackPanel Grid.Row='1'><TextBlock Text='{Binding Title}' TextTrimming='CharacterEllipsis' FontSize='12' TextAlignment='Center'/>
   <Border Background='{ThemeResource ApplicationPageBackgroundThemeBrush}' CornerRadius='12' Padding='6' Margin='0,6,0,0'><TextBlock Text='{Binding Badge}' FontSize='14' TextAlignment='Center' Foreground='{ThemeResource SystemControlForegroundAccentBrush}'/></Border>
  </StackPanel>
 </Grid>
</Border></DataTemplate>");
            _grid.ContainerContentChanging += async (s, e) =>
            {
                if (!(e.Item is ProfileMediaTile tile)) return;
                if (e.InRecycleQueue)
                {
                    tile.Visible = false; tile.Preview = null; tile.Requested = false;
                    e.ItemContainer.ContextFlyout = null;
                    if (tile.File != null) _previews.Remove(tile.File.Id);
                    return;
                }
                tile.Visible = true;
                e.ItemContainer.ContextFlyout = CreateTileMenu(tile);
                e.ItemContainer.Padding = new Thickness(2); e.ItemContainer.Margin = new Thickness(0);
                e.ItemContainer.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                e.ItemContainer.VerticalContentAlignment = VerticalAlignment.Stretch;
                Windows.UI.Xaml.Automation.AutomationProperties.SetName(e.ItemContainer, tile.Title ?? title);
                await LoadPreviewAsync(tile);
            };
            _grid.ItemClick += async (s, e) =>
            {
                if (!(e.ClickedItem is ProfileMediaTile tile)) return;
                try { await OpenAsync(tile); }
                catch (Exception ex)
                {
                    if (!IsClosed) { Status.Text = ex.Message; Status.Visibility = Visibility.Visible; }
                }
            };
            _grid.SizeChanged += (s, e) => Resize();
            _grid.Loaded += (s, e) => { _gridVisible = true; QueueViewportFill(); };
            _grid.Unloaded += (s, e) => _gridVisible = false;
            Loaded += (s, e) =>
            {
                _viewer = _grid.GetScrollViewer();
                if (_viewer != null)
                {
                    _viewer.ViewChanged -= ScrollChanged;
                    _viewer.ViewChanged += ScrollChanged;
                }
                Resize();
                foreach (var tile in Tiles)
                    if (_grid.ContainerFromItem(tile) != null) { tile.Visible = true; _ = LoadPreviewAsync(tile); }
            };
            Opened += async (s, e) =>
            {
                foreach (var tile in Tiles) if (tile.Preview == null) tile.Requested = false;
                if (Tiles.Count == 0) await LoadMoreSafelyAsync();
                foreach (var tile in Tiles)
                    if (_grid.ContainerFromItem(tile) != null) { tile.Visible = true; _ = LoadPreviewAsync(tile); }
            };
            Closed += (s, e) =>
            {
                foreach (var tile in Tiles) { tile.Visible = false; tile.Preview = null; tile.Requested = false; }
                _previews.Clear();
            };
            var root = new Grid();
            root.Children.Add(_grid);
            root.Children.Add(_emptyState);
            Content = root;
        }
        private void Resize()
        {
            if (!(_grid.ItemsPanelRoot is ItemsWrapGrid panel)) return;
            var availableWidth = _grid.ActualWidth;
            if (double.IsNaN(availableWidth) || double.IsInfinity(availableWidth) || availableWidth <= 8) return;
            var width = Math.Max(1, Math.Floor((availableWidth - 8) / 3));
            var height = _catalog ? width + 64 : _gifts ? width : width * 1.25;
            if (panel.ItemWidth != width) panel.ItemWidth = width;
            if (panel.ItemHeight != height) panel.ItemHeight = height;
        }
        private async void ScrollChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            if (!_paginationError && _viewer != null && _viewer.VerticalOffset >= _viewer.ScrollableHeight - 160 && !e.IsIntermediate)
                await LoadMoreSafelyAsync();
        }
        protected async Task LoadMoreSafelyAsync()
        {
            if (Loading || End || IsClosed) return;
            Loading = true;
            var loadingText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText227");
            Status.Text = loadingText;
            Status.Visibility = Visibility.Visible;
            _retryButton.Visibility = Visibility.Collapsed;
            _retryPanel.Visibility = Visibility.Collapsed;
            _paginationError = false;
            try
            {
                await LoadMoreAsync();
                if (!IsClosed)
                {
                    if (Status.Text == loadingText) Status.Text = string.Empty;
                    Status.Visibility = string.IsNullOrEmpty(Status.Text) ? Visibility.Collapsed : Visibility.Visible;
                }
            }
            catch (Exception)
            {
                _paginationError = true;
                if (!IsClosed)
                {
                    Status.Text = Strings.Resources.UnknownError;
                    Status.Visibility = Visibility.Visible;
                    _retryButton.Visibility = Visibility.Visible;
                    _retryPanel.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                UpdateEmptyState();
                Loading = false; Resize();
                QueueViewportFill();
            }
        }
        private void QueueViewportFill()
        {
            if (_fillQueued || !_gridVisible || Loading || End || IsClosed || _paginationError) return;
            _fillQueued = true;
            _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, async () =>
            {
                _fillQueued = false;
                if (_gridVisible && !Loading && !End && !IsClosed && !_paginationError && _viewer != null && _viewer.ScrollableHeight < 160)
                    await LoadMoreSafelyAsync();
            });
        }
        private async Task LoadPreviewAsync(ProfileMediaTile tile)
        {
            if (tile.Requested || tile.File == null || IsClosed) return;
            tile.Requested = true;
            try
            {
                if (!_previews.TryGetValue(tile.File.Id, out var task))
                    _previews[tile.File.Id] = task = ReadPreviewAsync(tile);
                var image = await task;
                if (!IsClosed && tile.Visible) tile.Preview = image;
                if (!tile.Visible || IsClosed) { _previews.Remove(tile.File.Id); tile.Requested = false; }
                if (image == null) { _previews.Remove(tile.File.Id); tile.Requested = false; }
            }
            catch { _previews.Remove(tile.File.Id); tile.Requested = false; }
        }
        protected async Task<ImageSource> ReadPreviewAsync(ProfileMediaTile tile)
        {
            await _downloads.WaitAsync();
            try
            {
                if (IsClosed || !tile.Visible) return null;
                var file = tile.File;
                if (file.Local?.IsDownloadingCompleted != true)
                    file = await Service.SendAsync(new DownloadFile(file.Id, tile.DownloadPriority, 0, 0, true)) as File;
                if (IsClosed || !tile.Visible || file?.Local?.IsDownloadingCompleted != true || string.IsNullOrEmpty(file.Local.Path)) return null;
                if (tile.Lottie) return PlaceholderHelper.GetLottieFrame(file.Local.Path, 0, 160, 160);
                if (tile.Webp) return PlaceholderHelper.GetWebPFrame(file.Local.Path);
                return new BitmapImage(UriEx.GetLocal(file.Local.Path)) { DecodePixelWidth = 240 };
            }
            finally { _downloads.Release(); }
        }
        protected void UseDesktopStoryTemplate()
        {
            var resources = new ResourceDictionary { Source = new Uri("ms-appx:///Views/Desktop/DesktopStoryResources.xaml") };
            _grid.ItemTemplate = (DataTemplate)resources["DesktopStoryCell"];
        }
        protected void SetEmptyState(string text)
        {
            _showEmptyState = true;
            _emptyStateText.Text = text ?? string.Empty;
            UpdateEmptyState();
        }
        private void UpdateEmptyState()
        {
            _emptyState.Visibility = ShouldShowEmptyState(_showEmptyState, End, Tiles.Count, _paginationError)
                ? Visibility.Visible : Visibility.Collapsed;
        }
        private static bool ShouldShowEmptyState(bool enabled, bool end, int tileCount, bool paginationError)
        {
            return enabled && end && tileCount == 0 && !paginationError;
        }
        protected virtual MenuFlyout CreateTileMenu(ProfileMediaTile tile) => null;
        protected abstract Task LoadMoreAsync();
        protected abstract Task OpenAsync(ProfileMediaTile tile);
    }
}
