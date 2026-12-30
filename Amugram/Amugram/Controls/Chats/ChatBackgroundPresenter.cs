using Microsoft.Graphics.Canvas.Effects;
using System;
using System.Numerics;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls.Brushes;
using Amugram.Services;
using Amugram.Views;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Controls.Chats
{
    public class ChatBackgroundPresenter : Grid, IHandle<UpdateDefaultBackground>, IHandle<UpdateFile>
    {
        private int _session;
        private IProtoService _protoService;
        private IEventAggregator _aggregator;

        private Background _oldBackground = new Background();
        private bool? _oldDark;

        private Rectangle _imageBackground;
        private Rectangle _colorBackground;
        private readonly Canvas _defaultTiles = new Canvas { IsHitTestVisible = false };
        private ImageBrush _defaultTileBrush;
        private ImageBrush _wallpaperBrush;
        private Uri _defaultTileSource;
        private int _tileColumns;
        private int _tileRows;
        private const double DefaultTileWidth = 480;
        private const double DefaultTileHeight = 750;

        private SpriteVisual _blurVisual;
        private CompositionEffectBrush _blurBrush;

        private Visual _motionVisual;
        private Compositor _compositor;

        private BackgroundParallaxEffect _parallaxEffect;
        private bool _motionAllowed = true;
        // Small settings/dialog previews use the same wallpaper without starting
        // a second accelerometer/parallax subscription on Mobile.
        public bool MotionAllowed
        {
            get => _motionAllowed;
            set { _motionAllowed = value; UpdateMotion(value && (_protoService?.SelectedBackground?.IsMoving() ?? false)); }
        }

        public ChatBackgroundPresenter()
        {
            _parallaxEffect = new BackgroundParallaxEffect();
            _imageBackground = new Rectangle();
            _colorBackground = new Rectangle();
            _colorBackground.SizeChanged += OnSizeChanged;

            Children.Add(_colorBackground);
            Children.Add(_defaultTiles);
            Children.Add(_imageBackground);
            _defaultTiles.Visibility = Visibility.Collapsed;
            SizeChanged += (sender, args) =>
            {
                UpdateDefaultTiles(args.NewSize.Width, args.NewSize.Height);
            };

            RegisterPropertyChangedCallback(OpacityProperty, OnOpacityChanged);



            _motionVisual = ElementCompositionPreview.GetElementVisual(_colorBackground);
            _compositor = _motionVisual.Compositor;

            ElementCompositionPreview.GetElementVisual(this).Clip = _compositor.CreateInsetClip();
        }

        // Cover the resized viewport with native tiles. Keep the original tile
        // dimensions and leave custom wallpaper rendering unchanged.
        private void SetDefaultTiles(Uri source)
        {
            if (Equals(_defaultTileSource, source)) return;
            _defaultTileSource = source;
            _defaultTiles.Children.Clear();
            _tileColumns = _tileRows = 0;
            _defaultTileBrush = source == null ? null : new ImageBrush
            {
                ImageSource = new BitmapImage(source),
                Stretch = Stretch.Fill
            };
            _defaultTiles.Visibility = source == null ? Visibility.Collapsed : Visibility.Visible;
            UpdateDefaultTiles(ActualWidth, ActualHeight);
        }

        private void UpdateDefaultTiles(double width, double height)
        {
            if (_defaultTileBrush == null || width <= 0 || height <= 0) return;
            var columns = (int)Math.Ceiling(width / DefaultTileWidth);
            var rows = (int)Math.Ceiling(height / DefaultTileHeight);
            if (columns == _tileColumns && rows == _tileRows) return;
            _tileColumns = columns;
            _tileRows = rows;
            _defaultTiles.Children.Clear();
            for (var y = 0; y < rows; y++)
            {
                for (var x = 0; x < columns; x++)
                {
                    var tile = new Rectangle { Width = DefaultTileWidth, Height = DefaultTileHeight, Fill = _defaultTileBrush };
                    Canvas.SetLeft(tile, x * DefaultTileWidth);
                    Canvas.SetTop(tile, y * DefaultTileHeight);
                    _defaultTiles.Children.Add(tile);
                }
            }
        }

        private async void OnOpacityChanged(DependencyObject sender, DependencyProperty dp)
        {
            if (_motionAllowed && Opacity > 0 && (_protoService?.SelectedBackground?.IsMoving() ?? false) && await _parallaxEffect.IsSupportedAsync() && _motionAllowed && Opacity > 0)
            {
                await _parallaxEffect.RegisterAsync(OnParallaxChanged);
            }
            else
            {
                await _parallaxEffect.UnregisterAsync(OnParallaxChanged);
            }
        }

        private void OnParallaxChanged(object sender, (int x, int y) e)
        {
            _motionVisual.Offset = new Vector3(e.x, e.y, 0);
        }

        private async void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            _motionVisual.Size = e.NewSize.ToVector2();

            if ((_protoService?.SelectedBackground?.IsMoving() ?? false) && await _parallaxEffect.IsSupportedAsync())
            {
                _motionVisual.CenterPoint = new Vector3((float)e.NewSize.Width / 2, (float)e.NewSize.Height / 2, 0);
                _motionVisual.Scale = new Vector3(_parallaxEffect.getScale(e.NewSize.Width, e.NewSize.Height));
            }
            else
            {
                _motionVisual.CenterPoint = new Vector3(0);
                _motionVisual.Scale = new Vector3(1);
            }
        }

        public void Handle(UpdateDefaultBackground update)
        {
            this.BeginOnUIThread(() =>
            {
                if (update.ForDarkTheme == SettingsService.Current.Appearance.IsDarkTheme())
                {
                    Update(_session, _protoService.SelectedBackground, update.ForDarkTheme);
                }
            });
        }

        public void Handle(UpdateFile update)
        {
            // Most file updates belong to messages, not the wallpaper.
            if (_oldBackground?.Document?.DocumentValue?.Id != update.File.Id) return;
            this.BeginOnUIThread(() =>
            {
                var background = _oldBackground;
                if (background != null && background.UpdateFile(update.File)
                    && background.Document?.DocumentValue?.Local?.IsDownloadingCompleted == true)
                {
                    Update(_session, background, _oldDark ?? false, true);
                }
            });
        }

        public void Update(int session, IProtoService protoService, IEventAggregator aggregator)
        {
            if (_aggregator != null && !ReferenceEquals(_aggregator, aggregator)) _aggregator.Unsubscribe(this);
            _session = session;
            _protoService = protoService;
            _aggregator = aggregator;

            aggregator.Subscribe(this);
            //Update(session, settings.Wallpaper);
            Update(session, protoService.SelectedBackground, SettingsService.Current.Appearance.IsDarkTheme());
        }

        public void Detach()
        {
            _aggregator?.Unsubscribe(this);
            _aggregator = null;
            UpdateMotion(false);
        }

        private void Update(int session, Background background, bool dark, bool force = false)
        {
            if (!force && BackgroundEquals(_oldBackground, background) && _oldDark == dark)
            {
                return;
            }

            _oldBackground = background;
            _oldDark = dark;
            _wallpaperBrush = null;
            if (background != null) SetDefaultTiles(null);

            if (background == null)
            {
                UpdateMotion(false);
                UpdateBlurred(false);

                Background = null;
                _colorBackground.Opacity = 1;

                _colorBackground.Fill = null;
                SetDefaultTiles(new Uri(SettingsService.Current.Appearance.IsLightTheme()
                    ? "ms-appx:///Assets/Images/DefaultBackground.theme-light.png"
                    : "ms-appx:///Assets/Images/DefaultBackground.theme-dark.png"));
            }
            else if (background.Type is BackgroundTypeFill typeFill)
            {
                UpdateMotion(false);
                UpdateBlurred(false);

                Background = typeFill.ToBrush();
                _colorBackground.Opacity = 1;
                _colorBackground.Fill = null;
            }
            else if (background.Type is BackgroundTypePattern typePattern)
            {
                UpdateMotion(typePattern.IsMoving);
                UpdateBlurred(false);

                Background = typePattern.ToBrush();
                _colorBackground.Opacity = typePattern.Intensity / 100d;

                _colorBackground.Fill = null;
                var document = background.Document?.DocumentValue;
                if (document?.Local?.IsDownloadingCompleted == true)
                {
                    if (string.Equals(background.Document.MimeType, "application/x-tgwallpattern", StringComparison.OrdinalIgnoreCase))
                    {
                        _colorBackground.Fill = new TiledBrush { SvgSource = PlaceholderHelper.GetVectorSurface(null, document, typePattern.GetForeground()) };
                    }
                    else
                    {
                        _colorBackground.Fill = new ImageBrush { ImageSource = new BitmapImage(new Uri("file:///" + document.Local.Path)), AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center, Stretch = Stretch.UniformToFill };
                    }
                }
                else RequestBackgroundFile(document);
            }
            else if (background.Type is BackgroundTypeWallpaper typeWallpaper)
            {
                UpdateMotion(typeWallpaper.IsMoving);
                UpdateBlurred(typeWallpaper.IsBlurred);

                Background = null;
                _colorBackground.Opacity = 1;

                _colorBackground.Fill = null;
                var document = background.Document?.DocumentValue;
                if (document?.Local?.IsDownloadingCompleted != true)
                {
                    SetDefaultTiles(new Uri(dark
                        ? "ms-appx:///Assets/Images/DefaultBackground.theme-dark.png"
                        : "ms-appx:///Assets/Images/DefaultBackground.theme-light.png"));
                }
                if (background.Id == Constants.WallpaperLocalId)
                {
                    LoadLocalWallpaper(background);
                }
                else if (document?.Local?.IsDownloadingCompleted == true)
                {
                    ShowWallpaper(new BitmapImage(new Uri("file:///" + document.Local.Path)), dark);
                }
                else RequestBackgroundFile(document);
            }
        }

        private void ShowWallpaper(ImageSource image, bool dark)
        {
            // Fill the viewport in both orientations. UniformToFill preserves
            // the aspect ratio and crops the centered photo at the edges.
            SetDefaultTiles(null);
            Background = new SolidColorBrush(dark
                ? Windows.UI.Color.FromArgb(255, 20, 26, 26)
                : Windows.UI.Color.FromArgb(255, 223, 228, 232));
            _wallpaperBrush = new ImageBrush
            {
                ImageSource = image,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center,
                Stretch = Stretch.UniformToFill
            };
            _colorBackground.Fill = _wallpaperBrush;
        }

        private void RequestBackgroundFile(Telegram.Td.Api.File file)
        {
            if (file?.Local != null && file.Local.CanBeDownloaded
                && !file.Local.IsDownloadingActive && !file.Local.IsDownloadingCompleted)
            {
                _protoService?.DownloadFile(file.Id, 16);
            }
        }

        private async void LoadLocalWallpaper(Background background)
        {
            try
            {
                var access = Windows.Storage.AccessCache.StorageApplicationPermissions.FutureAccessList;
                if (string.IsNullOrEmpty(background.Name) || !access.ContainsItem(background.Name)) return;
                var file = await access.GetFileAsync(background.Name);
                using (var stream = await file.OpenReadAsync())
                {
                    var bitmap = new BitmapImage();
                    await bitmap.SetSourceAsync(stream);
                    if (!ReferenceEquals(_oldBackground, background)) return;
                    ShowWallpaper(bitmap, _oldDark ?? false);
                }
            }
            catch (Exception) { } // The stored file may have been removed or access revoked.
        }

        private bool BackgroundEquals(Background prev, Background next)
        {
            return Equals(prev, next);

            if (prev == null)
            {
                return false;
            }

            if (prev.Type is BackgroundTypeFill prevFill && next.Type is BackgroundTypeFill nextFill)
            {

            }
            else if (prev.Type is BackgroundTypePattern prevPattern && next.Type is BackgroundTypePattern nextPattern)
            {

            }
            else if (prev.Type is BackgroundTypeWallpaper prevWallpaper && next.Type is BackgroundTypeWallpaper nextWallpaper)
            {

            }
        }

        private async void UpdateMotion(bool enabled)
        {
            if (enabled && _motionAllowed && Opacity > 0 && await _parallaxEffect.IsSupportedAsync() && _motionAllowed && Opacity > 0)
            {
                _motionVisual.CenterPoint = new Vector3((float)ActualWidth / 2, (float)ActualHeight / 2, 0);
                _motionVisual.Scale = new Vector3(_parallaxEffect.getScale(ActualWidth, ActualHeight));

                await _parallaxEffect.RegisterAsync(OnParallaxChanged);
            }
            else
            {
                _motionVisual.Offset = Vector3.Zero;
                _motionVisual.CenterPoint = new Vector3(0);
                _motionVisual.Scale = new Vector3(1);

                await _parallaxEffect.UnregisterAsync(OnParallaxChanged);
            }
        }

        private void UpdateBlurred(bool enabled)
        {
            // W10M/ARM performance mode: backdrop blur is expensive and can be
            // unstable on old composition drivers. Always render the wallpaper
            // directly.
            ElementCompositionPreview.SetElementChildVisual(_imageBackground, null);

            _blurBrush?.Dispose();
            _blurBrush = null;

            _blurVisual?.Dispose();
            _blurVisual = null;
        }
    }
}
