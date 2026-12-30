# Proxy for calls

The settings checkbox is disabled. CallsService creates VoipDescriptor without proxy fields, and VoipManager.cpp passes .proxy = NULL to tgcalls. The TDLib proxy setting controls its own connections.

The vendored tgcalls Instance.h defines Proxy with host, port, login and password. NetworkManager.cpp passes it to the allocator. The v2 NativeNetworkingImpl stores the proxy and disables UDP/STUN when present. Its socket factory forwards proxy_info. Verify actual SOCKS5 routing for each supported call version before exposing the setting.

Implementation requires a WinRT descriptor extension, propagation of the selected SOCKS5 proxy and the user's preference from managed settings, and native ARM32 rebuild. MTProto and the embedded WebSocket proxy must not be passed as SOCKS5. Keep credentials out of logs. Test direct and proxy calls, reconnect and fallback behavior on Lumia before enabling the checkbox. Native rebuild and device validation remain pending.
