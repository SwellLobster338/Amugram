using System;
using System.Threading.Tasks;
using Amugram.Common;
using Windows.Graphics.Imaging;
using Windows.Media.Editing;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls
{
    public partial class VideoTimelineControl
    {
        public static readonly DependencyProperty TrimRightProperty = DependencyProperty.Register(
            "TrimRight", typeof(TimeSpan?), typeof(VideoTimelineControl), new PropertyMetadata(default(TimeSpan?)));

        public TimeSpan? TrimRight
        {
            get { return (TimeSpan?)GetValue(TrimRightProperty); }
            set { SetValue(TrimRightProperty, value); }
        }

        public static readonly DependencyProperty TrimLeftProperty = DependencyProperty.Register(
            "TrimLeft", typeof(TimeSpan?), typeof(VideoTimelineControl), new PropertyMetadata(default(TimeSpan?)));

        public TimeSpan? TrimLeft
        {
            get { return (TimeSpan?)GetValue(TrimLeftProperty); }
            set { SetValue(TrimLeftProperty, value); }
        }

        public event EventHandler<ThumbnailChangedEventArgs> ThumbnailChanged;
        protected virtual void RaiseThumbnailChanged(ThumbnailChangedEventArgs e)
        {
            ThumbnailChanged?.Invoke(this, e);
        }

        public static readonly DependencyProperty FileProperty = DependencyProperty.Register(
            "File", typeof(StorageFile), typeof(VideoTimelineControl), new PropertyMetadata(default(StorageFile), OnFileChanged));

        private static void OnFileChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var control = d as VideoTimelineControl;
            if (control != null)
            {
                control.OnFileChangedInternal(e.NewValue as StorageFile);
            }
        }

        private VideoProperties _videoProperties;

        private void OnFileChangedInternal(StorageFile storageFile)
        {
            Photos.Children.Clear();
            LeftTransform.X = -MaxTranslateX;
            LeftOpacityBorderTransform.X = -468;
            Left.IsHitTestVisible = false;
            RightTransform.X = MaxTranslateX;
            RightOpacityBorderTransform.X = 468;
            Right.IsHitTestVisible = false;
            _videoProperties = null;
            _composition = null;
            TrimRight = null;
            TrimLeft = null;
            _lastPosition = null;
            _isManipulating = false;

            var generation = ++_thumbnailGeneration;
            if (storageFile != null && IsLoaded)
                _ = LoadThumbnailsAsync(storageFile, generation);
        }

        private int _thumbnailGeneration;

        private async Task LoadThumbnailsAsync(StorageFile storageFile, int generation)
        {
            bool IsCurrent() => generation == _thumbnailGeneration && IsLoaded && ReferenceEquals(File, storageFile);
            try
            {
                // Debounce rapidly replaced files before opening a native decoder.
                await Task.Delay(1000);
                if (!IsCurrent()) return;
                var properties = await storageFile.Properties.GetVideoPropertiesAsync();
                if (!IsCurrent() || properties == null || properties.Width == 0 || properties.Height == 0) return;
                var clip = await MediaClip.CreateFromFileAsync(storageFile);
                if (!IsCurrent()) return;
                var composition = new MediaComposition();
                composition.Clips.Add(clip);
                _videoProperties = properties;
                _composition = composition;
                Left.IsHitTestVisible = true;
                Right.IsHitTestVisible = true;

                var scaleFactor = 100.0 / Math.Min(properties.Width, properties.Height);
                var normal = properties.Orientation == VideoOrientation.Normal || properties.Orientation == VideoOrientation.Rotate180;
                var width = (int)((normal ? properties.Width : properties.Height) * scaleFactor);
                var height = (int)((normal ? properties.Height : properties.Width) * scaleFactor);
                for (var i = 0; i < 9 && IsCurrent(); i++)
                {
                    var timestamp = new TimeSpan(properties.Duration.Ticks / 9 * i);
                    using (var photo = await composition.GetThumbnailAsync(timestamp, width, height, VideoFramePrecision.NearestKeyFrame))
                    {
                        if (!IsCurrent()) return;
                        var bitmap = new BitmapImage();
                        await bitmap.SetSourceAsync(photo);
                        if (!IsCurrent()) return;
                        Photos.Children.Add(new Image { Source = bitmap, Stretch = Stretch.UniformToFill, Width = 50, Height = 48 });
                    }
                }
            }
            catch (Exception ex)
            {
                if (IsCurrent()) MediaTrace.Write("timeline", "state=THUMBNAILS_" + ex.GetType().Name);
            }
        }

        public StorageFile File
        {
            get { return (StorageFile)GetValue(FileProperty); }
            set { SetValue(FileProperty, value); }
        }

        public VideoTimelineControl()
        {
            InitializeComponent();

            SizeChanged += OnSizeChanged;
            Loaded += (o, e) =>
            {
                if (File != null) OnFileChangedInternal(File);
            };

            Unloaded += (o, e) =>
            {
                ++_thumbnailGeneration;
                _composition = null;
                _videoProperties = null;
                Photos.Children.Clear();
                _isManipulating = false;
            };
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            foreach (Image element in Photos.Children)
            {
                element.Width = LayoutRoot.ActualWidth / 9;
            }
        }

        private MediaComposition _composition;

        private const double MaxTranslateX = 234;

        private void Left_OnManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
        {
            LeftTransform.X += e.Delta.Translation.X;
            if (LeftTransform.X <= -MaxTranslateX) LeftTransform.X = -MaxTranslateX;
            if (LeftTransform.X >= RightTransform.X - (Left.ActualWidth + Right.ActualWidth) / 2) LeftTransform.X = RightTransform.X - (Left.ActualWidth + Right.ActualWidth) / 2;

            LeftOpacityBorderTransform.X = LeftTransform.X - (468 - MaxTranslateX);

            var trimLeft = new TimeSpan((long)((LeftTransform.X + MaxTranslateX) / (2 * MaxTranslateX) * _videoProperties.Duration.Ticks));
            if (trimLeft.Ticks < 0)
            {
                trimLeft = TimeSpan.Zero;
            }

            SetThumbnailPosition(trimLeft);

            TrimLeft = trimLeft;
        }

        private void Right_OnManipulationDelta(object sender, ManipulationDeltaRoutedEventArgs e)
        {
            RightTransform.X += e.Delta.Translation.X;
            if (RightTransform.X >= MaxTranslateX) RightTransform.X = MaxTranslateX;
            if (RightTransform.X <= LeftTransform.X + (Left.ActualWidth + Right.ActualWidth) / 2) RightTransform.X = LeftTransform.X + (Left.ActualWidth + Right.ActualWidth) / 2;

            RightOpacityBorderTransform.X = RightTransform.X + (468 - MaxTranslateX);

            var trimRight = new TimeSpan((long)((RightTransform.X + MaxTranslateX) / (2 * MaxTranslateX) * _videoProperties.Duration.Ticks));
            if (trimRight.Ticks >= _videoProperties.Duration.Ticks)
            {
                trimRight = new TimeSpan(_videoProperties.Duration.Ticks - 1);
            }
            SetThumbnailPosition(trimRight);

            TrimRight = trimRight;
        }

        private TimeSpan? _lastPosition;

        private bool _isManipulating;

        private void SetThumbnailPosition(TimeSpan position)
        {
            _lastPosition = position;
        }

        private void Slider_OnManipulationStarted(object sender, ManipulationStartedRoutedEventArgs e)
        {
            _isManipulating = true;

            Task.Run(async () =>
            {
                TimeSpan processedPosition;
                while (_isManipulating)
                {
                    var position = _lastPosition;
                    if (position != null && processedPosition != position)
                    {
                        var thumbnailWidth = _videoProperties.Orientation == VideoOrientation.Normal || _videoProperties.Orientation == VideoOrientation.Rotate180 ? (int)_videoProperties.Width : (int)_videoProperties.Height;
                        var thumbnailHeight = _videoProperties.Orientation == VideoOrientation.Normal || _videoProperties.Orientation == VideoOrientation.Rotate180 ? (int)_videoProperties.Height : (int)_videoProperties.Width;
                        var photo = await _composition.GetThumbnailAsync(position.Value,
                            thumbnailWidth,
                            thumbnailHeight,
                            VideoFramePrecision.NearestFrame);

                        processedPosition = position.Value;
                        await Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                         {
                             RaiseThumbnailChanged(new ThumbnailChangedEventArgs { Thumbnail = photo });
                         });
                    }

                    //#if DEBUG
                    //                    VibrateController.Default.Start(TimeSpan.FromMilliseconds(50));
                    //#endif
                }
            });
        }

        private void Slider_OnManipulationCompleted(object sender, ManipulationCompletedRoutedEventArgs e)
        {
            _isManipulating = false;
        }
    }

    public class ThumbnailChangedEventArgs : System.EventArgs
    {
        public ImageStream Thumbnail { get; set; }
    }
}
