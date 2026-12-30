using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Common
{
    // Binds mixed text without applying the emoji font to ordinary characters.
    public static class EmojiText
    {
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.RegisterAttached("Value", typeof(string), typeof(EmojiText),
                new PropertyMetadata(null, OnValueChanged));

        public static string GetValue(DependencyObject target) => (string)target.GetValue(ValueProperty);
        public static void SetValue(DependencyObject target, string value) => target.SetValue(ValueProperty, value);

        private static void OnValueChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
        {
            if (target is TextBlock block)
                EmojiFontFallback.ApplySelectedEmoji(block, args.NewValue as string ?? string.Empty);
        }
    }
}
