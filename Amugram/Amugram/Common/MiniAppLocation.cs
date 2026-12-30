using System;
using System.Threading.Tasks;
using Windows.Data.Json;
using Windows.Devices.Geolocation;
using Windows.UI.Xaml.Controls;
using Windows.System;
using Amugram.Controls;

namespace Amugram.Common
{
    // One instance per open Mini App. Consent is never shared between bots.
    internal sealed class MiniAppLocation
    {
        private bool _requested;
        private bool _granted;
        private bool _busy;
        private bool _osDenied;
        private int _generation;

        // Call whenever the page changes bot, origin or account, and on close.
        public void Reset()
        {
            _generation++;
            _requested = false;
            _granted = false;
            _osDenied = false;
            _busy = false;
        }

        public string Check()
        {
            var result = new JsonObject();
            result["available"] = JsonValue.CreateBooleanValue(true);
            result["access_requested"] = JsonValue.CreateBooleanValue(_requested);
            result["access_granted"] = JsonValue.CreateBooleanValue(_granted && !_osDenied);
            return result.Stringify();
        }

        public async Task<string> RequestAsync(string botName)
        {
            var result = new JsonObject();
            result["available"] = JsonValue.CreateBooleanValue(false);
            if (_busy) return result.Stringify();
            var generation = _generation;
            _busy = true;
            try
            {
                if (!_requested)
                {
                    var consent = await MessagePopup.ShowAsync(
                        string.Format(Services.LocaleService.Current.GetString("MiniAppLocationPrompt"), botName),
                        Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                    if (generation != _generation) return result.Stringify();
                    _requested = true;
                    _granted = consent == ContentDialogResult.Primary;
                }
                if (!_granted) return result.Stringify();
                var access = await Geolocator.RequestAccessAsync();
                if (generation != _generation) return result.Stringify();
                _osDenied = access != GeolocationAccessStatus.Allowed;
                if (_osDenied) return result.Stringify();
                var position = await new Geolocator().GetGeopositionAsync();
                if (generation != _generation) return result.Stringify();
                var coordinate = position.Coordinate;
                result["available"] = JsonValue.CreateBooleanValue(true);
                result["latitude"] = JsonValue.CreateNumberValue(coordinate.Point.Position.Latitude);
                result["longitude"] = JsonValue.CreateNumberValue(coordinate.Point.Position.Longitude);
                result["horizontal_accuracy"] = JsonValue.CreateNumberValue(coordinate.Accuracy);
                result["altitude"] = JsonValue.CreateNullValue();
                result["course"] = JsonValue.CreateNullValue();
                result["speed"] = JsonValue.CreateNullValue();
                result["vertical_accuracy"] = JsonValue.CreateNullValue();
                result["course_accuracy"] = JsonValue.CreateNullValue();
                result["speed_accuracy"] = JsonValue.CreateNullValue();
            }
            catch { if (generation == _generation) _osDenied = true; }
            finally { if (generation == _generation) _busy = false; }
            return result.Stringify();
        }

        // The launcher only confirms that Settings was opened. It never grants
        // bot or OS access. The next RequestAsync asks for bot consent again
        // and checks the OS permission through RequestAccessAsync.
        public async Task<bool> OpenSettingsAsync(string botName)
        {
            if (_busy) return false;
            var generation = _generation;
            _busy = true;
            try
            {
                var russian = Services.LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true;
                var message = russian
                    ? $"Открыть системные настройки геолокации для проверки доступа? Разрешение для {botName} будет запрошено отдельно."
                    : $"Open system location settings to review access? Permission for {botName} will be requested separately.";
                var consent = await MessagePopup.ShowAsync(message, Strings.Resources.AppName, Strings.Resources.OK, Strings.Resources.Cancel);
                if (generation != _generation || consent != ContentDialogResult.Primary) return false;
                var opened = await Launcher.LaunchUriAsync(new Uri("ms-settings:privacy-location"));
                if (generation != _generation || !opened) return false;
                Reset();
                return true;
            }
            catch { return false; }
            finally { if (generation == _generation) _busy = false; }
        }
    }
}
