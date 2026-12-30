using System;
using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Capture;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using ZXing;
using ZXing.Common;

namespace Amugram.Views
{
    internal sealed class MiniAppQrScanner : ContentDialog
    {
        private readonly CaptureElement _preview = new CaptureElement { Stretch = Windows.UI.Xaml.Media.Stretch.UniformToFill };
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly TextBlock _prompt = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(12, 8, 12, 8) };
        private string _result;
        private readonly Action<string> _onCode;
        private string _lastCode;
        private int _emptyFrames;

        internal MiniAppQrScanner(string promptText, Action<string> onCode)
        {
            _onCode = onCode;
            Title = Amugram.Strings.Resources.AuthAnotherClientScan;
            CloseButtonText = Amugram.Strings.Resources.Cancel;
            var content = new StackPanel();
            if (!string.IsNullOrWhiteSpace(promptText))
            {
                _prompt.Text = promptText;
                content.Children.Add(_prompt);
            }
            content.Children.Add(_preview);
            Content = content;
            _preview.MinHeight = 220;
            Opened += OnOpened;
            Closed += OnClosed;
        }

        public static async Task<string> ScanAsync(string promptText = null)
        {
            MiniAppQrScanner dialog = null;
            dialog = new MiniAppQrScanner(promptText, code =>
            {
                dialog._result = code;
                dialog.CloseScanner();
            });
            await dialog.ShowAsync();
            return dialog._result;
        }

        // Call on the UI thread, including when the Mini App requests closure.
        internal void CloseScanner()
        {
            if (!_stop.IsCancellationRequested) _stop.Cancel();
            Hide();
        }

        private async void OnOpened(ContentDialog sender, ContentDialogOpenedEventArgs args)
        {
            using (var capture = new MediaCapture())
            {
                bool started = false;
                try
                {
                    await capture.InitializeAsync(new MediaCaptureInitializationSettings
                    {
                        MemoryPreference = MediaCaptureMemoryPreference.Cpu,
                        StreamingCaptureMode = StreamingCaptureMode.Video
                    });
                    if (_stop.IsCancellationRequested) return;
                    _preview.Source = capture;
                    await capture.StartPreviewAsync();
                    started = true;
                    var reader = new BarcodeReaderGeneric
                    {
                        Options = new DecodingOptions { PossibleFormats = new[] { BarcodeFormat.QR_CODE }, TryHarder = false }
                    };
                    while (!_stop.IsCancellationRequested)
                    {
                        using (var frame = await capture.GetPreviewFrameAsync())
                        {
                            var bitmap = frame.SoftwareBitmap;
                            if (bitmap != null)
                            {
                                using (var converted = SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore))
                                {
                                    var bytes = new byte[checked(converted.PixelWidth * converted.PixelHeight * 4)];
                                    converted.CopyToBuffer(bytes.AsBuffer());
                                    int width = converted.PixelWidth, height = converted.PixelHeight;
                                    var result = await Task.Run(() => reader.Decode(new RGBLuminanceSource(bytes, width, height, RGBLuminanceSource.BitmapFormat.BGRA32)));
                                    if (result != null && !_stop.IsCancellationRequested)
                                    {
                                        _emptyFrames = 0;
                                        if (!string.IsNullOrEmpty(result.Text) && result.Text != _lastCode)
                                        {
                                            _lastCode = result.Text;
                                            _onCode?.Invoke(result.Text);
                                        }
                                    }
                                    else if (++_emptyFrames >= 3) _lastCode = null;
                                }
                            }
                        }
                        await Task.Delay(350, _stop.Token);
                    }
                }
                catch (OperationCanceledException) { }
                catch (Exception ex) { Amugram.Common.StartupDiagnostics.Failure(ex, "Mini App QR camera"); if (!_stop.IsCancellationRequested) Hide(); }
                finally
                {
                    if (started) { try { await capture.StopPreviewAsync(); } catch (Exception) { } }
                    _preview.Source = null;
                }
            }
        }

        private void OnClosed(ContentDialog sender, ContentDialogClosedEventArgs args)
        {
            _stop.Cancel();
        }
    }
}

