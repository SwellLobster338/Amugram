// Copyright (c) Fela Ameghino 2015-2026. GPL-3.0.
// PaintEntityRenderer.DecodeSticker, Unigram 2738a528; retained ARM32 decoder APIs.
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Amugram.Common;
using Microsoft.Graphics.Canvas;
using RLottie;
using Unigram.Native;
using Windows.Graphics.DirectX;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls
{
    internal static class DesktopStickerRaster
    {
        internal static async Task<CanvasBitmap> DecodeAsync(string path, string format, int width, int height)
        {
            const int side = 512;
            var device = CanvasDevice.GetSharedDevice();
            var extension = Path.GetExtension(path).ToLowerInvariant();
            if (format == "tgs" || extension == ".tgs" || extension == ".json")
            {
                var ratio = Math.Min(1, (double)side / Math.Max(1, Math.Max(width, height)));
                int w = Math.Max(1, (int)(width * ratio)), h = Math.Max(1, (int)(height * ratio));
                var bitmap = new WriteableBitmap(w, h);
                var animation = await Task.Run(() => LottieAnimation.LoadFromFile(path, false, null));
                if (animation == null) throw new InvalidDataException("Unable to decode TGS sticker.");
                try
                {
                    await Task.Run(() => animation.RenderSync(bitmap, 0));
                    var bytes = bitmap.PixelBuffer.ToArray();
                    bool visible = false; for (int i = 3; i < bytes.Length; i += 4) if (bytes[i] != 0) { visible = true; break; }
                    if (!visible && animation.TotalFrame > 1)
                    {
                        await Task.Run(() => animation.RenderSync(bitmap, Math.Max(1, animation.TotalFrame / 4)));
                        bytes = bitmap.PixelBuffer.ToArray();
                    }
                    return CanvasBitmap.CreateFromBytes(device, bytes, w, h, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                }
                finally { animation.Dispose(); }
            }
            if (format == "webp" || extension == ".webp")
            {
                using (var stream = new InMemoryRandomAccessStream())
                {
                    PlaceholderImageHelper.Current.DrawWebP(path, stream); stream.Seek(0);
                    return await CanvasBitmap.LoadAsync(device, stream);
                }
            }
            if (format == "webm" || extension == ".webm" || extension == ".mp4" || extension == ".gif")
            {
                return await Task.Run(() =>
                {
                    CanvasBitmap bitmap = null;
                    try
                    {
                        using (var animation = VideoAnimation.LoadFromFile(path, false, false))
                        {
                            if (animation == null || animation.PixelWidth <= 0 || animation.PixelHeight <= 0 || (long)animation.PixelWidth * animation.PixelHeight > 4 * 1024 * 1024)
                                throw new InvalidDataException("Invalid video sticker dimensions.");
                            bitmap = CanvasBitmap.CreateFromBytes(device, new byte[animation.PixelWidth * animation.PixelHeight * 4], animation.PixelWidth, animation.PixelHeight, DirectXPixelFormat.R8G8B8A8UIntNormalized);
                            bool rendered = false;
                            for (int frame = 0; frame < 12 && !rendered; frame++) rendered = animation.RenderSync(bitmap, frame == 0) > 0;
                            if (!rendered) throw new InvalidDataException("No video sticker frame.");
                            var fit = Math.Min(1, (double)side / Math.Max(animation.PixelWidth, animation.PixelHeight));
                            if (fit < 1)
                            {
                                int w = Math.Max(1, (int)(animation.PixelWidth * fit)), h = Math.Max(1, (int)(animation.PixelHeight * fit));
                                using (var target = new CanvasRenderTarget(device, w, h, 96))
                                {
                                    using (var draw = target.CreateDrawingSession()) { draw.Clear(Windows.UI.Colors.Transparent); draw.DrawImage(bitmap, new Windows.Foundation.Rect(0, 0, w, h)); }
                                    return CanvasBitmap.CreateFromBytes(device, target.GetPixelBytes(), w, h, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                                }
                            }
                            var result = bitmap; bitmap = null; return result;
                        }
                    }
                    catch (Exception nativeError)
                    {
                        if (extension != ".webm" && format != "webm") throw;
                        MediaTrace.Write("editor.sticker.native", nativeError.GetType().Name);
                        var ratio = Math.Min(1, (double)side / Math.Max(1, Math.Max(width, height)));
                        int w = Math.Max(1, (int)(width * ratio)), h = Math.Max(1, (int)(height * ratio));
                        using (var decoder = new ManagedWebMDecoder(path, w, h))
                        {
                            var pixels = decoder.Next(false);
                            if (pixels == null) throw new InvalidDataException("No VP9 sticker frame.");
                            return CanvasBitmap.CreateFromBytes(device, pixels, w, h, DirectXPixelFormat.B8G8R8A8UIntNormalized);
                        }
                    }
                    finally { bitmap?.Dispose(); }
                });
            }
            var file = await StorageFile.GetFileFromPathAsync(path);
            using (var stream = await file.OpenReadAsync()) return await CanvasBitmap.LoadAsync(device, stream);
        }
    }
}
