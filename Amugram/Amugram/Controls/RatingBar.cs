using System;
using System.Collections.Generic;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    public class RatingBar : Control
    {
        private readonly Dictionary<int, FontIcon> _unselected = new Dictionary<int, FontIcon>();

        public RatingBar()
        {
            DefaultStyleKey = typeof(RatingBar);
        }

        protected override void OnApplyTemplate()
        {
            for (int i = 0; i < 5; i++)
            {
                _unselected[i] = GetTemplateChild($"Star{i}") as FontIcon;
            }

            if (Windows.ApplicationModel.DesignMode.DesignModeEnabled)
            {
                return;
            }

            PointerMoved += OnPointerMoved;
            PointerExited += OnPointerExited;
            PointerCaptureLost += OnPointerCaptureLost;
            PointerPressed += OnPointerPressed;
            PointerReleased += OnPointerReleased;

            UpdateVisual();
        }

        private void OnPointerMoved(object sender, PointerRoutedEventArgs e)
        {
            UpdateVisual(e);
        }

        private void OnPointerExited(object sender, PointerRoutedEventArgs e)
        {
            UpdateVisual();
        }

        private void OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            UpdateVisual();
        }

        private void OnPointerPressed(object sender, PointerRoutedEventArgs e)
        {
            CapturePointer(e.Pointer);
            UpdateVisual(e);
        }

        private void OnPointerReleased(object sender, PointerRoutedEventArgs e)
        {
            var position = e.GetCurrentPoint(this);
            Value = GetRatingIndex(position.Position.X) + 1;
            ReleasePointerCapture(e.Pointer);
            UpdateVisual(e);
        }

        private void UpdateVisual(PointerRoutedEventArgs e)
        {
            var position = e.GetCurrentPoint(this);
            UpdateVisual(GetRatingIndex(position.Position.X));
        }

        private int GetRatingIndex(double x)
        {
            var cellWidth = FontSize + Padding.Left + Padding.Right;
            if (cellWidth <= 0)
            {
                return 0;
            }

            var index = (int)Math.Floor(x / cellWidth);
            return Math.Max(0, Math.Min(4, index));
        }

        protected override void OnKeyDown(KeyRoutedEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Handled)
            {
                return;
            }

            var next = Value;
            switch (e.Key)
            {
                case Windows.System.VirtualKey.Left:
                    next = Math.Max(1, (Value < 1 ? 2 : Value) - 1);
                    break;
                case Windows.System.VirtualKey.Right:
                    next = Math.Min(5, (Value < 1 ? 0 : Value) + 1);
                    break;
                case Windows.System.VirtualKey.Home:
                    next = 1;
                    break;
                case Windows.System.VirtualKey.End:
                    next = 5;
                    break;
                default:
                    return;
            }

            Value = next;
            e.Handled = true;
        }

        private void UpdateVisual(int index = -1)
        {
            var value = Value - 1;

            for (int i = 0; i < _unselected.Count; i++)
            {
                var brush = i <= value || (i <= index) ? "TextControlBorderBrushFocused" : "TextControlBorderBrush";
                var glyph = i <= value && (index == -1 ? true : i <= index) ? "\uE1CF" : "\uE1CE";

                _unselected[i].Foreground = App.Current.Resources[brush] as SolidColorBrush;
                _unselected[i].Glyph = glyph;
            }
        }

        public event RatingBarValueChangedEventHandler ValueChanged;

        #region Value

        public int Value
        {
            get { return (int)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }

        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(int), typeof(RatingBar), new PropertyMetadata(0, OnValueChanged));

        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((RatingBar)d).OnValueChanged((int)e.NewValue, (int)e.OldValue);
        }

        private void OnValueChanged(int newValue, int oldValue)
        {
            if (Windows.ApplicationModel.DesignMode.DesignModeEnabled)
            {
                return;
            }

            if (newValue < 0 || newValue > 5)
            {
                Value = Math.Max(0, Math.Min(5, newValue));
                return;
            }

            UpdateVisual();
            ValueChanged?.Invoke(this, new RatingBarValueChangedEventArgs(newValue, oldValue));
        }

        #endregion
    }

    public delegate void RatingBarValueChangedEventHandler(object sender, RatingBarValueChangedEventArgs e);

    public class RatingBarValueChangedEventArgs : EventArgs
    {
        public RatingBarValueChangedEventArgs(int newValue, int oldValue)
        {
            NewValue = newValue;
            OldValue = oldValue;
        }

        public int NewValue { get; }

        public int OldValue { get; }
    }
}
