using System;
using System.Globalization;
using Windows.Foundation;
using Windows.Devices.Sensors;

namespace Amugram.Common
{
    /// <summary>
    /// Owns accelerometer access for one Mini App page. The callback may run on a
    /// sensor thread; its consumer must marshal events to the WebView dispatcher.
    /// </summary>
    public sealed class MiniAppAccelerometerBridge : IDisposable
    {
        private readonly object _gate = new object();
        private readonly Action<string, string> _sendEvent;
        private Accelerometer _sensor;
        private TypedEventHandler<Accelerometer, AccelerometerReadingChangedEventArgs> _readingHandler;
        private long _lastSampleTicks;
        private int _requestedInterval = 1000;
        private bool _disposed;

        public MiniAppAccelerometerBridge(Action<string, string> sendEvent)
        {
            _sendEvent = sendEvent ?? throw new ArgumentNullException(nameof(sendEvent));
        }

        public void Start(int refreshRate)
        {
            refreshRate = NormalizeRefreshRate(refreshRate);
            string eventName = "accelerometer_failed";
            lock (_gate)
            {
                if (_disposed) return;

                if (_sensor == null)
                {
                    try { _sensor = Accelerometer.GetDefault(); }
                    catch (Exception) { _sensor = null; }
                    if (_sensor == null)
                    {
                        eventName = "accelerometer_failed";
                    }
                    else
                    {
                        _readingHandler = ReadingChanged;
                        _sensor.ReadingChanged += _readingHandler;
                    }
                }

                if (_sensor != null)
                {
                    _requestedInterval = refreshRate;
                    try
                    {
                        var minimum = Math.Max(1u, _sensor.MinimumReportInterval);
                        _sensor.ReportInterval = Math.Max(minimum, (uint)refreshRate);
                        _lastSampleTicks = 0;
                        eventName = "accelerometer_started";
                    }
                    catch (Exception)
                    {
                        StopSensorLocked();
                        eventName = "accelerometer_failed";
                    }
                }
            }

            _sendEvent(eventName, eventName == "accelerometer_failed" ? "{\"error\":\"UNSUPPORTED\"}" : "{}");
        }

        public void Stop()
        {
            string eventName;
            lock (_gate)
            {
                if (_disposed) return;
                if (_sensor == null)
                {
                    eventName = "accelerometer_failed";
                }
                else
                {
                    StopSensorLocked();
                    eventName = "accelerometer_stopped";
                }
            }
            _sendEvent(eventName, eventName == "accelerometer_failed" ? "{\"error\":\"UNSUPPORTED\"}" : "{}");
        }

        private void ReadingChanged(Accelerometer sender, AccelerometerReadingChangedEventArgs args)
        {
            Action<string, string> callback;
            string payload;
            lock (_gate)
            {
                if (_disposed || !ReferenceEquals(sender, _sensor)) return;
                var now = System.Diagnostics.Stopwatch.GetTimestamp();
                if (_lastSampleTicks != 0 &&
                    (now - _lastSampleTicks) * 1000.0 / System.Diagnostics.Stopwatch.Frequency < _requestedInterval)
                    return;
                _lastSampleTicks = now;

                var reading = args.Reading;
                payload = "{\"x\":" + reading.AccelerationX.ToString("R", CultureInfo.InvariantCulture) +
                    ",\"y\":" + reading.AccelerationY.ToString("R", CultureInfo.InvariantCulture) +
                    ",\"z\":" + reading.AccelerationZ.ToString("R", CultureInfo.InvariantCulture) + "}";
                callback = _sendEvent;
            }
            try { callback("accelerometer_changed", payload); }
            catch (Exception) { }
        }

        private void StopSensorLocked()
        {
            var sensor = _sensor;
            var handler = _readingHandler;
            _sensor = null;
            _readingHandler = null;
            _lastSampleTicks = 0;
            if (sensor == null) return;
            try
            {
                if (handler != null) sensor.ReadingChanged -= handler;
                sensor.ReportInterval = 0;
            }
            catch (Exception) { }
        }

        private static int NormalizeRefreshRate(int refreshRate)
        {
            if (refreshRate <= 0) return 1000;
            return Math.Max(20, Math.Min(1000, refreshRate));
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
                StopSensorLocked();
            }
        }
    }
}
