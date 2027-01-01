using System;

namespace Amugram.Common
{
    // Called on the UI thread. Intermediate scroll notifications may arrive
    // repeatedly before the dispatcher can process the latest visible range.
    internal sealed class ScrollVisibilityCoalescer
    {
        private readonly Action<Action> _post;
        private readonly Action<bool> _update;
        private bool _pending;
        private int _version;

        public ScrollVisibilityCoalescer(Action<Action> post, Action<bool> update)
        {
            _post = post ?? throw new ArgumentNullException(nameof(post));
            _update = update ?? throw new ArgumentNullException(nameof(update));
        }

        public void Request(bool intermediate)
        {
            if (!intermediate)
            {
                Cancel();
                _update(false);
                return;
            }
            if (_pending) return;

            _pending = true;
            var version = ++_version;
            try
            {
                _post(() =>
                {
                    if (!_pending || version != _version) return;
                    _pending = false;
                    _update(true);
                });
            }
            catch
            {
                if (!_pending || version != _version) throw;
                _pending = false;
                _update(true);
            }
        }

        public void Cancel()
        {
            _pending = false;
            ++_version;
        }
    }
}
