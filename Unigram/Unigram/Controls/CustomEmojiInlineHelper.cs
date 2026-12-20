using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;
using Unigram.Common;
using Unigram.Services;
using Unigram.ViewModels;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Unigram.Controls
{
    // Lightweight inline renderer for TDLib custom emoji entities.
    //
    // The text glyph stays visible until TDLib has resolved/downloaded the
    // sticker, so unsupported/failed emoji can never make message text blank.
    // All custom emoji in one formatted text are fetched in a single TDLib
    // request by LoadAsync.
    public static class CustomEmojiInlineHelper
    {
        private static readonly object _cacheLock = new object();
        private static readonly Dictionary<long, Sticker> _stickerCache = new Dictionary<long, Sticker>();

        public static ContentControl CreatePlaceholder(string fallback, double size)
        {
            var text = new TextBlock
            {
                Text = fallback ?? string.Empty,
                FontSize = Math.Max(11, size - 3),
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                FontFamily = Application.Current.Resources["EmojiThemeFontFamily"] as FontFamily
            };

            return new ContentControl
            {
                Width = size,
                Height = size,
                Margin = new Thickness(0, 0, 0, -2),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                IsTabStop = false,
                Content = text
            };
        }

        public static void LoadAsync(
            MessageViewModel message,
            IDictionary<long, List<ContentControl>> targets,
            double size)
        {
            LoadAsync(message?.ProtoService, targets, size);
        }

        public static async void LoadAsync(
            IProtoService protoService,
            IDictionary<long, List<ContentControl>> targets,
            double size)
        {
            if (protoService == null || targets == null || targets.Count == 0)
            {
                return;
            }

            try
            {
                var ids = targets.Keys.Distinct().Take(200).ToList();
                var missing = new List<long>();

                // First paint from the in-process cache. This makes recycled chat
                // cells and repeatedly visible emoji appear immediately.
                foreach (var id in ids)
                {
                    Sticker cached = null;

                    lock (_cacheLock)
                    {
                        _stickerCache.TryGetValue(id, out cached);
                    }

                    if (cached == null)
                    {
                        missing.Add(id);
                        continue;
                    }

                    await ApplyStickerAsync(protoService, id, cached, targets, size);
                }

                if (missing.Count == 0)
                {
                    return;
                }

                var response = await protoService.SendAsync(new GetCustomEmojiStickers(missing));
                if (!(response is Stickers stickers) || stickers.StickersValue == null)
                {
                    return;
                }

                foreach (var sticker in stickers.StickersValue)
                {
                    if (!(sticker?.FullType is StickerFullTypeCustomEmoji customEmoji))
                    {
                        continue;
                    }

                    lock (_cacheLock)
                    {
                        _stickerCache[customEmoji.CustomEmojiId] = sticker;
                    }

                    await ApplyStickerAsync(
                        protoService,
                        customEmoji.CustomEmojiId,
                        sticker,
                        targets,
                        size);
                }
            }
            catch
            {
                // Rendering custom emoji is optional. Never let it break a chat row
                // or a message if Telegram/TDLib returns a transient error.
            }
        }

        private static async System.Threading.Tasks.Task ApplyStickerAsync(
            IProtoService protoService,
            long customEmojiId,
            Sticker sticker,
            IDictionary<long, List<ContentControl>> targets,
            double size)
        {
            if (sticker == null ||
                !targets.TryGetValue(customEmojiId, out var holders) ||
                holders == null)
            {
                return;
            }

            var file = sticker.StickerValue;
            if (file == null)
            {
                return;
            }

            if (!file.Local.IsDownloadingCompleted && file.Local.CanBeDownloaded)
            {
                // Custom emoji are tiny and visible in dense lists; use a higher
                // priority so the replacement arrives before the user notices a lag.
                var downloaded = await protoService.SendAsync(
                    new DownloadFile(file.Id, 32, 0, 0, true)) as File;

                if (downloaded != null)
                {
                    file = downloaded;
                }
            }

            if (!file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path))
            {
                return;
            }

            var finalFile = file;

            foreach (var holder in holders.ToArray())
            {
                if (holder == null)
                {
                    continue;
                }

                await holder.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                {
                    var view = CreateStickerView(sticker, finalFile, size);
                    if (view != null)
                    {
                        holder.Content = view;
                    }
                });
            }
        }

        private static UIElement CreateStickerView(Sticker sticker, File file, double size)
        {
            try
            {
                FrameworkElement element;

                if (sticker.IsAnimatedCompat())
                {
                    element = new LottieView(false)
                    {
                        Width = size,
                        Height = size,
                        AutoPlay = true,
                        IsLoopingEnabled = true,
                        IsCachingEnabled = false,
                        FrameSize = new SizeInt32
                        {
                            Width = Math.Max(24, (int)Math.Ceiling(size * 2)),
                            Height = Math.Max(24, (int)Math.Ceiling(size * 2))
                        },
                        Source = UriEx.GetLocal(file.Local.Path)
                    };
                }
                else if (sticker.IsVideoStickerCompat())
                {
                    element = new AnimationView
                    {
                        Width = size,
                        Height = size,
                        AutoPlay = true,
                        IsLoopingEnabled = true,
                        Source = UriEx.GetLocal(file.Local.Path)
                    };
                }
                else
                {
                    var bitmap = PlaceholderHelper.GetWebPFrame(file.Local.Path);
                    element = new Image
                    {
                        Width = size,
                        Height = size,
                        Stretch = Stretch.Uniform,
                        Source = bitmap ?? new BitmapImage(UriEx.GetLocal(file.Local.Path))
                    };
                }

                var wrapper = new Grid
                {
                    Width = size,
                    Height = size,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Clip = new RectangleGeometry
                    {
                        Rect = new Rect(0, 0, size, size)
                    }
                };

                element.HorizontalAlignment = HorizontalAlignment.Center;
                element.VerticalAlignment = VerticalAlignment.Center;
                wrapper.Children.Add(element);
                return wrapper;
            }
            catch
            {
                return null;
            }
        }
    }
}
