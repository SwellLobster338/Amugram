using System;
using System.Collections.Generic;
using Amugram.Services;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Controls
{
    // FlipView's mobile template provides swipe navigation but no persistent
    // position indicator or navigation buttons.
    public sealed class RichSlideshowView : Grid
    {
        private readonly FlipView _flip;
        private readonly StackPanel _dots;
        private readonly Border _indicator;
        private readonly Button _previous;
        private readonly Button _next;
        private readonly List<Ellipse> _pages = new List<Ellipse>();

        public RichSlideshowView(IList<FrameworkElement> items)
        {
            _flip = new FlipView { ItemsSource = items };
            Children.Add(_flip);

            _previous = NavigationButton("\uE76B", "Previous", HorizontalAlignment.Left);
            _next = NavigationButton("\uE76C", "Next", HorizontalAlignment.Right);
            _previous.Click += (s, e) => { if (_flip.SelectedIndex > 0) _flip.SelectedIndex--; };
            _next.Click += (s, e) => { if (_flip.SelectedIndex + 1 < _flip.Items.Count) _flip.SelectedIndex++; };
            Children.Add(_previous);
            Children.Add(_next);

            _dots = new StackPanel { Orientation = Orientation.Horizontal };
            _indicator = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(6, 3, 6, 3),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 8),
                IsHitTestVisible = false,
                Child = _dots
            };
            Children.Add(_indicator);
            for (var i = 0; i < items.Count; i++)
            {
                var dot = new Ellipse { Width = 5, Height = 5, Margin = new Thickness(2, 0, 2, 0) };
                _pages.Add(dot);
                _dots.Children.Add(dot);
            }
            _flip.SelectionChanged += (s, e) => UpdateNavigation();
            _flip.Loaded += (s, e) => UpdateNavigation();
            UpdateNavigation();
        }

        private static Button NavigationButton(string glyph, string name, HorizontalAlignment alignment)
        {
            var button = new Button
            {
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                Width = 32,
                Height = 32,
                HorizontalAlignment = alignment,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0),
                Content = new Border
                {
                    Width = 28, Height = 28, CornerRadius = new CornerRadius(14),
                    Background = new SolidColorBrush(Color.FromArgb(200, 24, 38, 49)),
                    Child = new FontIcon { Glyph = glyph, FontSize = 14, Foreground = new SolidColorBrush(Colors.White) }
                }
            };
            AutomationProperties.SetName(button, LocaleService.Current.GetString(name));
            return button;
        }

        private void UpdateNavigation()
        {
            var index = Math.Max(0, _flip.SelectedIndex);
            var multiple = _pages.Count > 1;
            _previous.Visibility = multiple && index > 0 ? Visibility.Visible : Visibility.Collapsed;
            _next.Visibility = multiple && index < _pages.Count - 1 ? Visibility.Visible : Visibility.Collapsed;
            _indicator.Visibility = multiple ? Visibility.Visible : Visibility.Collapsed;
            for (var i = 0; i < _pages.Count; i++)
                _pages[i].Fill = new SolidColorBrush(Color.FromArgb((byte)(i == index ? 255 : 135), 255, 255, 255));
        }
    }
}
