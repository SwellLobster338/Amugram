using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.Foundation;

namespace Amugram.Controls.Chats
{
    /// <summary>
    /// This button is intended to be placed over the BubbleTextBox
    /// </summary>
    public class ChatBottomButton : Button
    {
        public static readonly DependencyProperty WaveVisibilityProperty = DependencyProperty.Register(
            nameof(WaveVisibility), typeof(Visibility), typeof(ChatBottomButton), new PropertyMetadata(Visibility.Collapsed));

        public Visibility WaveVisibility
        {
            get => (Visibility)GetValue(WaveVisibilityProperty);
            set => SetValue(WaveVisibilityProperty, value);
        }

        public ChatBottomButton()
        {
            DefaultStyleKey = typeof(ChatBottomButton);
            // Keep the decorative layer inside the footer during layout transitions.
            var bounds = new RectangleGeometry();
            Clip = bounds;
            SizeChanged += (sender, args) => bounds.Rect = new Rect(0, 0, args.NewSize.Width, args.NewSize.Height);
        }
    }
}
