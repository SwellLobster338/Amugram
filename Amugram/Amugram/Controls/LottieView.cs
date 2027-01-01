using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI;
using Microsoft.Graphics.Canvas.UI.Xaml;
using RLottie;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Views;
using Windows.ApplicationModel;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.DirectX;
using Windows.Storage;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    [TemplatePart(Name = "Canvas", Type = typeof(CanvasControl))]
    [TemplatePart(Name = "Thumbnail", Type = typeof(Image))]
    public class LottieView : Control, IPlayerView
    {
        private CanvasControl _canvas;
        private CanvasBitmap _bitmap;
        private readonly object _bitmapLifetimeSync = new object();
        private readonly object _cacheLifetimeSync = new object();

        private Image _thumbnail;
        private bool _hideThumbnail;
        private bool _hasRenderedFrame;
        private Type _lastRenderErrorType;

        private static volatile string _lastDiagnostic;
        public static string LastDiagnostic => _lastDiagnostic;

        private string _source;
        private LottieAnimation _animation;

        private bool _animationShouldCache;
        private bool _animationIsCaching;
        private static SemaphoreSlim _cachingSemaphone = new SemaphoreSlim(1, 1);

        private double _animationFrameRate;
        private int _animationTotalFrame;

        private bool _shouldPlay;

        // Detect from hardware?
        private bool _limitFps = true;

        private bool _skipFrame;

        private int _index;
        private bool _backward;

        private bool _isLoopingEnabled = true;
        private bool _isCachingEnabled = true;

        private SizeInt32 _frameSize =new SizeInt32 { Width = 256, Height = 256 };

        private LoopThread _thread;
        private LoopThread _threadUI;
        private bool _subscribed;
        // Includes a play request waiting for the canvas or decoder.
        public bool IsPlaybackRequested => _subscribed || _shouldPlay;

        private ICanvasResourceCreator _device;

        public LottieView()
            : this(Services.SettingsService.Current.Diagnostics.FastAnimationsEnabled && CompositionCapabilities.GetForCurrentView().AreEffectsFast())
        {
        }

        public LottieView(bool fullFps)
        {
            _limitFps = !fullFps;
            _thread = fullFps ? LoopThread.Chats : LoopThreadPool.Stickers.Get();
            _threadUI = fullFps ? LoopThread.Chats : LoopThread.Stickers;

            DefaultStyleKey = typeof(LottieView);
            Loaded += OnLoaded;
        }

        //~LottieView()
        //{
        //    Dispose();
        //}

        public bool IsUnloaded { get; private set; }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (!IsUnloaded || Template == null) return;
            // RemoveFromVisualTree permanently destroys the old Win2D canvas.
            // Recycled controls need fresh template children even if Source
            // still points to exactly the same downloaded file.
            var template = Template;
            Template = null;
            Template = template;
            ApplyTemplate();
        }

        protected override void OnApplyTemplate()
        {
            var canvas = GetTemplateChild("Canvas") as CanvasControl;
            if (canvas == null)
            {
                return;
            }

            _canvas = canvas;
            IsUnloaded = false;
            _canvas.CreateResources += OnCreateResources;
            _canvas.Draw += OnDraw;
            _canvas.Unloaded += OnUnloaded;

            _thumbnail = (Image)GetTemplateChild("Thumbnail");

            OnSourceChanged(UriToPath(Source), _source);

            base.OnApplyTemplate();
        }

        public void Dispose()
        {
            _source = null;
            RetireAnimation();
        }

        private void RetireAnimation()
        {
            // Detach first. RenderSync and CreateCache each check ownership under
            // their respective gates. Dispose off the UI thread after both
            // admitted operations have finished; queued cache work then skips.
            var animation = Interlocked.Exchange(ref _animation, null);
            if (animation == null) return;
            _ = Task.Run(() =>
            {
                try
                {
                    lock (_cacheLifetimeSync)
                    lock (_bitmapLifetimeSync)
                        (animation as IDisposable)?.Dispose();
                }
                catch (Exception error)
                {
                    MediaTrace.Write("decoder", "state=TGS_DISPOSE_" + error.GetType().Name);
                }
            });
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            if (!ReferenceEquals(sender, _canvas)) return;
            IsUnloaded = true;

            _shouldPlay = _shouldPlay || _subscribed;
            Subscribe(false);

            _canvas.CreateResources -= OnCreateResources;
            _canvas.Draw -= OnDraw;
            _canvas.Unloaded -= OnUnloaded;
            _canvas.RemoveFromVisualTree();
            _canvas = null;

            Dispose();

            _hasRenderedFrame = false;
            _lastRenderErrorType = null;

            lock (_bitmapLifetimeSync)
            {
                var bitmap = _bitmap;
                _bitmap = null;
                bitmap?.Dispose();
            }
            _device = null;
        }

        private void OnTick(object sender, EventArgs args)
        {
            // The shared loop can still hold a snapshot from before Pause.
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
            if (!Volatile.Read(ref _subscribed)) return;
            _canvas?.Invalidate();
        }

        private static object _reusableLock = new object();
        private static byte[] _reusableBuffer;

        private void OnCreateResources(CanvasControl sender, CanvasCreateResourcesEventArgs args)
        {
            lock (_reusableLock)
            {
                if (_reusableBuffer == null)
                {
                    _reusableBuffer = new byte[256 * 256 * 4];
                }
            }

            _device = sender;
            lock (_bitmapLifetimeSync)
            {
                var previous = _bitmap;
                _bitmap = CanvasBitmap.CreateFromBytes(sender, _reusableBuffer, _frameSize.Width, _frameSize.Height, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                previous?.Dispose();
            }

            if (args.Reason == CanvasCreateResourcesReason.FirstTime)
            {
                OnSourceChanged(UriToPath(Source), _source);
                Invalidate();
            }
        }

        private void OnDraw(CanvasControl sender, CanvasDrawEventArgs args)
        {
            _device = args.DrawingSession.Device;

            if (_bitmap != null && _hasRenderedFrame)
            {
                args.DrawingSession.DrawImage(_bitmap, new Rect(0, 0, sender.Size.Width, sender.Size.Height));

                if (_hideThumbnail && _thumbnail != null)
                {
                    _hideThumbnail = false;
                    _thumbnail.Opacity = 0;
                }
            }
        }

        public void Invalidate()
        {
            var animation = _animation;
            if (animation == null || _animationIsCaching || _canvas == null || _bitmap == null)
            {
                return;
            }

            var index = _index;
            var framesPerUpdate = _limitFps ? _animationFrameRate < 60 ? 1 : 2 : 1;

            if (_animationFrameRate < 60 && !_limitFps)
            {
                if (_skipFrame)
                {
                    _skipFrame = false;
                    return;
                }

                _skipFrame = true;
            }

            var scheduleCache = false;
            try
            {
                lock (_bitmapLifetimeSync)
                {
                    if (_canvas == null || _bitmap == null || _animationIsCaching || !ReferenceEquals(animation, _animation)) return;
                    animation.RenderSync(_bitmap, index);
                    if (_animationShouldCache)
                    {
                        _animationShouldCache = false;
                        _animationIsCaching = true;
                        scheduleCache = true;
                    }
                }
                _lastRenderErrorType = null;

                if (!_hasRenderedFrame)
                {
                    _hasRenderedFrame = true;
                    _hideThumbnail = true;
                    _lastDiagnostic = "TGS:RENDER_OK";
                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                }
            }
            catch (Exception ex)
            {
                var errorType = ex.GetType();
                if (_lastRenderErrorType != errorType)
                {
                    _lastRenderErrorType = errorType;
                    _lastDiagnostic = "TGS:RENDER_" + errorType.Name;
                    MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                }
                return;
            }

            if (scheduleCache)
            {
#pragma warning disable CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed
                Windows.System.Threading.ThreadPool.RunAsync(state =>
                {
                    if (animation is LottieAnimation cached)
                    {
                        _cachingSemaphone.Wait();
                        try
                        {
                            lock (_cacheLifetimeSync)
                            {
                                if (ReferenceEquals(_animation, animation)) cached.CreateCache(256, 256);
                            }
                        }
                        catch (Exception error)
                        {
                            _lastDiagnostic = "TGS:CACHE_" + error.GetType().Name;
                            MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                            StartupDiagnostics.Trace("animation.cache: " + error);
                        }
                        finally
                        {
                            // A failed native cache must not block every next
                            // sticker on this semaphore, nor leave this view
                            // permanently refusing to render frames.
                            _cachingSemaphone.Release();
                            lock (_bitmapLifetimeSync)
                            {
                                if (ReferenceEquals(_animation, animation)) _animationIsCaching = false;
                            }
                        }
                    }
                });
#pragma warning restore CS4014 // Because this call is not awaited, execution of the current method continues before the call is completed
            }

            IndexChanged?.Invoke(this, index);

            if (_backward)
            {
                if (index - framesPerUpdate > 0)
                {
                    _index -= framesPerUpdate;
                }
                else
                {
                    _index = 0;
                    _backward = false;

                    if (!_isLoopingEnabled)
                    {
                        //sender.Paused = true;
                        //sender.ResetElapsedTime();
                        _ = Dispatcher.RunIdleAsync(idle => { if (ReferenceEquals(_animation, animation) && !_isLoopingEnabled) Subscribe(false); });
                    }
                }
            }
            else
            {
                if (index + framesPerUpdate < _animationTotalFrame)
                {
                    PositionChanged?.Invoke(this, Math.Min(1, Math.Max(0, (double)(index + 1) / _animationTotalFrame)));

                    _index += framesPerUpdate;
                }
                else
                {
                    _index = 0;

                    if (!_isLoopingEnabled)
                    {
                        //sender.Paused = true;
                        //sender.ResetElapsedTime();
                        _ = Dispatcher.RunIdleAsync(idle => { if (ReferenceEquals(_animation, animation) && !_isLoopingEnabled) Subscribe(false); });
                    }

                    PositionChanged?.Invoke(this, 1);
                }
            }
        }

        public void SetPosition(double position)
        {
            if (position < 0 || position > 1)
            {
                return;
            }

            var animation = _animation;
            if (animation == null)
            {
                return;
            }

            _index = (int)Math.Min(_animationTotalFrame - 1, Math.Ceiling(_animationTotalFrame * position));
        }

        public int Ciccio => _animationTotalFrame;
        public int Index => _index == int.MaxValue ? 0 : _index;

        private void OnSourceChanged(Uri newValue, Uri oldValue)
        {
            OnSourceChanged(UriToPath(newValue), UriToPath(oldValue));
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
                return;
            }

            if (string.Equals(newValue, oldValue, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(newValue, _source, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            // Preserve a running play request when the source changes.
            _shouldPlay = _shouldPlay || _subscribed;
            Subscribe(false);
            _hasRenderedFrame = false;
            _hideThumbnail = false;
            if (_thumbnail != null)
            {
                _thumbnail.Opacity = 1;
            }

            RetireAnimation();

            LottieAnimation animation;
            try
            {
                animation = LottieAnimation.LoadFromFile(newValue, _isCachingEnabled, ColorReplacements);
            }
            catch (Exception ex)
            {
                _lastDiagnostic = "TGS:LOAD_" + ex.GetType().Name;
                MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                Subscribe(false);
                return;
            }

            if (animation == null)
            {
                // Keep the static thumbnail visible when the native decoder can't
                // open the TGS file instead of replacing it with an empty canvas.
                _lastDiagnostic = "TGS:LOAD_NULL";
                MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
                Subscribe(false);
                return;
            }

            _lastDiagnostic = "TGS:LOADED";

            MediaTrace.Write("decoder", "player=" + GetHashCode() + ",state=" + _lastDiagnostic);
            _source = newValue;
            var shouldCache = animation.ShouldCache;
            var frameRate = animation.FrameRate;
            var totalFrame = animation.TotalFrame;
            lock (_bitmapLifetimeSync)
            {
                _animationShouldCache = shouldCache;
                _animationIsCaching = false;
                _animationFrameRate = frameRate;
                _animationTotalFrame = totalFrame;
                _animation = animation;
            }

            if (_backward)
            {
                _index = _animationTotalFrame - 1;
            }
            else
            {
                _index = 0;
            }

            //canvas.Paused = true;
            //canvas.ResetElapsedTime();
            //canvas.TargetElapsedTime = update > TimeSpan.Zero ? update : TimeSpan.MaxValue;

            if (AutoPlay || _shouldPlay)
            {
                _shouldPlay = false;
                Subscribe(true);
                //canvas.Paused = false;
            }
            else
            {
                Subscribe(false);

                // Invalidate to render the first frame
                Invalidate();
                _canvas.Invalidate();
            }
        }

        public void Play()
        {
            MediaTrace.Write("player.play", "player=" + GetHashCode() + ",canvas=" + (_canvas != null) + ",animation=" + (_animation != null));
            Play(false);
        }

        public void Play(bool backward = false)
        {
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
            _backward = backward;

            //canvas.Paused = false;
            Subscribe(true);
            //OnInvalidate();
        }

        public void Pause()
        {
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

        private void Subscribe(bool subscribe)
        {
            // Repeated Play/Pause calls must not rebuild the shared handler
            // snapshots or restart their timers.
            if (Volatile.Read(ref _subscribed) == subscribe) return;
            Volatile.Write(ref _subscribed, subscribe);

            _thread.Tick -= OnTick;
            _threadUI.Invalidate -= OnInvalidate;

            if (subscribe)
            {
                _thread.Tick += OnTick;
                _threadUI.Invalidate += OnInvalidate;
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
                    return Path.Combine(new[] { Package.Current.InstalledLocation.Path }.Union(uri.Segments.Select(x => x.Trim('/'))).ToArray());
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
            DependencyProperty.Register("IsLoopingEnabled", typeof(bool), typeof(LottieView), new PropertyMetadata(true, OnLoopingEnabledChanged));

        private static void OnLoopingEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((LottieView)d)._isLoopingEnabled = (bool)e.NewValue;
        }

        #endregion

        #region IsCachingEnabled

        public bool IsCachingEnabled
        {
            get { return (bool)GetValue(IsCachingEnabledProperty); }
            set { SetValue(IsCachingEnabledProperty, value); }
        }

        public static readonly DependencyProperty IsCachingEnabledProperty =
            DependencyProperty.Register("IsCachingEnabled", typeof(bool), typeof(LottieView), new PropertyMetadata(true, OnCachingEnabledChanged));

        private static void OnCachingEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((LottieView)d)._isCachingEnabled = (bool)e.NewValue;
        }

        #endregion

        #region IsBackward

        public bool IsBackward
        {
            get { return (bool)GetValue(IsBackwardProperty); }
            set { SetValue(IsBackwardProperty, value); }
        }

        public static readonly DependencyProperty IsBackwardProperty =
            DependencyProperty.Register("IsBackward", typeof(bool), typeof(LottieView), new PropertyMetadata(false, OnBackwardChanged));
        
        private static void OnBackwardChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((LottieView)d)._backward = (bool)e.NewValue;
        }

        #endregion

        #region FrameSize

        public SizeInt32 FrameSize
        {
            get { return (SizeInt32)GetValue(FrameSizeProperty); }
            set { SetValue(FrameSizeProperty, value); }
        }

        public static readonly DependencyProperty FrameSizeProperty =
            DependencyProperty.Register("FrameSize", typeof(SizeInt32), typeof(LottieView), new PropertyMetadata(new SizeInt32 { Width = 256, Height = 256 }, OnFrameSizeChanged));

        private static void OnFrameSizeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((LottieView)d)._frameSize = (SizeInt32)e.NewValue;
        }

        #endregion

        #region AutoPlay

        public bool AutoPlay
        {
            get { return (bool)GetValue(AutoPlayProperty); }
            set { SetValue(AutoPlayProperty, value); }
        }

        public static readonly DependencyProperty AutoPlayProperty =
            DependencyProperty.Register("AutoPlay", typeof(bool), typeof(LottieView), new PropertyMetadata(true));

        #endregion

        #region Source

        public Uri Source
        {
            get { return (Uri)GetValue(SourceProperty); }
            set { SetValue(SourceProperty, value); }
        }

        public static readonly DependencyProperty SourceProperty =
            DependencyProperty.Register("Source", typeof(Uri), typeof(LottieView), new PropertyMetadata(null, OnSourceChanged));

        private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((LottieView)d).OnSourceChanged((Uri)e.NewValue, (Uri)e.OldValue);
        }

        #endregion

        #region Thumbnail

        public ImageSource Thumbnail
        {
            get { return (ImageSource)GetValue(ThumbnailProperty); }
            set { SetValue(ThumbnailProperty, value); }
        }

        public static readonly DependencyProperty ThumbnailProperty =
            DependencyProperty.Register("Thumbnail", typeof(ImageSource), typeof(LottieView), new PropertyMetadata(null));

        #endregion

        public event EventHandler<double> PositionChanged;
        public event EventHandler<int> IndexChanged;

        public IReadOnlyDictionary<uint, uint> ColorReplacements { get; set; }
    }
}
