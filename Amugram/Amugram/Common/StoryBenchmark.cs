#if AMUGRAM_STORY_BENCHMARK
using System;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Controls;
using Amugram.Controls.Messages.Content;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Windows.Foundation;
using Windows.Foundation.Metadata;
using Windows.Graphics.Imaging;
using Windows.Media.Core;
using Windows.Media.Playback;
using Windows.Storage;
using Windows.UI.Core;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    // Local synthetic playback only. This never opens an account story.
    internal static class StoryBenchmark
    {
        private static int _running;

        internal static async Task RunAsync()
        {
            if (Interlocked.Exchange(ref _running, 1) != 0) return;
            var root = new Grid { Background = new SolidColorBrush(Colors.Black) };
            Window.Current.Content = root;
            Window.Current.Activate();
            var log = new StringBuilder("Synthetic H264 story 720x1280 30fps, 12s\n");
            StorageFile local = null;
            StorageFile hevc = null;
            AnimationView player = null;
            try
            {
                var packaged = await StorageFile.GetFileFromApplicationUriAsync(
                    new Uri("ms-appx:///Assets/Diagnostics/story-benchmark.mp4"));
                local = await packaged.CopyAsync(ApplicationData.Current.TemporaryFolder,
                    "amugram-story-benchmark.mp4", NameCollisionOption.ReplaceExisting);
                player = new AnimationView
                {
                    UseStoryPlaybackCadence = true,
                    AutoPlay = true,
                    IsLoopingEnabled = true,
                    CaptureBenchmarkFrames = true,
                    Source = new Uri(local.Path)
                };
                root.Children.Add(player);
                var warmup = Stopwatch.StartNew();
                while (warmup.ElapsedMilliseconds < 10000 &&
                    (!player.HasRenderedFrame || player.BenchmarkDraws < 3 || !Window.Current.Visible))
                    await Task.Delay(250);
                int drawsBefore = player.BenchmarkDraws;
                int canvasBefore = player.BenchmarkCanvasDraws;
                int nativeBefore = player.BenchmarkNativeFrames;
                int managedBefore = player.BenchmarkManagedFrames;
                int ticksBefore = player.BenchmarkTicks;
                int invalidationsBefore = player.BenchmarkInvalidations;
                bool visible = Window.Current.Visible, interrupted = false;
                var timer = Stopwatch.StartNew();
                long lastSample = 0;
                for (int i = 0; i < 20; i++)
                {
                    await Task.Delay(500);
                    long now = timer.ElapsedMilliseconds;
                    visible &= Window.Current.Visible;
                    if (!visible || now - lastSample > 1500) interrupted = true;
                    lastSample = now;
                }
                timer.Stop();
                int draws = player.BenchmarkDraws - drawsBefore;
                int native = player.BenchmarkNativeFrames - nativeBefore;
                int managed = player.BenchmarkManagedFrames - managedBefore;
                log.AppendFormat(CultureInfo.InvariantCulture,
                    "seconds={0:F3} visible={1} interrupted={2} firstFrame={3}\n" +
                    "distinctDraws={4} drawFps={5:F2} canvasDraws={6}\n" +
                    "nativeFrames={7} nativeFps={8:F2} managedFrames={9} managedFps={10:F2}\n" +
                    "ticks={11} invalidations={12} appMemory={13}\n{14}\n",
                    timer.Elapsed.TotalSeconds, visible, interrupted, player.HasRenderedFrame,
                    draws, draws / timer.Elapsed.TotalSeconds, player.BenchmarkCanvasDraws - canvasBefore,
                    native, native / timer.Elapsed.TotalSeconds, managed, managed / timer.Elapsed.TotalSeconds,
                    player.BenchmarkTicks - ticksBefore, player.BenchmarkInvalidations - invalidationsBefore,
                    Windows.System.MemoryManager.AppMemoryUsage, player.BenchmarkState);
                log.AppendLine(player.BenchmarkNativeStoryTiming);
                player.Pause();
                player.Source = null;
                player.Dispose();
                player = null;
                root.Children.Clear();
                await MeasureDirectPresentationAsync(root, local, log);
                log.AppendLine("fixture=H264");
                await MeasureProductionViewerAsync(root, local, log);
                var hevcPackaged = await StorageFile.GetFileFromApplicationUriAsync(
                    new Uri("ms-appx:///Assets/Diagnostics/story-benchmark-hevc.mp4"));
                hevc = await hevcPackaged.CopyAsync(ApplicationData.Current.TemporaryFolder,
                    "amugram-story-benchmark-hevc.mp4", NameCollisionOption.ReplaceExisting);
                log.AppendLine("fixture=HEVC");
                await MeasureDirectPresentationAsync(root, hevc, log);
                await MeasureProductionViewerAsync(root, hevc, log);
                await MeasureSoftwareAsync(root, hevc, log, false);
                await MeasureSoftwareAsync(root, hevc, log, true);
                await MeasureSoftwareAsync(root, hevc, log, true, true, false);
                await MeasureSoftwareAsync(root, hevc, log, true, true, true);
                log.AppendLine("fixture=H264 frame-server");
                await MeasurePlatformAsync(root, local, log);
                await MeasurePlatformAsync(root, local, log, writableSurface: true);
                log.AppendLine("fixture=HEVC frame-server");
                await MeasurePlatformAsync(root, hevc, log, writableSurface: true);
            }
            catch (Exception ex) { log.AppendLine("error=" + ex.GetType().Name + " " + ex.HResult); }
            finally
            {
                if (player != null)
                {
                    player.Pause();
                    player.Source = null;
                    player.Dispose();
                }
                if (local != null) { try { await local.DeleteAsync(); } catch { } }
                if (hevc != null) { try { await hevc.DeleteAsync(); } catch { } }
                try
                {
                    var output = await ApplicationData.Current.LocalFolder.CreateFileAsync(
                        "StoryBenchmark.txt", CreationCollisionOption.ReplaceExisting);
                    await FileIO.WriteTextAsync(output, log.ToString());
                }
                catch (Exception ex) { log.AppendLine("writeError=" + ex.GetType().Name); }
                root.Children.Clear();
                root.Children.Add(new ScrollViewer { Content = new TextBlock { Text = log.ToString(),
                    Foreground = new SolidColorBrush(Colors.White), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12) } });
                Interlocked.Exchange(ref _running, 0);
            }
        }

        private static async Task MeasureSoftwareAsync(Grid root, StorageFile file, StringBuilder log, bool skipNonReferenceFilter, bool neon = false, bool scaleNeon = true)
        {
            AnimationView player = null;
            try
            {
                player = new AnimationView
                {
                    UseStoryPlaybackCadence = true, AutoPlay = true, IsLoopingEnabled = true,
                    CaptureBenchmarkFrames = true, BenchmarkSkipHevcNonReferenceFilter = skipNonReferenceFilter, BenchmarkUseStoryNeon = neon, BenchmarkUseStoryScaleNeon = scaleNeon,
                    Source = new Uri(file.Path)
                };
                root.Children.Add(player);
                var warmup = Stopwatch.StartNew();
                while (warmup.ElapsedMilliseconds < 10000 &&
                    (!player.HasRenderedFrame || player.BenchmarkDraws < 3 || !Window.Current.Visible))
                    await Task.Delay(250);
                int before = player.BenchmarkDraws;
                bool visible = Window.Current.Visible, interrupted = false;
                var timer = Stopwatch.StartNew();
                long last = 0;
                for (int i = 0; i < 20; i++)
                {
                    await Task.Delay(500);
                    long now = timer.ElapsedMilliseconds;
                    visible &= Window.Current.Visible;
                    if (!visible || now - last > 1500) interrupted = true;
                    last = now;
                }
                timer.Stop();
                int draws = player.BenchmarkDraws - before;
                log.AppendFormat(CultureInfo.InvariantCulture,
                    "hevcSoftware skipNonReferenceFilter={0} seconds={1:F3} visible={2} interrupted={3} draws={4} drawFps={5:F2} scaleNeon={6} scaleNeonFrames={7}\n",
                    skipNonReferenceFilter, timer.Elapsed.TotalSeconds, visible, interrupted, draws, draws / timer.Elapsed.TotalSeconds, scaleNeon, player.BenchmarkStoryScaleNeonFrames);
                log.AppendLine(player.BenchmarkNativeStoryTiming);
            }
            catch (Exception ex) { log.AppendLine("hevcSoftwareError=" + ex.GetType().Name); }
            finally
            {
                if (player != null) { player.Pause(); player.Source = null; player.Dispose(); root.Children.Remove(player); }
            }
        }

        private static async Task MeasureProductionViewerAsync(Grid root, StorageFile file, StringBuilder log)
        {
            StoryContent viewer = null;
            try
            {
                // Null message prevents all TDLib story requests. This opens the
                // same popup and forces its direct-player fallback on the fixture.
                viewer = new StoryContent(null);
                // Attach to the live XAML tree before opening its popup.
                root.Children.Add(viewer);
                await viewer.OpenDiagnosticVideoAsync(file.Path);
                var previous = viewer.DiagnosticPlaybackState;
                int changes = 0;
                bool visible = Window.Current.Visible, interrupted = false;
                var timer = Stopwatch.StartNew();
                long lastSample = 0;
                for (int i = 0; i < 12; i++)
                {
                    await Task.Delay(500);
                    long now = timer.ElapsedMilliseconds;
                    visible &= Window.Current.Visible;
                    if (!visible || now - lastSample > 1500) interrupted = true;
                    lastSample = now;
                    var state = viewer.DiagnosticPlaybackState;
                    if (state != previous) changes++;
                    previous = state;
                }
                timer.Stop();
                log.AppendFormat(CultureInfo.InvariantCulture,
                    "productionViewer seconds={0:F3} visible={1} interrupted={2} stateChanges={3}/12 final={4}\n" +
                    "Verify popup video, controls and overlay visually; state changes are not FPS.\n",
                    timer.Elapsed.TotalSeconds, visible, interrupted, changes, previous);
            }
            catch (Exception ex)
            {
                log.AppendLine("productionViewerError=" + ex.GetType().Name + ":0x" + ex.HResult.ToString("X8"));
            }
            finally { if (viewer != null) { viewer.ClosePreview(); root.Children.Remove(viewer); } }
        }

        // Direct XAML presentation leaves decoding and composition to the
        // platform. Position advances alone do not prove visible frames, so
        // capture the device screen during this phase to verify the picture.
        private static async Task MeasureDirectPresentationAsync(Grid root, StorageFile file, StringBuilder log)
        {
            if (!ApiInformation.IsTypePresent("Windows.UI.Xaml.Controls.MediaPlayerElement"))
            {
                log.AppendLine("directPresentation=unavailable");
                return;
            }

            MediaPlayer media = null;
            MediaSource source = null;
            MediaPlayerElement surface = null;
            string failure = "";
            try
            {
                source = MediaSource.CreateFromStorageFile(file);
                media = new MediaPlayer { AutoPlay = false, IsLoopingEnabled = true };
                media.MediaFailed += (sender, args) => failure = args.ErrorMessage ?? "unknown";
                surface = new MediaPlayerElement
                {
                    AreTransportControlsEnabled = false,
                    Stretch = Stretch.Uniform
                };
                surface.SetMediaPlayer(media);
                root.Children.Add(surface);
                root.Children.Add(new TextBlock
                {
                    Text = "Direct MediaPlayerElement — verify visible video",
                    Foreground = new SolidColorBrush(Colors.White),
                    VerticalAlignment = VerticalAlignment.Top,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    IsHitTestVisible = false
                });
                media.Source = source;
                media.Play();
                var session = media.PlaybackSession;
                var warmup = Stopwatch.StartNew();
                while (warmup.ElapsedMilliseconds < 5000 &&
                    (session.NaturalVideoWidth == 0 || session.Position == TimeSpan.Zero) && failure.Length == 0)
                    await Task.Delay(250);

                int advancingSamples = 0, wraps = 0;
                bool visible = Window.Current.Visible, interrupted = false;
                var previous = session.Position;
                var timer = Stopwatch.StartNew();
                long lastSample = 0;
                for (int i = 0; i < 30; i++)
                {
                    await Task.Delay(500);
                    long now = timer.ElapsedMilliseconds;
                    visible &= Window.Current.Visible;
                    if (!visible || now - lastSample > 1500) interrupted = true;
                    lastSample = now;
                    var position = session.Position;
                    if (position > previous) advancingSamples++;
                    else if (position < previous) wraps++;
                    previous = position;
                }
                timer.Stop();
                log.AppendFormat(CultureInfo.InvariantCulture,
                    "directPresentation=MediaPlayerElement seconds={0:F3} visible={1} interrupted={2}\n" +
                    "natural={3}x{4} advancingSamples={5}/30 wraps={6} state={7} failure={8}\n" +
                    "Visual presentation requires screen verification; position is not FPS.\n",
                    timer.Elapsed.TotalSeconds, visible, interrupted, session.NaturalVideoWidth,
                    session.NaturalVideoHeight, advancingSamples, wraps, session.PlaybackState, failure);
            }
            catch (Exception ex)
            {
                log.AppendLine("directPresentationError=" + ex.GetType().Name + ":0x" + ex.HResult.ToString("X8"));
            }
            finally
            {
                try { if (surface != null) surface.SetMediaPlayer(null); } catch { }
                if (media != null)
                {
                    media.Pause();
                    media.Source = null;
                    media.Dispose();
                }
                source?.Dispose();
                root.Children.Clear();
            }
        }

        // Frame-server mode differs from the normal MediaElement presentation
        // path. Notifications, copies and submitted draws do not prove
        // compositor presentation.
        private static async Task MeasurePlatformAsync(Grid root, StorageFile file, StringBuilder log, bool writableSurface = false)
        {
            if (!ApiInformation.IsPropertyPresent("Windows.Media.Playback.MediaPlayer", "IsVideoFrameServerEnabled") ||
                !ApiInformation.IsMethodPresent("Windows.Media.Playback.MediaPlayer", "CopyFrameToVideoSurface"))
            {
                log.AppendLine("platform=frame-server-unavailable");
                return;
            }

            MediaPlayer media = null;
            MediaSource source = null;
            SoftwareBitmap backing = null;
            CanvasRenderTarget writableTarget = null;
            TypedEventHandler<MediaPlayer, object> handler = null;
            int active = 1, pending = 0, events = 0, copies = 0, draws = 0, errors = 0;
            string lastError = "";
            try
            {
                var device = CanvasDevice.GetSharedDevice();
                if (writableSurface)
                    writableTarget = new CanvasRenderTarget(device, 720, 1280, 96,
                        Windows.Graphics.DirectX.DirectXPixelFormat.B8G8R8A8UIntNormalized, CanvasAlphaMode.Ignore);
                else
                    backing = new SoftwareBitmap(BitmapPixelFormat.Rgba8, 720, 1280, BitmapAlphaMode.Ignore);
                var imageSource = new CanvasImageSource(device, 720, 1280, 96);
                root.Children.Add(new Image { Source = imageSource, Stretch = Stretch.Uniform });
                var dispatcher = root.Dispatcher;
                source = MediaSource.CreateFromStorageFile(file);
                media = new MediaPlayer { IsVideoFrameServerEnabled = true, IsLoopingEnabled = true, AutoPlay = false };
                handler = (sender, args) =>
                {
                    if (Volatile.Read(ref active) == 0) return;
                    Interlocked.Increment(ref events);
                    // Coalesce UI work. A copied frame can be newer than the
                    // notification that scheduled this callback.
                    if (Interlocked.Exchange(ref pending, 1) != 0) return;
                    try
                    {
                        _ = dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                        {
                            var stage = "create-surface";
                            try
                            {
                                if (Volatile.Read(ref active) == 0) return;
                                using (var bitmap = writableSurface ? null : CanvasBitmap.CreateFromSoftwareBitmap(device, backing))
                                {
                                    CanvasBitmap frame = (CanvasBitmap)writableTarget ?? bitmap;
                                    stage = "copy-frame";
                                    sender.CopyFrameToVideoSurface(frame);
                                    Interlocked.Increment(ref copies);
                                    stage = "draw-frame";
                                    using (var drawing = imageSource.CreateDrawingSession(Colors.Black))
                                        drawing.DrawImage(frame);
                                }
                                Interlocked.Increment(ref draws);
                            }
                            catch (Exception ex)
                            {
                                lastError = stage + ":" + ex.GetType().Name + ":0x" + ex.HResult.ToString("X8");
                                Interlocked.Increment(ref errors);
                            }
                            finally { Volatile.Write(ref pending, 0); }
                        });
                    }
                    catch (Exception ex)
                    {
                        lastError = ex.GetType().Name + ":0x" + ex.HResult.ToString("X8");
                        Interlocked.Increment(ref errors);
                        Volatile.Write(ref pending, 0);
                    }
                };
                media.VideoFrameAvailable += handler;
                media.Source = source;
                media.Play();
                var warmup = Stopwatch.StartNew();
                while (warmup.ElapsedMilliseconds < 5000 && Volatile.Read(ref draws) < 3)
                    await Task.Delay(250);
                int eventsBefore = Volatile.Read(ref events), copiesBefore = Volatile.Read(ref copies);
                int drawsBefore = Volatile.Read(ref draws), errorsBefore = Volatile.Read(ref errors);
                bool visible = Window.Current.Visible, interrupted = false;
                var timer = Stopwatch.StartNew();
                long lastSample = 0;
                for (int i = 0; i < 20; i++)
                {
                    await Task.Delay(500);
                    long now = timer.ElapsedMilliseconds;
                    visible &= Window.Current.Visible;
                    if (!visible || now - lastSample > 1500) interrupted = true;
                    lastSample = now;
                }
                timer.Stop();
                int eventCount = Volatile.Read(ref events) - eventsBefore;
                int copyCount = Volatile.Read(ref copies) - copiesBefore;
                int drawCount = Volatile.Read(ref draws) - drawsBefore;
                log.AppendFormat(CultureInfo.InvariantCulture,
                    "platform=MediaPlayer frame-server surface=" + (writableSurface ? "render-target" : "software-bitmap") +
                    " seconds={0:F3} visible={1} interrupted={2}\n" +
                    "available={3} copies={4} canvasDrawSubmitted={5} errors={6} lastError={7}\n" +
                    "availableHz={8:F2} copyHz={9:F2} drawSubmitHz={10:F2}; compositor presentation unmeasured\n",
                    timer.Elapsed.TotalSeconds, visible, interrupted, eventCount, copyCount, drawCount,
                    Volatile.Read(ref errors) - errorsBefore, lastError,
                    eventCount / timer.Elapsed.TotalSeconds, copyCount / timer.Elapsed.TotalSeconds,
                    drawCount / timer.Elapsed.TotalSeconds);
            }
            catch (Exception ex)
            {
                log.AppendLine("platformError=" + ex.GetType().Name + ":0x" + ex.HResult.ToString("X8"));
            }
            finally
            {
                Volatile.Write(ref active, 0);
                if (media != null)
                {
                    if (handler != null) media.VideoFrameAvailable -= handler;
                    media.Pause();
                    media.Source = null;
                    media.Dispose();
                }
                source?.Dispose();
                root.Children.Clear();
                backing?.Dispose();
                writableTarget?.Dispose();
            }
        }
    }
}
#endif
