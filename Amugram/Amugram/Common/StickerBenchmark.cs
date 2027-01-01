#if AMUGRAM_STICKER_BENCHMARK
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Controls;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    internal static class StickerBenchmark
    {
        private static int _running;

        internal static async Task RunAsync()
        {
            if (Interlocked.Exchange(ref _running, 1) != 0) return;
            var root = new Grid { Background = new SolidColorBrush(Colors.Black) };
            var tiles = new Grid();
            root.Children.Add(tiles);
            Window.Current.Content = root;
            Window.Current.Activate();
            var log = new StringBuilder();
            log.AppendLine("Synthetic VP9 256x256 30fps; native/managed/draw counts");
            StorageFile local = null;
            var players = new List<AnimationView>();
            try
            {
                var packaged = await StorageFile.GetFileFromApplicationUriAsync(
                    new Uri("ms-appx:///Assets/Diagnostics/sticker-benchmark.webm"));
                local = await packaged.CopyAsync(ApplicationData.Current.TemporaryFolder,
                    "amugram-sticker-benchmark.webm", NameCollisionOption.ReplaceExisting);
                foreach (var count in new[] { 1, 4, 8 })
                {
                    Clear(tiles, players);
                    tiles.ColumnDefinitions.Clear();
                    tiles.RowDefinitions.Clear();
                    var columns = count == 1 ? 1 : count == 4 ? 2 : 4;
                    var rows = (count + columns - 1) / columns;
                    for (int i = 0; i < columns; i++) tiles.ColumnDefinitions.Add(new ColumnDefinition());
                    for (int i = 0; i < rows; i++) tiles.RowDefinitions.Add(new RowDefinition());
                    for (int i = 0; i < count; i++)
                    {
                        var view = new AnimationView
                        {
                            UseStickerPlaybackBudget = true,
                            AutoPlay = true,
                            IsLoopingEnabled = true,
                            CaptureBenchmarkFrames = true,
                            Source = new Uri(local.Path)
                        };
                        Grid.SetColumn(view, i % columns);
                        Grid.SetRow(view, i / columns);
                        tiles.Children.Add(view);
                        players.Add(view);
                    }
                    // Wait for actual frame progression, including the managed fallback.
                    // Failed opens still get measured and reported after the timeout.
                    var warmup = Stopwatch.StartNew();
                    while (warmup.ElapsedMilliseconds < 10000)
                    {
                        bool ready = true;
                        foreach (var player in players)
                            ready &= player.HasRenderedFrame && player.BenchmarkDraws >= 3;
                        if (ready && Window.Current.Visible) break;
                        await Task.Delay(250);
                    }
                    var before = new int[count];
                    var canvasBefore = new int[count];
                    var nativeBefore = new int[count];
                    var managedBefore = new int[count];
                    var ticksBefore = new int[count];
                    var invalidationsBefore = new int[count];
                    for (int i = 0; i < count; i++)
                    {
                        before[i] = players[i].BenchmarkDraws;
                        canvasBefore[i] = players[i].BenchmarkCanvasDraws;
                        nativeBefore[i] = players[i].BenchmarkNativeFrames;
                        managedBefore[i] = players[i].BenchmarkManagedFrames;
                        ticksBefore[i] = players[i].BenchmarkTicks;
                        invalidationsBefore[i] = players[i].BenchmarkInvalidations;
                    }
                    bool visible = Window.Current.Visible;
                    bool interrupted = false;
                    var timer = Stopwatch.StartNew();
                    long lastSample = 0;
                    for (int sample = 0; sample < 12; sample++)
                    {
                        await Task.Delay(500);
                        long now = timer.ElapsedMilliseconds;
                        if (!Window.Current.Visible || now - lastSample > 1500) interrupted = true;
                        visible &= Window.Current.Visible;
                        lastSample = now;
                    }
                    timer.Stop();
                    log.AppendFormat(CultureInfo.InvariantCulture,
                        "players={0} seconds={1:F3} visible={2} interrupted={3} appMemory={4}\n",
                        count, timer.Elapsed.TotalSeconds, visible, interrupted, Windows.System.MemoryManager.AppMemoryUsage);
                    for (int i = 0; i < count; i++)
                    {
                        var player = players[i];
                        int draws = player.BenchmarkDraws - before[i];
                        int native = player.BenchmarkNativeFrames - nativeBefore[i];
                        int managed = player.BenchmarkManagedFrames - managedBefore[i];
                        log.AppendFormat(CultureInfo.InvariantCulture,
                            "  tile={0} distinctDraws={1} canvasDraws={2} native={3} managed={4} drawFps={5:F2} ticks={6} invalidations={7} firstFrame={8} {9}\n",
                            i, draws, player.BenchmarkCanvasDraws - canvasBefore[i], native, managed,
                            draws / timer.Elapsed.TotalSeconds, player.BenchmarkTicks - ticksBefore[i],
                            player.BenchmarkInvalidations - invalidationsBefore[i], player.HasRenderedFrame, player.BenchmarkState);
                    }
                }
            }
            catch (Exception ex) { log.AppendLine("error=" + ex.GetType().Name + " " + ex.HResult); }
            finally
            {
                Clear(tiles, players);
                if (local != null) { try { await local.DeleteAsync(); } catch { } }
                try
                {
                    var output = await ApplicationData.Current.LocalFolder.CreateFileAsync(
                        "StickerBenchmark.txt", CreationCollisionOption.ReplaceExisting);
                    await FileIO.WriteTextAsync(output, log.ToString());
                }
                catch (Exception ex) { log.AppendLine("writeError=" + ex.GetType().Name); }
                root.Children.Clear();
                root.Children.Add(new ScrollViewer { Content = new TextBlock { Text = log.ToString(),
                    Foreground = new SolidColorBrush(Colors.White), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12) } });
                Interlocked.Exchange(ref _running, 0);
            }
        }

        private static void Clear(Grid grid, List<AnimationView> players)
        {
            foreach (var player in players)
            {
                player.Pause();
                player.AutoPlay = false;
                player.Source = null;
                player.Dispose();
            }
            grid.Children.Clear();
            players.Clear();
        }
    }
}
#endif
