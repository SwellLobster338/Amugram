using System;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    internal static class DesktopMediaVisibility
    {
        internal static bool IsVisible(FrameworkElement view)
        {
            var window = Window.Current;
            if (window == null || !window.Visible || view.ActualWidth <= 0 || view.ActualHeight <= 0) return false;
            try
            {
                for (DependencyObject current = view; current != null; current = VisualTreeHelper.GetParent(current))
                    if (current is UIElement element && (element.Visibility != Visibility.Visible || element.Opacity <= 0)) return false;
                var bounds = view.TransformToVisual(window.Content).TransformBounds(new Rect(0, 0, view.ActualWidth, view.ActualHeight));
                return Controls.InlineEmojiPlayback.IntersectsViewport(bounds, window.Bounds.Width, window.Bounds.Height);
            }
            catch (ArgumentException) { return IsOpenPopupContent(view); }
            catch (InvalidOperationException) { return IsOpenPopupContent(view); }
            catch (System.Runtime.InteropServices.COMException) { return IsOpenPopupContent(view); }
        }
        private static bool IsOpenPopupContent(FrameworkElement view)
        {
            // A phone popup can have a separate visual root. Only an actually
            // open popup may bypass the cross-root transform; recycled views
            // outside the live window remain paused.
            foreach (var popup in VisualTreeHelper.GetOpenPopups(Window.Current))
            {
                if (!popup.IsOpen) continue;
                for (DependencyObject current = view; current != null; current = VisualTreeHelper.GetParent(current))
                    if (ReferenceEquals(current, popup.Child)) return true;
            }
            return false;
        }
    }
}
