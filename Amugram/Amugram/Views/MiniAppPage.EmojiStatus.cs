using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.Data.Json;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views
{
    public sealed partial class MiniAppPage
    {
        private MiniAppEmojiStatus _emojiStatus;
        private Uri _emojiOrigin;
        private IProtoService _emojiService;
        private long _emojiBot, _emojiGestureStamp;
        private int _emojiGeneration;
        private bool _emojiHandling, _emojiAccess;

        private void ClearMiniAppEmojiStatus()
        {
            _emojiStatus = null;
            _emojiOrigin = null;
            _emojiService = null;
            _emojiBot = 0;
            _emojiGestureStamp = 0;
            _emojiAccess = false;
        }

        private void EnsureMiniAppEmojiStatus()
        {
            if (_service == null || _origin == null || _botId <= 0) return;
            if (_emojiStatus != null && ReferenceEquals(_emojiOrigin, _origin) &&
                ReferenceEquals(_emojiService, _service) && _emojiBot == _botId && _emojiGeneration == _navigationGeneration) return;
            var origin = _origin;
            var service = _service;
            var bot = _botId;
            var generation = _navigationGeneration;
            bool Current() => ReferenceEquals(origin, _origin) && ReferenceEquals(service, _service)
                && bot == _botId && generation == _navigationGeneration;
            _emojiOrigin = origin;
            _emojiService = service;
            _emojiBot = bot;
            _emojiGeneration = generation;
            _emojiGestureStamp = 0;
            _emojiAccess = false;
            _emojiStatus = new MiniAppEmojiStatus(bot, service.SendAsync, Current, () => Current() && _emojiAccess);
        }

        // Call only from trusted host-observed pointer/key or native button input.
        private void RecordMiniAppEmojiGesture()
        {
            EnsureMiniAppEmojiStatus();
            if (_emojiStatus == null || !ReferenceEquals(_emojiOrigin, _origin) ||
                !ReferenceEquals(_emojiService, _service) || _emojiBot != _botId || _emojiGeneration != _navigationGeneration) return;
            _emojiGestureStamp = Stopwatch.GetTimestamp();
            _emojiStatus.RecordUserGesture();
        }

        private static bool EmojiStatusPayload(JsonObject envelope, out string id, out int duration)
        {
            id = null;
            duration = 0;
            if (envelope == null || !envelope.ContainsKey("eventData")) return false;
            var data = envelope["eventData"];
            JsonObject obj;
            if (data.ValueType == JsonValueType.Object) obj = data.GetObject();
            else if (data.ValueType == JsonValueType.String && JsonObject.TryParse(data.GetString(), out var parsed)) obj = parsed;
            else return false;
            if (!obj.ContainsKey("custom_emoji_id") || obj["custom_emoji_id"].ValueType != JsonValueType.String) return false;
            id = obj["custom_emoji_id"].GetString();
            if (id.Length > 20) { id = null; return false; }
            if (!obj.ContainsKey("duration")) return true;
            if (obj["duration"].ValueType != JsonValueType.Number) { duration = -1; return false; }
            var value = obj["duration"].GetNumber();
            if (double.IsNaN(value) || value < 0 || value > int.MaxValue || value != Math.Truncate(value))
            { duration = -1; return false; }
            duration = (int)value;
            return true;
        }

        private static string EmojiConsentText(string russian, string english)
        {
            return LocaleService.Current.Language?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true ? russian : english;
        }

        private async Task<bool> HandleMiniAppEmojiStatusAsync(string type, JsonObject envelope)
        {
            if (type != "web_app_request_emoji_status_access" && type != "web_app_set_emoji_status") return false;
            EnsureMiniAppEmojiStatus();
            var stamp = _emojiGestureStamp;
            var elapsed = Stopwatch.GetTimestamp() - stamp;
            if (_emojiStatus == null || stamp == 0 || elapsed < 0 || elapsed > Stopwatch.Frequency * 10L || _emojiHandling) return true;
            var helper = _emojiStatus;
            var service = _emojiService;
            var bot = _emojiBot;
            var origin = _emojiOrigin;
            var generation = _emojiGeneration;
            bool Current() => ReferenceEquals(helper, _emojiStatus) && ReferenceEquals(service, _service)
                && ReferenceEquals(origin, _origin) && bot == _botId && generation == _navigationGeneration;
            async Task<bool> Confirm(string title, string body)
            {
                if (!Current()) return false;
                var dialog = new ContentDialog { Title = title, Content = new TextBlock { Text = body, TextWrapping = Windows.UI.Xaml.TextWrapping.Wrap },
                    PrimaryButtonText = Strings.Resources.OK, CloseButtonText = Strings.Resources.Cancel };
                return await dialog.ShowAsync() == ContentDialogResult.Primary && Current();
            }
            var name = service.GetUser(bot)?.FirstName;
            if (string.IsNullOrWhiteSpace(name)) name = bot.ToString(CultureInfo.InvariantCulture);
            _emojiHandling = true;
            try
            {
                if (type == "web_app_request_emoji_status_access")
                {
                    // Refresh the server-owned flag; never trust a value supplied by JS.
                    var full = await service.SendAsync(new GetUserFullInfo(bot)) as UserFullInfo;
                    if (!Current()) return true;
                    if (full?.BotInfo == null) { SendEvent("emoji_status_access_requested", "{\"status\":\"cancelled\"}"); return true; }
                    _emojiAccess = full.BotInfo.CanManageEmojiStatus;
                }
                string id = null;
                int duration = 0;
                if (type == "web_app_set_emoji_status" && !EmojiStatusPayload(envelope, out id, out duration) && duration != -1) id = null;
                await helper.HandleAsync(type, id, duration,
                    () => Confirm(EmojiConsentText("Доступ к статусу", "Emoji status access"),
                        EmojiConsentText($"Разрешить {name} менять ваш эмодзи-статус?", $"Allow {name} to manage your emoji status?")),
                    (emoji, ttl) => Confirm(EmojiConsentText("Эмодзи-статус", "Emoji status"), emoji.HasValue
                        ? EmojiConsentText($"{name} предлагает статус {emoji.Value} на {ttl} с (0 — без срока).", $"{name} suggests status {emoji.Value} for {ttl} seconds (0 means no expiry).")
                        : EmojiConsentText($"{name} предлагает снять ваш эмодзи-статус.", $"{name} suggests removing your emoji status.")),
                    (eventName, json) => { if (Current()) SendEvent(eventName, json); });
            }
            catch
            {
                if (Current())
                {
                    if (type == "web_app_request_emoji_status_access") SendEvent("emoji_status_access_requested", "{\"status\":\"cancelled\"}");
                    else SendEvent("emoji_status_failed", "{\"error\":\"SERVER_ERROR\"}");
                }
            }
            finally { _emojiHandling = false; }
            return true;
        }
    }
}
