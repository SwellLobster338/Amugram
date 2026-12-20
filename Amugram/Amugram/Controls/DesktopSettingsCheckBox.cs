// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// Native Mobile CheckBox with the pinned Desktop settings template. The source
// template's FontIcon fallback replaces its unavailable AnimatedIcon host.
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    public sealed class DesktopSettingsCheckBox : CheckBox
    {
        public DesktopSettingsCheckBox() { DefaultStyleKey = typeof(DesktopSettingsCheckBox); }
        public bool IsFaux { get => (bool)GetValue(IsFauxProperty); set => SetValue(IsFauxProperty, value); }
        public static readonly DependencyProperty IsFauxProperty = DependencyProperty.Register(nameof(IsFaux), typeof(bool), typeof(DesktopSettingsCheckBox), new PropertyMetadata(false));
        protected override void OnToggle() { if (!IsFaux) base.OnToggle(); }
        public CornerRadius Radius { get => (CornerRadius)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(nameof(Radius), typeof(CornerRadius), typeof(DesktopSettingsCheckBox), new PropertyMetadata(default(CornerRadius)));
    }
}
