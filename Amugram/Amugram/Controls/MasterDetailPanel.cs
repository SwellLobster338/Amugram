using System;
using Amugram.Services;
using Windows.Foundation;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    public class MasterDetailPanel : Panel
    {
        private const double columnCompactWidthLeft = 72;
        private const double columnMinimalWidthLeft = 260;
        private const double columnMaximalWidthLeft = 540;
        private const double columnMinimalWidthMain = 380;
        private const double kDefaultDialogsWidthRatio = 5d / 14d;

        private double gripWidthRatio = SettingsService.Current.DialogsWidthRatio;
        private double dialogsWidthRatio = SettingsService.Current.DialogsWidthRatio;

        private MasterDetailState _currentState;
        public MasterDetailState CurrentState
        {
            get
            {
                return _currentState;
            }
            set
            {
                if (_currentState != value)
                {
                    _currentState = value;
                    ViewStateChanged?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        private bool _allowCompact = true;
        private bool _fullWidthDetail;
        public bool FullWidthDetail
        {
            get => _fullWidthDetail;
            set
            {
                if (_fullWidthDetail == value) return;
                _fullWidthDetail = value;
                InvalidateMeasure();
                InvalidateArrange();
            }
        }

        public bool AllowCompact
        {
            get
            {
                return _allowCompact;
            }
            set
            {
                if (_allowCompact != value)
                {
                    _allowCompact = value;
                    InvalidateMeasure();
                    InvalidateArrange();
                }
            }
        }

        private bool _isBlank;
        public bool IsBlank
        {
            get { return (bool)GetValue(IsBlankProperty); }
            set { SetValue(IsBlankProperty, value); }
        }

        public static readonly DependencyProperty IsBlankProperty =
            DependencyProperty.Register("IsBlank", typeof(bool), typeof(MasterDetailPanel), new PropertyMetadata(true, OnBlankChanged));

        private static void OnBlankChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var newValue = (bool)e.NewValue;
            var oldValue = (bool)e.OldValue;

            ((MasterDetailPanel)d)._isBlank = newValue;

            if (newValue != oldValue)
            {
                ((MasterDetailPanel)d).InvalidateMeasure();
                ((MasterDetailPanel)d).InvalidateArrange();
            }
        }

        private bool _registerEvents = true;

        // Native XAML often discards the inner managed stack on phone builds.
        // Capture the failing boundary before that happens, without swallowing it.
        public static string LastLayoutFailure { get; private set; }

        public static void RecordLayoutFailure(string stage, UIElement element, Size size)
        {
            try
            {
                var report = new System.Text.StringBuilder();
                report.AppendLine(stage + " available=" + size.Width + "x" + size.Height);
                var failingPage = FindLayoutElement(element, "Amugram.Views.Desktop.DesktopPrivacyNewChatPage", 12);
                var root = failingPage ?? element;
                report.AppendLine(failingPage == null ? "layout-subtree:" : "new-chat-page-subtree:");
                var remaining = failingPage == null ? 60 : 220;
                DescribeLayout(root, report, 0, ref remaining);
                LastLayoutFailure = (LastLayoutFailure + "\n" + report).Trim();
                if (LastLayoutFailure.Length > 20000) LastLayoutFailure = LastLayoutFailure.Substring(0, 20000);
                var detail = report.ToString().Replace('\r', ' ').Replace('\n', '|');
                if (detail.Length > 4000) detail = detail.Substring(0, 4000);
                Amugram.Common.StartupDiagnostics.TraceImmediate("layout.failure stage=" + stage
                    + " element=" + (element?.GetType().FullName ?? "null")
                    + " size=" + size.Width + "x" + size.Height + " tree=" + detail);
            }
            catch { } // Diagnostic collection must preserve the original exception.
        }

        private static DependencyObject FindLayoutElement(DependencyObject element, string typeName, int depth)
        {
            if (element == null || depth < 0) return null;
            if (string.Equals(element.GetType().FullName, typeName, StringComparison.Ordinal)) return element;

            var count = Windows.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(element);
            for (var i = 0; i < count; i++)
            {
                var found = FindLayoutElement(Windows.UI.Xaml.Media.VisualTreeHelper.GetChild(element, i), typeName, depth - 1);
                if (found != null) return found;
            }
            return null;
        }

        private static void DescribeLayout(DependencyObject element, System.Text.StringBuilder report, int depth, ref int remaining)
        {
            if (element == null || remaining-- <= 0) return;
            report.Append(new string(' ', depth * 2)).Append(element.GetType().FullName);
            if (element is FrameworkElement view)
            {
                report.Append(" name=").Append(view.Name)
                    .Append(" actual=").Append(view.ActualWidth).Append('x').Append(view.ActualHeight)
                    .Append(" desired=").Append(view.DesiredSize.Width).Append('x').Append(view.DesiredSize.Height)
                    .Append(" explicit=").Append(view.Width).Append('x').Append(view.Height)
                    .Append(" min=").Append(view.MinWidth).Append('x').Append(view.MinHeight)
                    .Append(" visibility=").Append(view.Visibility);
            }
            report.AppendLine();
            if (depth >= 14) return;
            var count = Windows.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(element);
            for (var i = 0; i < count && remaining > 0; i++)
                DescribeLayout(Windows.UI.Xaml.Media.VisualTreeHelper.GetChild(element, i), report, depth + 1, ref remaining);
        }

        private static void MeasureChild(UIElement element, Size size, string stage)
        {
            try { element.Measure(size); }
            catch { RecordLayoutFailure(stage, element, size); throw; }
        }

        private static void ArrangeChild(UIElement element, Rect rectangle, string stage)
        {
            // Headers can temporarily exceed the viewport during navigation.
            // Match Measure's zero-height constraint instead of arranging a negative slot.
            var slot = new Rect(rectangle.X, rectangle.Y, Math.Max(0, rectangle.Width), Math.Max(0, rectangle.Height));
            try { element.Arrange(slot); }
            catch
            {
                RecordLayoutFailure(stage + " origin=" + slot.X + "," + slot.Y, element, new Size(slot.Width, slot.Height));
                throw;
            }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            LastLayoutFailure = null;
            var background = Children[0];
            var masterHeader = Children[1];
            var detailHeader = Children[2];
            var banner = Children[3];
            var detail = Children[4];
            var master = Children[5];
            var grip = Children[6] as FrameworkElement;

            if (_registerEvents)
            {
                _registerEvents = false;

                grip.PointerEntered += Grip_PointerEntered;
                grip.PointerExited += Grip_PointerExited;
                grip.PointerPressed += Grip_PointerPressed;
                grip.PointerMoved += Grip_PointerMoved;
                grip.PointerReleased += Grip_PointerReleased;
                grip.PointerCanceled += Grip_PointerReleased;
                grip.PointerCaptureLost += Grip_PointerReleased;
                grip.Unloaded += Grip_Unloaded;
            }

            // Single column mode
            if (availableSize.Width < columnMinimalWidthLeft + columnMinimalWidthMain)
            {
                MeasureChild(background, availableSize, "MasterDetailPanel.background.Measure");
                MeasureChild(masterHeader, availableSize, "MasterDetailPanel.masterHeader.Measure");
                MeasureChild(detailHeader, availableSize, "MasterDetailPanel.detailHeader.Measure");
                MeasureChild(banner, availableSize, "MasterDetailPanel.banner.Measure");

                MeasureChild(master, new Size(availableSize.Width, Math.Max(0, availableSize.Height - banner.DesiredSize.Height - masterHeader.DesiredSize.Height)), "MasterDetailPanel.master.Measure");
                MeasureChild(detail, new Size(availableSize.Width, Math.Max(0, availableSize.Height - banner.DesiredSize.Height - detailHeader.DesiredSize.Height)), "MasterDetailPanel.detail.Measure");

                MeasureChild(grip, new Size(0, 0), "MasterDetailPanel.grip.Measure");
            }
            else
            {
                var result = 0d;
                if (FullWidthDetail)
                {
                    result = 0;
                }
                else if (dialogsWidthRatio == 0 && _allowCompact)
                {
                    result = columnCompactWidthLeft;
                }
                else
                {
                    result = dialogsWidthRatio > 0 ? CountDialogsWidthFromRatio(availableSize.Width, dialogsWidthRatio) : columnMinimalWidthLeft;
                }

                MeasureChild(masterHeader, new Size(result, availableSize.Height), "MasterDetailPanel.masterHeader.Measure");
                MeasureChild(detailHeader, new Size(availableSize.Width - result, availableSize.Height), "MasterDetailPanel.detailHeader.Measure");
                MeasureChild(banner, new Size(availableSize.Width - result, availableSize.Height), "MasterDetailPanel.banner.Measure");
                MeasureChild(background, new Size(availableSize.Width - result, availableSize.Height), "MasterDetailPanel.background.Measure");

                MeasureChild(master, new Size(result, availableSize.Height - masterHeader.DesiredSize.Height), "MasterDetailPanel.master.Measure");
                MeasureChild(detail, new Size(availableSize.Width - result, availableSize.Height - banner.DesiredSize.Height - detailHeader.DesiredSize.Height), "MasterDetailPanel.detail.Measure");

                MeasureChild(grip, new Size(FullWidthDetail ? 0 : 8, availableSize.Height), "MasterDetailPanel.grip.Measure");
            }

            return availableSize;
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var background = Children[0];
            var masterHeader = Children[1];
            var detailHeader = Children[2];
            var banner = Children[3];
            var detail = Children[4];
            var master = Children[5];
            var grip = Children[6];

            // Single column mode
            if (finalSize.Width < columnMinimalWidthLeft + columnMinimalWidthMain)
            {
                CurrentState = MasterDetailState.Minimal;

                ArrangeChild(background, new Rect(new Point(0, 0), finalSize), "MasterDetailPanel.background.Arrange");
                ArrangeChild(masterHeader, new Rect(new Point(0, 0), finalSize), "MasterDetailPanel.masterHeader.Arrange");
                ArrangeChild(detailHeader, new Rect(new Point(0, 0), finalSize), "MasterDetailPanel.detailHeader.Arrange");
                ArrangeChild(banner, new Rect(new Point(0, Math.Max(detailHeader.DesiredSize.Height, masterHeader.DesiredSize.Height)), finalSize), "MasterDetailPanel.banner.Arrange");

                var masterSlot = new Rect(0, banner.DesiredSize.Height + masterHeader.DesiredSize.Height, finalSize.Width, Math.Max(0, finalSize.Height - banner.DesiredSize.Height - masterHeader.DesiredSize.Height));
                ArrangeChild(master, masterSlot, "MasterDetailPanel.master.Arrange");
                ArrangeChild(detail, new Rect(0, banner.DesiredSize.Height + detailHeader.DesiredSize.Height, finalSize.Width, Math.Max(0, finalSize.Height - banner.DesiredSize.Height - detailHeader.DesiredSize.Height)), "MasterDetailPanel.detail.Arrange");

                ArrangeChild(grip, new Rect(0, 0, 0, 0), "MasterDetailPanel.grip.Arrange");
            }
            else
            {
                var result = 0d;
                if (FullWidthDetail)
                {
                    result = 0;
                    CurrentState = MasterDetailState.Expanded;
                }
                else if (dialogsWidthRatio == 0 && _allowCompact)
                {
                    result = columnCompactWidthLeft;
                    CurrentState = MasterDetailState.Compact;
                }
                else
                {
                    result = dialogsWidthRatio > 0 ? CountDialogsWidthFromRatio(finalSize.Width, dialogsWidthRatio) : columnMinimalWidthLeft;
                    CurrentState = MasterDetailState.Expanded;
                }

                ArrangeChild(background, new Rect(result, 0, finalSize.Width - result, finalSize.Height), "MasterDetailPanel.background.Arrange");
                ArrangeChild(masterHeader, new Rect(0, 0, result, finalSize.Height), "MasterDetailPanel.masterHeader.Arrange");
                ArrangeChild(detailHeader, new Rect(result, 0, finalSize.Width - result, finalSize.Height), "MasterDetailPanel.detailHeader.Arrange");
                ArrangeChild(banner, new Rect(result, detailHeader.DesiredSize.Height, finalSize.Width - result, finalSize.Height), "MasterDetailPanel.banner.Arrange");

                var masterSlot = new Rect(0, masterHeader.DesiredSize.Height, result, Math.Max(0, finalSize.Height - masterHeader.DesiredSize.Height));
                ArrangeChild(master, masterSlot, "MasterDetailPanel.master.Arrange");
                ArrangeChild(detail, new Rect(result, banner.DesiredSize.Height + detailHeader.DesiredSize.Height, finalSize.Width - result, Math.Max(0, finalSize.Height - banner.DesiredSize.Height - detailHeader.DesiredSize.Height)), "MasterDetailPanel.detail.Arrange");

                ArrangeChild(grip, new Rect(result, 0, FullWidthDetail ? 0 : 8, finalSize.Height), "MasterDetailPanel.grip.Arrange");
            }

            return finalSize;
        }

        private double CountDialogsWidthFromRatio(double width, double ratio)
        {
            var result = Math.Round(width * ratio);
            result = Math.Max(result, columnMinimalWidthLeft);
            result = Math.Min(result, width - columnMinimalWidthMain);

            return result;
        }

        private static readonly CoreCursor _defaultCursor = new CoreCursor(CoreCursorType.Arrow, 1);
        private static readonly CoreCursor _resizeCursor = new CoreCursor(CoreCursorType.SizeWestEast, 1);

        private bool _pointerPressed;
        private double _pointerDelta;

        private void Grip_PointerEntered(object sender, PointerRoutedEventArgs e)
        {
            Window.Current.CoreWindow.PointerCursor = _resizeCursor;
        }

        private void Grip_PointerExited(object sender, PointerRoutedEventArgs e)
        {
            if (!_pointerPressed)
            {
                Window.Current.CoreWindow.PointerCursor = _defaultCursor;
            }
        }

        private void Grip_Unloaded(object sender, RoutedEventArgs e)
        {
            Window.Current.CoreWindow.PointerCursor = _defaultCursor;
        }

        private void Grip_PointerPressed(object sender, PointerRoutedEventArgs e)
        {
            var master = Children[5] as FrameworkElement;
            var grip = Children[6] as UserControl;

            _pointerPressed = true;
            _pointerDelta = e.GetCurrentPoint(this).Position.X - master.ActualWidth;

            VisualStateManager.GoToState(grip as UserControl, "Pressed", false);

            grip.CapturePointer(e.Pointer);
            e.Handled = true;
        }

        private void Grip_PointerMoved(object sender, PointerRoutedEventArgs e)
        {
            if (_pointerPressed)
            {
                var master = Children[5] as FrameworkElement;
                var grip = Children[6] as UserControl;

                var point = e.GetCurrentPoint(this);

                var newWidth = point.Position.X - _pointerDelta;
                var newRatio = (newWidth < columnMinimalWidthLeft / 2)
                    ? 0
                    : newWidth / ActualWidth;

                if (newRatio == 0 && _allowCompact)
                {
                    newWidth = columnCompactWidthLeft;
                }
                else
                {
                    newWidth = CountDialogsWidthFromRatio(ActualWidth, newRatio);
                }

                ArrangeChild(grip, new Rect(newWidth, 0, 8, ActualHeight), "MasterDetailPanel.grip.Arrange");
                gripWidthRatio = newRatio;
            }
        }

        private void Grip_PointerReleased(object sender, PointerRoutedEventArgs e)
        {
            var master = Children[5] as FrameworkElement;
            var grip = Children[6] as UserControl;

            _pointerPressed = false;
            VisualStateManager.GoToState(grip, "Normal", false);

            dialogsWidthRatio = gripWidthRatio;
            SettingsService.Current.DialogsWidthRatio = gripWidthRatio;

            InvalidateMeasure();
            InvalidateArrange();

            grip.ReleasePointerCapture(e.Pointer);
            e.Handled = true;

            var point = e.GetCurrentPoint(Children[6]);
            if (point.Position.X < 0 || point.Position.X > 8)
            {
                Window.Current.CoreWindow.PointerCursor = _defaultCursor;
            }
        }

        public event EventHandler ViewStateChanged;
    }
}
