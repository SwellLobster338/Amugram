// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PaintToolbar palette/tool controls, Unigram 2738a528; retained Mobile ink adapter.
using System;
using System.Linq;
using Amugram.Controls.DesktopMedia;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{

    public sealed partial class DesktopDrawToolbar : Grid
    {
        private readonly Color[] _colors = Enumerable.Range(0, 6).Select(index => PencilTools.GetDefaultColor((PencilTool)index)).ToArray();
        private readonly double[] _weights = Enumerable.Range(0, 6).Select(index => PencilTools.GetDefaultWeight((PencilTool)index)).ToArray();
        public PencilTool Tool { get; private set; }
        public Color Color => _colors[(int)Tool];
        public float Thickness => PencilTools.GetThickness(Tool, _weights[(int)Tool]);
        public float EraserThickness => PencilTools.GetThickness(PencilTool.Eraser, _weights[(int)PencilTool.Eraser]);
        public event EventHandler Changed;
        public DesktopDrawToolbar() { InitializeComponent(); UpdateTool(); }

        private static Color FromArgb(uint color) => Windows.UI.Color.FromArgb((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color);
        private void Tool_Click(object sender, RoutedEventArgs e)
        {
            Tool = sender == ArrowTool ? PencilTool.Arrow : sender == MarkerTool ? PencilTool.Marker : sender == NeonTool ? PencilTool.Neon : sender == BlurTool ? PencilTool.Blur : sender == EraserTool ? PencilTool.Eraser : PencilTool.Pen;
            UpdateTool(); Changed?.Invoke(this, EventArgs.Empty);
        }
        private void UpdateTool()
        {
            PenTool.IsChecked = Tool == PencilTool.Pen;
            MarkerTool.IsChecked = Tool == PencilTool.Marker;
            EraserTool.IsChecked = Tool == PencilTool.Eraser;
            ArrowTool.IsChecked = Tool == PencilTool.Arrow; NeonTool.IsChecked = Tool == PencilTool.Neon; BlurTool.IsChecked = Tool == PencilTool.Blur;
            BlurTool.IsEnabled = false;
            Grid.SetColumn(ToolSelection, (int)Tool);
            ColorButton.IsEnabled = PencilTools.HasColor(Tool);
            ColorSwatchPanel.Opacity = PencilTools.HasColor(Tool) ? 1 : .4;
            ColorSwatch.Fill = new SolidColorBrush(Color);
            WeightSlider.SetRange(PencilTools.GetMinimumWeight(Tool), PencilTools.GetMaximumWeight(Tool), _weights[(int)Tool]);
        }
        private void ColorFlyout_Opening(object sender, object e)
        {
            var colors = DesktopDrawColors.Presets.Select(value => new SolidColorBrush(FromArgb(value))).ToArray();
            ColorPalette.ItemsSource = colors;
            ColorPalette.SelectedIndex = Array.FindIndex(colors, value => value.Color == Color);
        }
        private void ColorPalette_ItemClick(object sender, ItemClickEventArgs e)
        {
            if (!(e.ClickedItem is SolidColorBrush brush) || !PencilTools.HasColor(Tool)) return;
            _colors[(int)Tool] = brush.Color;
            ColorSwatch.Fill = brush; ColorFlyout.Hide(); Changed?.Invoke(this, EventArgs.Empty);
        }
        private void WeightSlider_ValueChanged(object sender, EventArgs e)
        {
            _weights[(int)Tool] = WeightSlider.Value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
