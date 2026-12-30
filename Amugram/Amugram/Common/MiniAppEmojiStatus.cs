using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Td.Api;

namespace Amugram.Common
{
    // One instance per authenticated bot/page. Call only after origin validation.
    internal sealed class MiniAppEmojiStatus
    {
        private readonly long _botId;
        private readonly Func<Function, Task<BaseObject>> _send;
        private readonly Func<bool> _isCurrent, _hasAccess;
        private long _gesture;
        private int _busy;

        public MiniAppEmojiStatus(long botId, Func<Function, Task<BaseObject>> send,
            Func<bool> isCurrent, Func<bool> hasAccess)
        {
            _botId = botId;
            _send = send ?? throw new ArgumentNullException(nameof(send));
            _isCurrent = isCurrent ?? throw new ArgumentNullException(nameof(isCurrent));
            _hasAccess = hasAccess ?? throw new ArgumentNullException(nameof(hasAccess));
        }

        // Call exclusively from a real host-observed user input event.
        public void RecordUserGesture() => Interlocked.Exchange(ref _gesture, Stopwatch.GetTimestamp());

        private bool HasRecentGesture()
        {
            var stamp = Interlocked.Read(ref _gesture);
            var elapsed = Stopwatch.GetTimestamp() - stamp;
            return stamp != 0 && elapsed >= 0 && elapsed <= Stopwatch.Frequency * 10L;
        }

        // Parse custom_emoji_id as a string and duration as an optional integer
        // at the bridge boundary. A null ID is invalid. An empty ID or "0"
        // requests removal. confirmStatus receives null for removal and TTL seconds.
        public async Task<bool> HandleAsync(string type, string customEmojiId, int duration,
            Func<Task<bool>> confirmAccess, Func<long?, int, Task<bool>> confirmStatus, Action<string, string> reply)
        {
            var access = type == "web_app_request_emoji_status_access";
            if (!access && type != "web_app_set_emoji_status") return false;
            void Reply(string name, string json)
            {
                if (_isCurrent()) reply(name, json);
            }
            void Failed(string error)
            {
                if (access) Reply("emoji_status_access_requested", "{\"status\":\"cancelled\"}");
                else Reply("emoji_status_failed", "{\"error\":\"" + error + "\"}");
            }
            // Telegram ignores stale or concurrent requests.
            if (!_isCurrent() || _botId <= 0 || !HasRecentGesture() || Interlocked.Exchange(ref _busy, 1) != 0) return true;
            try
            {
                if (access)
                {
                    if (!_hasAccess())
                    {
                        if (confirmAccess == null || !await confirmAccess() || !_isCurrent()) { Failed("USER_DECLINED"); return true; }
                        if (!(await _send(new ToggleBotCanManageEmojiStatus(_botId, true)) is Ok)) { Failed("SERVER_ERROR"); return true; }
                    }
                    Reply("emoji_status_access_requested", "{\"status\":\"allowed\"}");
                    return true;
                }
                long? id = null;
                if (customEmojiId == null) { Failed("SUGGESTED_EMOJI_INVALID"); return true; }
                if (customEmojiId.Length != 0 && customEmojiId != "0")
                {
                    if (!long.TryParse(customEmojiId, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsed) || parsed == 0)
                    { Failed("SUGGESTED_EMOJI_INVALID"); return true; }
                    id = parsed;
                }
                var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (duration < 0 || (id.HasValue && duration > 0 && now + duration > int.MaxValue) || (!id.HasValue && duration != 0))
                { Failed("DURATION_INVALID"); return true; }
                if (confirmStatus == null || !await confirmStatus(id, duration) || !_isCurrent())
                { Failed("USER_DECLINED"); return true; }
                now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                if (duration > 0 && now + duration > int.MaxValue) { Failed("DURATION_INVALID"); return true; }
                // Manual status changes require explicit consent, independently
                // of permission for the bot to manage statuses later.
                var status = id.HasValue ? new EmojiStatus(new EmojiStatusTypeCustomEmoji(id.Value), duration == 0 ? 0 : checked((int)(now + duration))) : null;
                var result = await _send(new SetEmojiStatus(status));
                if (result is Ok) Reply("emoji_status_set", "null");
                else Failed("SERVER_ERROR");
            }
            catch { Failed("SERVER_ERROR"); }
            finally { Interlocked.Exchange(ref _busy, 0); }
            return true;
        }
    }
}
