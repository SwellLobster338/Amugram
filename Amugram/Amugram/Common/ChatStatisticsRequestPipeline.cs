using System;
using System.Threading;
using System.Threading.Tasks;

namespace Amugram.Common
{
    /// <summary>
    /// Identifies the current statistics load and invalidates earlier work when
    /// another load starts or the page is left.
    /// </summary>
    internal sealed class ChatStatisticsLoadGate
    {
        private readonly object _sync = new object();
        private int _generation;
        private Lease _currentLease;

        internal sealed class Lease
        {
            private readonly CancellationTokenSource _source;
            private int _isDisposed;

            internal Lease(int generation)
            {
                Generation = generation;
                _source = new CancellationTokenSource();
                Token = _source.Token;
            }

            internal int Generation { get; private set; }
            internal CancellationToken Token { get; private set; }
            internal bool IsDisposed => Volatile.Read(ref _isDisposed) != 0;

            internal void CancelAndDispose()
            {
                try
                {
                    _source.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // A concurrent completion may already have disposed this lease.
                }
                finally
                {
                    Dispose();
                }
            }

            internal void Dispose()
            {
                if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
                {
                    _source.Dispose();
                }
            }
        }

        public Lease Begin()
        {
            Lease previous;
            Lease lease;

            lock (_sync)
            {
                previous = _currentLease;
                lease = new Lease(++_generation);
                _currentLease = lease;
            }

            previous?.CancelAndDispose();
            return lease;
        }

        public bool IsCurrent(Lease lease)
        {
            if (lease == null)
            {
                return false;
            }

            lock (_sync)
            {
                return lease.Generation == _generation &&
                    ReferenceEquals(_currentLease, lease) &&
                    !lease.IsDisposed &&
                    !lease.Token.IsCancellationRequested;
            }
        }

        public bool TryComplete(Lease lease, Action complete)
        {
            if (lease == null)
            {
                return false;
            }

            var completed = false;
            try
            {
                lock (_sync)
                {
                    if (lease.Generation != _generation ||
                        !ReferenceEquals(_currentLease, lease) ||
                        lease.IsDisposed ||
                        lease.Token.IsCancellationRequested)
                    {
                        // A stale request still owns its lease and must release it.
                    }
                    else
                    {
                        _currentLease = null;
                        complete?.Invoke();
                        completed = true;
                    }
                }
            }
            finally
            {
                lease.Dispose();
            }
            return completed;
        }

        public void Cancel(Action cancelled = null)
        {
            Lease lease = null;
            try
            {
                lock (_sync)
                {
                    lease = _currentLease;
                    _currentLease = null;
                    _generation++;
                    cancelled?.Invoke();
                }
            }
            finally
            {
                lease?.CancelAndDispose();
            }
        }
    }

    /// <summary>
    /// Runs a required request and an optional follow-up request without letting
    /// a failed optional request discard the primary result.
    /// </summary>
    internal static class ChatStatisticsRequestPipeline
    {
        public static async Task RunAsync<TPrimary, TSecondary>(
            CancellationToken token,
            Func<CancellationToken, Task<TPrimary>> primaryRequest,
            Func<TPrimary, bool> isValidPrimary,
            Action<TPrimary> applyPrimary,
            Func<TPrimary, bool> shouldRequestSecondary,
            Func<TPrimary, CancellationToken, Task<TSecondary>> secondaryRequest,
            Func<TSecondary, bool> isValidSecondary,
            Action<TSecondary> applySecondary,
            Action secondaryFailed,
            Func<bool> isCurrent)
        {
            token.ThrowIfCancellationRequested();

            var primary = await primaryRequest(token);
            token.ThrowIfCancellationRequested();
            if (isCurrent != null && !isCurrent())
            {
                return;
            }

            if (ReferenceEquals(primary, null) || (isValidPrimary != null && !isValidPrimary(primary)))
            {
                return;
            }

            applyPrimary?.Invoke(primary);
            if (isCurrent != null && !isCurrent())
            {
                return;
            }

            bool requestSecondary;
            try
            {
                requestSecondary = shouldRequestSecondary != null && shouldRequestSecondary(primary);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                if (isCurrent == null || isCurrent())
                {
                    secondaryFailed?.Invoke();
                }
                return;
            }

            if (!requestSecondary)
            {
                return;
            }

            TSecondary secondary;
            try
            {
                token.ThrowIfCancellationRequested();
                secondary = await secondaryRequest(primary, token);
                token.ThrowIfCancellationRequested();
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                if (isCurrent == null || isCurrent())
                {
                    secondaryFailed?.Invoke();
                }
                return;
            }

            if (isCurrent != null && !isCurrent())
            {
                return;
            }

            if (ReferenceEquals(secondary, null) || (isValidSecondary != null && !isValidSecondary(secondary)))
            {
                secondaryFailed?.Invoke();
                return;
            }

            applySecondary?.Invoke(secondary);
        }
    }
}
