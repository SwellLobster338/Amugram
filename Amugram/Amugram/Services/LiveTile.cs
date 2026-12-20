using System;
using System.Collections.Generic;
using System.Linq;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace Amugram.Services
{
    // OS-managed rotation: no polling, image downloads or background timers.
    internal static class LiveTile
    {
        private sealed class Entry { public int Account; public long Chat; public int Id; public string Title, Text, Picture; }
        private static readonly object Gate = new object();
        private static readonly List<Entry> Recent = new List<Entry>();
        private static int _count;
        private static bool _previewsHidden;

        public static void UpdateCount(int count)
        {
            lock (Gate) { _count = Math.Max(0, count); if (_count == 0) Recent.Clear(); Publish(); }
        }
        public static void Add(int account, long chat, int id, string title, string text, string picture = "")
        {
            lock (Gate)
            {
                Recent.RemoveAll(x => x.Account == account && x.Id == id && x.Chat == chat);
                Recent.Insert(0, new Entry { Account = account, Chat = chat, Id = id, Title = title, Text = text, Picture = picture });
                if (Recent.Count > 5) Recent.RemoveRange(5, Recent.Count - 5);
                _previewsHidden = false;
                Publish();
            }
        }
        public static void RemoveChat(int account, long chat)
        {
            lock (Gate) { if (Recent.RemoveAll(x => x.Account == account && x.Chat == chat) > 0) Publish(); }
        }
        public static void HidePreviews()
        {
            lock (Gate)
            {
                // Scope settings can arrive repeatedly while TDLib restores the
                // account. Clearing the OS tile queue once is enough until a new
                // preview is added; repeated WinRT tile calls were blocking the
                // update subscriber during cold startup.
                if (_previewsHidden) return;
                Recent.Clear();
                _previewsHidden = true;
                Publish();
            }
        }
        private static string Text(string value)
        {
            value = new string((value ?? "").Where(c => !char.IsControl(c) || c == '\n').ToArray());
            if (value.Length > 240) value = value.Substring(0, char.IsHighSurrogate(value[239]) ? 239 : 240);
            return value.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
        }
        internal static string Payload(string title, string text, int count, string picture = "")
        {
            var body = "<text hint-style='subtitle' hint-wrap='true'>" + Text(title) + "</text>"
                + "<text hint-style='captionSubtle' hint-wrap='true' hint-maxLines='3'>" + Text(text) + "</text>"
                + (count > 0 && text != count.ToString() ? "<text hint-style='captionSubtle'>" + count + "</text>" : "");
            if (!string.IsNullOrEmpty(picture))
                body = "<group><subgroup hint-weight='25'><image hint-crop='circle' src='" + Text(picture)
                    + "'/></subgroup><subgroup hint-weight='75'>" + body + "</subgroup></group>";
            return "<tile><visual branding='nameAndLogo'>"
                + "<binding template='TileMedium'>" + body + "</binding>"
                + "<binding template='TileWide'>" + body + "</binding>"
                + "<binding template='TileLarge'>" + body + "</binding></visual></tile>";
        }
        private static void Publish()
        {
            try
            {
                var updater = TileUpdateManager.CreateTileUpdaterForApplication("App");
                updater.Clear();
                updater.EnableNotificationQueue(true);
                if (Recent.Count == 0)
                {
                    if (_count > 0) Send(updater, "Amugram", _count.ToString(), "count");
                    return;
                }
                foreach (var entry in Recent)
                    Send(updater, entry.Title, entry.Text, entry.Account + ":" + entry.Id, entry.Picture);
            }
            catch { /* Disabled tiles must not interrupt notifications or startup. */ }
        }
        private static void Send(TileUpdater updater, string title, string text, string tag, string picture = "")
        {
            var xml = new XmlDocument(); xml.LoadXml(Payload(title, text, _count, picture));
            updater.Update(new TileNotification(xml) { Tag = tag, ExpirationTime = DateTimeOffset.Now.AddHours(24) });
        }
    }
}
