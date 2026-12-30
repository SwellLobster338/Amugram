using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.ApplicationModel.Activation;
using Windows.Data.Json;
using Windows.Foundation.Metadata;
using Windows.Storage;
using Windows.UI.StartScreen;

namespace Amugram.Common
{
    // Only original Telegram links can be pinned. A WebAppUrl is a temporary
    // authenticated URL and must never be persisted or used as a tile target.
    internal static class MiniAppHomeScreen
    {
        internal enum Status { Unsupported, Missing, Added }

        private const string Prefix = "miniapp_";
        private const string SettingPrefix = "miniapp.tile.";
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private static readonly TimeSpan GestureLifetime = TimeSpan.FromSeconds(10);

        internal static bool IsCanonicalLink(Uri link)
        {
            return link != null && link.IsAbsoluteUri && link.AbsoluteUri.Length <= 2048 &&
                link.Scheme == "https" && link.Host.Equals("t.me", StringComparison.OrdinalIgnoreCase) &&
                link.IsDefaultPort && string.IsNullOrEmpty(link.UserInfo) &&
                string.IsNullOrEmpty(link.Fragment) && link.AbsolutePath.Length > 1;
        }

        private static bool Supported => ApiInformation.IsTypePresent("Windows.UI.StartScreen.SecondaryTile") &&
            ApiInformation.IsMethodPresent("Windows.UI.StartScreen.SecondaryTile", "RequestCreateAsync");

        private static async Task<bool> IsVerifiedAsync(IProtoService service, long botId, Uri link, Func<bool> isCurrent)
        {
            if (service == null || botId <= 0 || !IsCanonicalLink(link) || isCurrent == null || !isCurrent()) return false;
            try
            {
                var type = await service.SendAsync(new GetInternalLinkType(link.AbsoluteUri));
                string username;
                bool main;
                if (type is InternalLinkTypeMainWebApp mainApp) { username = mainApp.BotUsername; main = true; }
                else if (type is InternalLinkTypeWebApp app) { username = app.BotUsername; main = false; }
                else return false;
                if (string.IsNullOrEmpty(username) || !isCurrent()) return false;
                var chat = await service.SendAsync(new SearchPublicChat(username)) as Chat;
                var user = chat?.Type is ChatTypePrivate peer ? service.GetUser(peer.UserId) : null;
                return isCurrent() && user?.Id == botId && user.Type is UserTypeBot bot && (!main || bot.HasMainWebApp);
            }
            catch (Exception) { return false; }
        }

        private static string TileId(int session, long botId, Uri link)
        {
            var input = session.ToString(CultureInfo.InvariantCulture) + ":" +
                botId.ToString(CultureInfo.InvariantCulture) + ":" + link.AbsoluteUri;
            using (var hash = SHA256.Create())
            {
                var bytes = hash.ComputeHash(Encoding.UTF8.GetBytes(input));
                return Prefix + BitConverter.ToString(bytes, 0, 16).Replace("-", "").ToLowerInvariant();
            }
        }

        private static bool Fresh(DateTimeOffset gesture)
        {
            var age = DateTimeOffset.UtcNow - gesture;
            return age >= TimeSpan.Zero && age <= GestureLifetime;
        }

        internal static async Task<Status> CheckAsync(IProtoService service, long botId, Uri canonicalLink, Func<bool> isCurrent)
        {
            try
            {
                if (!Supported || !await IsVerifiedAsync(service, botId, canonicalLink, isCurrent)) return Status.Unsupported;
                return SecondaryTile.Exists(TileId(service.SessionId, botId, canonicalLink)) ? Status.Added : Status.Missing;
            }
            catch (Exception) { return Status.Unsupported; }
        }

        // Call on the UI thread after a trusted Mini App interaction. Never pass
        // a timestamp obtained from the web content itself.
        internal static async Task<bool> AddAsync(IProtoService service, long botId, Uri canonicalLink,
            string displayName, DateTimeOffset gesture, Func<bool> isCurrent)
        {
            if (!Fresh(gesture) || isCurrent == null || !isCurrent()) return false;
            await Gate.WaitAsync();
            try
            {
                if (!Supported || !Fresh(gesture) || !await IsVerifiedAsync(service, botId, canonicalLink, isCurrent) ||
                    !Fresh(gesture) || !isCurrent()) return false;
                var id = TileId(service.SessionId, botId, canonicalLink);
                var settings = ApplicationData.Current.LocalSettings.Values;
                var key = SettingPrefix + id;
                var record = new JsonObject();
                record["session"] = Windows.Data.Json.JsonValue.CreateStringValue(service.SessionId.ToString(CultureInfo.InvariantCulture));
                record["bot"] = Windows.Data.Json.JsonValue.CreateStringValue(botId.ToString(CultureInfo.InvariantCulture));
                record["link"] = Windows.Data.Json.JsonValue.CreateStringValue(canonicalLink.AbsoluteUri);
                var previous = settings.ContainsKey(key) ? settings[key] : null;
                settings[key] = record.Stringify();
                if (SecondaryTile.Exists(id)) return true;
                try
                {
                    var name = string.IsNullOrWhiteSpace(displayName) ? "Mini App" : displayName.Trim();
                    if (name.Length > 64) name = name.Substring(0, 64);
                    var tile = new SecondaryTile(id, name, id,
                        new Uri("ms-appx:///Assets/Logos/Square150x150Logo.png"), TileSize.Default);
                    if (await tile.RequestCreateAsync()) return true;
                }
                catch (Exception) { }
                if (previous == null) settings.Remove(key); else settings[key] = previous;
                return false;
            }
            catch (Exception) { return false; }
            finally { Gate.Release(); }
        }

        // The activation contains only an opaque tile id. The original link
        // and account are recovered from app-local storage and checked again.
        internal static bool TryGetActivation(IActivatedEventArgs args, out int session, out long botId, out Uri link)
        {
            session = 0; botId = 0; link = null;
            if (!(args is LaunchActivatedEventArgs launch)) return false;
            var id = launch.TileId;
            if (string.IsNullOrEmpty(id) || id.Length != Prefix.Length + 32 ||
                !id.StartsWith(Prefix, StringComparison.Ordinal) || launch.Arguments != id) return false;
            for (int i = Prefix.Length; i < id.Length; i++)
                if (!((id[i] >= '0' && id[i] <= '9') || (id[i] >= 'a' && id[i] <= 'f'))) return false;
            try
            {
                var values = ApplicationData.Current.LocalSettings.Values;
                if (!values.TryGetValue(SettingPrefix + id, out var raw) || !(raw is string json) ||
                    !JsonObject.TryParse(json, out var record) ||
                    !int.TryParse(record.GetNamedString("session"), NumberStyles.None, CultureInfo.InvariantCulture, out var s) ||
                    !long.TryParse(record.GetNamedString("bot"), NumberStyles.None, CultureInfo.InvariantCulture, out var b) || b <= 0 ||
                    !Uri.TryCreate(record.GetNamedString("link"), UriKind.Absolute, out var uri) || !IsCanonicalLink(uri) ||
                    TileId(s, b, uri) != id) return false;
                session = s; botId = b; link = uri;
                return true;
            }
            catch (Exception) { return false; }
        }

        internal static Task<bool> VerifyActivationAsync(IProtoService service, long botId, Uri link, Func<bool> isCurrent)
        {
            return IsVerifiedAsync(service, botId, link, isCurrent);
        }
    }
}
