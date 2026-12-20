// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PaintToolbar text actions, Unigram 2738a528; Mobile entity binding.
using System;
using System.Linq;
using Amugram.Controls.DesktopMedia;
using Amugram.Services;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    public sealed partial class DesktopTextToolbar : Grid
    {
        private PaintEntity _entity;
        public event EventHandler Changed;
        public event EventHandler NewTextRequested;
        public DesktopTextToolbar() { InitializeComponent(); Bind(null); }
        private static string Label(string key) => LocaleService.Current.GetString("Desktop." + key);
        public void Bind(PaintEntity entity)
        {
            _entity = entity?.Type == PaintEntityType.Text ? entity : null;
            AlignButton.IsEnabled = FontButton.IsEnabled = ColorButton.IsEnabled = WeightSlider.IsEnabled = _entity != null;
            FrameFilled.Visibility = _entity?.Frame == PaintTextFrame.Filled ? Visibility.Visible : Visibility.Collapsed;
            FrameTranslucent.Visibility = _entity?.Frame == PaintTextFrame.Translucent ? Visibility.Visible : Visibility.Collapsed;
            FrameSolid.Visibility = _entity?.Frame == PaintTextFrame.Solid ? Visibility.Visible : Visibility.Collapsed;
            FrameNone.Visibility = _entity?.Frame == PaintTextFrame.None ? Visibility.Visible : Visibility.Collapsed;
            if (_entity == null) return;
            AlignButton.Glyph = _entity.Alignment == PaintTextAlignment.Center ? "\uEB13" : _entity.Alignment == PaintTextAlignment.Right ? "\uEB11" : "\uEB12";
            PaintEntityRenderer.GetFont(_entity.Font, out var family, out var weight, out var style, out var stretch);
            FontButton.FontFamily = new FontFamily(family); FontButton.FontWeight = weight; FontButton.FontStyle = style; FontButton.FontStretch = stretch;
            FontButton.Glyph = "Aa"; ToolTipService.SetToolTip(FontButton, GetFontName(_entity.Font));
            ColorSwatch.Fill = new SolidColorBrush(_entity.Color); WeightSlider.SetRange(.5, 2, _entity.TextSize);
        }
        private void AlignButton_Click(object sender, RoutedEventArgs e)
        {
            if (_entity == null) return;
            _entity.Alignment = _entity.Alignment == PaintTextAlignment.Left ? PaintTextAlignment.Center : _entity.Alignment == PaintTextAlignment.Center ? PaintTextAlignment.Right : PaintTextAlignment.Left;
            Notify();
        }
        private void FrameButton_Click(object sender, RoutedEventArgs e)
        {
            if (_entity == null) return;
            _entity.Frame = (PaintTextFrame)(((int)_entity.Frame + 1) % 4); Notify();
        }
        private static string GetFontName(PaintTextFont font)
            => font == PaintTextFont.Italic ? Label("PhotoEditorTypefaceItalic") : font == PaintTextFont.Serif ? Label("PhotoEditorTypefaceSerif")
            : font == PaintTextFont.Condensed ? Label("PhotoEditorTypefaceCondensed") : font == PaintTextFont.Mono ? Label("PhotoEditorTypefaceMono")
            : font == PaintTextFont.Display ? "Georgia" : "Segoe UI";
        private void FontButton_Click(object sender, RoutedEventArgs e)
        {
            if (_entity == null) return;
            var target = _entity; var menu = new MenuFlyout();
            foreach (PaintTextFont font in Enum.GetValues(typeof(PaintTextFont)))
            {
                var item = new ToggleMenuFlyoutItem { Text = GetFontName(font), IsChecked = target.Font == font, FontSize = 15 };
                PaintEntityRenderer.GetFont(font, out var family, out var weight, out var style, out var stretch);
                item.FontFamily = new FontFamily(family); item.FontWeight = weight; item.FontStyle = style; item.FontStretch = stretch;
                item.Click += (s, args) => { if (_entity != target) return; target.Font = font; Notify(); };
                menu.Items.Add(item);
            }
            menu.ShowAt(FontButton);
        }
        private void AddText_Click(object sender, RoutedEventArgs e) => NewTextRequested?.Invoke(this, EventArgs.Empty);
        private void ColorFlyout_Opening(object sender, object e)
        {
            var colors = DesktopDrawColors.Presets.Select(value => new SolidColorBrush(Color.FromArgb((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value))).ToArray();
            ColorPalette.ItemsSource = colors; ColorPalette.SelectedIndex = Array.FindIndex(colors, item => item.Color == _entity?.Color);
        }
        private void ColorPalette_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (_entity == null || !(e.ClickedItem is SolidColorBrush brush)) return;
            _entity.Color = brush.Color; ColorFlyout.Hide(); Notify();
        }
        private void WeightSlider_ValueChanged(object sender, EventArgs e)
        {
            if (_entity == null) return;
            _entity.TextSize = (float)WeightSlider.Value; Notify();
        }
        private void Notify() { Bind(_entity); Changed?.Invoke(this, EventArgs.Empty); }
    }
}
