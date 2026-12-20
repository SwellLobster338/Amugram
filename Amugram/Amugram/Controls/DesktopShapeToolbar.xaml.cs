// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PaintToolbar shape actions, Unigram 2738a528; Mobile entity binding.
using System;
using System.Linq;
using Amugram.Controls.DesktopMedia;
using Windows.UI;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    public sealed partial class DesktopShapeToolbar : Grid
    {
        private PaintEntity _entity;
        public event EventHandler Changed;
        public DesktopShapeToolbar() { InitializeComponent(); Bind(null); }
        public void Bind(PaintEntity entity)
        {
            _entity = entity?.Type == PaintEntityType.Shape ? entity : null;
            ColorButton.IsEnabled = WeightSlider.IsEnabled = _entity != null;
            if (_entity == null) return;
            ColorSwatch.Fill = new SolidColorBrush(_entity.Color); WeightSlider.SetRange(.05, 1, _entity.ShapeWeight);
        }
        private void ColorFlyout_Opening(object sender, object e)
        {
            var colors = DesktopDrawColors.Presets.Select(value => new SolidColorBrush(Color.FromArgb((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value))).ToArray();
            ColorPalette.ItemsSource = colors; ColorPalette.SelectedIndex = Array.FindIndex(colors, item => item.Color == _entity?.Color);
        }
        private void ColorPalette_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (_entity == null || !(e.ClickedItem is SolidColorBrush brush)) return;
            _entity.Color = brush.Color; ColorSwatch.Fill = brush; ColorFlyout.Hide(); Changed?.Invoke(this, EventArgs.Empty);
        }
        private void WeightSlider_ValueChanged(object sender, EventArgs e)
        {
            if (_entity == null) return;
            _entity.ShapeWeight = (float)WeightSlider.Value; Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
