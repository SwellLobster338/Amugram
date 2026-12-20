using System;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.UI.Xaml.Input;

namespace Amugram.Controls
{
    public class VideoRangeSlider : RangeBase
    {
        private bool _pressed;
        private double _delta;
        private double _distance;
        private FrameworkElement _target;

        private double _tempMin = 0;
        private double _tempMax = 1;

        private double _minimum = 0;
        private double _maximum = 1;
        private double _value = 0.5;

        private double _minLength = 0;
        private double _maxLength = 1;

        private const double THICKNESS = 12;
        // The visual trim grips are 12 effective pixels wide. Expand their
        // pointer hit area for touch without changing their rendered geometry.
        private const double TOUCH_TARGET_WIDTH = 44;

        private FrameworkElement BackgroundMinimum;
        private FrameworkElement BackgroundMaximum;
        private FrameworkElement MiddleThumb1;
        private FrameworkElement MinimumThumb;
        private FrameworkElement MaximumThumb;
        private FrameworkElement MiddleThumb2;

        public VideoRangeSlider()
        {
            DefaultStyleKey = typeof(VideoRangeSlider);
            SizeChanged += OnSizeChanged;
            PointerCanceled += Slider_OnPointerCanceled;
            PointerCaptureLost += Slider_OnPointerCaptureLost;
        }

        public event EventHandler<double> MinimumChanged;
        public event EventHandler<double> MaximumChanged;

        public TimeSpan OriginalDuration { get; private set; }

        public void SetOriginalDuration(TimeSpan duration)
        {
            SetOriginalDuration(duration, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(10), false);
        }

        public void SetOriginalDuration(TimeSpan duration, TimeSpan minimumLength, TimeSpan maximumLength)
        {
            SetOriginalDuration(duration, minimumLength, maximumLength, true);
        }

        public double SelectionStart => _minimum;
        public double SelectionEnd => _maximum;
        public double CursorPosition => _value;

        private void SetOriginalDuration(TimeSpan duration, TimeSpan minimumLength, TimeSpan maximumLength, bool synchronizeRange)
        {
            var previousValue = _value;
            OriginalDuration = duration > TimeSpan.Zero ? duration : TimeSpan.Zero;
            var seconds = OriginalDuration.TotalSeconds;
            if (seconds <= 0)
            {
                _minLength = 0;
                _maxLength = 1;
            }
            else
            {
                _maxLength = Math.Max(0, Math.Min(maximumLength.TotalSeconds / seconds, 1));
                _minLength = Math.Max(0, Math.Min(minimumLength.TotalSeconds / seconds, _maxLength));
            }

            // RangeBase properties expose the selected interval. Keep the legacy
            // EditMediaPopup initialization unchanged, while giving new callers
            // a consistent initial selection before the first pointer event.
            if (synchronizeRange)
            {
                Minimum = 0;
                Maximum = 1;
            }

            _minimum = 0;
            _maximum = _maxLength;
            _value = synchronizeRange ? (_minimum + _maximum) / 2 : previousValue;

            if (synchronizeRange)
            {
                Maximum = _maximum;
                Value = _value;
            }

            Arrange();
        }

        protected override void OnApplyTemplate()
        {
            BackgroundMinimum = GetTemplateChild("BackgroundMinimum") as FrameworkElement;
            BackgroundMaximum = GetTemplateChild("BackgroundMaximum") as FrameworkElement;
            MiddleThumb1 = GetTemplateChild("MiddleThumb1") as FrameworkElement;
            MinimumThumb = GetTemplateChild("MinimumThumb") as FrameworkElement;
            MaximumThumb = GetTemplateChild("MaximumThumb") as FrameworkElement;
            MiddleThumb2 = GetTemplateChild("MiddleThumb2") as FrameworkElement;
        }

        protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
        {
            _maximum = newMaximum;
            Arrange();
        }

        protected override void OnMinimumChanged(double oldMinimum, double newMinimum)
        {
            _minimum = newMinimum;
            Arrange();
        }

        protected override void OnValueChanged(double oldValue, double newValue)
        {
            _value = newValue;
            Arrange();
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            Arrange();
        }

        protected override void OnPointerPressed(PointerRoutedEventArgs e)
        {
            if (_pressed || MinimumThumb == null || MaximumThumb == null || MiddleThumb1 == null || MiddleThumb2 == null)
            {
                return;
            }

            var pointer = e.GetCurrentPoint(this);
            var point = pointer.Position;
            var source = e.OriginalSource;
            FrameworkElement target = null;

            // Keep the exact visual target when the user hits it. The two
            // middle targets retain their existing range/cursor semantics.
            if (source == MinimumThumb)
            {
                target = MinimumThumb;
            }
            else if (source == MaximumThumb)
            {
                target = MaximumThumb;
            }
            else if (source == MiddleThumb2)
            {
                target = MiddleThumb2;
            }
            else
            {
                var radius = TOUCH_TARGET_WIDTH / 2;
                var minimumCenter = MinimumThumb.Margin.Left + MinimumThumb.ActualWidth / 2;
                var maximumCenter = MaximumThumb.Margin.Left + MaximumThumb.ActualWidth / 2;
                var cursorCenter = MiddleThumb2.Margin.Left + MiddleThumb2.ActualWidth / 2;
                var minimumDistance = Math.Abs(point.X - minimumCenter);
                var maximumDistance = Math.Abs(point.X - maximumCenter);
                var cursorDistance = Math.Abs(point.X - cursorCenter);
                var nearestDistance = Math.Min(minimumDistance, Math.Min(maximumDistance, cursorDistance));

                if (nearestDistance <= radius)
                {
                    // When expanded targets overlap, the nearest handle wins.
                    // At an exact tie, keep the existing range-drag behavior
                    // when the range surface itself was hit.
                    var minimumTie = Math.Abs(minimumDistance - nearestDistance) < 0.001;
                    var maximumTie = Math.Abs(maximumDistance - nearestDistance) < 0.001;
                    var cursorTie = Math.Abs(cursorDistance - nearestDistance) < 0.001;
                    var tieCount = (minimumTie ? 1 : 0) + (maximumTie ? 1 : 0) + (cursorTie ? 1 : 0);
                    if (tieCount > 1 && source == MiddleThumb1)
                    {
                        target = MiddleThumb1;
                    }
                    else if (minimumTie)
                    {
                        target = MinimumThumb;
                    }
                    else if (cursorTie)
                    {
                        target = MiddleThumb2;
                    }
                    else
                    {
                        target = MaximumThumb;
                    }
                }
                else if (source == MiddleThumb1)
                {
                    target = MiddleThumb1;
                }
            }

            // Do not steal/capture touches outside the interactive targets.
            if (target == null)
            {
                return;
            }

            _pressed = true;
            CapturePointer(e.Pointer);

            if (target == MinimumThumb)
            {
                _tempMin = Math.Max(0, _maximum - _maxLength);
                _tempMax = Math.Max(0, _maximum - _minLength);
                _target = target;
            }
            else if (target == MiddleThumb1)
            {
                _tempMin = 0;
                _tempMax = 1 - (_maximum - _minimum);
                _target = target;
            }
            else if (target == MiddleThumb2)
            {
                _tempMin = _minimum;
                _tempMax = _maximum;
                _target = target;
            }
            else if (target == MaximumThumb)
            {
                _tempMin = Math.Min(1, _minimum + _minLength);
                _tempMax = Math.Min(1, _minimum + _maxLength);
                _target = target;
            }

            _delta = _target.Margin.Left - point.X;
            _distance = _maximum - _minimum;
        }

        protected override void OnPointerMoved(PointerRoutedEventArgs e)
        {
            if (!_pressed)
            {
                return;
            }

            var pointer = e.GetCurrentPoint(this);
            Calculate(pointer.Position.X, false);
            Arrange();
        }

        protected override void OnPointerReleased(PointerRoutedEventArgs e)
        {
            if (!_pressed)
            {
                return;
            }

            _pressed = false;
            ReleasePointerCapture(e.Pointer);

            var pointer = e.GetCurrentPoint(this);
            Calculate(pointer.Position.X, true);
            Arrange();
            _target = null;
        }

        private void Slider_OnPointerCanceled(object sender, PointerRoutedEventArgs e)
        {
            if (!_pressed)
            {
                return;
            }

            _pressed = false;
            _target = null;
            ReleasePointerCapture(e.Pointer);
        }

        private void Slider_OnPointerCaptureLost(object sender, PointerRoutedEventArgs e)
        {
            if (_pressed)
            {
                _pressed = false;
                _target = null;
            }
        }

        private void Calculate(double x, bool set)
        {
            var width = ActualWidth - THICKNESS;
            var delta = _delta + x;
            delta = Math.Max(_tempMin * width, Math.Min(_tempMax * width, delta));

            if (_target == MinimumThumb)
            {
                _minimum = delta / width;
                _value = Math.Max(_minimum, _value);
            }
            else if (_target == MiddleThumb1)
            {
                _minimum = delta / width;
                _maximum = (delta / width) + _distance;
                _value = Math.Max(_minimum, Math.Min(_maximum, _value));
            }
            else if (_target == MiddleThumb2)
            {
                _value = delta / width;
            }
            else if (_target == MaximumThumb)
            {
                _maximum = delta / width;
                _value = Math.Min(_maximum, _value);
            }

            if (set)
            {
                Maximum = _maximum;
                Minimum = _minimum;
                Value = _value;

                MaximumChanged?.Invoke(this, _target == MaximumThumb ? _maximum : _target == MiddleThumb2 ? _value : _minimum);
            }
            else
            {
                MinimumChanged?.Invoke(this, _target == MaximumThumb ? _maximum : _target == MiddleThumb2 ? _value : _minimum);
            }
        }

        private void Arrange()
        {
            if (BackgroundMinimum == null)
            {
                return;
            }

            var width = ActualWidth - THICKNESS;
            BackgroundMinimum.Margin = new Thickness(0, 0, ((1 - _minimum) * (width - THICKNESS)) + THICKNESS, 0);
            BackgroundMaximum.Margin = new Thickness((_maximum * (width - THICKNESS)) + THICKNESS, 0, 0, 0);
            MiddleThumb1.Margin = new Thickness(_minimum * (width - THICKNESS), 0, (1 - _maximum) * (width - THICKNESS), 0);
            MinimumThumb.Margin = new Thickness(_minimum * (width - THICKNESS), 0, 0, 0);
            MiddleThumb2.Margin = new Thickness(THICKNESS / 2 + _value * (width - THICKNESS), 0, 0, 0);
            MaximumThumb.Margin = new Thickness(THICKNESS + _maximum * (width - THICKNESS), 0, 0, 0);
        }
    }
}
