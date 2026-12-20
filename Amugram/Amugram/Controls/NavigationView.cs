using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    public class NavigationView : ContentControl
    {
        private Button TogglePaneButton;
        private SplitView RootSplitView;
        private FrameworkElement PaneContentGrid;
        private Border PaneBodyBackground;
        private SplitViewDisplayMode _defaultDrawerDisplayMode;
        private double _defaultOpenPaneLength;
        private double _defaultCompactPaneLength;
        private bool _hasCapturedDrawerDefaults;
        private bool _drawerEnabled = true;

        private Thickness? _previousTopPadding;

        public NavigationView()
        {
            DefaultStyleKey = typeof(NavigationView);
        }

        protected override void OnApplyTemplate()
        {
            TogglePaneButton = GetTemplateChild("TogglePaneButton") as Button;
            RootSplitView = GetTemplateChild("RootSplitView") as SplitView;
            PaneContentGrid = GetTemplateChild("PaneContentGrid") as FrameworkElement;
            PaneBodyBackground = GetTemplateChild("PaneBodyBackground") as Border;
            if (RootSplitView != null && !_hasCapturedDrawerDefaults)
            {
                _defaultDrawerDisplayMode = RootSplitView.DisplayMode;
                _defaultOpenPaneLength = RootSplitView.OpenPaneLength;
                _defaultCompactPaneLength = RootSplitView.CompactPaneLength;
                _hasCapturedDrawerDefaults = true;
            }
            RefreshPaneTheme(Services.SettingsService.Current.Appearance.GetCalculatedElementTheme());

            if (TogglePaneButton != null)
            {
                TogglePaneButton.Click += Toggle_Click;
            }

            if (Common.ApiInfo.CanUseSplitViewPaneOpeningEvent)
            {
                RootSplitView.PaneOpening += OnPaneOpening;
            }
            RootSplitView.PaneClosing += OnPaneClosing;
            ApplyDrawerEnabled();
        }

        private void Toggle_Click(object sender, RoutedEventArgs e)
        {
            if (!_drawerEnabled)
            {
                IsPaneOpen = false;
                return;
            }

            IsPaneOpen = !IsPaneOpen;
        }

        private void OnPaneOpening(SplitView sender, object args)
        {
            if (!_drawerEnabled)
            {
                IsPaneOpen = false;
                return;
            }

            RefreshPaneTheme(Services.SettingsService.Current.Appearance.GetCalculatedElementTheme());
            PaneOpening?.Invoke(sender, args);

            // On phones the pane overlays the content. Changing padding here
            // needlessly lays out the entire chat list during the open animation.
            if (Common.ApiInfo.IsFullExperience)
            {
                _previousTopPadding = TopPadding;
                TopPadding = new Thickness();
            }

            if (TogglePaneButton != null)
            {
                TogglePaneButton.RequestedTheme = ElementTheme.Dark;
                TogglePaneButton.Foreground = new Windows.UI.Xaml.Media.SolidColorBrush(Windows.UI.Colors.White);
            }
        }

        private void OnPaneClosing(SplitView sender, SplitViewPaneClosingEventArgs args)
        {
            PaneClosing?.Invoke(sender, args);

            if (_previousTopPadding != null)
            {
                TopPadding = _previousTopPadding.Value;
                _previousTopPadding = null;
            } 

            if (TogglePaneButton != null)
            {
                TogglePaneButton.RequestedTheme = ElementTheme.Default;
                TogglePaneButton.Foreground = Application.Current.Resources["PageHeaderForegroundBrush"] as Windows.UI.Xaml.Media.Brush;
            }
        }

        public event TypedEventHandler<SplitView, object> PaneOpening;
        public event TypedEventHandler<SplitView, SplitViewPaneClosingEventArgs> PaneClosing;

        internal void RefreshPaneTheme(ElementTheme theme)
        {
            if (theme == ElementTheme.Default)
                theme = Services.SettingsService.Current.Appearance.GetCalculatedElementTheme();
            // A closed SplitView pane can be outside the window's visual tree.
            // Refresh its explicit roots too, including the detached footer list.
            foreach (var root in new[] { PaneContentGrid, PaneFooter as FrameworkElement })
            {
                if (root == null) continue;
                root.RequestedTheme = theme;
            }
            // On 15063 the closed pane can retain the old application-level
            // ThemeResource even after its foreground has refreshed.
            var key = theme == ElementTheme.Dark ? "Default" : "Light";
            if (PaneBodyBackground != null && Application.Current.Resources.ThemeDictionaries.TryGetValue(key, out var value)
                && value is ResourceDictionary colors && colors.TryGetValue("AppBackgroundBrush", out var brush))
                PaneBodyBackground.Background = brush as Windows.UI.Xaml.Media.Brush;
        }

        #region IsPaneOpen

        public bool IsPaneOpen
        {
            get { return (bool)GetValue(IsPaneOpenProperty); }
            set { SetValue(IsPaneOpenProperty, value); }
        }

        public static readonly DependencyProperty IsPaneOpenProperty =
            DependencyProperty.Register("IsPaneOpen", typeof(bool), typeof(NavigationView), new PropertyMetadata(false, OnIsPaneOpenChanged));

        private static void OnIsPaneOpenChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
        {
            var navigation = sender as NavigationView;
            if (navigation == null || !(bool)args.NewValue) return;

            // SplitView's two-way binding also writes IsPaneOpen when its gesture
            // recognizer runs. Reject that value here so gestures and any keyboard
            // or programmatic toggle cannot reopen the compact phone drawer.
            if (!navigation._drawerEnabled)
            {
                navigation.SetValue(IsPaneOpenProperty, false);
                return;
            }

            if (!Common.ApiInfo.CanUseSplitViewPaneOpeningEvent)
            {
                navigation.OnPaneOpening(null, null);
            }
        }

        #endregion

        #region PaneHeader

        public object PaneHeader
        {
            get { return (object)GetValue(PaneHeaderProperty); }
            set { SetValue(PaneHeaderProperty, value); }
        }

        public static readonly DependencyProperty PaneHeaderProperty =
            DependencyProperty.Register("PaneHeader", typeof(object), typeof(NavigationView), new PropertyMetadata(null));

        #endregion

        #region PaneFooter

        public object PaneFooter
        {
            get { return (object)GetValue(PaneFooterProperty); }
            set { SetValue(PaneFooterProperty, value); }
        }

        public static readonly DependencyProperty PaneFooterProperty =
            DependencyProperty.Register("PaneFooter", typeof(object), typeof(NavigationView), new PropertyMetadata(null));

        #endregion

        #region PaneToggleButtonVisibility

        public Visibility PaneToggleButtonVisibility
        {
            get { return (Visibility)GetValue(PaneToggleButtonVisibilityProperty); }
            set { SetValue(PaneToggleButtonVisibilityProperty, value); }
        }

        public static readonly DependencyProperty PaneToggleButtonVisibilityProperty =
            DependencyProperty.Register("PaneToggleButtonVisibility", typeof(Visibility), typeof(NavigationView), new PropertyMetadata(Visibility.Visible));

        #endregion

        #region TopPadding

        public Thickness TopPadding
        {
            get { return (Thickness)GetValue(TopPaddingProperty); }
            set { SetValue(TopPaddingProperty, value); }
        }

        public static readonly DependencyProperty TopPaddingProperty =
            DependencyProperty.Register("TopPadding", typeof(Thickness), typeof(NavigationView), new PropertyMetadata(null));

        public void SetTopPadding(Thickness thickness)
        {
            _previousTopPadding = thickness;
            TopPadding = thickness;
        }

        public void SetDrawerEnabled(bool enabled)
        {
            _drawerEnabled = enabled;
            ApplyDrawerEnabled();
        }

        private void ApplyDrawerEnabled()
        {
            if (RootSplitView == null) return;

            // Inline mode with no pane width removes the overlay affordance on
            // compact phones. A zero-width pane alone is not an input guard:
            // keyboard toggle or a stale binding could still set IsPaneOpen.
            if (_drawerEnabled)
            {
                if (_hasCapturedDrawerDefaults)
                {
                    RootSplitView.DisplayMode = _defaultDrawerDisplayMode;
                    RootSplitView.OpenPaneLength = _defaultOpenPaneLength;
                    RootSplitView.CompactPaneLength = _defaultCompactPaneLength;
                }
            }
            else
            {
                IsPaneOpen = false;
                RootSplitView.DisplayMode = SplitViewDisplayMode.Inline;
                RootSplitView.OpenPaneLength = 0;
                RootSplitView.CompactPaneLength = 0;
            }
        }

        #endregion
    }
}
