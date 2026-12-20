using System;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;

namespace Amugram.Services
{
    // Upgrade cleanup only. No registration, network tunnel or native imports.
    internal static class RetiredTunnelMigration
    {
        internal static bool IsRetired(Proxy proxy) => proxy?.Server == "127.0.0.1"
            && proxy.Port >= 45000 && proxy.Port < 55000
            && proxy.Type is ProxyTypeSocks5 socks && socks.Username == "amugram-warp";

        internal static async Task RemoveAsync(Func<Function, Task<BaseObject>> send, int sessionId)
        {
            var response = await send(new GetProxies());
            Check(response);
            if (!(response is AddedProxies list)) throw new InvalidOperationException("Proxy list unavailable during upgrade");
            var retired = list.Proxies.Where(p => IsRetired(p.Proxy)).ToArray();
            if (retired.Any(p => p.IsEnabled))
            {
                // Disable the dead listener before any fallible replacement work.
                Check(await send(new DisableProxy()));
                var replacement = list.Proxies.FirstOrDefault(p => TgWsProxyService.IsBuiltIn(p.Proxy));
                if (replacement == null)
                {
                    var added = await send(new AddProxy(TgWsProxyService.CreateEntry(sessionId), false, string.Empty));
                    Check(added);
                    replacement = added as AddedProxy;
                    if (replacement == null) throw new InvalidOperationException("TG WS Proxy entry was not created");
                }
                Check(await send(new EnableProxy(replacement.Id)));
            }
            foreach (var entry in retired) Check(await send(new RemoveProxy(entry.Id)));
        }
        private static void Check(BaseObject response)
        {
            if (response is Error error) throw new InvalidOperationException(error.Message);
        }
    }
}
