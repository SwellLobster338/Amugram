// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// SettingsButton, Unigram 2738a528. Adapter to the retained Mobile GlyphButton
// and its accessibility peer; the original control template is imported intact
// except for unavailable brush transitions and Mobile theme-resource aliases.
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls
{
    public enum DesktopSettingsGlyphVisibility { Auto = -1, False = 0, True = 1 }
    public sealed class DesktopSettingsButton : BadgeButton
    {
        private UIElement _description, _chevron, _premium;
        public DesktopSettingsButton()
        {
            DefaultStyleKey = typeof(DesktopSettingsButton);
            RegisterPropertyChangedCallback(GlyphProperty, (s, p) => UpdateParts());
        }
        public object Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
        public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(nameof(Description), typeof(object), typeof(DesktopSettingsButton), new PropertyMetadata(null, Changed));
        public bool IsChevronVisible { get => (bool)GetValue(IsChevronVisibleProperty); set => SetValue(IsChevronVisibleProperty, value); }
        public static readonly DependencyProperty IsChevronVisibleProperty = DependencyProperty.Register(nameof(IsChevronVisible), typeof(bool), typeof(DesktopSettingsButton), new PropertyMetadata(false, Changed));
        public bool IsPremiumVisible { get => (bool)GetValue(IsPremiumVisibleProperty); set => SetValue(IsPremiumVisibleProperty, value); }
        public static readonly DependencyProperty IsPremiumVisibleProperty = DependencyProperty.Register(nameof(IsPremiumVisible), typeof(bool), typeof(DesktopSettingsButton), new PropertyMetadata(false, Changed));
        public string ChevronGlyph { get => (string)GetValue(ChevronGlyphProperty); set => SetValue(ChevronGlyphProperty, value); }
        public static readonly DependencyProperty ChevronGlyphProperty = DependencyProperty.Register(nameof(ChevronGlyph), typeof(string), typeof(DesktopSettingsButton), new PropertyMetadata("\uE0E3"));
        public VerticalAlignment VerticalBadgeAlignment { get => (VerticalAlignment)GetValue(VerticalBadgeAlignmentProperty); set => SetValue(VerticalBadgeAlignmentProperty, value); }
        public static readonly DependencyProperty VerticalBadgeAlignmentProperty = DependencyProperty.Register(nameof(VerticalBadgeAlignment), typeof(VerticalAlignment), typeof(DesktopSettingsButton), new PropertyMetadata(VerticalAlignment.Center));
        public DesktopSettingsGlyphVisibility IsGlyphVisible { get => (DesktopSettingsGlyphVisibility)GetValue(IsGlyphVisibleProperty); set => SetValue(IsGlyphVisibleProperty, value); }
        public static readonly DependencyProperty IsGlyphVisibleProperty = DependencyProperty.Register(nameof(IsGlyphVisible), typeof(DesktopSettingsGlyphVisibility), typeof(DesktopSettingsButton), new PropertyMetadata(DesktopSettingsGlyphVisibility.Auto, Changed));
        public string BadgeLabel { get; set; }
        public Windows.UI.Xaml.Media.ImageSource IconSource { get => (Windows.UI.Xaml.Media.ImageSource)GetValue(IconSourceProperty); set => SetValue(IconSourceProperty, value); }
        public static readonly DependencyProperty IconSourceProperty = DependencyProperty.Register(nameof(IconSource), typeof(Windows.UI.Xaml.Media.ImageSource), typeof(DesktopSettingsButton), new PropertyMetadata(null));
        public DataTemplate BadgeTemplate { get => (DataTemplate)GetValue(BadgeTemplateProperty); set => SetValue(BadgeTemplateProperty, value); }
        public static readonly DependencyProperty BadgeTemplateProperty = DependencyProperty.Register(nameof(BadgeTemplate), typeof(DataTemplate), typeof(DesktopSettingsButton), new PropertyMetadata(null));
        private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((DesktopSettingsButton)sender).UpdateParts();
        protected override void OnApplyTemplate() { _description = _chevron = _premium = null; base.OnApplyTemplate(); UpdateParts(); }
        private void UpdateParts()
        {
            SetVisibility("GlyphPresenter", IsGlyphVisible == DesktopSettingsGlyphVisibility.True || IsGlyphVisible == DesktopSettingsGlyphVisibility.Auto && !string.IsNullOrEmpty(Glyph));
            SetOptionalVisibility(ref _description, "DescriptionPresenter", Description is string text ? !string.IsNullOrEmpty(text) : Description != null);
            SetOptionalVisibility(ref _chevron, "Chevron", IsChevronVisible);
            SetOptionalVisibility(ref _premium, "Premium", IsPremiumVisible);
        }
        private void SetOptionalVisibility(ref UIElement element, string name, bool visible)
        {
            if (element == null && visible) element = GetTemplateChild(name) as UIElement;
            if (element != null) element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
        private void SetVisibility(string name, bool visible)
        {
            if (GetTemplateChild(name) is UIElement element) element.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
