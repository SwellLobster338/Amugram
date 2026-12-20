// Exact default CF domains decoded from Flowseal config.py a232472c (MIT).
// No client-owned endpoints. Only the selected embedded proxy calls these routes.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
namespace Amugram.Services
{
    internal sealed class TgWsRoute
    {
        internal string Host, Domain;
        internal bool Fallback;
        internal int TimeoutSeconds => Fallback ? 6 : 3;
    }
    internal static class TgWsRoutes
    {
        private static readonly string[] CfDomains = { "pclead.co.uk",
            "offshor.co.uk",
            "cakeisalie.co.uk",
            "noskomnadzor.co.uk",
            "lovetrue.co.uk",
            "sorokdva.co.uk",
            "pyatdesyatdva.co.uk",
            "kartoshka.co.uk",
            "sorokodin.co.uk",
            "pyatdesyatodin.co.uk",
            "notelega.co.uk",
            "ebally.co.uk",
            "nebally.co.uk",
            "havegreatday.co.uk",
            "pomogite.co.uk",
            "fixtelega.co.uk",
            "sadnews.co.uk",
            "onedaychamp.co.uk",
            "stopblocking.co.uk",
            "nothingthere.co.uk" };
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, TgWsRoute> Preferred = new Dictionary<string, TgWsRoute>();
        private static readonly Dictionary<string, TgWsRoute> PreferredCf = new Dictionary<string, TgWsRoute>();
        private static int _rotation = -1;
        private static readonly Dictionary<string, DateTime> RejectedUntil = new Dictionary<string, DateTime>();
        private static readonly Dictionary<string, int> Strikes = new Dictionary<string, int>();
        // Forkgram shares CF-domain health across parallel main/media sessions;
        // direct media endpoints retain their own cooldown.
        private static string RouteKey(TgWsProtocol p, TgWsRoute r) => r.Fallback
            ? "CF:" + r.Domain.Substring(r.Domain.IndexOf('.') + 1)
            : Key(p) + ":" + r.Host + ":" + r.Domain;
        private static bool SameEndpoint(TgWsRoute a, TgWsRoute b) => a != null && b != null
            && a.Host == b.Host && a.Domain == b.Domain;
        private static bool Available(TgWsProtocol p, TgWsRoute r)
        {
            lock (Sync)
            {
                var key = RouteKey(p, r);
                if (!RejectedUntil.TryGetValue(key, out var until)) return true;
                if (DateTime.UtcNow < until) return false;
                RejectedUntil.Remove(key); return true;
            }
        }
        internal static void Rejected(TgWsProtocol p, TgWsRoute r)
        {
            if (r == null) return;
            Failed(p, r);
            lock (Sync)
            {
                var key = RouteKey(p, r);
                if (RejectedUntil.TryGetValue(key, out var deadline) && deadline > DateTime.UtcNow) return;
                Strikes.TryGetValue(key, out var strikes);
                Strikes[key] = Math.Min(strikes + 1, 4);
                RejectedUntil[key] = DateTime.UtcNow.AddSeconds(Math.Min(300, 30 * (1 << Math.Min(strikes, 4))));
            }
        }
        private static string Key(TgWsProtocol protocol) => protocol.Dc + ":" + protocol.Test + ":" + protocol.Media;
        internal static IEnumerable<TgWsRoute> For(TgWsProtocol protocol)
        {
            TgWsRoute preferred;
            lock (Sync)
            {
                if (!Preferred.TryGetValue(Key(protocol), out preferred))
                    PreferredCf.TryGetValue(protocol.Dc + ":" + protocol.Test, out preferred);
            }
            if (preferred != null && Available(protocol, preferred)) yield return preferred;
            var dc = protocol.Dc == 203 ? 2 : protocol.Dc;
            int start = (Interlocked.Increment(ref _rotation) & int.MaxValue) % CfDomains.Length;
            // Exhaust independent CF routes before blocked direct endpoints.
            // BridgeConnection races at most two handshakes; unhealthy routes are skipped.
            if (!protocol.Test)
            for (int i = 0; i < CfDomains.Length; i++)
            {
                var domain = "kws" + dc + "." + CfDomains[(start+i)%CfDomains.Length];
                var route = new TgWsRoute { Host = domain, Domain = domain, Fallback = true };
                if ((preferred == null || preferred.Domain != domain) && Available(protocol, route)) yield return route;
            }
            foreach (var domain in protocol.Domains())
            foreach (var host in TgWsWebSocket.Hosts(protocol.Dc, protocol.Test, domain))
                if (preferred == null || preferred.Host != host || preferred.Domain != domain)
                {
                    var route = new TgWsRoute { Host = host, Domain = domain };
                    if (Available(protocol, route)) yield return route;
                }
        }

        internal static void Connected(TgWsProtocol protocol, TgWsRoute route)
        { lock (Sync) {
            RejectedUntil.Remove(RouteKey(protocol, route)); Strikes.Remove(RouteKey(protocol, route));
            Preferred[Key(protocol)] = route; if (route.Fallback) PreferredCf[protocol.Dc + ":" + protocol.Test] = route;
        } }
        internal static void Failed(TgWsProtocol protocol, TgWsRoute route)
        {
            lock (Sync)
            {
                if (Preferred.TryGetValue(Key(protocol), out var old) && SameEndpoint(old, route)) Preferred.Remove(Key(protocol));
                var cfKey = protocol.Dc + ":" + protocol.Test;
                if (PreferredCf.TryGetValue(cfKey, out var shared) && SameEndpoint(shared, route)) PreferredCf.Remove(cfKey);
            }
        }
    }
}
