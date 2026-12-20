using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls.Messages.Content;
using Amugram.Services;
using Amugram.ViewModels.Delegates;
using Amugram.ViewModels.Gallery;
using Windows.Foundation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Input;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Gallery
{
    public sealed partial class GalleryContentView : Grid
    {
        private IGalleryDelegate _delegate;
        private GalleryContent _item;
        private bool _spoilerRevealed;
        private int _thumbnailFileId;
        private string _thumbnailPath;
        private ImageSource _thumbnailSource;

        public GalleryContent Item => _item;
        public Grid Presenter => Panel;

        public GalleryContentView()
        {
            InitializeComponent();
        }

        public void UpdateItem(IGalleryDelegate delegato, GalleryContent item)
        {
            _delegate = delegato;
            _item = item;

            Tag = item;

            Panel.Background = null;
            Texture.Source = null;
            _spoilerRevealed = false;

            ScrollingHost.ChangeView(0, 0, 1, true);

            if (item == null)
            {
                _thumbnailSource = null;
                _thumbnailFileId = 0;
                _thumbnailPath = null;
                SpoilerOverlay.Visibility = Visibility.Collapsed;
                return;
            }

            UpdateSpoiler(item);

            var data = item.GetFile();
            var thumb = item.GetThumbnail();

            if (thumb == null || _thumbnailFileId != thumb.Id
                || !string.Equals(_thumbnailPath, thumb.Local.Path, StringComparison.Ordinal))
            {
                _thumbnailSource = null;
                _thumbnailFileId = 0;
                _thumbnailPath = null;
            }

            Panel.Constraint = item.Constraint;
            Panel.InvalidateMeasure();

            if (thumb != null && (item.IsVideo || (item.IsPhoto && !data.Local.IsDownloadingCompleted)))
            {
                UpdateThumbnail(item, thumb);
            }

            UpdateFile(item, data);
        }

        public void UpdateFile(GalleryContent item, File file)
        {
            if (item == null || !ReferenceEquals(item, _item) || file == null)
            {
                return;
            }

            var data = item.GetFile();
            var thumb = item.GetThumbnail();

            if (thumb != null && thumb.Id != data.Id && thumb.Id == file.Id)
            {
                UpdateThumbnail(item, file);
                return;
            }
            else if (data == null || data.Id != file.Id)
            {
                return;
            }

            UpdateAccessibleActionName(item, file);

            var size = Math.Max(file.Size, file.ExpectedSize);
            if (file.Local.IsDownloadingActive)
            {
                Button.SetGlyph(file.Id, MessageContentState.Downloading);
                Button.Progress = SafeProgress(file.Local.DownloadedSize, size);
                Button.Opacity = 1;
            }
            else if (file.Remote.IsUploadingActive)
            {
                Button.SetGlyph(file.Id, MessageContentState.Uploading);
                Button.Progress = SafeProgress(file.Remote.UploadedSize, size);
                Button.Opacity = 1;
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
            {
                Button.SetGlyph(file.Id, MessageContentState.Download);
                Button.Progress = 0;
                Button.Opacity = 1;

                if (item.IsPhoto)
                {
                    item.ProtoService.DownloadFile(file.Id, 1);
                }
            }
            else
            {
                if (item.IsVideo)
                {
                    Button.SetGlyph(file.Id, MessageContentState.Play);
                    Button.Progress = 1;
                    Button.Opacity = 1;
                }
                else if (item.IsPhoto)
                {
                    Button.SetGlyph(file.Id, MessageContentState.Photo);
                    Button.Opacity = 0;
                    Texture.Source = new BitmapImage(new Uri("file:///" + file.Local.Path));
                }
            }
        }

        private void UpdateAccessibleActionName(GalleryContent item, File file)
        {
            string name;
            if (file.Local.IsDownloadingActive)
            {
                name = Strings.Resources.AccActionCancelDownload;
            }
            else if (file.Remote.IsUploadingActive)
            {
                name = Strings.Resources.SendingFile;
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
            {
                name = Strings.Resources.TapToDownload;
            }
            else if (item.IsVideo)
            {
                name = Strings.Resources.AccActionPlay;
            }
            else
            {
                name = Strings.Resources.OpenFile;
            }

            AutomationProperties.SetName(Button, name);
        }

        private void UpdateThumbnail(GalleryContent item, File file)
        {
            if (file.Local.IsDownloadingCompleted)
            {
                if (_thumbnailSource == null || _thumbnailFileId != file.Id
                    || !string.Equals(_thumbnailPath, file.Local.Path, StringComparison.Ordinal))
                {
                    // Gallery file updates can repeat after completion; avoid decoding the same
                    // thumbnail synchronously on the UI thread for every callback.
                    _thumbnailSource = PlaceholderHelper.GetBlurred(file.Local.Path);
                    _thumbnailFileId = file.Id;
                    _thumbnailPath = file.Local.Path;
                }

                Panel.Background = new ImageBrush { ImageSource = _thumbnailSource, Stretch = Stretch.UniformToFill };
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                item.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        private static double SafeProgress(long transferred, long total)
        {
            if (total <= 0)
            {
                return 0;
            }

            return Math.Max(0d, Math.Min(1d, (double)transferred / total));
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            var item = _item;
            if (item == null)
            {
                return;
            }

            var file = item.GetFile();
            if (file == null)
            {
                return;
            }

            if (file.Local.IsDownloadingActive)
            {
                item.ProtoService.Send(new CancelDownloadFile(file.Id, false));
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive && !file.Local.IsDownloadingCompleted)
            {
                if (SettingsService.Current.IsStreamingEnabled && item.IsVideo && item.IsStreamable)
                {
                    _delegate?.OpenFile(item, file);
                }
                else
                {
                    item.ProtoService.DownloadFile(file.Id, 32);
                }
            }
            else
            {
                if (item.IsVideo)
                {
                    _delegate?.OpenFile(item, file);
                }

                _delegate?.OpenItem(item);
            }
        }

        private void UpdateSpoiler(GalleryContent item)
        {
            var hasSpoiler = item is GalleryMessage message && message.HasSpoiler;
            SpoilerOverlay.Visibility = hasSpoiler && !_spoilerRevealed
                ? Visibility.Visible
                : Visibility.Collapsed;

        }

        private void SpoilerOverlay_Tapped(object sender, TappedRoutedEventArgs e)
        {
            _spoilerRevealed = true;
            SpoilerOverlay.Visibility = Visibility.Collapsed;
            e.Handled = true;
        }

        public void Reset()
        {
            _spoilerRevealed = false;
            ScrollingHost.ChangeView(0, 0, 1, true);

            if (_item != null)
            {
                UpdateSpoiler(_item);
            }
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            Panel.MaxWidth = availableSize.Width;
            Panel.MaxHeight = availableSize.Height;

            return base.MeasureOverride(availableSize);
        }

        private void ScrollingHost_ViewChanged(object sender, ScrollViewerViewChangedEventArgs e)
        {
            Panel.ManipulationMode = ScrollingHost.ZoomFactor == 1 ? ManipulationModes.TranslateY | ManipulationModes.TranslateRailsY | ManipulationModes.System : ManipulationModes.System;
        }
    }
}
