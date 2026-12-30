using System;
using Telegram.Td.Api;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Controls
{
    /// <summary>
    /// Responsive waveform scrubber for TDLib voice notes. The byte data is
    /// Telegram's packed 5-bit waveform; playback stays in PlaybackService.
    /// </summary>
    public class ProgressVoice : PlaybackSlider
    {
        private readonly object _waveformLock = new object();
        private Path _played;
        private Path _unplayed;
        private RectangleGeometry _progressClip;
        private byte[] _waveform = Array.Empty<byte>();

        public ProgressVoice()
        {
            DefaultStyleKey = typeof(ProgressVoice);
            SizeChanged += OnSizeChanged;
        }

        protected override void OnApplyTemplate()
        {
            _played = GetTemplateChild("ProgressBarIndicator") as Path;
            _unplayed = GetTemplateChild("HorizontalTrackRect") as Path;
            _progressClip = new RectangleGeometry();
            if (_played != null) _played.Clip = _progressClip;
            base.OnApplyTemplate();
            RebuildWaveform();
            UpdateProgressClip();
        }

        public void UpdateWave(VoiceNote voiceNote)
        {
            // TDLib may reuse its IList while messages are being rebound. Copy it
            // before a SizeChanged callback reads it so Count/index can never race.
            var source = voiceNote?.Waveform;
            byte[] snapshot = Array.Empty<byte>();
            if (source != null)
            {
                try
                {
                    var count = Math.Max(0, Math.Min(source.Count, 8192));
                    snapshot = new byte[count];
                    for (var index = 0; index < count; index++)
                    {
                        snapshot[index] = source[index];
                    }
                }
                catch (ArgumentException)
                {
                    // A recycled/mutated TDLib collection is equivalent to an
                    // empty waveform; the audio message itself remains playable.
                    snapshot = Array.Empty<byte>();
                }
                catch (InvalidOperationException)
                {
                    snapshot = Array.Empty<byte>();
                }
            }

            lock (_waveformLock)
            {
                // Message updates can rebind the same voice note repeatedly.
                // Preserve the existing geometry when the waveform is unchanged.
                if (WaveformsEqual(_waveform, snapshot)) return;
                _waveform = snapshot;
            }

            RequestWaveformRebuild();
        }

        private static bool WaveformsEqual(byte[] left, byte[] right)
        {
            if (ReferenceEquals(left, right)) return true;
            if (left == null || right == null || left.Length != right.Length) return false;
            for (var index = 0; index < left.Length; index++)
                if (left[index] != right[index]) return false;
            return true;
        }

        protected override void OnValueChanged(double oldValue, double newValue)
        {
            base.OnValueChanged(oldValue, newValue);
            UpdateProgressClip();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            RebuildWaveform();
            UpdateProgressClip();
        }

        private void RequestWaveformRebuild()
        {
            if (Dispatcher == null || Dispatcher.HasThreadAccess)
            {
                RebuildWaveform();
                UpdateProgressClip();
                return;
            }

            // Paths are XAML objects and must only be mutated on their UI thread.
            var ignored = Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () =>
            {
                RebuildWaveform();
                UpdateProgressClip();
            });
        }

        private void RebuildWaveform()
        {
            try
            {
                BuildWaveformGeometry();
            }
            catch (ArgumentException)
            {
                // Older Mobile XAML can reject geometry during template recycling.
                // Keep the previous path and allow playback to continue.
            }
        }

        private void BuildWaveformGeometry()
        {
            var width = ActualWidth;
            var actualHeight = ActualHeight;
            if (_played == null || _unplayed == null || double.IsNaN(width) || double.IsInfinity(width) ||
                double.IsNaN(actualHeight) || double.IsInfinity(actualHeight) || width <= 0 || actualHeight <= 0)
            {
                return;
            }

            byte[] waveformBytes;
            lock (_waveformLock)
            {
                waveformBytes = _waveform;
            }

            var sampleCount = waveformBytes.Length * 8 / 5;
            var maxBars = Math.Max(1, Math.Min(512, (int)Math.Floor((width + 1.5) / 4.0)));
            var height = Math.Max(12, Math.Min(20, actualHeight));
            var center = height / 2.0;
            var barWidth = 2.5;
            var step = Math.Max(barWidth + 1.5, width / (double)maxBars);
            var waveform = new GeometryGroup();
            var playedWaveform = new GeometryGroup();

            for (var bar = 0; bar < maxBars; bar++)
            {
                var start = maxBars == 1 ? 0 : (int)Math.Floor(bar * sampleCount / (double)maxBars);
                var end = maxBars == 1 ? sampleCount : Math.Max(start + 1, (int)Math.Floor((bar + 1) * sampleCount / (double)maxBars));
                end = Math.Min(sampleCount, end);
                var peak = 0;
                for (var sample = start; sample < end; sample++)
                {
                    peak = Math.Max(peak, ReadSample(waveformBytes, sample));
                }

                var amplitude = Math.Max(2.5, (peak / 31.0) * (height - 5.0));
                var x = Math.Max(0, Math.Min(width, bar * step + barWidth / 2.0));
                waveform.Children.Add(new LineGeometry
                {
                    StartPoint = new Windows.Foundation.Point(x, center - amplitude / 2.0),
                    EndPoint = new Windows.Foundation.Point(x, center + amplitude / 2.0)
                });
                playedWaveform.Children.Add(new LineGeometry
                {
                    StartPoint = new Windows.Foundation.Point(x, center - amplitude / 2.0),
                    EndPoint = new Windows.Foundation.Point(x, center + amplitude / 2.0)
                });
            }

            // UWP XAML on Mobile can reject attaching one Geometry to two Paths.
            // Each path owns its geometry even though the coordinates match.
            _played.Data = playedWaveform;
            _unplayed.Data = waveform;
        }

        private static int ReadSample(byte[] waveform, int index)
        {
            if (waveform == null || index < 0)
            {
                return 0;
            }

            var bit = index * 5;
            var byteIndex = bit / 8;
            var shift = bit % 8;
            if (byteIndex >= waveform.Length)
            {
                return 0;
            }

            var packed = (int)waveform[byteIndex];
            if (byteIndex + 1 < waveform.Length)
            {
                packed |= waveform[byteIndex + 1] << 8;
            }

            return (packed >> shift) & 0x1f;
        }

        private void UpdateProgressClip()
        {
            var width = ActualWidth;
            var height = ActualHeight;
            if (_played == null || !IsFinite(width) || !IsFinite(height) || width <= 0 || height <= 0)
            {
                return;
            }

            var minimum = Minimum;
            var maximum = Maximum;
            var value = Value;
            var progress = 0.0;
            if (IsFinite(minimum) && IsFinite(maximum) && IsFinite(value))
            {
                var range = maximum - minimum;
                if (IsFinite(range) && range > 0)
                {
                    var normalized = (value - minimum) / range;
                    if (IsFinite(normalized))
                    {
                        progress = Math.Max(0, Math.Min(1, normalized));
                    }
                }
            }

            var rect = new Rect(0, 0, width * progress, height);
            if (_progressClip != null && !_progressClip.Rect.Equals(rect)) _progressClip.Rect = rect;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
