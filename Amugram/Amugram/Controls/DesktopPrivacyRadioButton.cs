// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PrivacyRadioButton behavior with the original Desktop settings template.
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml;

namespace Amugram.Controls
{
    public sealed class DesktopPrivacyRadioButton : DesktopSettingsRadioButton
    {
        public DesktopPrivacyRadioButton()
        {
            Click += (sender, args) => { if (!IsFaux) Value = Type; };
            Loaded += (sender, args) => UpdateSelection();
        }
        public PrivacyValue Type { get => (PrivacyValue)GetValue(TypeProperty); set => SetValue(TypeProperty, value); }
        public static readonly DependencyProperty TypeProperty = DependencyProperty.Register(nameof(Type), typeof(PrivacyValue), typeof(DesktopPrivacyRadioButton), new PropertyMetadata(default(PrivacyValue), Changed));
        public PrivacyValue Value { get => (PrivacyValue)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
        public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(PrivacyValue), typeof(DesktopPrivacyRadioButton), new PropertyMetadata(default(PrivacyValue), Changed));
        private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((DesktopPrivacyRadioButton)sender).UpdateSelection();
        private void UpdateSelection() { IsChecked = Value == Type; }
    }
}
