using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;
using System;

namespace Amugram.Controls
{
    public class PlaybackSlider : RangeBase
    {
        private Grid LayoutRoot;

        public event EventHandler SeekCompleted;

        public PlaybackSlider()
        {
            DefaultStyleKey = typeof(PlaybackSlider);
        }

        protected override void OnApplyTemplate()
        {
            LayoutRoot = GetTemplateChild("LayoutRoot") as Grid;
            if (LayoutRoot != null)
            {
                UpdateLayoutRoot();
            }

            base.OnApplyTemplate();
        }

        protected override void OnValueChanged(double oldValue, double newValue)
        {
            base.OnValueChanged(oldValue, newValue);

            if (LayoutRoot != null)
            {
                UpdateLayoutRoot();
            }
        }

        protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
        {
            base.OnMaximumChanged(oldMaximum, newMaximum);

            if (LayoutRoot != null)
            {
                UpdateLayoutRoot();
            }
        }

        private void UpdateLayoutRoot()
        {
            if (LayoutRoot == null || LayoutRoot.ColumnDefinitions.Count < 2)
            {
                return;
            }

            var maximum = Math.Max(0, Maximum);
            var value = Math.Max(0, Math.Min(maximum, Value));
            LayoutRoot.ColumnDefinitions[0].Width = new GridLength(value, GridUnitType.Star);
            LayoutRoot.ColumnDefinitions[1].Width = new GridLength(Math.Max(0.001, maximum - value), GridUnitType.Star);
        }

        private bool _pressed;
#pragma warning disable CS0414 // field value is never used - WHY?
        private bool _entered;
#pragma warning disable CS0414 // field value is never used

        protected override void OnPointerEntered(PointerRoutedEventArgs e)
        {
            _entered = true;
            VisualStateManager.GoToState(this, "PointerOver", true);

            base.OnPointerEntered(e);
        }

        protected override void OnPointerPressed(PointerRoutedEventArgs e)
        {
            if (ActualWidth <= 0 || Maximum <= Minimum)
            {
                base.OnPointerPressed(e);
                return;
            }

            _pressed = true;
            VisualStateManager.GoToState(this, "PointerOver", true);
            CapturePointer(e.Pointer);

            var point = e.GetCurrentPoint(this);
            Value = Minimum + Math.Max(0, Math.Min(1, point.Position.X / ActualWidth)) * (Maximum - Minimum);

            base.OnPointerPressed(e);
        }

        protected override void OnPointerMoved(PointerRoutedEventArgs e)
        {
            if (_pressed)
            {
                var point = e.GetCurrentPoint(this);
                if (ActualWidth > 0 && Maximum > Minimum)
                {
                    Value = Minimum + Math.Max(0, Math.Min(1, point.Position.X / ActualWidth)) * (Maximum - Minimum);
                }
            }

            VisualStateManager.GoToState(this, "PointerOver", true);

            base.OnPointerMoved(e);
        }

        protected override void OnPointerExited(PointerRoutedEventArgs e)
        {
            if (_pressed)
            {
                _entered = true;
                VisualStateManager.GoToState(this, "PointerOver", true);
            }
            else
            {
                _entered = false;
                VisualStateManager.GoToState(this, "Normal", true);
            }

            base.OnPointerExited(e);
        }

        protected override void OnPointerCanceled(PointerRoutedEventArgs e)
        {
            _pressed = false;
            UpdateVisualState(e);

            base.OnPointerCanceled(e);
        }

        protected override void OnPointerCaptureLost(PointerRoutedEventArgs e)
        {
            _pressed = false;
            UpdateVisualState(e);

            base.OnPointerCaptureLost(e);
        }

        protected override void OnPointerReleased(PointerRoutedEventArgs e)
        {
            var commit = _pressed;
            _pressed = false;
            ReleasePointerCapture(e.Pointer);
            UpdateVisualState(e);

            base.OnPointerReleased(e);
            if (commit)
            {
                SeekCompleted?.Invoke(this, EventArgs.Empty);
            }
        }

        private void UpdateVisualState(PointerRoutedEventArgs e)
        {
            var pointer = e.GetCurrentPoint(this);
            if (pointer.Position.X >= 0 && pointer.Position.Y >= 0 && pointer.Position.X <= ActualWidth && pointer.Position.Y <= ActualHeight)
            {
                _entered = true;
                VisualStateManager.GoToState(this, "PointerOver", true);
            }
            else
            {
                _entered = false;
                VisualStateManager.GoToState(this, "Normal", true);
            }
        }
    }
}
