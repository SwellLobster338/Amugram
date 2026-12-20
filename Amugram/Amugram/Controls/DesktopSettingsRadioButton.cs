// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0. Unigram 2738a528.
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    public class DesktopSettingsRadioButton : RadioButton
    {
        private UIElement _description, _chevron;
        public DesktopSettingsRadioButton() { DefaultStyleKey = typeof(DesktopSettingsRadioButton); }
        public CornerRadius Radius { get => (CornerRadius)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
        public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(nameof(Radius), typeof(CornerRadius), typeof(DesktopSettingsRadioButton), new PropertyMetadata(default(CornerRadius)));
        public object Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
        public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(object), typeof(DesktopSettingsRadioButton), new PropertyMetadata(null, Changed));
        public bool IsFaux { get => (bool)GetValue(IsFauxProperty); set => SetValue(IsFauxProperty, value); }
        public static readonly DependencyProperty IsFauxProperty = DependencyProperty.Register(nameof(IsFaux), typeof(bool), typeof(DesktopSettingsRadioButton), new PropertyMetadata(false));
        public bool IsChevronVisible { get => (bool)GetValue(IsChevronVisibleProperty); set => SetValue(IsChevronVisibleProperty, value); }
        public static readonly DependencyProperty IsChevronVisibleProperty = DependencyProperty.Register(nameof(IsChevronVisible), typeof(bool), typeof(DesktopSettingsRadioButton), new PropertyMetadata(true, Changed));
        protected override void OnToggle() { if (!IsFaux) base.OnToggle(); }
        protected override void OnApplyTemplate() { base.OnApplyTemplate(); _description = _chevron = null; UpdateParts(); }
        private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((DesktopSettingsRadioButton)sender).UpdateParts();
        private void UpdateParts()
        {
            var show = Description is string text ? !string.IsNullOrEmpty(text) : Description != null;
            if (_description == null && show) _description = GetTemplateChild("DescriptionPresenter") as UIElement;
            if (_description != null) _description.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (_chevron == null && !IsChevronVisible) _chevron = GetTemplateChild("Chevron") as UIElement;
            if (_chevron != null) _chevron.Opacity = IsChevronVisible ? 1 : 0;
        }
    }
}
