using System;

namespace Amugram.Common
{
    // Fail closed until a device-tested, user-verification-bound secure store is
    // available. Windows Hello consent alone does not encrypt a stored token.
    internal sealed class MiniAppBiometry
    {
        private readonly string _deviceId = Guid.NewGuid().ToString("N");
        private bool _initialized;
        private bool _accessRequested;

        private string Info => "{\"available\":false,\"access_requested\":" + (_accessRequested ? "true" : "false")
            + ",\"access_granted\":false,\"token_saved\":false,\"device_id\":\"" + _deviceId + "\"}";

        // Call on the page UI thread after the existing origin validation.
        // No incoming token is read, retained, logged or returned.
        public bool TryHandle(string eventType, Action<string, string> send)
        {
            if (send == null) throw new ArgumentNullException(nameof(send));
            switch (eventType)
            {
                case "web_app_biometry_get_info":
                    _initialized = true;
                    send("biometry_info_received", Info);
                    return true;
                case "web_app_biometry_request_access":
                    _initialized = true;
                    _accessRequested = true;
                    send("biometry_info_received", Info);
                    return true;
                case "web_app_biometry_request_auth":
                    if (!_initialized) send("biometry_info_received", Info);
                    send("biometry_auth_requested", "{\"status\":\"failed\"}");
                    return true;
                case "web_app_biometry_update_token":
                    if (!_initialized) send("biometry_info_received", Info);
                    send("biometry_token_updated", "{\"status\":\"failed\"}");
                    return true;
                case "web_app_biometry_open_settings":
                    // No permission or secure token exists to configure.
                    return true;
                default:
                    return false;
            }
        }
    }
}
