using System;
using System.Collections.Generic;
using System.Linq;
using Amugram.Common;
using Amugram.Services;
using Telegram.Td.Api;
using Windows.UI.Core;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Settings
{
    // Container recycling can happen while a thumbnail is downloading.
    internal sealed class StickerSetThumbnailUpdates
    {
        private readonly Dictionary<int, List<Tuple<WeakReference<Image>, bool>>> _pending = new Dictionary<int, List<Tuple<WeakReference<Image>, bool>>>();

        public void Bind(Image image, StickerSetInfo set, IProtoService proto)
        {
            Unbind(image);
            var cover = set?.Thumbnail ?? set?.Covers?.FirstOrDefault()?.Thumbnail;
            var file = cover?.File;
            if (file?.Local == null) return;

            image.Tag = file.Id;
            if (file.Local.IsDownloadingCompleted)
            {
                SetFrame(image, file.Local.Path, cover.Format is ThumbnailFormatTgs);
                return;
            }

            if (!file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive) return;

            if (!_pending.TryGetValue(file.Id, out var images))
            {
                images = new List<Tuple<WeakReference<Image>, bool>>();
                _pending.Add(file.Id, images);
            }
            images.Add(Tuple.Create(new WeakReference<Image>(image), cover.Format is ThumbnailFormatTgs));
            if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
                proto.DownloadFile(file.Id, 1);
        }

        public void Unbind(Image image)
        {
            if (image == null) return;
            if (image.Tag is int id && _pending.TryGetValue(id, out var images))
            {
                images.RemoveAll(entry => !entry.Item1.TryGetTarget(out var target) || ReferenceEquals(target, image));
                if (images.Count == 0) _pending.Remove(id);
            }
            image.Tag = null;
            image.Source = null;
        }

        public async void Update(Telegram.Td.Api.File file, CoreDispatcher dispatcher)
        {
            if (file?.Local == null || !file.Local.IsDownloadingCompleted) return;
            await dispatcher.RunAsync(CoreDispatcherPriority.Normal, () =>
            {
                if (!_pending.TryGetValue(file.Id, out var images)) return;
                _pending.Remove(file.Id);
                foreach (var reference in images)
                {
                    if (reference.Item1.TryGetTarget(out var image) && image.Tag is int id && id == file.Id)
                        SetFrame(image, file.Local.Path, reference.Item2);
                }
            });
        }

        private static void SetFrame(Image image, string path, bool animated)
        {
            image.Source = animated ? PlaceholderHelper.GetLottieFrame(path, 0, 48, 48) : PlaceholderHelper.GetWebPFrame(path);
        }

        public void Clear() => _pending.Clear();
    }
}
