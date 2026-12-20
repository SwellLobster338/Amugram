using System.Runtime.CompilerServices;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    // StackPanel.Spacing requires desktop build 16299. Phone builds stop at 15063.
    public class MobileStackPanel : StackPanel
    {
        private sealed class ChildMargin
        {
            public Thickness Original;
            public Thickness Applied;
            public bool Initialized;
        }

        private readonly ConditionalWeakTable<FrameworkElement, ChildMargin> _margins =
            new ConditionalWeakTable<FrameworkElement, ChildMargin>();
        private double _itemSpacing;
        public double ItemSpacing
        {
            get => _itemSpacing;
            set { if (_itemSpacing != value) { _itemSpacing = value; InvalidateMeasure(); } }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            FrameworkElement lastVisible = null;
            foreach (var child in Children)
                if (child is FrameworkElement visible && visible.Visibility == Visibility.Visible) lastVisible = visible;
            foreach (var child in Children)
            {
                if (!(child is FrameworkElement element)) continue;
                var state = _margins.GetValue(element, key => new ChildMargin());
                if (!state.Initialized || !element.Margin.Equals(state.Applied))
                    state.Original = element.Margin;
                state.Initialized = true;
                state.Applied = state.Original;
                if (element.Visibility == Visibility.Visible && element != lastVisible)
                {
                    var original = state.Original;
                    state.Applied = Orientation == Orientation.Vertical
                        ? new Thickness(original.Left, original.Top, original.Right, original.Bottom + ItemSpacing)
                        : new Thickness(original.Left, original.Top, original.Right + ItemSpacing, original.Bottom);
                }
                if (!element.Margin.Equals(state.Applied)) element.Margin = state.Applied;
            }
            return base.MeasureOverride(availableSize);
        }
    }
}
