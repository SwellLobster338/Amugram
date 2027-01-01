using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.Foundation;
using Windows.Graphics;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.Graphics.Canvas;
using Windows.Graphics.DirectX;

namespace Amugram.Controls
{
    // Lightweight inline renderer for TDLib custom emoji entities.
    //
    // Keep the alternative glyph until a downloaded sticker has been decoded.
    // Chat previews use bounded cached posters; message bodies use animations.
    // All custom emoji in one formatted text are fetched in a single TDLib
    // request by LoadAsync.
    public static class CustomEmojiInlineHelper
    {
        private static readonly ConditionalWeakTable<IProtoService, Dictionary<int, System.Threading.Tasks.TaskCompletionSource<File>>> _downloads = new ConditionalWeakTable<IProtoService, Dictionary<int, System.Threading.Tasks.TaskCompletionSource<File>>>();

        public static void OnFileUpdated(IProtoService service, File file)
        {
            if (file?.Local?.IsDownloadingCompleted != true || !_downloads.TryGetValue(service, out var pending)) return;
            lock (pending)
            {
                if (pending.TryGetValue(file.Id, out var completion)) completion.TrySetResult(file);
            }
        }

        private static async System.Threading.Tasks.Task<File> DownloadEmojiFileAsync(IProtoService service, File file)
        {
            if (file.Local.IsDownloadingCompleted) return file;
            var pending = _downloads.GetOrCreateValue(service);
            System.Threading.Tasks.TaskCompletionSource<File> completion;
            bool start;
            lock (pending)
            {
                start = !pending.TryGetValue(file.Id, out completion);
                if (start) pending[file.Id] = completion = new System.Threading.Tasks.TaskCompletionSource<File>(System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
            }
            try
            {
                if (start)
                {
                    var result = await service.SendAsync(new DownloadFile(file.Id, 16, 0, 0, false));
                    if (result is File downloaded) OnFileUpdated(service, downloaded);
                    else completion.TrySetResult(file);
                }
                var finished = await System.Threading.Tasks.Task.WhenAny(completion.Task, System.Threading.Tasks.Task.Delay(30000));
                return finished == completion.Task ? await completion.Task : file;
            }
            finally
            {
                lock (pending)
                {
                    if (pending.TryGetValue(file.Id, out var current) && ReferenceEquals(current, completion)) pending.Remove(file.Id);
                }
            }
        }
        public static void ClearCache()
        {
            lock (_cacheLock)
            {
                // In-flight requests retain the old cache. Their completion must
                // not repopulate the newly cleared cache.
                _stickerCaches = new ConditionalWeakTable<IProtoService, StickerLookupCache>();
                _posterCache.Clear();
            }
        }

        private static readonly object _cacheLock = new object();
        private sealed class StickerLookupCache
        {
            public readonly Dictionary<long, Sticker> Stickers = new Dictionary<long, Sticker>();
            public readonly Dictionary<long, TaskCompletionSource<Sticker>> Pending = new Dictionary<long, TaskCompletionSource<Sticker>>();
        }
        private static ConditionalWeakTable<IProtoService, StickerLookupCache> _stickerCaches = new ConditionalWeakTable<IProtoService, StickerLookupCache>();
        private static readonly Dictionary<string, ImageSource> _posterCache = new Dictionary<string, ImageSource>();
        private sealed class AnimatedBinding { public Sticker Sticker; public File File; public double Size; public long Id; }
        private static readonly ConditionalWeakTable<ContentControl, AnimatedBinding> _animatedBindings = new ConditionalWeakTable<ContentControl, AnimatedBinding>();

        private static void ReloadAnimatedHolder(object sender, RoutedEventArgs args)
        {
            var holder = sender as ContentControl;
            if (holder != null && _animatedBindings.TryGetValue(holder, out var binding) && holder.Tag is long id && id == binding.Id)
            {
                // CanvasControl is torn down by old animation controls on Unloaded.
                // A reattached inline needs a fresh view, even if Source is unchanged.
                var view = CreateStickerView(binding.Sticker, binding.File, binding.Size);
                if (view != null) holder.Content = view;
            }
        }

        private static int _diagnosticCount;
        private static readonly object _statusLock = new object();
        private static readonly Dictionary<string, int> _statusCounts = new Dictionary<string, int>();

        private static void TraceFailure(string stage, long id, string detail)
        {
            if (System.Threading.Interlocked.Increment(ref _diagnosticCount) <= 24)
                StartupDiagnostics.Trace("customemoji." + stage + " id=" + id + " detail=" + detail);
        }

        private static void TraceStatus(string stage, long id, string detail)
        {
            var limit = stage == "applied" ? 8 : 4;
            lock (_statusLock)
            {
                _statusCounts.TryGetValue(stage, out var count);
                if (count >= limit)
                {
                    return;
                }

                _statusCounts[stage] = count + 1;
            }

            StartupDiagnostics.Trace("customemoji." + stage + " id=" + id + " detail=" + detail);
        }

        public static ContentControl CreatePlaceholder(string fallback, double size)
        {
            var text = new TextBlock
            {
                // Keep Telegram's fallback glyph visible until the custom
                // sticker has actually been decoded. This is also the only
                // useful presentation when the sticker file is unavailable.
                Text = fallback ?? string.Empty,
                FontSize = Math.Max(11, size - 3),
                TextAlignment = TextAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                FontFamily = Application.Current.Resources["SelectedEmojiFontFamily"] as FontFamily
            };

            var holder = new ContentControl
            {
                Width = size,
                Height = size,
                Margin = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
                IsTabStop = false,
                Content = text
            };
            holder.Loaded += ReloadAnimatedHolder;
            return holder;
        }

        public static ContentControl CreateInlinePlaceholder(double size, string fallback = null)
        {
            // The source text owns spacing. Extra padding can force the final
            // emoji onto a line of its own even when its image would fit.
            var holder = CreatePlaceholder(fallback, size);
            holder.Width = size;
            holder.MinWidth = holder.Width;
            holder.MaxWidth = holder.Width;
            holder.Padding = new Thickness(0);
            holder.HorizontalContentAlignment = HorizontalAlignment.Center;
            holder.Clip = new RectangleGeometry { Rect = new Rect(0, 0, holder.Width, size) };
            return holder;
        }

        public static Run AddPreviewPlaceholder(RichTextBlock text, Canvas layer, ContentControl holder, double size, Func<double> leadingWidth, Func<bool> isTruncated = null)
        {
            // Only single-line chat previews use this overlay. Message text
            // uses InlineUIContainer so wrapping reserves actual element bounds.
            // Never infer an emoji's leading edge from Mobile's caret position.
            if (leadingWidth == null) throw new ArgumentNullException(nameof(leadingWidth));
            var slotFontSize = size;
            var run = new Run { Text = "\u2003", FontSize = slotFontSize,
                CharacterSpacing = 0,
                FontFamily = new FontFamily("Segoe UI"), Foreground = new SolidColorBrush(Windows.UI.Colors.Transparent) };
            text.MinWidth = Math.Max(text.MinWidth, size);
            text.MinHeight = Math.Max(text.MinHeight, size);
            holder.Opacity = 0;
            layer.Children.Add(holder);
            var reports = 0;
            double lastLeft = double.NaN, lastTop = double.NaN, lastWidth = double.NaN, lastHeight = double.NaN;
            bool lastVisible = false;
            EventHandler<object> update = (sender, args) =>
            {
                try
                {
                    // Chat previews use the untrimmed prefix advance. Mobile's
                    // TextPointer collapses distinct hidden positions onto the
                    // ellipsis caret, placing later emoji over visible text.
                    var rect = new Rect(leadingWidth(), 0, size, text.ActualHeight);
                    if (double.IsNaN(rect.X) || double.IsInfinity(rect.X)) { holder.Opacity = 0; return; }
                    var left = rect.X;
                    var visible = text.Visibility == Visibility.Visible && rect.Height > 0 && rect.Y >= 0 && rect.Y < text.ActualHeight;
                    var reserve = isTruncated?.Invoke() == true ? 16 : 0;
                    visible &= left >= 0 && left + size <= text.ActualWidth - reserve - (reserve > 0 ? 1 : 0);
                    var top = rect.Y + Math.Max(0, (rect.Height - size) / 2);
                    // LayoutUpdated fires for the entire window. Reassigning
                    // Clip on every event schedules another layout indefinitely.
                    if (lastLeft == left && lastTop == top && lastWidth == text.ActualWidth && lastHeight == text.ActualHeight && lastVisible == visible) return;
                    lastLeft = left; lastTop = top; lastWidth = text.ActualWidth; lastHeight = text.ActualHeight; lastVisible = visible;
                    Canvas.SetLeft(holder, left);
                    Canvas.SetTop(holder, top);
                    var bounds = new Rect(0, 0, Math.Max(0, text.ActualWidth), Math.Max(0, text.ActualHeight));
                    if (!(layer.Clip is RectangleGeometry clip) || !clip.Rect.Equals(bounds)) layer.Clip = new RectangleGeometry { Rect = bounds };
                    holder.Opacity = visible ? 1 : 0;
                    if (reports++ < 2) MediaTrace.Write("overlay", "id=" + holder.Tag + ",visible=" + visible + ",text=" + text.ActualWidth + "x" + text.ActualHeight + ",rect=" + rect + ",content=" + holder.Content?.GetType().Name);
                }
                catch { holder.Opacity = 0; }
            };
            text.LayoutUpdated += update;
            holder.Unloaded += (sender, args) => text.LayoutUpdated -= update;
            holder.Loaded += (sender, args) => { text.LayoutUpdated -= update; text.LayoutUpdated += update; update(null, null); };
            return run;
        }

        public static void LoadAsync(
            MessageViewModel message,
            IDictionary<long, List<ContentControl>> targets,
            double size, bool animate = true, bool chatListOnly = false)
        {
            LoadAsync(message?.ProtoService, targets, size, animate, chatListOnly);
        }

        public static async void LoadAsync(
            IProtoService protoService,
            IDictionary<long, List<ContentControl>> targets,
            double size, bool animate = true, bool chatListOnly = false)
        {
            if (protoService == null || targets == null || targets.Count == 0)
            {
                return;
            }

            try
            {
                // Every target is bound to the id represented by its dictionary
                // entry. This is required by ApplyStickerAsync's recycled-cell
                // guard and also covers inline holders (message text, reactions,
                // headers) that are not hosted by UpdateEmojiStatus.
                foreach (var pair in targets)
                {
                    if (pair.Value == null)
                    {
                        continue;
                    }

                    foreach (var holder in pair.Value)
                    {
                        if (holder != null)
                        {
                            holder.Tag = pair.Key;
                        }
                    }
                }

                var ids = targets.Keys.Distinct().Take(200).ToList();
                var requested = new Dictionary<long, TaskCompletionSource<Sticker>>();
                var owned = new Dictionary<long, TaskCompletionSource<Sticker>>();
                var cached = new Dictionary<long, Sticker>();
                var applying = new List<Task>();
                TraceStatus("request", ids.Count, "targets=" + targets.Count + ",size=" + size);

                StickerLookupCache cache;
                lock (_cacheLock)
                {
                    cache = _stickerCaches.GetValue(protoService, _ => new StickerLookupCache());
                    foreach (var id in ids)
                    {
                        if (cache.Stickers.TryGetValue(id, out var sticker))
                        {
                            cached[id] = sticker;
                        }
                        else
                        {
                            if (!cache.Pending.TryGetValue(id, out var completion))
                            {
                                completion = new TaskCompletionSource<Sticker>(TaskCreationOptions.RunContinuationsAsynchronously);
                                cache.Pending[id] = completion;
                                owned[id] = completion;
                            }
                            requested[id] = completion;
                        }
                    }
                }

                // Reserve ids before sending. Overlapping callers join the same
                // completion, while each owner sends one batch to TDLib.
                if (owned.Count != 0)
                    _ = FetchStickersAsync(protoService, cache, owned);

                foreach (var pair in cached)
                    applying.Add(ApplyStickerAsync(protoService, pair.Key, pair.Value, targets, size, animate, chatListOnly));

                foreach (var pair in requested)
                    applying.Add(ApplyResolvedStickerAsync(protoService, pair.Key, pair.Value.Task,
                        targets, size, animate, chatListOnly));

                await Task.WhenAll(applying);
            }
            catch (Exception error)
            {
                TraceFailure("exception", 0, error.GetType().Name + ":" + error.Message);
            }
        }


        private static async Task FetchStickersAsync(IProtoService service, StickerLookupCache cache,
            Dictionary<long, TaskCompletionSource<Sticker>> owned)
        {
            var results = new Dictionary<long, Sticker>();
            try
            {
                var response = await service.SendAsync(new GetCustomEmojiStickers(owned.Keys.ToList())).ConfigureAwait(false);
                if (response is Stickers stickers && stickers.StickersValue != null)
                {
                    foreach (var sticker in stickers.StickersValue)
                    {
                        if (sticker?.FullType is StickerFullTypeCustomEmoji emoji && owned.ContainsKey(emoji.CustomEmojiId))
                            results[emoji.CustomEmojiId] = sticker;
                    }
                }
                else
                {
                    var error = response as Error;
                    TraceFailure("lookup", owned.Count, error == null ? response?.GetType().Name ?? "null" : error.Code + ":" + error.Message);
                }
            }
            catch (Exception error)
            {
                TraceFailure("lookup", owned.Count, error.GetType().Name + ":" + error.Message);
            }
            finally
            {
                lock (_cacheLock)
                {
                    foreach (var pair in owned)
                    {
                        results.TryGetValue(pair.Key, out var sticker);
                        if (sticker != null) cache.Stickers[pair.Key] = sticker;
                        cache.Pending.Remove(pair.Key);
                        // Missing and failed lookups remain retryable.
                        pair.Value.TrySetResult(sticker);
                    }
                }
            }
        }

        private static async Task ApplyResolvedStickerAsync(IProtoService service, long id, Task<Sticker> lookup,
            IDictionary<long, List<ContentControl>> targets, double size, bool animate, bool chatListOnly)
        {
            // Resume on the caller's UI context. ApplyStickerAsync also checks
            // the holder's current id before touching a recycled row.
            var sticker = await lookup;
            if (sticker != null)
                await ApplyStickerAsync(service, id, sticker, targets, size, animate, chatListOnly);
        }

        public static string HideCustomEmojiFallbacks(FormattedText formatted)
        {
            var source = formatted?.Text ?? string.Empty;
            if (formatted?.Entities == null || source.Length == 0)
            {
                return source;
            }

            var characters = source.ToCharArray();
            foreach (var entity in formatted.Entities)
            {
                if (!(entity?.Type is TextEntityTypeCustomEmoji) ||
                    entity.Offset < 0 || entity.Length <= 0 ||
                    entity.Offset > characters.Length || entity.Length > characters.Length - entity.Offset)
                {
                    continue;
                }

                // Preserve UTF-16 offsets, including pairs and multi-codepoint
                // emoji, for plain previews that cannot host sticker controls.
                for (var i = entity.Offset; i < entity.Offset + entity.Length; i++)
                {
                    characters[i] = ' ';
                }
            }

            return new string(characters);
        }

        public static void UpdateNameStatus(IProtoService protoService, object owner, RichTextBlock target, string name, double size, bool includeStatus = true)
        {
            if (target == null)
            {
                return;
            }

            // Invalidate holders before rebinding a virtualized list row. Late
            // downloads must not paint a status belonging to its previous user.
            foreach (var block in target.Blocks)
            {
                if (block is Paragraph oldParagraph)
                {
                    foreach (var inline in oldParagraph.Inlines)
                    {
                        if (inline is InlineUIContainer container && container.Child is ContentControl oldHolder)
                        {
                            oldHolder.Tag = null;
                        }
                    }
                }
            }

            target.Blocks.Clear();
            var paragraph = new Paragraph();
            paragraph.Inlines.Add(new Run { Text = name ?? string.Empty });
            target.Blocks.Add(paragraph);

            if (!includeStatus)
            {
                return;
            }

            var id = GetEmojiStatusCustomEmojiId(owner);
            if (protoService == null || id == 0)
            {
                return;
            }

            var holder = CreatePlaceholder(string.Empty, size);
            holder.Tag = id;
            paragraph.Inlines.Add(new Run { Text = "\u00A0" });
            paragraph.Inlines.Add(new InlineUIContainer { Child = holder });
            LoadAsync(protoService, new Dictionary<long, List<ContentControl>>
            {
                { id, new List<ContentControl> { holder } }
            }, size);
        }

        public static long GetEmojiStatusCustomEmojiId(object owner)
        {
            try
            {
                var status = GetCompatMember(owner, "EmojiStatus", "emoji_status", "emojiStatus");
                if (status == null)
                {
                    return 0;
                }

                var type = GetCompatMember(status, "Type", "EmojiStatusType", "type") ?? status;
                var typeName = type.GetType().Name ?? string.Empty;

                if (typeName.IndexOf("UpgradedGift", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    var model = ToInt64(GetCompatMember(type, "ModelCustomEmojiId", "model_custom_emoji_id", "modelCustomEmojiId"));
                    if (model != 0)
                    {
                        return model;
                    }

                    var symbol = ToInt64(GetCompatMember(type, "SymbolCustomEmojiId", "symbol_custom_emoji_id", "symbolCustomEmojiId"));
                    if (symbol != 0)
                    {
                        return symbol;
                    }
                }

                var direct = ToInt64(GetCompatMember(type, "CustomEmojiId", "custom_emoji_id", "customEmojiId"));
                if (direct != 0)
                {
                    return direct;
                }

                return ToInt64(GetCompatMember(status, "CustomEmojiId", "custom_emoji_id", "customEmojiId"));
            }
            catch
            {
                return 0;
            }
        }

        public static void UpdateEmojiStatus(IProtoService protoService, object owner, ContentControl host, double size, bool chatListOnly = false)
        {
            if (host == null)
            {
                return;
            }

            try
            {
                host.Content = null;
                host.Tag = null;
                host.Visibility = Visibility.Collapsed;

                var id = GetEmojiStatusCustomEmojiId(owner);
                if (protoService == null || id == 0)
                {
                    return;
                }

                host.Width = size;
                host.Height = size;
                host.IsHitTestVisible = false;
                host.IsTabStop = false;
                host.Tag = id;
                host.Visibility = Visibility.Visible;

                // Reserve the status slot without showing a substitute glyph.
                // The downloaded custom emoji/gift replaces this empty holder.
                host.Content = CreatePlaceholder(string.Empty, size);

                var targets = new Dictionary<long, List<ContentControl>>
                {
                    { id, new List<ContentControl> { host } }
                };

                LoadAsync(protoService, targets, size, true, chatListOnly);
            }
            catch
            {
                // Emoji status must never be able to take down a recycled chat row.
                host.Content = null;
                host.Tag = null;
                host.Visibility = Visibility.Collapsed;
            }
        }

        private static object GetCompatMember(object value, params string[] names)
        {
            if (value == null || names == null)
            {
                return null;
            }

            var info = value.GetType().GetTypeInfo();
            while (info != null)
            {
                foreach (var name in names)
                {
                    var property = info.GetDeclaredProperty(name);
                    if (property != null)
                    {
                        try
                        {
                            return property.GetValue(value);
                        }
                        catch
                        {
                        }
                    }

                }

                var baseType = info.BaseType;
                info = baseType != null ? baseType.GetTypeInfo() : null;
            }

            return null;
        }

        private static long ToInt64(object value)
        {
            try
            {
                return value == null ? 0 : Convert.ToInt64(value);
            }
            catch
            {
                return 0;
            }
        }

        private static async System.Threading.Tasks.Task ApplyStickerAsync(
            IProtoService protoService,
            long customEmojiId,
            Sticker sticker,
            IDictionary<long, List<ContentControl>> targets,
            double size, bool animate = true, bool chatListOnly = false)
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

            if (!animate && sticker.Thumbnail?.File != null)
            {
                // For a small static inline, Telegram's real sticker thumbnail
                // avoids depending on VP9/TGS decoding on an old ARM phone.
                // Never substitute a different emoji with the same fallback.
                var thumbnailFile = sticker.Thumbnail.File;
                if (!thumbnailFile.Local.IsDownloadingCompleted && (thumbnailFile.Local.CanBeDownloaded || thumbnailFile.Local.IsDownloadingActive))
                {
                    var downloaded = await DownloadEmojiFileAsync(protoService, thumbnailFile);
                    if (downloaded != null) sticker.Thumbnail.File = thumbnailFile = downloaded;
                }
                if (thumbnailFile.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(thumbnailFile.Local.Path))
                {
                    var applied = false;
                    foreach (var holder in holders.ToArray())
                    {
                        if (holder == null) continue;
                        await holder.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
                        {
                            if (!(holder.Tag is long id) || id != customEmojiId) return;
                            var view = CreateThumbnailView(sticker.Thumbnail, thumbnailFile, size);
                            if (view == null) return;
                            _animatedBindings.Remove(holder);
                            holder.Content = view;
                            applied = true;
                            TraceStatus("thumbnail", customEmojiId, "file=" + thumbnailFile.Id + ",size=" + size);
                        });
                    }
                    if (applied) return;
                }
            }

            if (!file.Local.IsDownloadingCompleted && (file.Local.CanBeDownloaded || file.Local.IsDownloadingActive))
            {
                // Keep emoji responsive while leaving the highest priority for
                // small avatars and media explicitly opened by the user.
                var downloaded = await DownloadEmojiFileAsync(protoService, file);

                if (downloaded != null)
                {
                    file = downloaded;
                    sticker.StickerValue = downloaded;
                }
            }

            if (!file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path))
            {
                TraceFailure("download", customEmojiId, "incomplete");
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
                    // Chat/User cells are recycled aggressively. Ignore an async
                    // result when the holder has already been rebound to another
                    // emoji status (or to a row without a status).
                    long boundId;
                    try
                    {
                        boundId = holder.Tag == null ? 0 : Convert.ToInt64(holder.Tag);
                    }
                    catch
                    {
                        boundId = 0;
                    }

                    if (boundId != customEmojiId)
                    {
                        TraceStatus("recycled", customEmojiId, "bound=" + boundId);
                        return;
                    }

                    var view = animate ? CreateStickerView(sticker, finalFile, size, chatListOnly) : CreatePosterView(sticker, finalFile, size);
                    if (view != null)
                    {
                        _animatedBindings.Remove(holder);
                        if (animate && (sticker.IsAnimatedCompat() || sticker.IsVideoStickerCompat()))
                            _animatedBindings.Add(holder, new AnimatedBinding { Sticker = sticker, File = finalFile, Size = size, Id = customEmojiId });
                        holder.Content = view;
                        TraceStatus("applied", customEmojiId, "file=" + finalFile.Id + ",size=" + size + ",animated=" + animate);
                    }
                    else
                    {
                        TraceFailure("render", customEmojiId, "unsupported file/view");
                    }
                });
            }
        }

        private static UIElement CreateStickerView(Sticker sticker, File file, double size, bool chatListOnly = false)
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
                        AutoPlay = false,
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
                        AutoPlay = false,
                        IsLoopingEnabled = true,
                        Source = UriEx.GetLocal(file.Local.Path)
                    };
                }
                else
                {
                    var bitmap = PlaceholderHelper.GetWebPFrame(file.Local.Path, Math.Max(1, (int)Math.Ceiling(size)));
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

                if (element is LottieView lottie) InlineEmojiPlayback.Attach(lottie, () => lottie.Play(), () => lottie.Pause(), chatListOnly);
                else if (element is AnimationView animation) InlineEmojiPlayback.Attach(animation, () => animation.Play(), () => animation.Pause(), chatListOnly);
                element.HorizontalAlignment = HorizontalAlignment.Center;
                element.VerticalAlignment = VerticalAlignment.Center;
                wrapper.Children.Add(element);
                return wrapper;
            }
            catch (Exception error)
            {
                TraceFailure("decode", file?.Id ?? 0, error.GetType().Name + ":" + error.Message);
                return null;
            }
        }

        private static UIElement CreatePosterView(Sticker sticker, File file, double size)
        {
            // A plain Image participates in old RichTextBlock inline layout.
            // No CanvasControl, per-emoji timer or decoder survives in a chat row.
            var key = file.Local.Path + ":" + size;
            ImageSource poster;
            lock (_cacheLock) _posterCache.TryGetValue(key, out poster);
            try
            {
                if (poster == null && sticker.IsAnimatedCompat())
                {
                    // Use the CanvasBitmap overload used by the working sticker
                    // player, then explicitly publish the pixels to XAML. Do not
                    // cache a transparent lead-in as the permanent preview.
                    var animation = RLottie.LottieAnimation.LoadFromFile(file.Local.Path, false, null);
                    if (animation != null)
                    {
                        try
                        {
                            var pixels = Math.Max(24, (int)Math.Ceiling(size * 2));
                            using (var frame = CanvasBitmap.CreateFromBytes(CanvasDevice.GetSharedDevice(), new byte[pixels * pixels * 4], pixels, pixels, DirectXPixelFormat.B8G8R8A8UIntNormalized))
                            {
                                var last = Math.Max(0, animation.TotalFrame - 1);
                                foreach (var index in new[] { last / 4, last / 2, 0, last * 3 / 4, last }.Distinct())
                                {
                                    animation.RenderSync(frame, index);
                                    var bytes = frame.GetPixelBytes();
                                    if (!HasVisiblePixels(bytes)) continue;
                                    var image = new WriteableBitmap(pixels, pixels);
                                    using (var stream = image.PixelBuffer.AsStream()) stream.Write(bytes, 0, bytes.Length);
                                    image.Invalidate(); poster = image; break;
                                }
                            }
                        }
                        finally { animation.Dispose(); }
                    }
                }
                else if (poster == null && sticker.IsVideoStickerCompat())
                {
                    var animation = Unigram.Native.VideoAnimation.LoadFromFile(file.Local.Path, false, true);
                    if (animation != null)
                    {
                        try
                        {
                            var width = animation.PixelWidth; var height = animation.PixelHeight;
                            if (width > 0 && height > 0 && width <= 2048 && height <= 2048)
                            {
                                var device = CanvasDevice.GetSharedDevice();
                                using (var frame = CanvasBitmap.CreateFromBytes(device, new byte[width * height * 4], width, height, DirectXPixelFormat.R8G8B8A8UIntNormalized))
                                {
                                    if (animation.RenderSync(frame, true) > 0)
                                    {
                                        using (var target = new CanvasRenderTarget(device, (float)(size * 2), (float)(size * 2), 96))
                                        {
                                            using (var draw = target.CreateDrawingSession()) { draw.Clear(Windows.UI.Colors.Transparent); draw.DrawImage(frame, new Rect(0, 0, size * 2, size * 2), new Rect(0, 0, width, height)); }
                                            var image = new WriteableBitmap((int)(size * 2), (int)(size * 2));
                                            using (var stream = image.PixelBuffer.AsStream()) { var bytes = target.GetPixelBytes(); stream.Write(bytes, 0, bytes.Length); }
                                            image.Invalidate(); poster = image;
                                        }
                                    }
                                }
                            }
                        }
                        finally { animation.Dispose(); }
                    }
                }
                else if (poster == null) poster = PlaceholderHelper.GetWebPFrame(file.Local.Path, Math.Max(1, (int)Math.Ceiling(size)));
                if (poster == null) return null;
                lock (_cacheLock)
                {
                    if (_posterCache.Count >= 256) _posterCache.Remove(_posterCache.Keys.First());
                    _posterCache[key] = poster;
                }
                return new Image { Width = size, Height = size, Source = poster, Stretch = Stretch.Uniform };
            }
            catch (Exception error) { TraceFailure("poster", file.Id, error.Message); return null; }
        }

        private static UIElement CreateThumbnailView(Thumbnail thumbnail, File file, double size)
        {
            try
            {
                var key = "thumb:" + file.Local.Path + ":" + size;
                ImageSource source;
                lock (_cacheLock) _posterCache.TryGetValue(key, out source);
                if (source == null)
                {
                    if (thumbnail.Format is ThumbnailFormatWebp)
                        source = PlaceholderHelper.GetWebPFrame(file.Local.Path, Math.Max(1, (int)Math.Ceiling(size)));
                    else if (thumbnail.Format is ThumbnailFormatJpeg || thumbnail.Format is ThumbnailFormatPng)
                        source = new BitmapImage { DecodePixelWidth = Math.Max(1, (int)Math.Ceiling(size)), DecodePixelHeight = Math.Max(1, (int)Math.Ceiling(size)), DecodePixelType = DecodePixelType.Logical, UriSource = UriEx.GetLocal(file.Local.Path) };
                    if (source == null) return null;
                    lock (_cacheLock)
                    {
                        if (_posterCache.Count >= 256) _posterCache.Remove(_posterCache.Keys.First());
                        _posterCache[key] = source;
                    }
                }
                return new Image { Width = size, Height = size, Source = source, Stretch = Stretch.Uniform };
            }
            catch (Exception error) { TraceFailure("thumbnail", file.Id, error.Message); return null; }
        }

        internal static bool HasVisiblePixels(byte[] pixels)
        {
            if (pixels == null) return false;
            for (var index = 3; index < pixels.Length; index += 4)
                if (pixels[index] != 0) return true;
            return false;
        }
    }
}
