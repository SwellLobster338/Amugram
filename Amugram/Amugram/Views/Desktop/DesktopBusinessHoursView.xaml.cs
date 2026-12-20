// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// BusinessHoursPage/ViewModel, Unigram 2738a528; Mobile service and cell adapters.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Views.Desktop
{
    public sealed partial class DesktopBusinessHoursView : UserControl, IDesktopFeatureView
    {
        public UIElement HeaderAction => Done;
        private readonly IProtoService _service;
        private readonly Action _saved;
        private readonly List<DesktopBusinessHoursRange>[] _days = Enumerable.Range(0, 7).Select(x => new List<DesktopBusinessHoursRange>()).ToArray();
        private readonly TextBlock[] _descriptions = new TextBlock[7];
        private readonly ToggleSwitch[] _switches = new ToggleSwitch[7];
        private bool _loaded, _loading, _busy, _updating, _visible;
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        private static string DayName(int index) => CultureInfo.CurrentCulture.DateTimeFormat.GetDayName((DayOfWeek)((index + 1) % 7));
        public DesktopBusinessHoursView(IProtoService service, Action saved)
        {
            InitializeComponent(); _service = service; _saved = saved;
            TextBlockHelper.SetMarkdown(Info, Label("BusinessHoursInfo"));
            for (var index = 0; index < 7; index++)
            {
                var day = index;
                // BusinessHoursCell: the editable label and its independent open/closed switch.
                var grid = new Grid { Padding = new Thickness(12, 8, 12, 8) };
                grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var text = new StackPanel();
                text.Children.Add(new TextBlock { Text = DayName(day) });
                _descriptions[day] = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Opacity = 0.65 };
                text.Children.Add(_descriptions[day]);
                var edit = new Button { Content = text, Background = new SolidColorBrush(Windows.UI.Colors.Transparent), BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left };
                edit.Click += async (s, e) => await ChangeHoursAsync(day);
                grid.Children.Add(edit);
                var toggle = _switches[day] = new ToggleSwitch { OnContent = null, OffContent = null, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
                toggle.Toggled += (s, e) =>
                {
                    if (_updating || !_loaded) return;
                    _days[day].Clear();
                    if (toggle.IsOn) _days[day].Add(new DesktopBusinessHoursRange(TimeSpan.Zero, TimeSpan.Zero));
                    UpdateControls();
                };
                Grid.SetColumn(toggle, 1); grid.Children.Add(toggle); Days.Items.Add(grid);
            }
            Loaded += OnLoaded;
            Unloaded += (s, e) => { _visible = false; Animation.Pause(); };
        }
        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            _visible = true;
            if (_loaded || _loading) return;
            _loading = true;
            try
            {
                var full = await _service.SendAsync(new GetUserFullInfo(_service.Options.MyId)) as UserFullInfo;
                if (full == null) return;
                var hours = full.BusinessInfo?.OpeningHours;
                for (int day = 0; day < 7; day++) _days[day].AddRange(SplitDay(hours?.OpeningHours ?? new BusinessOpeningHoursInterval[0], day));
                Enabled.IsChecked = hours != null;
                var zones = await _service.SendAsync(new GetTimeZones()) as TimeZones;
                if (zones != null)
                {
                    Zone.ItemsSource = zones.TimeZonesValue;
                    Zone.SelectedItem = zones.TimeZonesValue.FirstOrDefault(x => x.Id == hours?.TimeZoneId)
                        ?? zones.TimeZonesValue.FirstOrDefault(x => x.UtcTimeOffset == (int)DateTimeOffset.Now.Offset.TotalSeconds);
                }
                _loaded = true;
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _loading = false; UpdateControls(); }
        }
        internal static DesktopBusinessHoursRange[] SplitDay(IList<BusinessOpeningHoursInterval> intervals, int day)
        {
            // Telegram intervals can run beyond Sunday; wrap the tail into Monday.
            var result = new List<DesktopBusinessHoursRange>();
            foreach (var interval in intervals)
            foreach (var shift in new[] { -10080, 0, 10080 })
            {
                var start = Math.Max(day * 1440, interval.StartMinute + shift);
                var end = Math.Min((day + 1) * 1440, interval.EndMinute + shift);
                if (end > start) result.Add(new DesktopBusinessHoursRange(TimeSpan.FromMinutes(start - day * 1440), TimeSpan.FromMinutes(end - day * 1440 == 1440 ? 0 : end - day * 1440)));
            }
            return result.ToArray();
        }
        internal static BusinessOpeningHoursInterval[] BuildIntervals(IList<DesktopBusinessHoursRange>[] days)
        {
            var intervals = new List<BusinessOpeningHoursInterval>();
            for (var day = 0; day < days.Length; day++)
            foreach (var range in days[day])
            {
                var start = (int)range.Start.TotalMinutes;
                var end = (int)range.End.TotalMinutes;
                if (end <= start) end += 1440;
                intervals.Add(new BusinessOpeningHoursInterval(day * 1440 + start, day * 1440 + end));
            }
            // Coalesce adjacent/overlapping periods instead of sending contradictory ranges.
            var merged = new List<BusinessOpeningHoursInterval>();
            foreach (var interval in intervals.OrderBy(x => x.StartMinute))
            {
                var last = merged.LastOrDefault();
                if (last != null && interval.StartMinute <= last.EndMinute) last.EndMinute = Math.Max(last.EndMinute, interval.EndMinute);
                else merged.Add(new BusinessOpeningHoursInterval(interval.StartMinute, interval.EndMinute));
            }
            return merged.ToArray();
        }
        private void Enabled_Click(object sender, RoutedEventArgs e) => UpdateControls();
        private void Zone_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (Done != null) UpdateControls(); }
        private void UpdateControls()
        {
            if (Details == null) return;
            _updating = true;
            try
            {
                Details.Visibility = Enabled.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                Enabled.IsEnabled = _loaded && !_busy;
                Details.IsHitTestVisible = _loaded && !_busy;
                for (int day = 0; day < 7; day++)
                {
                    if (_switches[day] == null) continue;
                    _switches[day].IsOn = _days[day].Count > 0;
                    _descriptions[day].Text = _days[day].Count == 0 ? Label("BusinessHoursDayClosed")
                        : _days[day].Count == 1 && _days[day][0].Start == TimeSpan.Zero && _days[day][0].End == TimeSpan.Zero ? Label("BusinessHoursDayFullOpened")
                        : string.Join(", ", _days[day].Select(x => DateTime.Today.Add(x.Start).ToString("t", CultureInfo.CurrentCulture) + " – " + DateTime.Today.Add(x.End).ToString("t", CultureInfo.CurrentCulture)));
                }
                Done.IsEnabled = _loaded && !_busy && (Enabled.IsChecked != true || Zone.SelectedItem != null);
            }
            finally { _updating = false; }
        }
        private async Task ChangeHoursAsync(int day)
        {
            if (_busy || !_loaded) return;
            _busy = true; UpdateControls();
            try
            {
                var popup = new DesktopChooseHoursPopup(DayName(day), _days[day]);
                if (await MessageDialogExtensions.ShowQueuedAsync(popup) != ContentDialogResult.Primary || !_visible) return;
                _days[day].Clear(); _days[day].AddRange(popup.Ranges);
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private async void Done_Click(object sender, RoutedEventArgs e)
        {
            if (_busy || !Done.IsEnabled) return;
            _busy = true; UpdateControls();
            try
            {
                var intervals = BuildIntervals(_days);
                var settings = Enabled.IsChecked == true && intervals.Length > 0 ? new BusinessOpeningHours(((Telegram.Td.Api.TimeZone)Zone.SelectedItem).Id, intervals) : null;
                var result = await _service.SendAsync(new SetBusinessOpeningHours(settings));
                if (result is Ok) { if (_visible) _saved(); }
                else await ShowErrorAsync((result as Error)?.Message ?? Label("ErrorOccurred"));
            }
            catch (Exception ex) { await ShowErrorAsync(ex.Message); }
            finally { _busy = false; UpdateControls(); }
        }
        private Task ShowErrorAsync(string message) => !_visible ? Task.CompletedTask : MessagePopup.ShowAsync(message, Label("BusinessHours"), Strings.Resources.OK);
    }
}
