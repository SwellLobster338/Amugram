using System;
using System.Linq;
using System.Numerics;
using System.Threading;
using Telegram.Td.Api;
using Amugram.ViewModels;
using Windows.Foundation;
using Windows.Media.Playback;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;
using Amugram.Common;

namespace Amugram.Controls
{
    public class MediaPlayerView : MediaPlayerPresenter
    {
        private MediaPlayerSurface _videoSurface;
        private CompositionSurfaceBrush _videoBrush;
        private CompositionSurfaceBrush _maskSource;
        private CompositionMaskBrush _roundMaskBrush;
        private SpriteVisual _roundVideoVisual;
        private LoadedImageSurface _circleMaskSurface;
        private UIElement _visualHost;
        private bool _usingRoundVideoSurface;
        private MediaPlayer _roundSurfacePlayer;
        private Size _roundSurfaceSize;
        private long? _videoPlayerChangedToken;
        private static int _roundMaskDiagnostics;

        private static void TraceRoundMask(int bit, string code)
        {
            int previous;
            do
            {
                previous = Volatile.Read(ref _roundMaskDiagnostics);
                if ((previous & bit) != 0) return;
            } while (Interlocked.CompareExchange(ref _roundMaskDiagnostics, previous | bit, previous) != previous);
            StartupDiagnostics.Trace(code);
        }

        public MediaPlayerView()
        {
            Loaded += MediaPlayerView_Loaded;
            Unloaded += MediaPlayerView_Unloaded;
            SizeChanged += MediaPlayerView_SizeChanged;
        }

        private void MediaPlayerView_Loaded(object sender, RoutedEventArgs e)
        {
            if (Parent is FrameworkElement host && IsVideoNoteHost(host.Tag) && !_videoPlayerChangedToken.HasValue)
                _videoPlayerChangedToken = RegisterPropertyChangedCallback(MediaPlayerProperty, OnVideoPlayerChanged);
            TryEnableRoundVideoNoteSurface();
        }

        private void MediaPlayerView_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (_roundVideoVisual != null)
                _roundVideoVisual.Size = new Vector2((float)e.NewSize.Width, (float)e.NewSize.Height);
        }

        private void OnVideoPlayerChanged(DependencyObject sender, DependencyProperty property)
        {
            ReleaseRoundVideoSurface();
            TryEnableRoundVideoNoteSurface();
        }

        private void MediaPlayerView_Unloaded(object sender, RoutedEventArgs e)
        {
            if (_videoPlayerChangedToken.HasValue)
            {
                UnregisterPropertyChangedCallback(MediaPlayerProperty, _videoPlayerChangedToken.Value);
                _videoPlayerChangedToken = null;
            }
            ReleaseRoundVideoSurface();
        }

        private void TryEnableRoundVideoNoteSurface()
        {
            if (_usingRoundVideoSurface || !(Parent is FrameworkElement host) || !IsVideoNoteHost(host.Tag))
                return;
            if (MediaPlayer == null)
            {
                TraceRoundMask(1, "video-note.mask.no_player");
                return;
            }

            var stage = 0;
            try
            {
                var compositor = ElementCompositionPreview.GetElementVisual(host).Compositor;
                stage = 1;
                _roundSurfacePlayer = MediaPlayer;
                _roundSurfacePlayer.MediaOpened += RoundVideoMediaOpened;
                _roundSurfaceSize = GetRoundSurfaceSize(_roundSurfacePlayer);
                _roundSurfacePlayer.SetSurfaceSize(_roundSurfaceSize);
                stage = 2;
                _videoSurface = MediaPlayer.GetSurface(compositor);
                stage = 3;
                _videoBrush = compositor.CreateSurfaceBrush(_videoSurface.CompositionSurface);
                _videoBrush.Stretch = CompositionStretch.UniformToFill;
                stage = 4;
                _circleMaskSurface = LoadedImageSurface.StartLoadFromUri(new Uri("ms-appx:///Assets/VideoNoteCircleMask.png"), new Size(200, 200));
                _circleMaskSurface.LoadCompleted += CircleMaskLoadCompleted;
                _maskSource = compositor.CreateSurfaceBrush(_circleMaskSurface);
                _maskSource.Stretch = CompositionStretch.UniformToFill;
                stage = 5;
                _roundMaskBrush = compositor.CreateMaskBrush();
                _roundMaskBrush.Source = _videoBrush;
                _roundMaskBrush.Mask = _maskSource;
                _roundVideoVisual = compositor.CreateSpriteVisual();
                _roundVideoVisual.Size = new Vector2((float)ActualWidth, (float)ActualHeight);
                _roundVideoVisual.Brush = _roundMaskBrush;
                _visualHost = host;
                stage = 6;
                ElementCompositionPreview.SetElementChildVisual(host, _roundVideoVisual);
                _usingRoundVideoSurface = true;
            }
            catch (Exception ex)
            {
                ReleaseRoundVideoSurface();
                TraceRoundMask(4, "video-note.mask.unavailable" + " stage=" + stage + " hresult=0x" + ex.HResult.ToString("X8"));
            }
        }

        private void CircleMaskLoadCompleted(LoadedImageSurface sender, LoadedImageSourceLoadCompletedEventArgs args)
        {
            if (!ReferenceEquals(sender, _circleMaskSurface)) return;
            sender.LoadCompleted -= CircleMaskLoadCompleted;
            if (args.Status != LoadedImageSourceLoadStatus.Success)
            {
                ReleaseRoundVideoSurface();
                TraceRoundMask(8, "video-note.mask.load_failed");
                return;
            }
            if (_usingRoundVideoSurface)
            {
                Opacity = 0;
                TraceRoundMask(2, "video-note.mask.attached");
            }
        }

        private static bool IsVideoNoteHost(object tag)
        {
            if (!(tag is MessageViewModel message)) return false;
            if (message.Content is MessageVideoNote) return true;
            var text = message.Content as MessageText;
            return text?.LinkPreview?.GetVideoNote() != null;
        }

        private void RoundVideoMediaOpened(MediaPlayer sender, object args)
        {
            var ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                if (!ReferenceEquals(sender, _roundSurfacePlayer) || _roundMaskBrush == null || _videoBrush == null) return;
                var size = GetRoundSurfaceSize(sender);
                if (size.Width == _roundSurfaceSize.Width && size.Height == _roundSurfaceSize.Height) return;
                // GetSurface uses the size set before its creation. Recreate it
                // once the decoder reports the actual video dimensions, so a
                // provisional square surface cannot retain pillarboxing.
                MediaPlayerSurface surface = null;
                CompositionSurfaceBrush brush = null;
                try
                {
                    sender.SetSurfaceSize(size);
                    surface = sender.GetSurface(_videoBrush.Compositor);
                    brush = _videoBrush.Compositor.CreateSurfaceBrush(surface.CompositionSurface);
                    brush.Stretch = CompositionStretch.UniformToFill;
                    _roundMaskBrush.Source = brush;
                    var oldBrush = _videoBrush;
                    var oldSurface = _videoSurface;
                    _videoBrush = brush;
                    _videoSurface = surface;
                    _roundSurfaceSize = size;
                    brush = null;
                    surface = null;
                    oldBrush.Dispose();
                    oldSurface?.Dispose();
                }
                catch (Exception ex)
                {
                    TraceRoundMask(16, "video-note.mask.resize_failed hresult=0x" + ex.HResult.ToString("X8"));
                }
                finally
                {
                    brush?.Dispose();
                    surface?.Dispose();
                }
            });
        }

        private static Size GetRoundSurfaceSize(MediaPlayer player)
        {
            var session = player.PlaybackSession;
            var width = session?.NaturalVideoWidth ?? 0;
            var height = session?.NaturalVideoHeight ?? 0;
            if (width == 0 || height == 0)
            {
                return new Size(640, 640);
            }

            var scale = 640d / Math.Max(width, height);
            return new Size(Math.Max(1, Math.Round(width * scale)),
                Math.Max(1, Math.Round(height * scale)));
        }

        private void ReleaseRoundVideoSurface()
        {
            if (_roundSurfacePlayer != null) _roundSurfacePlayer.MediaOpened -= RoundVideoMediaOpened;
            _roundSurfacePlayer = null;
            if (_visualHost != null)
            {
                try { ElementCompositionPreview.SetElementChildVisual(_visualHost, null); } catch { }
            }
            if (_usingRoundVideoSurface) Opacity = 1;
            _usingRoundVideoSurface = false;
            _visualHost = null;
            // These composition objects own native surfaces. Close the objects
            // created for this view when a recycled video note leaves it.
            try { _roundVideoVisual?.Dispose(); } catch { }
            _roundVideoVisual = null;
            try { _roundMaskBrush?.Dispose(); } catch { }
            _roundMaskBrush = null;
            try { _maskSource?.Dispose(); } catch { }
            _maskSource = null;
            try { _videoBrush?.Dispose(); } catch { }
            _videoBrush = null;
            try { _videoSurface?.Dispose(); } catch { }
            _videoSurface = null;
            if (_circleMaskSurface != null) _circleMaskSurface.LoadCompleted -= CircleMaskLoadCompleted;
            try { _circleMaskSurface?.Dispose(); } catch { }
            _circleMaskSurface = null;
        }

        //public MediaPlayerView()
        //{
        //    DefaultStyleKey = typeof(MediaPlayerView);
        //}

        #region Constraint

        public object Constraint
        {
            get { return (object)GetValue(ConstraintProperty); }
            set { SetValue(ConstraintProperty, value); }
        }

        public static readonly DependencyProperty ConstraintProperty =
            DependencyProperty.Register("Constraint", typeof(object), typeof(MediaPlayerView), new PropertyMetadata(null, OnConstraintChanged));

        private static void OnConstraintChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((MediaPlayerView)d).InvalidateMeasure();
        }

        #endregion

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Constraint == null)
            {
                return base.MeasureOverride(availableSize);
            }

            var availableWidth = Math.Min(availableSize.Width, Math.Min(double.IsNaN(Width) ? double.PositiveInfinity : Width, MaxWidth));
            var availableHeight = Math.Min(availableSize.Height, Math.Min(double.IsNaN(Height) ? double.PositiveInfinity : Height, MaxHeight));

            var ttl = false;
            var width = 0.0;
            var height = 0.0;

            var constraint = Constraint;
            if (constraint is MessageViewModel viewModel)
            {
                ttl = viewModel.Ttl > 0;
                constraint = viewModel.Content;
            }
            else if (constraint is Message message)
            {
                ttl = message.GetTtlCompat() > 0;
                constraint = message.Content;
            }

            #region MessageContent

            if (constraint is MessageAnimation animationMessage)
            {
                constraint = animationMessage.Animation;
            }
            else if (constraint is MessageInvoice invoiceMessage)
            {
                constraint = invoiceMessage.ProductInfo?.Photo;
            }
            else if (constraint is MessageGame gameMessage)
            {
                if (gameMessage.Game.Animation != null)
                {
                    constraint = gameMessage.Game.Animation;
                }
                else if (gameMessage.Game.Photo != null)
                {
                    constraint = gameMessage.Game.Photo;
                }
            }
            else if (constraint is MessageLocation locationMessage)
            {
                constraint = locationMessage.Location;
            }
            else if (constraint is MessagePhoto photoMessage)
            {
                constraint = photoMessage.Photo;
            }
            else if (constraint is MessageSticker stickerMessage)
            {
                constraint = stickerMessage.Sticker;
            }
            else if (constraint is MessageText textMessage)
            {
                if (textMessage?.LinkPreview?.GetAnimation() != null)
                {
                    constraint = textMessage?.LinkPreview?.GetAnimation();
                }
                else if (textMessage?.LinkPreview?.GetDocument() != null)
                {
                    constraint = textMessage?.LinkPreview?.GetDocument();
                }
                else if (textMessage?.LinkPreview?.GetPhoto() != null)
                {
                    constraint = textMessage?.LinkPreview?.GetPhoto();
                }
                else if (textMessage?.LinkPreview?.GetSticker() != null)
                {
                    constraint = textMessage?.LinkPreview?.GetSticker();
                }
                else if (textMessage?.LinkPreview?.GetVideo() != null)
                {
                    constraint = textMessage?.LinkPreview?.GetVideo();
                }
                else if (textMessage?.LinkPreview?.GetVideoNote() != null)
                {
                    constraint = textMessage?.LinkPreview?.GetVideoNote();
                }
            }
            else if (constraint is MessageVenue venueMessage)
            {
                constraint = venueMessage.Venue;
            }
            else if (constraint is MessageVideo videoMessage)
            {
                constraint = videoMessage.Video;
            }
            else if (constraint is MessageVideoNote videoNoteMessage)
            {
                constraint = videoNoteMessage.VideoNote;
            }
            else if (constraint is MessageChatChangePhoto chatChangePhoto)
            {
                constraint = chatChangePhoto.Photo;
            }

            #endregion

            #region InlineQueryResult

            if (constraint is InlineQueryResultAnimation animationResult)
            {
                constraint = animationResult.Animation;
            }
            else if (constraint is InlineQueryResultLocation locationResult)
            {
                constraint = locationResult.Location;
            }
            else if (constraint is InlineQueryResultPhoto photoResult)
            {
                constraint = photoResult.Photo;
            }
            else if (constraint is InlineQueryResultSticker stickerResult)
            {
                constraint = stickerResult.Sticker;
            }
            else if (constraint is InlineQueryResultVideo videoResult)
            {
                constraint = videoResult.Video;
            }

            #endregion

            if (constraint is Animation animation)
            {
                width = animation.Width;
                height = animation.Height;
            }
            else if (constraint is Location location)
            {
                width = 320;
                height = 200;
            }
            else if (constraint is Photo photo)
            {
                if (ttl)
                {
                    width = 240;
                    height = 240;
                }
                else
                {
                    constraint = photo.Sizes.OrderByDescending(x => x.Width).FirstOrDefault();
                }
            }
            else if (constraint is ChatPhoto chatPhoto)
            {
                constraint = chatPhoto.Sizes.OrderByDescending(x => x.Width).FirstOrDefault();
            }
            else if (constraint is Sticker sticker)
            {
                width = sticker.Width;
                height = sticker.Height;
            }
            else if (constraint is Venue venue)
            {
                width = 320;
                height = 200;
            }
            else if (constraint is Video video)
            {
                if (ttl)
                {
                    width = 240;
                    height = 240;
                }
                else
                {
                    width = video.Width;
                    height = video.Height;
                }
            }
            else if (constraint is VideoNote videoNote)
            {
                width = 200;
                height = 200;
            }

            if (constraint is PhotoSize photoSize)
            {
                width = photoSize.Width;
                height = photoSize.Height;
            }



#pragma warning disable CS0164 // This label has not been referenced
        Calculate:
#pragma warning restore CS0164 // This label has not been referenced
            if (width > availableWidth || height > availableHeight)
            {
                var ratioX = availableWidth / width;
                var ratioY = availableHeight / height;
                var ratio = Math.Min(ratioX, ratioY);

                //if (Holder != null)
                //{
                //    Holder.Width = width * ratio;
                //    Holder.Height = height * ratio;
                //}

                base.MeasureOverride(new Size(width * ratio, height * ratio));
                return new Size(width * ratio, height * ratio);
            }
            else
            {
                base.MeasureOverride(new Size(width, height));
                return new Size(width, height);
            }
        }
    }
}
