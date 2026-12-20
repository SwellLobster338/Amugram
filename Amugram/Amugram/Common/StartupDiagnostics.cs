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
        private const long MaxBytes = 65536;
        private static bool _begun;
        private static readonly Queue<string> Pending = new Queue<string>();
        private static int _writerScheduled;
        private static bool _full;
        private static System.Threading.Timer _monitor;
        private static int _samples;
        private static long _lastUiTicks;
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
            Stage("Diagnostics.begin");
            try
            {
                _monitor = new System.Threading.Timer(_ =>
                {
                    Sample();
                    // This is a startup trace, not a periodic production monitor.
                    // One minute still captures client creation, authorization and
                    // initial chat hydration while limiting idle wakeups and log IO.
                    if (System.Threading.Interlocked.Increment(ref _samples) >= MaxSamples) _monitor?.Dispose();
                }, null, 1000, 1000);
            }
            catch { }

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
                    if (info.Exists && info.Length >= MaxBytes) { _full = true; return; }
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
                    if (length >= MaxBytes) { lock (Gate) _full = true; continue; }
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
}
