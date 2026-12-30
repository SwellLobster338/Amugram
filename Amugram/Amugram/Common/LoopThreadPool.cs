using System;

namespace Amugram.Common
{
    public class LoopThreadPool
    {
        private readonly LoopThread[] _pool;
        private readonly TimeSpan _interval;
        private int _lastUsed = -1;

        public LoopThreadPool(int count, TimeSpan interval)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
            _pool = new LoopThread[count];
            _interval = interval;
        }

        [ThreadStatic]
        private static LoopThreadPool _animations;
        public static LoopThreadPool Animations => _animations = _animations ?? new LoopThreadPool(3, TimeSpan.FromMilliseconds(1000 / 25));

        [ThreadStatic]
        private static LoopThreadPool _stickers;
        public static LoopThreadPool Stickers => _stickers = _stickers ?? new LoopThreadPool(2, TimeSpan.FromMilliseconds(1000 / 30));

        public LoopThread Get()
        {
            _lastUsed++;

            if (_lastUsed >= _pool.Length)
            {
                _lastUsed = 0;
            }

            // Pools are thread-local. Create timers only for slots actually used.
            return _pool[_lastUsed] ?? (_pool[_lastUsed] = new LoopThread(_interval));
        }
    }
}
