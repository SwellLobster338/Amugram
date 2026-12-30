using System;
using System.Diagnostics;
using System.Threading;
using Windows.Data.Json;
using Windows.Devices.Sensors;
using Windows.Foundation;

namespace Amugram.Common
{
    /// <summary>
    /// Owns the UWP gyrometer for one Mini App session. Sensor callbacks are sent
    /// through the supplied transport and do not depend on a XAML dispatcher.
    /// </summary>
    public sealed class MiniAppGyroscopeBridge : IDisposable
    {
        private readonly object _gate = new object();
        private readonly object _lifecycleGate = new object();
        private Gyrometer _sensor;
        private TypedEventHandler<Gyrometer, GyrometerReadingChangedEventArgs> _readingHandler;
        private Action<string, string> _sendEvent;
        private int _generation;
        private long _lastReadingTicks;
        private uint _refreshRateMilliseconds;
        private bool _disposed;

        public void Start(JsonObject eventData, Action<string, string> sendEvent)
        {
            lock (_lifecycleGate)
                StartCore(eventData, sendEvent);
        }

        private void StartCore(JsonObject eventData, Action<string, string> sendEvent)
        {
            if (sendEvent == null) return;
            StopCore();

            Gyrometer sensor;
            try { sensor = Gyrometer.GetDefault(); }
            catch (Exception) { sensor = null; }
            if (sensor == null)
            {
                sendEvent("gyroscope_failed", "{\"error\":\"UNSUPPORTED\"}");
                return;
            }

            var requestedInterval = ReadRefreshRate(eventData);
            var sensorInterval = Math.Max(requestedInterval, sensor.MinimumReportInterval);
            var generation = Interlocked.Increment(ref _generation);
            var handler = new TypedEventHandler<Gyrometer, GyrometerReadingChangedEventArgs>(
                (sender, args) => ReadingChanged(generation, sender, args));

            lock (_gate)
            {
                if (_disposed) return;
                _sensor = sensor;
                _readingHandler = handler;
                _sendEvent = sendEvent;
                _refreshRateMilliseconds = requestedInterval;
                _lastReadingTicks = 0;
                try
                {
                    sensor.ReportInterval = sensorInterval;
                    sensor.ReadingChanged += handler;
                }
                catch (Exception)
                {
                    _sensor = null;
                    _readingHandler = null;
                    _sendEvent = null;
                    Interlocked.Increment(ref _generation);
                    sendEvent("gyroscope_failed", "{\"error\":\"UNSUPPORTED\"}");
                    return;
                }
            }

            sendEvent("gyroscope_started", "{}");
        }

        public void Stop(Action<string, string> sendEvent)
        {
            lock (_lifecycleGate)
            {
                var wasStarted = StopCore();
                if (sendEvent != null)
                    sendEvent(wasStarted ? "gyroscope_stopped" : "gyroscope_failed",
                        wasStarted ? "{}" : "{\"error\":\"UNSUPPORTED\"}");
            }
        }

        public void Dispose()
        {
            lock (_lifecycleGate)
            {
                lock (_gate)
                {
                    _disposed = true;
                }
                StopCore();
            }
        }

        private bool StopCore()
        {
            Gyrometer sensor;
            TypedEventHandler<Gyrometer, GyrometerReadingChangedEventArgs> handler;
            lock (_gate)
            {
                Interlocked.Increment(ref _generation);
                sensor = _sensor;
                handler = _readingHandler;
                _sensor = null;
                _readingHandler = null;
                _sendEvent = null;
                _lastReadingTicks = 0;
            }

            if (sensor != null && handler != null)
            {
                try { sensor.ReadingChanged -= handler; }
                catch (Exception) { }
            }
            return sensor != null && handler != null;
        }

        private void ReadingChanged(int generation, Gyrometer sender, GyrometerReadingChangedEventArgs args)
        {
            if (args == null || args.Reading == null) return;
            var now = Stopwatch.GetTimestamp();
            lock (_gate)
            {
                if (_disposed || generation != _generation || !ReferenceEquals(sender, _sensor) || _sendEvent == null)
                    return;

                var elapsedTicks = now - _lastReadingTicks;
                var minimumTicks = _lastReadingTicks == 0 ? 0 :
                    (long)(_refreshRateMilliseconds * (double)Stopwatch.Frequency / 1000.0);
                if (_lastReadingTicks != 0 && elapsedTicks < minimumTicks) return;
                _lastReadingTicks = now;
                var transport = _sendEvent;
                var payload = new JsonObject();
                payload["x"] = JsonValue.CreateNumberValue(ToRadiansPerSecond(args.Reading.AngularVelocityX));
                payload["y"] = JsonValue.CreateNumberValue(ToRadiansPerSecond(args.Reading.AngularVelocityY));
                payload["z"] = JsonValue.CreateNumberValue(ToRadiansPerSecond(args.Reading.AngularVelocityZ));
                try { transport("gyroscope_changed", payload.Stringify()); }
                catch (Exception) { }
            }
        }

        private static double ToRadiansPerSecond(double degreesPerSecond)
        {
            if (double.IsNaN(degreesPerSecond) || double.IsInfinity(degreesPerSecond)) return 0;
            return degreesPerSecond * Math.PI / 180.0;
        }

        private static uint ReadRefreshRate(JsonObject eventData)
        {
            const uint defaultRate = 1000;
            if (eventData == null || !eventData.ContainsKey("refresh_rate") ||
                eventData["refresh_rate"].ValueType != JsonValueType.Number)
                return defaultRate;

            var value = eventData.GetNamedNumber("refresh_rate", defaultRate);
            if (double.IsNaN(value) || double.IsInfinity(value)) return defaultRate;
            if (value < 20) return 20;
            if (value > 1000) return 1000;
            return (uint)Math.Round(value);
        }
    }
}
