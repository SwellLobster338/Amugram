//
// Copyright (c) Fela Ameghino 2015-2026
//
// Distributed under the GNU General Public License v3.0. (See accompanying
// file LICENSE or copy at https://www.gnu.org/licenses/gpl-3.0.txt)
//

using Amugram.Converters;
using Telegram.Td.Api;
using Windows.UI;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls.Cells
{
    public sealed partial class SessionCell : Grid
    {
        public SessionCell()
        {
            InitializeComponent();
        }

        public Session Session
        {
            set => UpdateSession(value);
        }

        public void UpdateSession(Session session)
        {
            if (session == null)
            {
                Glyph.Text = "\uE977";
                GlyphBackground.Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x00, 0x79, 0xFF));

                // TODO: show loading skeleton

                NameApp.Text = "\u200B";
                Title.Text = "\u200B";
                Subtitle.Text = "\u200B";
                return;
            }

            var icon = IconForSession(session);

            Glyph.Text = icon.Glyph;
            GlyphBackground.Background = new SolidColorBrush(icon.Background);

            NameApp.Text = session.DeviceModel;
            Title.Text = string.Format("{0} {1}", session.ApplicationName, session.ApplicationVersion);
            Subtitle.Text = string.Format("{0} \u2022 {1}", session.Location, session.IsCurrent ? Strings.Resources.Online : BindConvert.Current.DateExtended(session.LastActiveDate));
        }

        public static (string Glyph, Color Background, string Animation) IconForSession(Session session)
        {
            switch (session.DeviceType)
            {
                case SessionDeviceTypeXbox _: return ("", Color.FromArgb(0xff, 0x35, 0xc7, 0x59), null);
                case SessionDeviceTypeChrome _: return ("\uE96D", Color.FromArgb(0xFF, 0x35, 0xC7, 0x59), "Chrome");
                case SessionDeviceTypeBrave _: return ("", Color.FromArgb(0xFF, 0xFF, 0x95, 0x00), null);
                case SessionDeviceTypeVivaldi _: return ("", Color.FromArgb(0xFF, 0xFF, 0x3C, 0x30), null);
                case SessionDeviceTypeSafari _: return ("\uE974", Color.FromArgb(0xFF, 0x00, 0x79, 0xFF), "Safari");
                case SessionDeviceTypeApple _: return ("\uE974", Color.FromArgb(0xFF, 0x00, 0x79, 0xFF), "Safari");
                case SessionDeviceTypeFirefox _: return ("\uE96F", Color.FromArgb(0xFF, 0xFF, 0x95, 0x00), "Firefox");
                case SessionDeviceTypeOpera _: return ("", Color.FromArgb(0xFF, 0xFF, 0x3C, 0x30), null);
                case SessionDeviceTypeAndroid _: return ("\uE96C", Color.FromArgb(0xFF, 0x35, 0xC7, 0x59), "Android");
                case SessionDeviceTypeIphone _: return ("\uE971", Color.FromArgb(0xFF, 0x00, 0x79, 0xFF), "Iphone");
                case SessionDeviceTypeIpad _: return ("\uE970", Color.FromArgb(0xFF, 0x00, 0x79, 0xFF), "Ipad");
                case SessionDeviceTypeMac _: return ("\uE973", Color.FromArgb(0xFF, 0x00, 0x79, 0xFF), "Mac");
                case SessionDeviceTypeUbuntu _: return ("\uE976", Color.FromArgb(0xFF, 0xFF, 0x95, 0x00), "Ubuntu");
                case SessionDeviceTypeLinux _: return ("\uE972", Color.FromArgb(0xFF, 0x8E, 0x8E, 0x93), "Linux");
                case SessionDeviceTypeWindows _: return ("\uE977", Color.FromArgb(0xFF, 0x00, 0x79, 0xFF), "Windows");
                case SessionDeviceTypeEdge _: return ("\uE96E", Color.FromArgb(0xFF, 0x00, 0x79, 0xFF), "Edge");
                default: return ("\uE977", Color.FromArgb(0xFF, 0x8E, 0x8E, 0x93), null);
            }
        }
    }
}
