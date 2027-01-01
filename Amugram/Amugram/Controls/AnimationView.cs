using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI;
using Microsoft.Graphics.Canvas.UI.Xaml;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Common;
using Unigram.Native;
using Amugram.Views;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.Storage;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    [TemplatePart(Name = "Canvas", Type = typeof(CanvasControl))]
    [TemplatePart(Name = "Thumbnail", Type = typeof(Image))]
    public class AnimationView : Control, IPlayerView
    {
        private CanvasControl _canvas;
        private CanvasBitmap _bitmap;
        private int _canvasGeneration;

        private Image _thumbnail;
        private bool? _hideThumbnail;
        private bool _hasRenderedFrame;
        private bool _firstFrameEventRaised;
        private int _emptyFrames;
        private int _managedPresentationPending;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private int _managedPresentedVersion;
        private int _managedDrawnVersion;
        private int _managedDrawCount;
#endif
        private int _videoFrameVersion;
        private int _storyPresentationQueued;
        private int _videoInvalidatedVersion;
        private long _lastNativeFrameTimestamp;
        private readonly object _storyClockSync = new object();
        private readonly Stopwatch _storyClock = new Stopwatch();
        private long _storyClockOffsetMs;
        private long _nativeStickerSampleTime;
        private uint _nativeStickerSampleHash;
        private bool _nativeStickerSampleComplete;
        private bool _nativeStickerSecondSampleMatched;
        private Type _lastRenderErrorType;

        private static volatile string _lastDiagnostic;
        public static string LastDiagnostic => _lastDiagnostic;

        private string _source;
        private VideoAnimation _animation;

        private bool _shouldPlay;
        private bool _playbackSuppressed;

        private bool _isLoopingEnabled = true;

        private LoopThread _thread;
        private LoopThread _stickerThread;
        private LoopThread _subscribedTickThread;
        private LoopThread _subscribedInvalidateThread;
        private bool _subscribed;
        // Includes a play request waiting for the canvas or decoder.
        public bool IsPlaybackRequested => _subscribed || _shouldPlay;
        private int _rendering;
        private readonly object _nativeLifetimeSync = new object();
        private int _activeNativeOperations;
        private int _animationPixelWidth;
        private int _animationPixelHeight;
        private int _storyDisplayPixelWidth;
        private int _storyDisplayPixelHeight;
        private readonly object _nativeCleanupSync = new object();
        private readonly Queue<VideoAnimation> _pendingNativeCleanup = new Queue<VideoAnimation>();
        private bool _nativeCleanupWorkerRunning;
        private readonly object _storyFrameMetricsSync = new object();
        private long _storyFrameMetricsWindowStart;
        private int _storyDecodedFrameCount;
        private long _storyLastDecodedTimestamp;
        private long _storyMaxDecodedGap;
        private int _storySlowDecodedGaps;
        private int _storyCanvasDrawCount;
        private int _storyMetricWindows;
        private int _storyMetricsComplete;
        private const int StoryMetricWindowLimit = 15;
        private long _storyRenderAttempts;
        private long _storyRenderOverlapSkips;
        private long _storyRenderTicksTotal;
        private long _storyRenderTicksMax;
        private long _storyNativeRenderTicksTotal;
        private long _storyNativeRenderTicksMax;
        private bool _needsTemplateReload;
        private ManagedWebMDecoder _managedDecoder;
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private int _managedFallbackFrameCount;
        private int _managedFallbackProgressReported;
        private uint _managedFallbackFirstChecksum;
#endif
        private int _fallbackRequested;
        private int _fallbackGeneration;
        private readonly object _fallbackCancellationSync = new object();
        private CancellationTokenSource _fallbackCancellation;
        private readonly object _seekSync = new object();
        private long _pendingSeekMilliseconds = -1;
        private bool _seekWorkRunning;
        private bool _seekResumePlayback;

        private ICanvasResourceCreator _device;

        public AnimationView()
        {
            DefaultStyleKey = typeof(AnimationView);
            Loaded += OnLoaded;
            SizeChanged += OnPlaybackSizeChanged;
        }

        private void OnPlaybackSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!UseStoryPlaybackCadence || e.NewSize.Width <= 0 || e.NewSize.Height <= 0) return;
            double scale = 1;
            try { scale = Windows.Graphics.Display.DisplayInformation.GetForCurrentView().RawPixelsPerViewPixel; }
            catch { }
            Volatile.Write(ref _storyDisplayPixelWidth, Math.Max(1, (int)Math.Ceiling(e.NewSize.Width * scale)));
            Volatile.Write(ref _storyDisplayPixelHeight, Math.Max(1, (int)Math.Ceiling(e.NewSize.Height * scale)));
            RefreshStoryBitmapSize();
        }

        private void RefreshStoryBitmapSize()
        {
            if (!UseStoryPlaybackCadence) return;
            var width = Volatile.Read(ref _animationPixelWidth);
            var height = Volatile.Read(ref _animationPixelHeight);
            var device = _device;
            if (width <= 0 || height <= 0 || device == null) return;
            var size = GetRenderSize(width, height);
            lock (_nativeLifetimeSync)
            {
                if (_animation == null || _bitmap == null ||
                    (_bitmap.SizeInPixels.Width == size.Width && _bitmap.SizeInPixels.Height == size.Height)) return;
                try
                {
                    var previousBitmap = _bitmap;
                    _bitmap = CanvasBitmap.CreateFromBytes(device, new byte[checked(size.Width * size.Height * 4)],
                        size.Width, size.Height, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                    _ = ReleaseRetiredBitmapAsync(previousBitmap);
                }
                catch { return; }
            }
            Invalidate();
            _canvas?.Invalidate();
        }

        private (int Width, int Height) GetRenderSize(int width, int height)
        {
            if (UseStickerPlaybackBudget && width > 0 && height > 0)
            {
#if MOBILE
                var stickerScale = Math.Min(1d, Math.Min(256d / width, 256d / height));
                return (Math.Max(1, (int)Math.Round(width * stickerScale)), Math.Max(1, (int)Math.Round(height * stickerScale)));
#endif
            }
            var displayWidth = Volatile.Read(ref _storyDisplayPixelWidth);
            var displayHeight = Volatile.Read(ref _storyDisplayPixelHeight);
            if (!UseStoryPlaybackCadence || displayWidth <= 0 || displayHeight <= 0) return (width, height);
#if MOBILE
            // Story frames are converted to RGBA and uploaded on every frame.
            // Bound that work on mobile, preserving the source aspect ratio.
            var portrait = displayHeight >= displayWidth;
            displayWidth = Math.Min(displayWidth, portrait ? 540 : 960);
            displayHeight = Math.Min(displayHeight, portrait ? 960 : 540);
#endif
            var scale = Math.Min(1d, Math.Min((double)displayWidth / width, (double)displayHeight / height));
            return (Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
        }

        // Story video needs a 60 Hz render opportunity when the decoder can keep up.
        // Ordinary stickers and animations retain the lower shared cadence.
        public bool UseStoryPlaybackCadence { get; set; }
        public bool UseStickerPlaybackBudget { get; set; }
#if AMUGRAM_STICKER_BENCHMARK || AMUGRAM_STORY_BENCHMARK
        internal bool CaptureBenchmarkFrames { get; set; }
        private int _benchmarkDraws;
        private int _benchmarkLastDrawVersion;
        private int _benchmarkLastManagedVersion;
        private int _benchmarkCanvasDraws;
        private int _benchmarkTicks;
        private int _benchmarkInvalidations;
        private string _benchmarkNativeFailure;
        private int _benchmarkStoryCalls;
        private int _benchmarkStoryPositive;
        private int _benchmarkStoryLastResult;
        private long _benchmarkStoryRenderTicks;
        private long _benchmarkStoryMaxTicks;
        private long _benchmarkStoryLastPositionMs;
        private string _benchmarkStoryException;
        internal int BenchmarkDraws => Volatile.Read(ref _benchmarkDraws);
        internal int BenchmarkCanvasDraws => Volatile.Read(ref _benchmarkCanvasDraws);
        internal int BenchmarkTicks => Volatile.Read(ref _benchmarkTicks);
        internal int BenchmarkInvalidations => Volatile.Read(ref _benchmarkInvalidations);
        internal int BenchmarkNativeFrames => Volatile.Read(ref _videoFrameVersion);
        internal int BenchmarkManagedFrames => Volatile.Read(ref _managedPresentedVersion);
#if AMUGRAM_STORY_BENCHMARK
        internal bool BenchmarkSkipHevcNonReferenceFilter { get; set; }
        internal bool BenchmarkUseStoryNeon { get; set; }
        internal bool BenchmarkUseStoryScaleNeon { get; set; } = true;
        internal int BenchmarkStoryScaleNeonFrames
        {
            get
            {
                lock (_nativeLifetimeSync)
                    return _animation?.StoryScaleNeonFrames ?? 0;
            }
        }
        internal string BenchmarkNativeStoryTiming
        {
            get
            {
                lock (_nativeLifetimeSync)
                {
                    var animation = _animation;
                    if (animation == null) return "nativeTiming=unavailable";
                    var count = animation.StoryTimingSamples;
                    if (count == 0) return "nativeTimingSamples=0";
                    return string.Format(CultureInfo.InvariantCulture,
                        "nativeTimingSamples={0},decodeMs={1:F3},convertMs={2:F3},uploadMs={3:F3},hevcNonRefFilter={4},neonFrames={5}", count,
                        animation.StoryDecodeMicroseconds / (1000.0 * count),
                        animation.StoryConvertMicroseconds / (1000.0 * count),
                        animation.StoryUploadMicroseconds / (1000.0 * count), animation.StoryHevcNonReferenceFilter, animation.StoryNeonFrames);
                }
            }
        }
#endif
        internal string BenchmarkState => "subscribed=" + Volatile.Read(ref _subscribed)
            + ",suppressed=" + _playbackSuppressed + ",canvas=" + (_canvas != null)
            + ",native=" + (_animation != null) + ",managed=" + (_managedDecoder != null) + ",nativeFailure=" + _benchmarkNativeFailure
            + ",storyCalls=" + Volatile.Read(ref _benchmarkStoryCalls)
            + ",storyPositive=" + Volatile.Read(ref _benchmarkStoryPositive)
            + ",storyLastResult=" + Volatile.Read(ref _benchmarkStoryLastResult)
            + ",storyRenderMs=" + (Interlocked.Read(ref _benchmarkStoryRenderTicks) * 1000.0 / Stopwatch.Frequency).ToString("F2", CultureInfo.InvariantCulture)
            + ",storyMaxMs=" + (Interlocked.Read(ref _benchmarkStoryMaxTicks) * 1000.0 / Stopwatch.Frequency).ToString("F2", CultureInfo.InvariantCulture)
            + ",storyPositionMs=" + Interlocked.Read(ref _benchmarkStoryLastPositionMs)
            + ",storyException=" + _benchmarkStoryException;
#endif
#if DEBUG || AMUGRAM_DIAGNOSTICS
        private bool StoryMetricsEnabled => UseStoryPlaybackCadence && Volatile.Read(ref _storyMetricsComplete) == 0;
#else
        private const bool StoryMetricsEnabled = false;
#endif
        public bool HasRenderedFrame => Volatile.Read(ref _hasRenderedFrame);

        public event EventHandler FirstFrameRendered;

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!_needsTemplateReload || Template == null) return;
            var template = Template;
            Template = null;
            Template = template;
            ApplyTemplate();
        }

        //~AnimationView()
        //{
        //    Dispose();
        //}

        protected override void OnApplyTemplate()
        {
            if (UseStoryPlaybackCadence && _storyDisplayPixelWidth == 0)
            {
                // The story surface may still be collapsed while its decoder opens.
                // Window bounds provide an initial size until layout reports the surface.
                try
                {
                    var bounds = Window.Current.Bounds;
                    var scale = Windows.Graphics.Display.DisplayInformation.GetForCurrentView().RawPixelsPerViewPixel;
                    if (bounds.Width > 0 && bounds.Height > 0)
                    {
                        Volatile.Write(ref _storyDisplayPixelWidth, Math.Max(1, (int)Math.Ceiling(bounds.Width * scale)));
                        Volatile.Write(ref _storyDisplayPixelHeight, Math.Max(1, (int)Math.Ceiling(bounds.Height * scale)));
                    }
                }
                catch { }
            }
            var canvas = GetTemplateChild("Canvas") as CanvasControl;
            if (canvas == null)
            {
                return;
            }

            _canvas = canvas;
            _needsTemplateReload = false;
            _canvas.CreateResources += OnCreateResources;
            _canvas.Draw += OnDraw;
            _canvas.Unloaded += OnUnloaded;

            _thumbnail = (Image)GetTemplateChild("Thumbnail");

            OnSourceChanged(UriToPath(Source), _source);

            base.OnApplyTemplate();
        }

        public void Dispose()
        {
            Subscribe(false);
            Interlocked.Increment(ref _fallbackGeneration);
            CancelPendingManagedFallback();
            CanvasBitmap retiredBitmap;
            lock (_nativeLifetimeSync)
            {
                // Invalidate pending opens before retiring the bitmap. A recycled
                // row may keep its canvas alive after its decoder is released.
                _canvasGeneration++;
                _source = null;
                retiredBitmap = _bitmap;
                _bitmap = null;
            }
            var decoder = _managedDecoder;
            _managedDecoder = null;
            decoder?.Dispose();
#if DEBUG || AMUGRAM_DIAGNOSTICS
            Interlocked.Exchange(ref _managedFallbackFrameCount, 0);
            Interlocked.Exchange(ref _managedFallbackProgressReported, 0);
#endif
            DetachNativeAnimation();
            _hasRenderedFrame = false;
            if (_thumbnail != null) _thumbnail.Opacity = 1;
            _ = ReleaseRetiredBitmapAsync(retiredBitmap);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(sender, _canvas)) return;
            CanvasBitmap retiredBitmap;
            lock (_nativeLifetimeSync)
            {
                _canvasGeneration++;
                _needsTemplateReload = true;
                retiredBitmap = _bitmap;
                _bitmap = null;
            }
            _shouldPlay = _shouldPlay || _subscribed;
            Subscribe(false);

            _canvas.CreateResources -= OnCreateResources;
            _canvas.Draw -= OnDraw;
            _canvas.Unloaded -= OnUnloaded;
            _canvas.RemoveFromVisualTree();
            _canvas = null;

            Dispose();

            _device = null;

            DetachNativeAnimation();
            _hasRenderedFrame = false;

            _ = ReleaseRetiredBitmapAsync(retiredBitmap);
        }

        private async Task ReleaseRetiredBitmapAsync(CanvasBitmap bitmap)
        {
            if (bitmap == null) return;
            // Captured native operations own a lease until RenderSync/seek
            // returns. Never block the XAML thread waiting for those calls.
            while (HasActiveNativeOperations())
                await Task.Delay(10).ConfigureAwait(false);
            try
            {
                // Serialize disposal with Draw and managed presentation.
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () => bitmap.Dispose());
            }
            catch (Exception error)
            {
                MediaTrace.Write("decoder", "state=BITMAP_DISPOSE_" + error.GetType().Name);
            }
        }

        private void OnTick(object sender, EventArgs args)
        {
#if AMUGRAM_STICKER_BENCHMARK || AMUGRAM_STORY_BENCHMARK
            if (CaptureBenchmarkFrames) Interlocked.Increment(ref _benchmarkTicks);
#endif
            // LoopThread publishes a snapshot of handlers. A tick already in
            // flight can arrive after this view has paused or been recycled.
            if (!Volatile.Read(ref _subscribed)) return;
            try
            {
                Invalidate();
            }
            catch
            {
                _ = Dispatcher.RunIdleAsync(idle => Subscribe(false));
            }
        }

        private void OnInvalidate(object sender, EventArgs e)
        {
#if AMUGRAM_STICKER_BENCHMARK || AMUGRAM_STORY_BENCHMARK
            if (CaptureBenchmarkFrames) Interlocked.Increment(ref _benchmarkInvalidations);
#endif
            // A previously captured handler can run after unsubscription.
            if (!Volatile.Read(ref _subscribed)) return;
            if (UseStoryPlaybackCadence || UseStickerPlaybackBudget)
            {
                var version = Volatile.Read(ref _videoFrameVersion);
                if (version == _videoInvalidatedVersion) return;
                _videoInvalidatedVersion = version;
            }
            _canvas?.Invalidate();
        }

        private void QueueStoryPresentation(CanvasBitmap bitmap)
        {
            // Present completed story frames promptly, coalescing UI work.
            if (Interlocked.Exchange(ref _storyPresentationQueued, 1) != 0) return;
            try
            {
                _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    Volatile.Write(ref _storyPresentationQueued, 0);
                    if (Volatile.Read(ref _subscribed) && ReferenceEquals(bitmap, _bitmap))
                        _canvas?.Invalidate();
                });
            }
            catch { Volatile.Write(ref _storyPresentationQueued, 0); }
        }

        private static object _reusableLock = new object();
        private static byte[] _reusableBuffer;
        private const int MaxReusableBufferBytes = 256 * 1024;

        private void OnCreateResources(CanvasControl sender, CanvasCreateResourcesEventArgs args)
        {
            // Remember the Win2D device even if Source hasn't been assigned yet.
            // In message controls Source is commonly set after InitializeComponent,
            // so relying only on CreateResources meant WebM was never opened at all.
            _device = sender;

            if (!string.IsNullOrEmpty(_source))
            {
                args.TrackAsyncAction(LoadAnimationAsync(_source, sender).AsAsyncAction());
            }
        }

        private Task LoadAnimationAsync(string source, ICanvasResourceCreator device)
        {
            var canvasGeneration = Volatile.Read(ref _canvasGeneration);
            return Task.Run(() =>
            {
                if (string.IsNullOrEmpty(source) || device == null)
                {
                    return;
                }

                VideoAnimation animation;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                var storyLoadTimer = UseStoryPlaybackCadence ? Stopwatch.StartNew() : null;
#endif
                try
                {
                    // LoopThread already limits work to 25 fps. Native timestamp
                    // filtering can discard every frame of some sticker files.
#if AMUGRAM_STORY_BENCHMARK
                    animation = UseStoryPlaybackCadence && CaptureBenchmarkFrames && BenchmarkSkipHevcNonReferenceFilter
                        ? VideoAnimation.LoadFromFileStoryFilterTest(source, false, false, true)
                        : VideoAnimation.LoadFromFile(source, false, false);
#elif MOBILE
                    animation = UseStoryPlaybackCadence
                        ? VideoAnimation.LoadFromFileForStory(source, false, false)
                        : VideoAnimation.LoadFromFile(source, false, false);
#else
                    animation = VideoAnimation.LoadFromFile(source, false, false);
#endif
                }
                catch (Exception ex)
                {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    storyLoadTimer?.Stop();
#endif
                    _lastDiagnostic = "WEBM:LOAD_" + ex.GetType().Name;
                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:LOAD_FAILED");
                    RequestManagedOpenFallback(source);
                    return;
                }
#if DEBUG || AMUGRAM_DIAGNOSTICS
                storyLoadTimer?.Stop();
#endif

                if (animation == null)
                {
                    _lastDiagnostic = "WEBM:NATIVE_LOAD_NULL";
                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:NATIVE_LOAD_NULL");
                    RequestManagedOpenFallback(source);
                    return;
                }

#if AMUGRAM_STORY_BENCHMARK
                if (UseStoryPlaybackCadence && CaptureBenchmarkFrames)
                    {
                    animation.EnableStoryTiming(true);
                    animation.EnableStoryNeon(BenchmarkUseStoryNeon);
                    animation.EnableStoryScaleNeon(BenchmarkUseStoryScaleNeon);
                }
#endif

                var animationTransferred = false;
                try
                {
                    // A recycled control may have moved to another sticker while the
                    // decoder was opening the previous file.
                    if (!string.Equals(source, _source, StringComparison.OrdinalIgnoreCase) || _canvas == null)
                    {
                        return;
                    }

                    _lastDiagnostic = "WEBM:LOADED";

                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    if (UseStoryPlaybackCadence)
                    {
                        MediaTrace.Write("stories.viewer.decoder",
                            "state=opened,loadMs=" + storyLoadTimer.ElapsedMilliseconds
                            + ",threads=" + ReadDecoderProperty(animation, "DecoderThreadCount")
                            + ",activeThreadType=" + ReadDecoderProperty(animation, "ActiveDecoderThreadType")
                            + ",width=" + animation.PixelWidth
                            + ",height=" + animation.PixelHeight);
                    }
#endif

                    // Rewind after stream probing before requesting the first frame.
                    animation.SeekToMilliseconds(0, false);

                    // Keep only small initialization buffers alive. Large story frames
                    // otherwise permanently pin a LOH allocation for every later view.
                    var renderSize = GetRenderSize(animation.PixelWidth, animation.PixelHeight);
                    var bufferSize = checked(renderSize.Width * renderSize.Height * 4);
                    byte[] initialBuffer;
                    if (bufferSize > MaxReusableBufferBytes)
                    {
                        initialBuffer = new byte[bufferSize];
                    }
                    else
                    {
                        lock (_reusableLock)
                        {
                            if (_reusableBuffer == null || _reusableBuffer.Length < bufferSize)
                                _reusableBuffer = new byte[bufferSize];
                            initialBuffer = _reusableBuffer;
                        }
                    }

                    CanvasBitmap bitmap;
                    try
                    {
                        bitmap = CanvasBitmap.CreateFromBytes(device, initialBuffer, renderSize.Width, renderSize.Height, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                    }
                    catch (Exception ex)
                    {
                        _lastDiagnostic = "WEBM:BITMAP_" + ex.GetType().Name;
                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                        return;
                    }

                    VideoAnimation previous;
                    CanvasBitmap previousBitmap;
                    lock (_nativeLifetimeSync)
                    {
                        if (canvasGeneration != _canvasGeneration ||
                            !string.Equals(source, _source, StringComparison.OrdinalIgnoreCase) || _canvas == null)
                        {
                            bitmap.Dispose();
                            return;
                        }
                        previous = _animation;
                        previousBitmap = _bitmap;
                        _bitmap = bitmap;
                        _animation = animation;
                        _animationPixelWidth = animation.PixelWidth;
                        _animationPixelHeight = animation.PixelHeight;
                    }
                    _device = device;
                    animationTransferred = true;
                    _ = ReleaseRetiredBitmapAsync(previousBitmap);

                    if (previous != null && !ReferenceEquals(previous, animation))
                    {
                        QueueNativeAnimationCleanup(previous);
                    }

                    // Render a real first frame immediately. The timer will continue
                    // playback afterwards if the view is subscribed.
                    Invalidate();
                    _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
                    {
                        if (!string.Equals(source, _source, StringComparison.OrdinalIgnoreCase)) return;
                        RefreshStoryBitmapSize();
                        if (!_playbackSuppressed && (AutoPlay || _shouldPlay))
                        {
                            _shouldPlay = false;
                            Subscribe(true);
                        }
                        _canvas?.Invalidate();
                    });
                }
                catch (Exception ex)
                {
                    var stale = !string.Equals(source, _source, StringComparison.OrdinalIgnoreCase) || _canvas == null;
                    if (ex.HResult == unchecked((int)0x80004004) && stale)
                    {
                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:CANCELLED_STALE_LOAD");
                        return;
                    }
                    throw;
                }
                finally
                {
                    if (!animationTransferred)
                    {
                        try
                        {
                            animation.Stop();
                            animation.Dispose();
                        }
                        catch
                        {
                        }
                    }
                }
            });
        }

        private static string ReadDecoderProperty(VideoAnimation animation, string propertyName)
        {
            try
            {
                var property = animation.GetType().GetRuntimeProperty(propertyName);
                var value = property == null ? null : property.GetValue(animation, null);
                return value == null
                    ? "unavailable"
                    : Convert.ToString(value, CultureInfo.InvariantCulture);
            }
            catch
            {
                return "unavailable";
            }
        }

        private void OnDraw(CanvasControl sender, CanvasDrawEventArgs args)
        {
            _device = args.DrawingSession.Device;

            var pixelWidth = Volatile.Read(ref _animationPixelWidth);
            var pixelHeight = Volatile.Read(ref _animationPixelHeight);
            if (pixelWidth <= 0 || pixelHeight <= 0 || !_hasRenderedFrame)
            {
                return;
            }

            var width = (double)pixelWidth;
            var height = (double)pixelHeight;
            var x = 0d;
            var y = 0d;

            //if (width > sender.Size.Width || height > sender.Size.Height)
            {
                double ratioX = (double)sender.Size.Width / width;
                double ratioY = (double)sender.Size.Height / height;

                if (ratioX > ratioY)
                {
                    width = sender.Size.Width;
                    height *= ratioX;
                    y = (sender.Size.Height - height) / 2;
                }
                else
                {
                    width *= ratioY;
                    height = sender.Size.Height;
                    x = (sender.Size.Width - width) / 2;
                }
            }

            args.DrawingSession.DrawImage(_bitmap, new Rect(x, y, width, height));
#if AMUGRAM_STICKER_BENCHMARK || AMUGRAM_STORY_BENCHMARK
            if (CaptureBenchmarkFrames)
            {
                Interlocked.Increment(ref _benchmarkCanvasDraws);
                int version = Volatile.Read(ref _videoFrameVersion);
                int managedVersion = Volatile.Read(ref _managedPresentedVersion);
                if (version != _benchmarkLastDrawVersion || managedVersion != _benchmarkLastManagedVersion)
                {
                    _benchmarkLastDrawVersion = version;
                    _benchmarkLastManagedVersion = managedVersion;
                    Interlocked.Increment(ref _benchmarkDraws);
                }
            }
#endif
#if DEBUG || AMUGRAM_DIAGNOSTICS
            // Count distinct fallback frames actually consumed by the UI canvas.
            if (_managedDecoder != null && _managedDrawnVersion != _managedPresentedVersion)
            {
                _managedDrawnVersion = _managedPresentedVersion;
                if (++_managedDrawCount == 10)
                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:UI_DRAW_ADVANCED,frames=10");
            }
#endif
            RecordStoryFrameMetric(false);

            if (!_firstFrameEventRaised)
            {
                _firstFrameEventRaised = true;
                var handler = FirstFrameRendered;
                if (handler != null)
                {
                    _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => handler(this, EventArgs.Empty));
                }
            }

            if (_hideThumbnail == true && _thumbnail != null)
            {
                _hideThumbnail = false;
                _thumbnail.Opacity = 0;
            }
        }

        public void Invalidate()
        {
            // Source rebinding/unloading happens on the UI thread while ticks
            // come from a ThreadPool timer. Never let two native RenderSync
            // calls overlap, and render only into the bitmap paired with the
            // animation instance captured at the start of this tick.
            var renderStarted = StoryMetricsEnabled ? Stopwatch.GetTimestamp() : 0;
            if (Interlocked.Exchange(ref _rendering, 1) != 0)
            {
                RecordStoryRenderMetric(renderStarted, 0, true);
                return;
            }

            long nativeRenderTicks = 0;
            try
            {
                var managed = _managedDecoder;
                if (managed != null)
                {
                    // Next reuses its output buffer. Do not decode into it
                    // while the UI still owns the previous frame, or spend
                    // CPU converting frames that cannot be presented.
                    if (Volatile.Read(ref _managedPresentationPending) != 0) return;
                    var pixels = managed.Next(_isLoopingEnabled);
                    if (pixels != null && ReferenceEquals(managed, _managedDecoder) && _bitmap != null)
                    {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                        RecordManagedFallbackFrame(pixels);
#endif
                        RecordStoryFrameMetric(true);
                        // Win2D canvas presentation belongs to the UI thread.
                        // Coalesce pending frames so slow UI cannot accumulate work.
                        if (Interlocked.Exchange(ref _managedPresentationPending, 1) == 0)
                        {
                            var managedBitmap = _bitmap;
                            try
                            {
                                _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                                {
                                    try
                                    {
                                        if (!ReferenceEquals(managed, _managedDecoder) ||
                                            !ReferenceEquals(managedBitmap, _bitmap) || _canvas == null) return;
                                        managedBitmap.SetPixelBytes(pixels);
                                        _hasRenderedFrame = true;
                                        _hideThumbnail = true;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                                        _managedPresentedVersion++;
#endif
                                        _canvas.Invalidate();
                                    }
                                    catch (Exception error)
                                    {
                                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:UI_PRESENT_" + error.GetType().Name);
                                        if (ReferenceEquals(managed, _managedDecoder)) Pause();
                                    }
                                    finally { Volatile.Write(ref _managedPresentationPending, 0); }
                                });
                            }
                            catch { Volatile.Write(ref _managedPresentationPending, 0); throw; }
                        }
                    }
                    return;
                }
                VideoAnimation animation;
                CanvasBitmap bitmap;
                lock (_nativeLifetimeSync)
                {
                    animation = _animation;
                    bitmap = _bitmap;
                    if (animation != null) _activeNativeOperations++;
                }

                if (animation == null)
                {
                    return;
                }

                try
                {
                    if (_canvas == null || bitmap == null) return;
                    var nativeRenderStarted = StoryMetricsEnabled ? Stopwatch.GetTimestamp() : 0;
                    var rendered = UseStoryPlaybackCadence
#if AMUGRAM_STICKER_BENCHMARK || AMUGRAM_STORY_BENCHMARK
                        ? RenderBenchmarkStoryFrame(animation, bitmap, !_hasRenderedFrame && _emptyFrames == 0)
#else
                        ? animation.RenderStoryFrame(bitmap, StoryPositionMilliseconds(), !_hasRenderedFrame && _emptyFrames == 0)
#endif
                        : animation.RenderSync(bitmap, !_hasRenderedFrame && _emptyFrames == 0);
                    if (nativeRenderStarted != 0) nativeRenderTicks = Stopwatch.GetTimestamp() - nativeRenderStarted;

                    if (rendered > 0)
                    {
                        if (UseStoryPlaybackCadence || UseStickerPlaybackBudget) Interlocked.Increment(ref _videoFrameVersion);
                        Volatile.Write(ref _lastNativeFrameTimestamp, Stopwatch.GetTimestamp());
                        if (!_nativeStickerSampleComplete && !UseStoryPlaybackCadence && _isLoopingEnabled &&
                            Volatile.Read(ref _animationPixelWidth) <= 256 && Volatile.Read(ref _animationPixelHeight) <= 256 &&
                            string.Equals(Path.GetExtension(_source), ".webm", StringComparison.OrdinalIgnoreCase))
                        {
                            var now = Stopwatch.GetTimestamp();
                            if (_nativeStickerSampleTime == 0)
                            {
                                _nativeStickerSampleHash = ComputeManagedFrameChecksum(bitmap.GetPixelBytes());
                                _nativeStickerSampleTime = now;
                            }
                            else if (!_nativeStickerSecondSampleMatched && now - _nativeStickerSampleTime >= Stopwatch.Frequency * 2)
                            {
                                _nativeStickerSecondSampleMatched = ComputeManagedFrameChecksum(bitmap.GetPixelBytes()) == _nativeStickerSampleHash;
                                if (!_nativeStickerSecondSampleMatched) _nativeStickerSampleComplete = true;
                            }
                            else if (_nativeStickerSecondSampleMatched && now - _nativeStickerSampleTime >= Stopwatch.Frequency * 3)
                            {
                                _nativeStickerSampleComplete = true;
                                if (ComputeManagedFrameChecksum(bitmap.GetPixelBytes()) == _nativeStickerSampleHash)
                                    RequestManagedOpenFallback(_source);
                            }
                        }
                        _lastRenderErrorType = null;
                        RecordStoryFrameMetric(true);
                    }

                    if (!ReferenceEquals(animation, _animation) || !ReferenceEquals(bitmap, _bitmap))
                    {
                        return;
                    }

                    if (rendered > 0 && UseStoryPlaybackCadence)
                        QueueStoryPresentation(bitmap);

                    if (rendered > 0 && !_hasRenderedFrame)
                    {
                        _hasRenderedFrame = true;
                        _hideThumbnail = true;
                        _lastDiagnostic = "WEBM:RENDER_OK";
                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                    }
                    else if (rendered <= 0 && _hasRenderedFrame && _isLoopingEnabled &&
                        string.Equals(Path.GetExtension(_source), ".webm", StringComparison.OrdinalIgnoreCase))
                    {
                        // Some VP9 streams render the first frame then stop producing
                        // frames at the loop boundary. Allow normal frame pacing first.
                        var lastFrame = Volatile.Read(ref _lastNativeFrameTimestamp);
                        if (lastFrame != 0 && Stopwatch.GetTimestamp() - lastFrame > Stopwatch.Frequency * 2 &&
                            Interlocked.Exchange(ref _fallbackRequested, 1) == 0)
                        {
                            var source = _source;
                            _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
                            {
                                if (!ReferenceEquals(animation, _animation) || source != _source) return;
                                if (_playbackSuppressed) { Interlocked.Exchange(ref _fallbackRequested, 0); return; }
                                _shouldPlay = _shouldPlay || _subscribed;
                                Subscribe(false);
                                _ = LoadManagedDecoderAsync(source);
                            });
                        }
                    }
                    else if (rendered <= 0 && !_hasRenderedFrame)
                    {
                        var emptyFrames = Interlocked.Increment(ref _emptyFrames);
                        if (emptyFrames == 1)
                        {
                            _lastDiagnostic = "WEBM:RENDER_0";
                            MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                        }
#if AMUGRAM_STICKER_BENCHMARK || AMUGRAM_STORY_BENCHMARK
                        if (CaptureBenchmarkFrames && emptyFrames == 3)
                            _benchmarkNativeFailure = "stage=" + ReadDecoderProperty(animation, "LastRenderStage")
                                + ",error=" + ReadDecoderProperty(animation, "LastRenderError")
                                + ",format=" + ReadDecoderProperty(animation, "LastFrameFormat")
                                + ",frame=" + ReadDecoderProperty(animation, "LastFrameWidth") + "x" + ReadDecoderProperty(animation, "LastFrameHeight")
                                + ",output=" + ReadDecoderProperty(animation, "LastOutputWidth") + "x" + ReadDecoderProperty(animation, "LastOutputHeight");
#endif
                        if (emptyFrames == 3)
                        {
                            _lastDiagnostic = "WEBM:NO_FRAMES";
                            MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                            _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
                            {
                                if (ReferenceEquals(animation, _animation) && !_hasRenderedFrame)
                                {
                                    _shouldPlay = _shouldPlay || _subscribed;
                                    Subscribe(false);
                                }
                                if (ReferenceEquals(animation, _animation) &&
                                    !_hasRenderedFrame &&
                                    string.Equals(Path.GetExtension(_source), ".webm", StringComparison.OrdinalIgnoreCase) &&
                                    Interlocked.Exchange(ref _fallbackRequested, 1) == 0)
                                    _ = LoadManagedDecoderAsync(_source);
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    var errorType = ex.GetType();
                    if (_lastRenderErrorType != errorType)
                    {
                        _lastRenderErrorType = errorType;
                        _lastDiagnostic = "WEBM:RENDER_" + errorType.Name;
                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                    }
                    if (string.Equals(Path.GetExtension(_source), ".webm", StringComparison.OrdinalIgnoreCase) &&
                        Interlocked.Exchange(ref _fallbackRequested, 1) == 0)
                    {
                        var source = _source;
                        _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
                        {
                            if (!ReferenceEquals(animation, _animation) || source != _source) return;
                            _shouldPlay = _shouldPlay || _subscribed;
                            Subscribe(false);
                            _ = LoadManagedDecoderAsync(source);
                        });
                    }
                }
                finally
                {
                    ExitNativeOperation();
                }
            }
            finally
            {
                RecordStoryRenderMetric(renderStarted, nativeRenderTicks, false);
                Volatile.Write(ref _rendering, 0);
            }
        }

        private void OnSourceChanged(Uri newValue, Uri oldValue)
        {
            OnSourceChanged(UriToPath(newValue), UriToPath(oldValue));
        }

        private void RequestManagedOpenFallback(string source)
        {
            if (!string.Equals(Path.GetExtension(source), ".webm", StringComparison.OrdinalIgnoreCase)) return;
            _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
            {
                if (_canvas == null || !string.Equals(source, _source, StringComparison.OrdinalIgnoreCase)) return;
                if (Interlocked.Exchange(ref _fallbackRequested, 1) != 0) return;
                _shouldPlay = _shouldPlay || _subscribed;
                Subscribe(false);
                _ = LoadManagedDecoderAsync(source);
            });
        }

        private async Task LoadManagedDecoderAsync(string source)
        {
            var generation = _fallbackGeneration;
            var cancellation = new CancellationTokenSource();
            lock (_fallbackCancellationSync)
            {
                if (_fallbackCancellation != null) _fallbackCancellation.Cancel();
                _fallbackCancellation = cancellation;
            }
            var cancellationToken = cancellation.Token;
            ManagedWebMDecoder decoder = null;
            try
            {
                decoder = await Task.Run(() => new ManagedWebMDecoder(source, 200, 200, cancellationToken), cancellationToken);
                if (cancellationToken.IsCancellationRequested) return;
                var pixels = await Task.Run(() => decoder.Next(true, cancellationToken), cancellationToken);
                if (cancellationToken.IsCancellationRequested) return;
                if (pixels == null) throw new InvalidOperationException("No VP9 fallback frame");
                if (generation != _fallbackGeneration || !string.Equals(source, _source, StringComparison.OrdinalIgnoreCase) || _canvas == null) { decoder.Dispose(); return; }
                var replacementBitmap = CanvasBitmap.CreateFromBytes(_canvas, pixels, 200, 200, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                CanvasBitmap previousBitmap;
                VideoAnimation previousAnimation;
                lock (_nativeLifetimeSync)
                {
                    previousBitmap = _bitmap;
                    previousAnimation = _animation;
                    _animation = null;
                    _bitmap = replacementBitmap;
                }
                QueueNativeAnimationCleanup(previousAnimation);
                _ = ReleaseRetiredBitmapAsync(previousBitmap);
                _managedDecoder = decoder;
                decoder = null;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                BeginManagedFallbackDiagnostics(pixels);
#endif
                _hasRenderedFrame = true; _hideThumbnail = true;
                MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:FALLBACK_OK");
                // Detach clears native dimensions. The managed decoder outputs 200x200.
                DetachNativeAnimation();
                Volatile.Write(ref _animationPixelWidth, 200);
                Volatile.Write(ref _animationPixelHeight, 200);
                if (!_playbackSuppressed && (AutoPlay || _shouldPlay)) { _shouldPlay = false; Subscribe(true); }
                _canvas.Invalidate();
            }
            catch (Exception error)
            {
                if (!cancellationToken.IsCancellationRequested)
                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:FALLBACK_" + error.GetType().Name + ",error=" + error.Message);
            }
            finally
            {
                decoder?.Dispose();
                lock (_fallbackCancellationSync)
                {
                    if (ReferenceEquals(_fallbackCancellation, cancellation)) _fallbackCancellation = null;
                }
                cancellation.Dispose();
            }
        }

#if DEBUG || AMUGRAM_DIAGNOSTICS
        private void BeginManagedFallbackDiagnostics(byte[] firstFrame)
        {
            _managedDrawCount = 0;
            _managedFallbackFirstChecksum = ComputeManagedFrameChecksum(firstFrame);
            Interlocked.Exchange(ref _managedFallbackProgressReported, 0);
            Interlocked.Exchange(ref _managedFallbackFrameCount, 1);
        }

        private void RecordManagedFallbackFrame(byte[] pixels)
        {
            // Hash only the first and tenth decoded frames, then emit one bounded
            // diagnostic. At 200x200 this is a small one-off cost per fallback.
            var frameCount = Interlocked.Increment(ref _managedFallbackFrameCount);
            if (frameCount != 10 || Interlocked.Exchange(ref _managedFallbackProgressReported, 1) != 0)
            {
                return;
            }

            var changed = ComputeManagedFrameChecksum(pixels) != _managedFallbackFirstChecksum;
            var state = changed ? "WEBM:FALLBACK_ADVANCED" : "WEBM:FALLBACK_STALLED";
            MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + state + ",frames=10,changed=" + changed.ToString().ToLowerInvariant());
        }
#endif

        private static uint ComputeManagedFrameChecksum(byte[] pixels)
        {
            unchecked
            {
                uint hash = 2166136261;
                if (pixels == null) return hash;
                for (var index = 0; index < pixels.Length; index++)
                {
                    hash ^= pixels[index];
                    hash *= 16777619;
                }
                return hash;
            }
        }

        private void CancelPendingManagedFallback()
        {
            lock (_fallbackCancellationSync)
            {
                var cancellation = _fallbackCancellation;
                _fallbackCancellation = null;
                if (cancellation != null) cancellation.Cancel();
            }
        }

        private void OnSourceChanged(string newValue, string oldValue)
        {
            var canvas = _canvas;
            if (canvas == null)
            {
                return;
            }

            if (newValue == null)
            {
                //canvas.Paused = true;
                //canvas.ResetElapsedTime();
                Subscribe(false);

                Dispose();
                DetachNativeAnimation();
                return;
            }

            if (string.Equals(newValue, oldValue, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(newValue, _source, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            _hasRenderedFrame = false;
            _firstFrameEventRaised = false;
            _hideThumbnail = false;
            _emptyFrames = 0;
            _nativeStickerSampleTime = 0;
            _nativeStickerSampleComplete = false;
            _nativeStickerSecondSampleMatched = false;
            _lastRenderErrorType = null;
            _fallbackRequested = 0;
            Interlocked.Increment(ref _fallbackGeneration);
            CancelPendingManagedFallback();
            var managedDecoder = _managedDecoder;
            _managedDecoder = null;
            managedDecoder?.Dispose();
            if (_thumbnail != null)
            {
                _thumbnail.Opacity = 1;
            }

            DetachNativeAnimation();

            _source = newValue;
            if (UseStoryPlaybackCadence) {
                lock (_storyClockSync) { _storyClock.Reset(); _storyClockOffsetMs = 0; }
            }
            ResetStoryFrameMetrics();

            // Keep the requested playback state, but don't tick the animation
            // loop while the decoder is still opening. A failed/null decoder
            // never reaches the success callback that starts playback.
            _shouldPlay = _shouldPlay || _subscribed;
            Subscribe(false);

            var device = _device;
            if (device != null)
            {
                _ = LoadAnimationAsync(newValue, device);
            }
        }

        private void DetachNativeAnimation()
        {
            VideoAnimation animation;
            lock (_nativeLifetimeSync)
            {
                animation = _animation;
                _animation = null;
                Volatile.Write(ref _animationPixelWidth, 0);
                Volatile.Write(ref _animationPixelHeight, 0);
            }
            QueueNativeAnimationCleanup(animation);
        }

        private void ExitNativeOperation()
        {
            lock (_nativeLifetimeSync)
            {
                _activeNativeOperations--;
            }
        }

        private void QueueNativeAnimationCleanup(VideoAnimation animation)
        {
            if (animation == null) return;

            var startWorker = false;
            lock (_nativeCleanupSync)
            {
                _pendingNativeCleanup.Enqueue(animation);
                if (!_nativeCleanupWorkerRunning)
                {
                    _nativeCleanupWorkerRunning = true;
                    startWorker = true;
                }
            }

            if (startWorker)
            {
                _ = Task.Run(ProcessNativeCleanupQueueAsync);
            }
        }

        private async Task ProcessNativeCleanupQueueAsync()
        {
            while (true)
            {
                // Native operations acquire a lease before capturing the decoder.
                // Detachment blocks new leases for this instance; wait for every
                // admitted render/seek call before releasing it off the UI thread.
                while (HasActiveNativeOperations())
                {
                    await Task.Delay(10).ConfigureAwait(false);
                }

                VideoAnimation animation;
                lock (_nativeCleanupSync)
                {
                    if (_pendingNativeCleanup.Count == 0)
                    {
                        _nativeCleanupWorkerRunning = false;
                        return;
                    }
                    animation = _pendingNativeCleanup.Dequeue();
                }

                try
                {
                    animation.Stop();
                    (animation as IDisposable)?.Dispose();
                }
                catch (Exception ex)
                {
                    MediaTrace.Write("decoder", "state=NATIVE_DISPOSE_" + ex.GetType().Name);
                }
            }
        }

        private bool HasActiveNativeOperations()
        {
            lock (_nativeLifetimeSync)
            {
                return _activeNativeOperations != 0;
            }
        }

        [Conditional("DEBUG"), Conditional("AMUGRAM_DIAGNOSTICS")]
        private void ResetStoryFrameMetrics()
        {
            if (!UseStoryPlaybackCadence) return;
            lock (_storyFrameMetricsSync)
            {
                _storyFrameMetricsWindowStart = 0;
                _storyMetricWindows = 0;
                Volatile.Write(ref _storyMetricsComplete, 0);
                _storyDecodedFrameCount = 0;
                _storyLastDecodedTimestamp = 0;
                _storyMaxDecodedGap = 0;
                _storySlowDecodedGaps = 0;
                _storyCanvasDrawCount = 0;
                Interlocked.Exchange(ref _storyRenderAttempts, 0);
                Interlocked.Exchange(ref _storyRenderOverlapSkips, 0);
                Interlocked.Exchange(ref _storyRenderTicksTotal, 0);
                Interlocked.Exchange(ref _storyRenderTicksMax, 0);
                Interlocked.Exchange(ref _storyNativeRenderTicksTotal, 0);
                Interlocked.Exchange(ref _storyNativeRenderTicksMax, 0);
            }
        }

        [Conditional("DEBUG"), Conditional("AMUGRAM_DIAGNOSTICS")]
        private void RecordStoryRenderMetric(long renderStarted, long nativeRenderTicks, bool overlapSkipped)
        {
            if (!StoryMetricsEnabled) return;

            var renderTicks = overlapSkipped || renderStarted == 0 ? 0 : Stopwatch.GetTimestamp() - renderStarted;
            Interlocked.Increment(ref _storyRenderAttempts);
            if (overlapSkipped) Interlocked.Increment(ref _storyRenderOverlapSkips);
            Interlocked.Add(ref _storyRenderTicksTotal, renderTicks);
            Interlocked.Add(ref _storyNativeRenderTicksTotal, nativeRenderTicks);
            UpdateMaximum(ref _storyRenderTicksMax, renderTicks);
            UpdateMaximum(ref _storyNativeRenderTicksMax, nativeRenderTicks);
        }

        private static void UpdateMaximum(ref long maximum, long value)
        {
            var current = Interlocked.Read(ref maximum);
            while (value > current)
            {
                var previous = Interlocked.CompareExchange(ref maximum, value, current);
                if (previous == current) return;
                current = previous;
            }
        }

        private static string FormatStoryRenderMetrics(long attempts, long overlapSkips, long renderTicksTotal,
            long renderTicksMax, long nativeRenderTicksTotal, long nativeRenderTicksMax)
        {
            var renderTotalMs = renderTicksTotal * 1000.0 / Stopwatch.Frequency;
            var renderMaximumMs = renderTicksMax * 1000.0 / Stopwatch.Frequency;
            var nativeTotalMs = nativeRenderTicksTotal * 1000.0 / Stopwatch.Frequency;
            var nativeMaximumMs = nativeRenderTicksMax * 1000.0 / Stopwatch.Frequency;
            return ",renderAttempts=" + attempts.ToString(CultureInfo.InvariantCulture)
                + ",renderOverlapSkips=" + overlapSkips.ToString(CultureInfo.InvariantCulture)
                + ",renderTotalMs=" + renderTotalMs.ToString("F2", CultureInfo.InvariantCulture)
                + ",renderMaxMs=" + renderMaximumMs.ToString("F2", CultureInfo.InvariantCulture)
                + ",nativeRenderTotalMs=" + nativeTotalMs.ToString("F2", CultureInfo.InvariantCulture)
                + ",nativeRenderMaxMs=" + nativeMaximumMs.ToString("F2", CultureInfo.InvariantCulture);
        }

        [Conditional("DEBUG"), Conditional("AMUGRAM_DIAGNOSTICS")]
        private void RecordStoryFrameMetric(bool decodedFrame)
        {
            if (!StoryMetricsEnabled) return;

            string sample = null;
            var now = Stopwatch.GetTimestamp();
            lock (_storyFrameMetricsSync)
            {
                if (!StoryMetricsEnabled) return;
                if (_storyFrameMetricsWindowStart == 0)
                {
                    _storyFrameMetricsWindowStart = now;
                }

                if (decodedFrame)
                {
                    _storyDecodedFrameCount++;
                    if (_storyLastDecodedTimestamp != 0)
                    {
                        var gap = now - _storyLastDecodedTimestamp;
                        if (gap > _storyMaxDecodedGap) _storyMaxDecodedGap = gap;
                        if (gap > Stopwatch.Frequency / 30) _storySlowDecodedGaps++;
                    }
                    _storyLastDecodedTimestamp = now;
                }
                else
                {
                    _storyCanvasDrawCount++;
                }

                var elapsed = now - _storyFrameMetricsWindowStart;
                if (elapsed < Stopwatch.Frequency) return;

                var seconds = (double)elapsed / Stopwatch.Frequency;
                var decodeFps = (_storyDecodedFrameCount / seconds).ToString("F1", CultureInfo.InvariantCulture);
                var canvasFps = (_storyCanvasDrawCount / seconds).ToString("F1", CultureInfo.InvariantCulture);
                var attempts = Interlocked.Exchange(ref _storyRenderAttempts, 0);
                var overlapSkips = Interlocked.Exchange(ref _storyRenderOverlapSkips, 0);
                var renderTicksTotal = Interlocked.Exchange(ref _storyRenderTicksTotal, 0);
                var renderTicksMax = Interlocked.Exchange(ref _storyRenderTicksMax, 0);
                var nativeRenderTicksTotal = Interlocked.Exchange(ref _storyNativeRenderTicksTotal, 0);
                var nativeRenderTicksMax = Interlocked.Exchange(ref _storyNativeRenderTicksMax, 0);
                sample = "decodeFps=" + decodeFps + ",canvasDrawFps=" + canvasFps
                    + ",decodeMaxGapMs=" + (_storyMaxDecodedGap * 1000.0 / Stopwatch.Frequency).ToString("F2", CultureInfo.InvariantCulture)
                    + ",decodeGapsOver33ms=" + _storySlowDecodedGaps.ToString(CultureInfo.InvariantCulture)
                    + ",windowMs=" + ((long)(seconds * 1000)).ToString(CultureInfo.InvariantCulture)
                    + FormatStoryRenderMetrics(attempts, overlapSkips, renderTicksTotal, renderTicksMax,
                        nativeRenderTicksTotal, nativeRenderTicksMax);

                _storyFrameMetricsWindowStart = now;
                _storyDecodedFrameCount = 0;
                _storyLastDecodedTimestamp = 0;
                _storyMaxDecodedGap = 0;
                _storySlowDecodedGaps = 0;
                _storyCanvasDrawCount = 0;
                if (++_storyMetricWindows >= StoryMetricWindowLimit)
                    Volatile.Write(ref _storyMetricsComplete, 1);
            }

            if (sample != null)
            {
                MediaTrace.Write("stories.viewer.fps", sample);
            }
        }

        public void Play()
        {
            _playbackSuppressed = false;
            lock (_seekSync)
            {
                _seekResumePlayback = true;
            }
            MediaTrace.Write("player.play", "player=" + GetHashCode() + ",canvas=" + (_canvas != null) + ",animation=" + (_animation != null));
            var canvas = _canvas;
            if (canvas == null)
            {
                _shouldPlay = true;
                return;
            }

            var animation = _animation;
            if (animation == null && _managedDecoder == null)
            {
                _shouldPlay = true;
                return;
            }

            _shouldPlay = false;

            //canvas.Paused = false;
            Subscribe(true);
            //OnInvalidate();
        }

        public void Pause()
        {
            _playbackSuppressed = true;
            lock (_seekSync)
            {
                _seekResumePlayback = false;
            }
            _shouldPlay = false;
            var canvas = _canvas;
            if (canvas == null)
            {
                //_source = newValue;
                return;
            }

            //canvas.Paused = true;
            //canvas.ResetElapsedTime();
            Subscribe(false);
        }

        public void SeekToMilliseconds(long milliseconds)
        {
            VideoAnimation animation;
            var startWorker = false;
            var resumePlayback = false;
            lock (_nativeLifetimeSync)
            {
                animation = _animation;
                if (animation == null) return;

                lock (_seekSync)
                {
                    _pendingSeekMilliseconds = Math.Max(0, milliseconds);
                    if (!_seekWorkRunning)
                    {
                        _seekWorkRunning = true;
                        _activeNativeOperations++;
                        _seekResumePlayback = _subscribed || _shouldPlay;
                        _shouldPlay = false;
                        resumePlayback = _seekResumePlayback;
                        startWorker = true;
                    }
                }
            }

            if (!startWorker) return;
            Subscribe(false);

            _ = Task.Run(() =>
            {
                long targetForStoryClock = 0;
                try
                {
                    while (true)
                    {
                        long target;
                        lock (_seekSync)
                        {
                            target = _pendingSeekMilliseconds;
                            _pendingSeekMilliseconds = -1;
                            if (target < 0)
                            {
                                _seekWorkRunning = false;
                                resumePlayback = _seekResumePlayback;
                                break;
                            }
                        }

                        try
                        {
                            animation.PrepareToSeek();
                            animation.SeekToMilliseconds(target, false);
                            targetForStoryClock = target;
                        }
                        catch (Exception ex)
                        {
                            MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=SEEK_" + ex.GetType().Name);
                        }
                    }
                }
                finally
                {
                    ExitNativeOperation();
                }

                _ = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
                {
                    if (!ReferenceEquals(animation, _animation)) return;
                    if (UseStoryPlaybackCadence)
                    {
                        lock (_storyClockSync)
                        {
                            _storyClock.Reset();
                            _storyClockOffsetMs = Math.Max(0, targetForStoryClock);
                        }
                    }
                    Invalidate();
                    _canvas?.Invalidate();
                    lock (_seekSync)
                    {
                        if (resumePlayback && _seekResumePlayback) Subscribe(true);
                    }
                });
            });
        }

#if AMUGRAM_STICKER_BENCHMARK || AMUGRAM_STORY_BENCHMARK
        private int RenderBenchmarkStoryFrame(VideoAnimation animation, CanvasBitmap bitmap, bool first)
        {
            if (!CaptureBenchmarkFrames)
                return animation.RenderStoryFrame(bitmap, StoryPositionMilliseconds(), first);

            var position = StoryPositionMilliseconds();
            Interlocked.Exchange(ref _benchmarkStoryLastPositionMs, (long)position);
            Interlocked.Increment(ref _benchmarkStoryCalls);
            var started = Stopwatch.GetTimestamp();
            try
            {
                var result = animation.RenderStoryFrame(bitmap, position, first);
                Volatile.Write(ref _benchmarkStoryLastResult, result);
                if (result > 0) Interlocked.Increment(ref _benchmarkStoryPositive);
                return result;
            }
            catch (Exception ex)
            {
                _benchmarkStoryException = ex.GetType().Name;
                throw;
            }
            finally
            {
                var elapsed = Stopwatch.GetTimestamp() - started;
                Interlocked.Add(ref _benchmarkStoryRenderTicks, elapsed);
                UpdateMaximum(ref _benchmarkStoryMaxTicks, elapsed);
            }
        }
#endif
        private double StoryPositionMilliseconds()
        {
            lock (_storyClockSync) return _storyClockOffsetMs + _storyClock.Elapsed.TotalMilliseconds;
        }

        private void Subscribe(bool subscribe)
        {
            // Play/Pause may be repeated by viewport updates. Reattaching the
            // same handlers rebuilds shared snapshots and restarts the timer.
            if (Volatile.Read(ref _subscribed) == subscribe) return;

            if (UseStoryPlaybackCadence)
            {
                lock (_storyClockSync)
                {
                    if (subscribe) _storyClock.Start();
                    else _storyClock.Stop();
                }
            }
            var oldTickThread = _subscribedTickThread;
            var oldInvalidateThread = _subscribedInvalidateThread;
            // Stop captured callbacks before removing them from the shared loop.
            Volatile.Write(ref _subscribed, subscribe);
            _subscribedTickThread = null;
            _subscribedInvalidateThread = null;
            if (oldTickThread != null) oldTickThread.Tick -= OnTick;
            if (oldInvalidateThread != null) oldInvalidateThread.Invalidate -= OnInvalidate;

            if (subscribe)
            {
                Volatile.Write(ref _lastNativeFrameTimestamp, Stopwatch.GetTimestamp());
                // Static thumbnails never need a playback timer or a pool slot.
                if (!UseStoryPlaybackCadence && !UseStickerPlaybackBudget && _thread == null)
                {
                    _thread = LoopThreadPool.Animations.Get();
                }
                // Spread sticker decoding over the bounded pool; keep Canvas invalidation on the UI timer.
                if (UseStickerPlaybackBudget && !UseStoryPlaybackCadence && _stickerThread == null)
                    _stickerThread = LoopThreadPool.Stickers.Get();
                var tickThread = UseStoryPlaybackCadence ? LoopThread.Stories : UseStickerPlaybackBudget ? _stickerThread : _thread;
                var invalidateThread = UseStoryPlaybackCadence ? LoopThread.Stories : UseStickerPlaybackBudget ? LoopThread.Stickers : LoopThread.Animations;
                tickThread.Tick += OnTick;
                if (!UseStoryPlaybackCadence) invalidateThread.Invalidate += OnInvalidate;
                _subscribedTickThread = tickThread;
                _subscribedInvalidateThread = UseStoryPlaybackCadence ? null : invalidateThread;
            }
        }

        private string UriToPath(Uri uri)
        {
            if (uri == null)
            {
                return null;
            }

            switch (uri.Scheme)
            {
                case "ms-appx":
                    return Path.Combine(uri.Segments.Select(x => x.Trim('/')).ToArray());
                case "ms-appdata":
                    switch (uri.Host)
                    {
                        case "local":
                            return Path.Combine(new[] { ApplicationData.Current.LocalFolder.Path }.Union(uri.Segments.Select(x => x.Trim('/'))).ToArray());
                        case "temp":
                            return Path.Combine(new[] { ApplicationData.Current.TemporaryFolder.Path }.Union(uri.Segments.Select(x => x.Trim('/'))).ToArray());
                    }
                    break;
                case "file":
                    return uri.LocalPath;
            }

            return null;
        }

        #region IsLoopingEnabled

        public bool IsLoopingEnabled
        {
            get { return (bool)GetValue(IsLoopingEnabledProperty); }
            set { SetValue(IsLoopingEnabledProperty, value); }
        }

        public static readonly DependencyProperty IsLoopingEnabledProperty =
            DependencyProperty.Register("IsLoopingEnabled", typeof(bool), typeof(AnimationView), new PropertyMetadata(true, OnLoopingEnabledChanged));

        private static void OnLoopingEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((AnimationView)d)._isLoopingEnabled = (bool)e.NewValue;
        }

        #endregion

        #region AutoPlay

        public bool AutoPlay
        {
            get { return (bool)GetValue(AutoPlayProperty); }
            set { SetValue(AutoPlayProperty, value); }
        }

        public static readonly DependencyProperty AutoPlayProperty =
            DependencyProperty.Register("AutoPlay", typeof(bool), typeof(AnimationView), new PropertyMetadata(true));

        #endregion

        #region Source

        public Uri Source
        {
            get { return (Uri)GetValue(SourceProperty); }
            set { SetValue(SourceProperty, value); }
        }

        public static readonly DependencyProperty SourceProperty =
            DependencyProperty.Register("Source", typeof(Uri), typeof(AnimationView), new PropertyMetadata(null, OnSourceChanged));

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var view = (AnimationView)d;
            view._playbackSuppressed = false;
            view.OnSourceChanged((Uri)e.NewValue, (Uri)e.OldValue);
        }

        #endregion

        #region Thumbnail

        public ImageSource Thumbnail
        {
            get { return (ImageSource)GetValue(ThumbnailProperty); }
            set { SetValue(ThumbnailProperty, value); }
        }

        public static readonly DependencyProperty ThumbnailProperty =
            DependencyProperty.Register("Thumbnail", typeof(ImageSource), typeof(AnimationView), new PropertyMetadata(null));

        #endregion

    }
}
