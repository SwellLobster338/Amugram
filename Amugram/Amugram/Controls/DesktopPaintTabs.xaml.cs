// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PaintTabs indicator, Unigram 2738a528. Mobile uses Composition Offset (15063).
using System;
using System.Numerics;
using Amugram.Controls.DesktopMedia;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Controls.Primitives;

namespace Amugram.Controls
{
    public sealed partial class DesktopPaintTabs : Grid
    {
        private int _indicatorIndex = -1;
        private bool _shapeFilled, _updatingShapeFill;
        public event Action<PaintShapeKind, bool> ShapeRequested;
        public event Action<bool> ShapeFillChanged;
        public void SetShapeFilled(bool value) { _shapeFilled = value; }
        public int SelectedIndex { get; private set; } = 1;
        public event EventHandler SelectionChanged;
        public DesktopPaintTabs() { InitializeComponent(); Select(1); }
        public void SetPhotoEnabled(bool enabled) { CropTab.IsEnabled = DrawTab.IsEnabled = TextTab.IsEnabled = StickerTab.IsEnabled = ShapesTab.IsEnabled = enabled; }
        public void Select(int index)
        {
            SelectedIndex = index;
            CropTab.IsChecked = index == 0; DrawTab.IsChecked = index == 1; TextTab.IsChecked = index == 2;
            ShapesTab.IsChecked = index == 4;
            StickerTab.IsChecked = index == 3;
            MoveIndicator(true);
        }
        private void Tab_Click(object sender, RoutedEventArgs e)
        {
            Select(sender == CropTab ? 0 : sender == TextTab ? 2 : 1);
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        private void TabsPanel_SizeChanged(object sender, SizeChangedEventArgs e) => MoveIndicator(false);
        private void ShapesTab_Click(object sender, RoutedEventArgs e)
        {
            Select(4); SelectionChanged?.Invoke(this, EventArgs.Empty); FlyoutBase.ShowAttachedFlyout(ShapesTab);
        }
        private void ShapesFlyout_Opening(object sender, object e)
        {
            _updatingShapeFill = true; ShapeFilled.IsChecked = _shapeFilled; _updatingShapeFill = false; UpdateShapeIcons();
        }
        private void ShapeItem_Click(object sender, RoutedEventArgs e)
        {
            var kind = sender == RectangleItem ? PaintShapeKind.Rectangle : sender == StarItem ? PaintShapeKind.Star
                : sender == BubbleItem ? PaintShapeKind.Bubble : sender == ArrowItem ? PaintShapeKind.Arrow : PaintShapeKind.Circle;
            ShapeRequested?.Invoke(kind, _shapeFilled);
        }
        private void ShapeFilled_Changed(object sender, RoutedEventArgs e)
        {
            if (_updatingShapeFill) return;
            _shapeFilled = ShapeFilled.IsChecked == true; UpdateShapeIcons(); ShapeFillChanged?.Invoke(_shapeFilled);
        }
        private void UpdateShapeIcons()
        {
            CircleIcon.Glyph = _shapeFilled ? "\uF7A5" : "\uF7A4"; RectangleIcon.Glyph = _shapeFilled ? "\uF7A7" : "\uF7A6";
            StarIcon.Glyph = _shapeFilled ? "\uE735" : "\uE734"; BubbleIcon.Glyph = _shapeFilled ? "\uE9B0" : "\uE8BD";
        }
        private void MoveIndicator(bool animate)
        {
            var tab = SelectedIndex == 0 ? CropTab : SelectedIndex == 2 ? TextTab : SelectedIndex == 3 ? StickerTab : SelectedIndex == 4 ? ShapesTab : DrawTab;
            if (tab.ActualWidth == 0) return;
            var x = (float)(tab.TransformToVisual(TabsPanel).TransformPoint(new Windows.Foundation.Point()).X + (tab.ActualWidth - 16) / 2);
            var visual = ElementCompositionPreview.GetElementVisual(Indicator);
            if (!animate || _indicatorIndex < 0) { visual.StopAnimation("Offset.X"); visual.Offset = new Vector3(x, 0, 0); }
            else if (SelectedIndex != _indicatorIndex)
            {
                var compositor = visual.Compositor;
                var easing = compositor.CreateCubicBezierEasingFunction(new Vector2(0.1f, 0.9f), new Vector2(0.2f, 1));
                var translation = compositor.CreateScalarKeyFrameAnimation();
                translation.InsertKeyFrame(1, x, easing); translation.Duration = TimeSpan.FromMilliseconds(400);
                var stretch = compositor.CreateScalarKeyFrameAnimation();
                stretch.InsertKeyFrame(0.4f, 1 + Math.Min(Math.Abs(x - visual.Offset.X) / 16, 4) / 2);
                stretch.InsertKeyFrame(1, 1, easing); stretch.Duration = translation.Duration;
                visual.CenterPoint = new Vector3(8, 1.5f, 0);
                visual.StartAnimation("Offset.X", translation); visual.StartAnimation("Scale.X", stretch);
            }
            _indicatorIndex = SelectedIndex;
        }
    }
}
