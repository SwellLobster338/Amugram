using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed class BusinessSettingsPopup : ModernFeaturePopup
    {
        private static readonly string[] SectionKeys = { "BusinessIntro", "BusinessLocation", "BusinessHours", "BusinessGreet", "BusinessAway" };
        private static string SectionTitle(int index) => LocaleService.Current.GetString("Desktop." + SectionKeys[index]);
        public BusinessSettingsPopup(IProtoService service) : this(service, -1) { }
        private BusinessSettingsPopup(IProtoService service, int section) : base(service, section < 0 ? "Telegram Business" : SectionTitle(section))
        {
            if (section < 0)
            {
                Content = new Amugram.Views.Desktop.DesktopBusinessView(Service, OpenDesktopFeatureAsync);
                return;
            }
            if (section == 1)
            {
                Content = new Amugram.Views.Desktop.DesktopBusinessLocationView(Service, Hide);
                return;
            }
            if (section == 0)
            {
                Content = new Amugram.Views.Desktop.DesktopBusinessIntroView(Service, Hide);
                return;
            }
            if (section == 2)
            {
                Content = new Amugram.Views.Desktop.DesktopBusinessHoursView(Service, Hide);
                return;
            }
            if (section == 3 || section == 4)
            {
                Content = new Amugram.Views.Desktop.DesktopBusinessMessagesView(Service, section == 4, Hide, popup => popup.ShowQueuedAsync());
                return;
            }
            throw new ArgumentOutOfRangeException(nameof(section));
        }

        private Task OpenDesktopFeatureAsync(string type)
        {
            switch (type)
            {
                case "BusinessFeatureStartPage": return new BusinessSettingsPopup(Service, 0).ShowQueuedAsync();
                case "BusinessFeatureLocation": return new BusinessSettingsPopup(Service, 1).ShowQueuedAsync();
                case "BusinessFeatureOpeningHours": return new BusinessSettingsPopup(Service, 2).ShowQueuedAsync();
                case "BusinessFeatureGreetingMessage": return new BusinessSettingsPopup(Service, 3).ShowQueuedAsync();
                case "BusinessFeatureAwayMessage": return new BusinessSettingsPopup(Service, 4).ShowQueuedAsync();
                case "BusinessFeatureQuickReplies": return new ModernListsPopup(Service, ModernListKind.QuickReplies).ShowQueuedAsync();
                case "BusinessFeatureAccountLinks": return new BusinessLinksPopup(Service).ShowQueuedAsync();
                case "BusinessFeatureBots": return new BusinessBotPopup(Service).ShowQueuedAsync();
                default: return Task.CompletedTask;
            }
        }





        internal static BusinessRecipients AllRecipients() => new BusinessRecipients(new long[0], new long[0], false, false, false, false, true);


        internal static Location ParseLocation(string latitude, string longitude)
        {
            if (string.IsNullOrWhiteSpace(latitude) && string.IsNullOrWhiteSpace(longitude)) return null;
            if (!double.TryParse(latitude.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
                || !double.TryParse(longitude.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)
                || double.IsNaN(lat) || double.IsInfinity(lat) || double.IsNaN(lon) || double.IsInfinity(lon)
                || lat < -90 || lat > 90 || lon < -180 || lon > 180)
                throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText057"));
            return new Location(lat, lon, 0);
        }

        private static string FormatInterval(BusinessOpeningHoursInterval interval)
        {
            var day = interval.StartMinute / 1440 + 1;
            return day + " " + (interval.StartMinute % 1440 / 60).ToString("00") + ":" + (interval.StartMinute % 60).ToString("00")
                + " - " + (interval.EndMinute / 1440 + 1) + " " + (interval.EndMinute % 1440 / 60).ToString("00") + ":" + (interval.EndMinute % 60).ToString("00");
        }

        internal static BusinessOpeningHoursInterval[] ParseHours(string text)
        {
            var result = new List<BusinessOpeningHoursInterval>();
            foreach (var line in (text ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var halves = line.Trim().Split('-');
                var left = halves.Length == 2 ? halves[0].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
                var right = halves.Length == 2 ? halves[1].Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries) : new string[0];
                if (left.Length != 2 || right.Length < 1 || right.Length > 2 || !int.TryParse(left[0], out var day) || day < 1 || day > 7
                    || !TimeSpan.TryParseExact(left[1], @"hh\:mm", CultureInfo.InvariantCulture, out var start)
                    || !TimeSpan.TryParseExact(right[right.Length - 1], @"hh\:mm", CultureInfo.InvariantCulture, out var end))
                    throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText058"));
                var endDay = day;
                if (right.Length == 2 && (!int.TryParse(right[0], out endDay) || endDay < 1 || endDay > 9)) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText059"));
                var from = (day - 1) * 1440 + (int)start.TotalMinutes;
                var to = (endDay - 1) * 1440 + (int)end.TotalMinutes;
                if (right.Length == 1 && to <= from) to += 1440;
                if (to <= from || to > 11520 || to - from > 10080) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText060"));
                result.Add(new BusinessOpeningHoursInterval(from, to));
            }
            var ordered = result.OrderBy(x => x.StartMinute).ToArray();
            for (var i = 1; i < ordered.Length; i++)
                if (ordered[i].StartMinute < ordered[i - 1].EndMinute) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText061"));
            if (ordered.Length > 1 && ordered[ordered.Length - 1].EndMinute > 10080
                && ordered[0].StartMinute < ordered[ordered.Length - 1].EndMinute - 10080)
                throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText062"));
            return ordered;
        }
    }

    public sealed class BusinessLinksPopup : ModernFeaturePopup
    {
        public BusinessLinksPopup(IProtoService service) : base(service, LocaleService.Current.GetString("Desktop.BusinessLinks"))
        {
            Content = new Amugram.Views.Desktop.DesktopBusinessLinksView(Service);
        }
    }

    public sealed class BusinessBotPopup : ModernFeaturePopup
    {
        public BusinessBotPopup(IProtoService service) : base(service, LocaleService.Current.GetString("Desktop.BusinessBots"))
        {
            Content = new Amugram.Views.Desktop.DesktopBusinessBotsView(Service, Hide);
        }
    }
}
