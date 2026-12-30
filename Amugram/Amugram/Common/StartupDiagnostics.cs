using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using Windows.ApplicationModel;
using Windows.Storage;
using Windows.System;
using Windows.System.Profile;

namespace Amugram.Common
{
#if DEBUG || AMUGRAM_DIAGNOSTICS
    public static class MediaTrace
    {
        private static readonly object Gate = new object();
        private static readonly System.Collections.Generic.Dictionary<string, int> Counts = new System.Collections.Generic.Dictionary<string, int>();
        public static void Write(string stage, string detail)
        {
            lock (Gate)
            {
                Counts.TryGetValue(stage, out var count);
                if (count >= 64) return;
                Counts[stage] = count + 1;
            }
            StartupDiagnostics.Trace("media." + stage + " " + detail);
        }

        // Use only around a small number of navigation boundaries where an
        // abrupt native/process exit would otherwise discard queued trace data.
        public static void WriteImmediate(string stage, string detail)
        {
            lock (Gate)
            {
                Counts.TryGetValue(stage, out var count);
                if (count >= 64) return;
                Counts[stage] = count + 1;
            }
            StartupDiagnostics.TraceImmediate("media." + stage + " " + detail);
        }
    }

    // Keep independent of TDLib and settings: used before service initialization.
    internal static class StartupDiagnostics
    {
        private static readonly object Gate = new object();
        private const int MaxSamples = 60;
        private static string _path;
        private static string _stage = "not started";
        // Keep enough startup context for a real Mini App reproduction. High-volume
        // media diagnostics can fill 64 KiB before the user reaches the page.
        private const long MaxBytes = 262144;
        private static bool _begun;
        private static readonly Queue<string> Pending = new Queue<string>();
        private static int _writerScheduled;
        private static bool _full;
        private static System.Threading.Timer _monitor;
        private static int _samples;
        private static long _lastUiTicks;
        private static int _metricsWindowActive;
        private static long _chatRowDrainTicks;
        private static long _chatRowDrainBatches;
        private static long _chatRowQueuedItems;
        private static long _chatRowRealizedItems;
        private static readonly long[] _updateCategoryTicks = new long[5];
        private static readonly long[] _updateCategoryCounts = new long[5];
        private static long _tdlibUpdateTicks;
        private static long _tdlibUpdateCount;
        public static Func<string> RuntimeState;
        private static string _chatStage = "?";
        public static string ChatStage
        {
            get { return System.Threading.Volatile.Read(ref _chatStage); }
            set { System.Threading.Volatile.Write(ref _chatStage, value); }
        }


        public static void Begin()
        {
            lock (Gate)
            {
                if (_begun) return;
                _begun = true;
                try
                {
                    var folder = ApplicationData.Current.LocalFolder.Path;
                    _path = Path.Combine(folder, "PortStartup.txt");
                    if (File.Exists(_path)) File.Copy(_path, Path.Combine(folder, "PortStartupPrevious.txt"), true);
                    var version = Package.Current.Id.Version;
                    File.WriteAllText(_path, "UTC " + DateTime.UtcNow.ToString("O")
                        + " Build " + version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision
                        + " OS " + AnalyticsInfo.VersionInfo.DeviceFamilyVersion + Environment.NewLine);
                }
                catch { _path = null; }
            }
            if (_path == null) return;
            Stage("Diagnostics.begin");
            try
            {
                _monitor = new System.Threading.Timer(_ =>
                {
                    Sample();
                    // This is a startup trace, not a periodic production monitor.
                    // One minute still captures client creation, authorization and
                    // initial chat hydration while limiting idle wakeups and log IO.
                    if (System.Threading.Interlocked.Increment(ref _samples) >= MaxSamples)
                    {
                        StopMetricsWindow();
                    }
                }, null, 1000, 1000);
                System.Threading.Interlocked.Exchange(ref _metricsWindowActive, 1);
            }
            catch { System.Threading.Interlocked.Exchange(ref _metricsWindowActive, 0); }

        }

        private static void StopMetricsWindow()
        {
            Interlocked.Exchange(ref _metricsWindowActive, 0);
            _monitor?.Dispose();
        }

        public static bool IsMetricsWindowActive => System.Threading.Volatile.Read(ref _metricsWindowActive) != 0;

        public static void RecordChatRowDrain(long elapsedTicks, int queuedItems, int realizedItems)
        {
            if (!IsMetricsWindowActive) return;
            System.Threading.Interlocked.Add(ref _chatRowDrainTicks, elapsedTicks);
            System.Threading.Interlocked.Increment(ref _chatRowDrainBatches);
            System.Threading.Interlocked.Add(ref _chatRowQueuedItems, queuedItems);
            System.Threading.Interlocked.Add(ref _chatRowRealizedItems, realizedItems);
        }

        public static string GetChatRowRuntimeState()
        {
            var elapsedMs = System.Threading.Interlocked.Read(ref _chatRowDrainTicks) * 1000
                / System.Diagnostics.Stopwatch.Frequency;
            return "chatDrainBatches=" + System.Threading.Interlocked.Read(ref _chatRowDrainBatches)
                + " chatDrainRows=" + System.Threading.Interlocked.Read(ref _chatRowRealizedItems)
                + "/" + System.Threading.Interlocked.Read(ref _chatRowQueuedItems)
                + " chatDrainMs=" + elapsedMs;
        }

        public static void RecordTdlibUpdateProcessing(int category, long elapsedTicks)
        {
            if (!IsMetricsWindowActive || category < 0 || category >= _updateCategoryTicks.Length) return;
            System.Threading.Interlocked.Add(ref _tdlibUpdateTicks, elapsedTicks);
            System.Threading.Interlocked.Increment(ref _tdlibUpdateCount);
            System.Threading.Interlocked.Add(ref _updateCategoryTicks[category], elapsedTicks);
            System.Threading.Interlocked.Increment(ref _updateCategoryCounts[category]);
        }

        public static string GetTdlibUpdateRuntimeState()
        {
            var elapsedMsPerTick = 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            return "tdTotal=" + System.Threading.Interlocked.Read(ref _tdlibUpdateCount) + "/"
                + (System.Threading.Interlocked.Read(ref _tdlibUpdateTicks) * elapsedMsPerTick).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)
                + " tdOther=" + UpdateCategory(0, elapsedMsPerTick)
                + " tdChat=" + UpdateCategory(1, elapsedMsPerTick)
                + " tdMessage=" + UpdateCategory(2, elapsedMsPerTick)
                + " tdFile=" + UpdateCategory(3, elapsedMsPerTick)
                + " tdAction=" + UpdateCategory(4, elapsedMsPerTick);
        }

        private static string UpdateCategory(int category, double elapsedMsPerTick)
        {
            var count = System.Threading.Interlocked.Read(ref _updateCategoryCounts[category]);
            var elapsedMs = System.Threading.Interlocked.Read(ref _updateCategoryTicks[category]) * elapsedMsPerTick;
            return count + "/" + elapsedMs.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        }

        public static void Stage(string stage)
        {
            lock (Gate) { _stage = stage; Append("stage=" + stage); }
        }

        public static void Trace(string message)
        {
            lock (Gate) { Append("trace=" + message); }
        }

        public static void TraceImmediate(string message)
        {
            lock (Gate)
            {
                try
                {
                    if (_path == null || _full) return;
                    var info = new FileInfo(_path);
                    if (info.Exists && info.Length >= MaxBytes) { _full = true; StopMetricsWindow(); return; }
                    File.AppendAllText(_path, DateTime.UtcNow.ToString("O") + " trace=" + message
                        + " memory=" + MemoryManager.AppMemoryUsage + "/" + MemoryManager.AppMemoryUsageLimit
                        + " thread=" + Environment.CurrentManagedThreadId + Environment.NewLine);
                }
                catch { }
            }
        }

        public static void UiPulse()
        {
            System.Threading.Interlocked.Exchange(ref _lastUiTicks, DateTime.UtcNow.Ticks);
        }

        public static void Sample()
        {
            string runtime = null;
            if (_samples % 5 == 0) { try { runtime = RuntimeState?.Invoke(); } catch { } }
            lock (Gate)
            {
                var uiTicks = System.Threading.Interlocked.Read(ref _lastUiTicks);
                var uiGap = uiTicks == 0 ? "not-started" : ((DateTime.UtcNow.Ticks - uiTicks) / TimeSpan.TicksPerMillisecond).ToString();
                Append("heartbeat stage=" + _stage + " uiGapMs=" + uiGap);
                if (runtime != null) Append("runtime=" + runtime);
            }
        }

        private static void Append(string message)
        {
            try
            {
                if (_path == null || _full || Pending.Count >= 256) return;
                Pending.Enqueue(DateTime.UtcNow.ToString("O") + " " + message
                    + " memory=" + MemoryManager.AppMemoryUsage + "/" + MemoryManager.AppMemoryUsageLimit
                    + " thread=" + Environment.CurrentManagedThreadId + Environment.NewLine);
                if (Interlocked.CompareExchange(ref _writerScheduled, 1, 0) == 0)
                    System.Threading.Tasks.Task.Run(() => FlushPending());
            }
            catch { } // Diagnostics must never prevent launching the app.
        }

        private static void FlushPending()
        {
            while (true)
            {
                string text, path;
                lock (Gate)
                {
                    if (Pending.Count == 0)
                    {
                        Interlocked.Exchange(ref _writerScheduled, 0);
                        return;
                    }
                    path = _path;
                    text = string.Concat(Pending.ToArray());
                    Pending.Clear();
                }
                try
                {
                    if (path == null) continue;
                    var length = new FileInfo(path).Length;
                    if (length >= MaxBytes) { lock (Gate) _full = true; StopMetricsWindow(); continue; }
                    // Disk writes run on one worker, never the XAML/TDLib thread.
                    File.AppendAllText(path, text);
                }
                catch { }
            }
        }

        public static void Failure(Exception exception, string boundary)
        {
            lock (Gate)
            {
                try
                {
                    var version = Package.Current.Id.Version;
                    File.WriteAllText(Path.Combine(ApplicationData.Current.LocalFolder.Path, "PortLastUnhandled.txt"),
                        "UTC " + DateTime.UtcNow.ToString("O") + " Build revision: " + version.Revision
                        + "\nBoundary: " + boundary + "\nStartup stage: " + _stage
                        + "\nChat stage: " + ChatStage
                        + "\nMemory: " + MemoryManager.AppMemoryUsage + "/" + MemoryManager.AppMemoryUsageLimit
                        + "\n" + exception);
                    Append("failure boundary=" + boundary + " type=" + exception?.GetType().Name);
                    if (exception != null) Append(exception.ToString());
                }
                catch { }
            }
        }
    }

#else
    // Conditional calls also omit argument construction in release builds.
    public static class MediaTrace
    {
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void Write(string stage, string detail) { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void WriteImmediate(string stage, string detail) { }
    }

    internal static class StartupDiagnostics
    {
        public static Func<string> RuntimeState;
        public static string ChatStage { get { return "?"; } set { } }
        public static bool IsMetricsWindowActive => false;
        public static string GetChatRowRuntimeState() => string.Empty;
        public static string GetTdlibUpdateRuntimeState() => string.Empty;
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void Begin() { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void Stage(string stage) { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void Trace(string message) { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void TraceImmediate(string message) { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void UiPulse() { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void Sample() { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void RecordChatRowDrain(long elapsedTicks, int queuedItems, int realizedItems) { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void RecordTdlibUpdateProcessing(int category, long elapsedTicks) { }
        [System.Diagnostics.Conditional("DEBUG"), System.Diagnostics.Conditional("AMUGRAM_DIAGNOSTICS")]
        public static void Failure(Exception exception, string boundary) { }
    }
#endif
}
