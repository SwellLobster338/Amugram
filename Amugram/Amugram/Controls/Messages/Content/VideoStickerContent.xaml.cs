using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class VideoStickerContent : HyperlinkButton, IContentWithFile
    {
        private MessageViewModel _message;
        public MessageViewModel Message => _message;

        public VideoStickerContent(MessageViewModel message)
        {
            InitializeComponent();
            UpdateMessage(message);
        }

        public void UpdateMessage(MessageViewModel message)
        {
            _message = message;

            var sticker = GetContent(message);
            if (sticker == null)
            {
                return;
            }

            Width = Player.Width = 200;
            Height = Player.Height = 200;

            // Keep the thumbnail visible until the first decoded WebM frame is
            // actually rendered. This also gives W10M a safe fallback if VP9 fails.
            if (sticker.Thumbnail != null)
            {
                UpdateThumbnail(message, sticker.Thumbnail);
            }

            UpdateFile(message, sticker.StickerValue);
        }

        public void UpdateMessageContentOpened(MessageViewModel message) { }

        public void UpdateFile(MessageViewModel message, File file)
        {
            var sticker = GetContent(message);
            if (sticker == null || file == null)
            {
                return;
            }

            if (sticker.Thumbnail != null && sticker.Thumbnail.File.Id == file.Id)
            {
                UpdateThumbnail(message, sticker.Thumbnail);
                return;
            }
            else if (sticker.StickerValue.Id != file.Id)
            {
                return;
            }

            if (file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path))
            {
                MediaTrace.Write("sticker.bind", "type=WEBM,file=" + file.Id + ",player=" + Player.GetHashCode() + ",play=" + SettingsService.Current.Stickers.PlayStickers + ",loop=" + SettingsService.Current.Stickers.IsLoopingEnabled);
                Player.IsLoopingEnabled = message.Content is MessageSticker && SettingsService.Current.Stickers.IsLoopingEnabled;
                Player.Source = UriEx.GetLocal(file.Local.Path);
                if (SettingsService.Current.Stickers.PlayStickers && (message.Content is MessageAnimatedEmoji ? DesktopPowerSavingPolicy.AutoPlayEmojiInChats : DesktopPowerSavingPolicy.AutoPlayStickersInChats))
                {
                    Player.Play();
                }
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        private void UpdateThumbnail(MessageViewModel message, Thumbnail thumbnail)
        {
            var file = thumbnail?.File;
            if (file == null)
            {
                return;
            }

            if (file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path))
            {
                if (thumbnail.Format is ThumbnailFormatWebp)
                {
                    Player.Thumbnail = PlaceholderHelper.GetWebPFrame(file.Local.Path);
                }
                else if (thumbnail.Format is ThumbnailFormatJpeg)
                {
                    Player.Thumbnail = new BitmapImage(UriEx.GetLocal(file.Local.Path));
                }
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            if (content is MessageSticker sticker)
            {
                return sticker.Sticker.IsVideoStickerCompat();
            }
            else if (content is MessageText text && text.LinkPreview != null && !primary)
            {
                return text.LinkPreview.GetSticker() != null && text.LinkPreview.GetSticker().IsVideoStickerCompat();
            }

            return false;
        }

        private Sticker GetContent(MessageViewModel message)
        {
            var content = message.GeneratedContent ?? message.Content;
            if (content is MessageSticker sticker)
            {
                return sticker.Sticker;
            }
            else if (content is MessageText text && text.LinkPreview != null)
            {
                return text.LinkPreview.GetSticker();
            }

            return null;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            var sticker = GetContent(_message);
            if (sticker != null)
            {
                _message.Delegate.OpenSticker(sticker);
            }
        }
    }
}
