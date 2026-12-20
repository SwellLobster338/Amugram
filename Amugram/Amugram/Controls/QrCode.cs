using System;
using Amugram.Common;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls
{
    [TemplatePart(Name = "Canvas", Type = typeof(Image))]
    public class QrCode : Control
    {
        private Image Canvas;
        private string CanvasPartName = "Canvas";

        private string _text;

        public QrCode()
        {
            DefaultStyleKey = typeof(QrCode);

            RegisterPropertyChangedCallback(ForegroundProperty, OnBrushChanged);
            RegisterPropertyChangedCallback(BackgroundProperty, OnBrushChanged);
        }

        private void OnBrushChanged(DependencyObject sender, DependencyProperty dp)
        {
            ((QrCode)sender).OnTextChanged(((QrCode)sender).Text, null);
        }

        protected override void OnApplyTemplate()
        {
            var canvas = GetTemplateChild(CanvasPartName) as Image;
            if (canvas == null)
            {
                return;
            }

            Canvas = canvas;
            OnTextChanged(_text, null);

            base.OnApplyTemplate();
        }

        private void OnTextChanged(string newValue, string oldValue)
        {
            var canvas = Canvas;
            if (canvas == null)
            {
                _text = newValue;
                return;
            }

            if (string.IsNullOrEmpty(newValue))
            {
                canvas.Source = null;
                return;
            }

            if (oldValue != null)
            {
                if (string.Equals(newValue, oldValue, StringComparison.Ordinal) ||
                    string.Equals(newValue, _text, StringComparison.Ordinal))
                {
                    return;
                }
            }

            _text = newValue;

            var foreground = Colors.Black;
            var background = Colors.White;

            if (Foreground is SolidColorBrush foreBrush)
            {
                foreground = foreBrush.Color;
            }
            if (Background is SolidColorBrush backBrush)
            {
                background = backBrush.Color;
            }

            if (newValue.StartsWith("tg://login?", StringComparison.Ordinal))
            {
                // Login tokens must be complete, unmodified and fully scannable.
                // Four modules of quiet zone; high ECC tolerates the small logo
                // drawn by the login page without modifying the encoded token.
                var qr = Net.Codecrete.QrCodeGenerator.QrCode.EncodeText(newValue,
                    Net.Codecrete.QrCodeGenerator.QrCode.Ecc.High);
                const int border = 4, scale = 6;
                int side = (qr.Size + 2 * border) * scale;
                var bitmap = new Windows.UI.Xaml.Media.Imaging.WriteableBitmap(side, side);
                var pixels = new byte[side * side * 4];
                for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    byte c = qr.GetModule(x / scale - border, y / scale - border) ? (byte)0 : (byte)255;
                    int i = (y * side + x) * 4;
                    pixels[i] = pixels[i + 1] = pixels[i + 2] = c;
                    pixels[i + 3] = 255;
                }
                using (var output = System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsStream(bitmap.PixelBuffer))
                    output.Write(pixels, 0, pixels.Length);
                bitmap.Invalidate();
                canvas.Source = bitmap;
            }
            else canvas.Source = PlaceholderHelper.GetQr(newValue, foreground, background);
        }

        #region Text

        public string Text
        {
            get { return (string)GetValue(TextProperty); }
            set { SetValue(TextProperty, value); }
        }

        public static readonly DependencyProperty TextProperty =
            DependencyProperty.Register("Text", typeof(string), typeof(QrCode), new PropertyMetadata(null, OnTextChanged));

        private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            ((QrCode)d).OnTextChanged((string)e.NewValue, (string)e.OldValue);
        }

        #endregion
    }
}
