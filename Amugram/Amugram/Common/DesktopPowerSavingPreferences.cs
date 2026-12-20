// Persistence adapter for the pinned Desktop PowerSavingPolicy. GPL-3.0.
using Amugram.Services;
using Windows.Storage;

namespace Amugram.Common
{
    internal static class DesktopPowerSavingPreferences
    {
        private static readonly object Gate = new object();
        private const string Prefix = "Desktop.PowerSaving.";
        private static bool Read(string key, bool fallback = true)
        {
            lock (Gate) return ApplicationData.Current.LocalSettings.Values.TryGetValue(Prefix + key, out object value) && value is bool enabled ? enabled : fallback;
        }
        private static void Write(string key, bool value)
        {
            lock (Gate) ApplicationData.Current.LocalSettings.Values[Prefix + key] = value;
        }
        internal static void Migrate()
        {
            lock (Gate)
            {
                foreach (var name in new[] { "AutoPlayStickers", "AutoPlayStickersInChats", "AutoPlayEmoji", "AutoPlayEmojiInChats" })
                    if (!ApplicationData.Current.LocalSettings.Values.ContainsKey(Prefix + name))
                        Write(name, SettingsService.Current.IsAutoPlayAnimationsEnabled && (name.Contains("Emoji") || SettingsService.Current.Stickers.PlayStickers));
            }
        }
        public static bool IsPowerSavingEnabled { get => Read(nameof(IsPowerSavingEnabled)); set => Write(nameof(IsPowerSavingEnabled), value); }
        public static bool AutoPlayAnimations { get => SettingsService.Current.IsAutoPlayAnimationsEnabled; set => SettingsService.Current.IsAutoPlayAnimationsEnabled = value; }
        public static bool AutoPlayVideos { get => SettingsService.Current.IsAutoPlayVideosEnabled; set => SettingsService.Current.IsAutoPlayVideosEnabled = value; }
        public static bool AutoPlayStickers { get => Read(nameof(AutoPlayStickers)); set => Write(nameof(AutoPlayStickers), value); }
        public static bool AutoPlayStickersInChats { get => Read(nameof(AutoPlayStickersInChats)); set => Write(nameof(AutoPlayStickersInChats), value); }
        public static bool AutoPlayEmoji { get => Read(nameof(AutoPlayEmoji)); set => Write(nameof(AutoPlayEmoji), value); }
        public static bool AutoPlayEmojiInChats { get => Read(nameof(AutoPlayEmojiInChats)); set => Write(nameof(AutoPlayEmojiInChats), value); }
        public static bool AreSmoothTransitionsEnabled { get => Read(nameof(AreSmoothTransitionsEnabled)); set => Write(nameof(AreSmoothTransitionsEnabled), value); }
        public static bool AreMaterialsEnabled { get => Read(nameof(AreMaterialsEnabled)); set => Write(nameof(AreMaterialsEnabled), value); }
        public static bool AreCallsAnimated { get => Read(nameof(AreCallsAnimated)); set => Write(nameof(AreCallsAnimated), value); }
    }
}
