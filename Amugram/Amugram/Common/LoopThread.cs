using System;
using System.Threading;
using Windows.UI.Xaml;

namespace Amugram.Common
{
    public class LoopThread
    {
        private static readonly EventHandler[] EmptyHandlers = new EventHandler[0];

        private readonly TimeSpan _interval;
        private readonly TimeSpan _tickInterval;

        private readonly Timer _timerTick;
        private readonly DispatcherTimer _timerInvalidate;

        private readonly object _tickLock = new object();
        private readonly object _invalidateLock = new object();
        private EventHandler[] _tickHandlers = EmptyHandlers;
        private EventHandler[] _invalidateHandlers = EmptyHandlers;
        private int _dropTick;
        private int _dropInvalidate;

        public LoopThread(TimeSpan interval, TimeSpan? tickInterval = null)
        {
            _interval = interval;
            _tickInterval = tickInterval ?? interval;

            _timerTick = new Timer(OnTick, null, Timeout.Infinite, Timeout.Infinite);

            _timerInvalidate = new DispatcherTimer();
            _timerInvalidate.Interval = _interval;
            _timerInvalidate.Tick += OnInvalidate;
        }

        [ThreadStatic]
        private static LoopThread _animations;
        public static LoopThread Animations => _animations = _animations ?? new LoopThread(TimeSpan.FromMilliseconds(1000 / 25));

        [ThreadStatic]
        private static LoopThread _stories;
        // Poll story decoding twice per UI interval so a frame prepared just
        // after a worker tick need not wait another full display interval.
        // The UI invalidation rate remains 60 Hz.
        public static LoopThread Stories => _stories = _stories ?? new LoopThread(
            TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 60),
            TimeSpan.FromTicks(TimeSpan.TicksPerSecond / 120));

        [ThreadStatic]
        private static LoopThread _stickers;
        public static LoopThread Stickers => _stickers = _stickers ?? new LoopThread(TimeSpan.FromMilliseconds(1000 / 30));

        [ThreadStatic]
        private static LoopThread _chats;
        public static LoopThread Chats => _chats = _chats ?? new LoopThread(TimeSpan.FromMilliseconds(1000 / 60));

        private void OnTick(object state)
        {
            if (Interlocked.Exchange(ref _dropTick, 1) != 0)
            {
                return;
            }

            try
            {
                var handlers = Volatile.Read(ref _tickHandlers);
                foreach (EventHandler handler in handlers)
                {
                    try { handler(state, EventArgs.Empty); }
                    catch (Exception error) { StartupDiagnostics.Trace("animation.tick: " + error); }
                }
            }
            finally { Volatile.Write(ref _dropTick, 0); }
        }

        private void OnInvalidate(object sender, object e)
        {
            if (Interlocked.Exchange(ref _dropInvalidate, 1) != 0)
            {
                return;
            }

            try
            {
                var handlers = Volatile.Read(ref _invalidateHandlers);
                foreach (EventHandler handler in handlers)
                {
                    try { handler(sender, EventArgs.Empty); }
                    catch (Exception error) { StartupDiagnostics.Trace("animation.invalidate: " + error); }
                }
            }
            finally { Volatile.Write(ref _dropInvalidate, 0); }
        }

        private event EventHandler _tick;
        public event EventHandler Tick
        {
            add
            {
                lock (_tickLock)
                {
                    var wasEmpty = _tick == null;
                    _tick += value;
                    Volatile.Write(ref _tickHandlers, CreateHandlerSnapshot(_tick));
                    if (wasEmpty) _timerTick.Change(TimeSpan.Zero, _tickInterval);
                }
            }
            remove
            {
                lock (_tickLock)
                {
                    _tick -= value;
                    Volatile.Write(ref _tickHandlers, CreateHandlerSnapshot(_tick));
                    if (_tick == null) _timerTick.Change(Timeout.Infinite, Timeout.Infinite);
                }
            }
        }

        private event EventHandler _invalidate;
        public event EventHandler Invalidate
        {
            add
            {
                lock (_invalidateLock)
                {
                    var wasEmpty = _invalidate == null;
                    _invalidate += value;
                    Volatile.Write(ref _invalidateHandlers, CreateHandlerSnapshot(_invalidate));
                    if (wasEmpty) _timerInvalidate.Start();
                }
            }
            remove
            {
                lock (_invalidateLock)
                {
                    _invalidate -= value;
                    Volatile.Write(ref _invalidateHandlers, CreateHandlerSnapshot(_invalidate));
                    if (_invalidate == null) _timerInvalidate.Stop();
                }
            }
        }

        private static EventHandler[] CreateHandlerSnapshot(EventHandler handlers)
        {
            if (handlers == null)
            {
                return EmptyHandlers;
            }

            var invocationList = handlers.GetInvocationList();
            var snapshot = new EventHandler[invocationList.Length];
            for (var i = 0; i < invocationList.Length; i++)
            {
                snapshot[i] = (EventHandler)invocationList[i];
            }

            return snapshot;
        }
    }
}
