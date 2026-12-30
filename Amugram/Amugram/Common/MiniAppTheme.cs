using Telegram.Td.Api;
using Windows.UI;
using Windows.UI.Xaml;

namespace Amugram.Common
{
    internal static class MiniAppTheme
    {
        public static ThemeParameters Create()
        {
            bool dark = Application.Current.RequestedTheme == ApplicationTheme.Dark;
            var background = dark ? Color.FromArgb(255, 24, 32, 38) : Colors.White;
            var secondary = dark ? Color.FromArgb(255, 34, 43, 50) : Color.FromArgb(255, 245, 247, 249);
            var foreground = dark ? Colors.White : Color.FromArgb(255, 25, 35, 44);
            var accent = Color.FromArgb(255, 35, 150, 174);
            var muted = dark ? Color.FromArgb(255, 155, 169, 180) : Color.FromArgb(255, 100, 116, 128);
            int Read(string key, Color fallback)
            {
                var c = Theme.Current?.GetColorOrDefault(key, fallback) ?? fallback;
                return (c.R << 16) | (c.G << 8) | c.B;
            }
            int bg = Read("SystemControlBackgroundAltHighBrush", background);
            int sec = Read("SystemControlBackgroundBaseLowBrush", secondary);
            int text = Read("SystemControlForegroundBaseHighBrush", foreground);
            int blue = Read("SystemControlHighlightAccentBrush", accent);
            int hint = Read("SystemControlForegroundBaseMediumBrush", muted);
            return new ThemeParameters
            {
                BackgroundColor = bg, SecondaryBackgroundColor = sec,
                HeaderBackgroundColor = bg, BottomBarBackgroundColor = bg,
                SectionBackgroundColor = sec, SectionSeparatorColor = hint,
                TextColor = text, AccentTextColor = blue, SectionHeaderTextColor = blue,
                SubtitleTextColor = hint, DestructiveTextColor = 0xD94B4B,
                HintColor = hint, LinkColor = blue, ButtonColor = blue, ButtonTextColor = 0xFFFFFF
            };
        }
    }
}
