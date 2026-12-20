// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// ChooseHoursPopup, Unigram 2738a528; range editing uses Mobile TimePicker.
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using Amugram.Controls;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Desktop
{
    public sealed class DesktopBusinessHoursRange
    {
        public TimeSpan Start { get; set; }
        public TimeSpan End { get; set; }
        public DesktopBusinessHoursRange(TimeSpan start, TimeSpan end) { Start = start; End = end; }
    }
    public sealed partial class DesktopChooseHoursPopup : ContentPopup
    {
        private readonly ObservableCollection<DesktopBusinessHoursRange> _ranges;
        public IList<DesktopBusinessHoursRange> Ranges => Open.IsChecked == true ? _ranges.ToArray() : new DesktopBusinessHoursRange[0];
        public DesktopChooseHoursPopup(string day, IEnumerable<DesktopBusinessHoursRange> ranges)
        {
            InitializeComponent(); Title = day;
            _ranges = new ObservableCollection<DesktopBusinessHoursRange>(ranges.Select(x => new DesktopBusinessHoursRange(x.Start, x.End)));
            Open.IsChecked = _ranges.Count > 0;
            UpdateOpen();
            PrimaryButtonText = Strings.Resources.OK; SecondaryButtonText = Strings.Resources.Cancel;
        }
        private void UpdateOpen()
        {
            ScrollingHost.ItemsSource = Open.IsChecked == true ? _ranges : null;
            Footer.Visibility = Open.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }
        private void Open_Click(object sender, RoutedEventArgs e)
        {
            if (Open.IsChecked == true && _ranges.Count == 0) _ranges.Add(new DesktopBusinessHoursRange(TimeSpan.Zero, TimeSpan.Zero));
            UpdateOpen();
        }
        private void Remove_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is DesktopBusinessHoursRange range) _ranges.Remove(range);
        }
        private void Add_Click(object sender, RoutedEventArgs e)
        {
            var start = _ranges.Count == 0 ? TimeSpan.FromHours(9) : _ranges[_ranges.Count - 1].End + TimeSpan.FromMinutes(1);
            if (start >= TimeSpan.FromDays(1)) return;
            var end = start + TimeSpan.FromHours(8);
            if (end >= TimeSpan.FromDays(1)) end = TimeSpan.FromMinutes(1439);
            _ranges.Add(new DesktopBusinessHoursRange(start, end));
        }
    }
}
