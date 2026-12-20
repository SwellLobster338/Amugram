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

        private Image _thumbnail;
        private bool? _hideThumbnail;
        private bool _hasRenderedFrame;
        private bool _firstFrameEventRaised;
        private int _emptyFrames;

        private static volatile string _lastDiagnostic;
        public static string LastDiagnostic => _lastDiagnostic;

        private string _source;
        private VideoAnimation _animation;

        private bool _shouldPlay;
        private bool _playbackSuppressed;

        private bool _isLoopingEnabled = true;

        private LoopThread _thread = LoopThreadPool.Animations.Get();
        private LoopThread _subscribedTickThread;
        private LoopThread _subscribedInvalidateThread;
        private bool _subscribed;
        private int _rendering;
        private readonly object _nativeLifetimeSync = new object();
        private int _activeNativeOperations;
        private int _animationPixelWidth;
        private int _animationPixelHeight;
        private readonly object _nativeCleanupSync = new object();
        private readonly Queue<VideoAnimation> _pendingNativeCleanup = new Queue<VideoAnimation>();
        private bool _nativeCleanupWorkerRunning;
        private readonly object _storyFrameMetricsSync = new object();
        private long _storyFrameMetricsWindowStart;
        private int _storyDecodedFrameCount;
        private int _storyCanvasDrawCount;
        private bool _needsTemplateReload;
        private ManagedWebMDecoder _managedDecoder;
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
        }

        // Story video needs a 60 Hz render opportunity when the decoder can keep up.
        // Ordinary stickers and animations retain the lower shared cadence.
        public bool UseStoryPlaybackCadence { get; set; }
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
            Interlocked.Increment(ref _fallbackGeneration);
            CancelPendingManagedFallback();
            var decoder = _managedDecoder;
            _managedDecoder = null;
            decoder?.Dispose();
            DetachNativeAnimation();
            _source = null;
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(sender, _canvas)) return;
            _needsTemplateReload = true;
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

            //_bitmap?.Dispose();
            //_bitmap?.Dispose();
            _bitmap = null;
        }

        private void OnTick(object sender, EventArgs args)
        {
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
            _canvas?.Invalidate();
        }

        private static object _reusableLock = new object();
        private static byte[] _reusableBuffer;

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
            return Task.Run(() =>
            {
                if (string.IsNullOrEmpty(source) || device == null)
                {
                    return;
                }

                VideoAnimation animation;
                var storyLoadTimer = UseStoryPlaybackCadence ? Stopwatch.StartNew() : null;
                try
                {
                    // LoopThread already limits work to 25 fps. Native timestamp
                    // filtering can discard every frame of some sticker files.
                    animation = VideoAnimation.LoadFromFile(source, false, false);
                }
                catch (Exception ex)
                {
                    storyLoadTimer?.Stop();
                    bool sourceExists = false;
                    long sourceLength = -1;
                    try
                    {
                        var sourceInfo = new FileInfo(source);
                        sourceExists = sourceInfo.Exists;
                        if (sourceExists) sourceLength = sourceInfo.Length;
                    }
                    catch
                    {
                    }

                    _lastDiagnostic = "WEBM:LOAD_" + ex.GetType().Name;
                    MediaTrace.Write("decoder", "player=" + GetHashCode()
                        + ",state=" + _lastDiagnostic
                        + ",source=" + source
                        + ",exists=" + sourceExists
                        + ",bytes=" + sourceLength
                        + ",loadMs=" + (storyLoadTimer == null ? -1 : storyLoadTimer.ElapsedMilliseconds)
                        + ",hresult=" + ex.HResult
                        + ",message=" + ex.Message);
                    return;
                }
                storyLoadTimer?.Stop();

                if (animation == null)
                {
                    _lastDiagnostic = "WEBM:NATIVE_LOAD_NULL";
                    string hevcStatus;
                    try
                    {
                        hevcStatus = FfmpegDecoderDiagnostics.ProbeHevcDecoder();
                    }
                    catch (Exception ex)
                    {
                        hevcStatus = "HEVC probe failed: " + ex.GetType().Name;
                    }

                    MediaTrace.Write("decoder", "player=" + GetHashCode()
                        + ",state=" + _lastDiagnostic
                        + ",loadMs=" + (storyLoadTimer == null ? -1 : storyLoadTimer.ElapsedMilliseconds)
                        + ",loadStage=unavailable-in-reused-winmd"
                        + ",hevc=" + hevcStatus);
                    return;
                }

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
                    if (UseStoryPlaybackCadence)
                    {
                        MediaTrace.Write("stories.viewer.decoder",
                            "state=opened,loadMs=" + storyLoadTimer.ElapsedMilliseconds
                            + ",threads=" + ReadDecoderProperty(animation, "DecoderThreadCount")
                            + ",activeThreadType=" + ReadDecoderProperty(animation, "ActiveDecoderThreadType")
                            + ",width=" + animation.PixelWidth
                            + ",height=" + animation.PixelHeight);
                    }

                    // Rewind after stream probing before requesting the first frame.
                    animation.SeekToMilliseconds(0, false);

                    lock (_reusableLock)
                    {
                        if (_reusableBuffer == null || _reusableBuffer.Length < animation.PixelWidth * animation.PixelHeight * 4)
                        {
                            _reusableBuffer = new byte[animation.PixelWidth * animation.PixelHeight * 4];
                        }
                    }

                    CanvasBitmap bitmap;
                    try
                    {
                        bitmap = CanvasBitmap.CreateFromBytes(device, _reusableBuffer, animation.PixelWidth, animation.PixelHeight, DirectXPixelFormat.R8G8B8A8UIntNormalized);
                    }
                    catch (Exception ex)
                    {
                        _lastDiagnostic = "WEBM:BITMAP_" + ex.GetType().Name;
                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                        return;
                    }

                    if (!string.Equals(source, _source, StringComparison.OrdinalIgnoreCase) || _canvas == null)
                    {
                        return;
                    }

                    VideoAnimation previous;
                    lock (_nativeLifetimeSync)
                    {
                        previous = _animation;
                        _bitmap = bitmap;
                        _animation = animation;
                        _animationPixelWidth = animation.PixelWidth;
                        _animationPixelHeight = animation.PixelHeight;
                    }
                    _device = device;
                    animationTransferred = true;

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
            if (Interlocked.Exchange(ref _rendering, 1) != 0)
            {
                return;
            }

            try
            {
                var managed = _managedDecoder;
                if (managed != null)
                {
                    var pixels = managed.Next(_isLoopingEnabled);
                    if (pixels != null && ReferenceEquals(managed, _managedDecoder) && _bitmap != null)
                    {
                        _bitmap.SetPixelBytes(pixels);
                        _hasRenderedFrame = true; _hideThumbnail = true;
                        RecordStoryFrameMetric(true);
                    }
                    return;
                }
                VideoAnimation animation;
                lock (_nativeLifetimeSync)
                {
                    animation = _animation;
                    if (animation != null) _activeNativeOperations++;
                }

                if (animation == null)
                {
                    return;
                }

                try
                {
                    var bitmap = _bitmap;
                    if (_canvas == null || bitmap == null) return;
                    var rendered = animation.RenderSync(bitmap, !_hasRenderedFrame && _emptyFrames == 0);

                    if (rendered > 0)
                    {
                        RecordStoryFrameMetric(true);
                    }

                    if (!ReferenceEquals(animation, _animation) || !ReferenceEquals(bitmap, _bitmap))
                    {
                        return;
                    }

                    if (rendered > 0 && !_hasRenderedFrame)
                    {
                        _hasRenderedFrame = true;
                        _hideThumbnail = true;
                        _lastDiagnostic = "WEBM:RENDER_OK";
                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                    }
                    else if (rendered <= 0 && !_hasRenderedFrame)
                    {
                        _lastDiagnostic = "WEBM:RENDER_0";
                        MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                        if (Interlocked.Increment(ref _emptyFrames) == 3)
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
                    _lastDiagnostic = "WEBM:RENDER_" + ex.GetType().Name;
                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                }
                finally
                {
                    ExitNativeOperation();
                }
            }
            finally
            {
                Volatile.Write(ref _rendering, 0);
            }
        }

        private void OnSourceChanged(Uri newValue, Uri oldValue)
        {
            OnSourceChanged(UriToPath(newValue), UriToPath(oldValue));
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
                _bitmap = CanvasBitmap.CreateFromBytes(_canvas, pixels, 200, 200, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                _managedDecoder = decoder;
                decoder = null;
                _hasRenderedFrame = true; _hideThumbnail = true;
                MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=WEBM:FALLBACK_OK");
                DetachNativeAnimation();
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

        private void ResetStoryFrameMetrics()
        {
            if (!UseStoryPlaybackCadence) return;
            lock (_storyFrameMetricsSync)
            {
                _storyFrameMetricsWindowStart = 0;
                _storyDecodedFrameCount = 0;
                _storyCanvasDrawCount = 0;
            }
        }

        private void RecordStoryFrameMetric(bool decodedFrame)
        {
            if (!UseStoryPlaybackCadence) return;

            string sample = null;
            var now = Stopwatch.GetTimestamp();
            lock (_storyFrameMetricsSync)
            {
                if (_storyFrameMetricsWindowStart == 0)
                {
                    _storyFrameMetricsWindowStart = now;
                }

                if (decodedFrame)
                {
                    _storyDecodedFrameCount++;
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
                sample = "decodeFps=" + decodeFps + ",canvasDrawFps=" + canvasFps
                    + ",windowMs=" + ((long)(seconds * 1000)).ToString(CultureInfo.InvariantCulture);

                _storyFrameMetricsWindowStart = now;
                _storyDecodedFrameCount = 0;
                _storyCanvasDrawCount = 0;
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
            if (animation == null)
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
                    Invalidate();
                    _canvas?.Invalidate();
                    lock (_seekSync)
                    {
                        if (resumePlayback && _seekResumePlayback) Subscribe(true);
                    }
                });
            });
        }

        private void Subscribe(bool subscribe)
        {
            var oldTickThread = _subscribedTickThread;
            var oldInvalidateThread = _subscribedInvalidateThread;
            _subscribedTickThread = null;
            _subscribedInvalidateThread = null;
            if (oldTickThread != null) oldTickThread.Tick -= OnTick;
            if (oldInvalidateThread != null) oldInvalidateThread.Invalidate -= OnInvalidate;

            _subscribed = subscribe;

            if (subscribe)
            {
                var tickThread = UseStoryPlaybackCadence ? LoopThread.Stories : _thread;
                var invalidateThread = UseStoryPlaybackCadence ? LoopThread.Stories : LoopThread.Animations;
                tickThread.Tick += OnTick;
                invalidateThread.Invalidate += OnInvalidate;
                _subscribedTickThread = tickThread;
                _subscribedInvalidateThread = invalidateThread;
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
