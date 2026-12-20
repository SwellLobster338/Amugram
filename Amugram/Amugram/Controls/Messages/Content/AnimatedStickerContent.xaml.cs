using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class AnimatedStickerContent : HyperlinkButton, IContentWithFile
    {
        private MessageViewModel _message;
        public MessageViewModel Message => _message;

        public AnimatedStickerContent(MessageViewModel message)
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

            if (message.Content is MessageAnimatedEmoji animatedEmoji)
            {
                Width = Player.Width = 200 * message.ProtoService.Config.GetNamedNumber("emojies_animated_zoom", 0.625f);
                Height = Player.Height = 200 * message.ProtoService.Config.GetNamedNumber("emojies_animated_zoom", 0.625f);
                //Player.ColorReplacements = animatedEmoji.AnimatedEmoji.ColorReplacements.ToDictionary(x => x.OldColor, x => x.NewColor);

                //TODO: Implement animated stickers
                //var sound = animatedEmoji.AnimatedEmoji.Sound;
                //if (sound != null && sound.Local.CanBeDownloaded && !sound.Local.IsDownloadingActive)
                //{
                //    message.ProtoService.DownloadFile(sound.Id, 1);
                //}
            }
            else
            {
                Width = Player.Width = 200;
                Height = Player.Height = 200;
                Player.ColorReplacements = null;
            }
            
            //TODO: Implement animated stickers... & outlines!
            //if (!sticker.StickerValue.Local.IsDownloadingCompleted)
            //{
            //    UpdateThumbnail(message, sticker.Outline);
            //}
            // Always keep a real thumbnail behind the canvas. On Windows 10 Mobile
            // the native TGS renderer can fail independently of TDLib downloading;
            // the message must never turn into a transparent hole.
            if (sticker.Thumbnail != null)
            {
                UpdateThumbnail(message, sticker.Thumbnail.File);
            }

            UpdateFile(message, sticker.StickerValue);
        }

        public void UpdateMessageContentOpened(MessageViewModel message) { }

        public void UpdateFile(MessageViewModel message, File file)
        {
            var sticker = GetContent(message);
            if (sticker == null)
            {
                return;
            }

            if (sticker.Thumbnail != null && sticker.Thumbnail.File.Id == file.Id)
            {
                UpdateThumbnail(message, file);
                return;
            }
            else if (sticker.StickerValue.Id != file.Id)
            {
                return;
            }

            if (file.Local.IsDownloadingCompleted)
            {
                MediaTrace.Write("sticker.bind", "type=TGS,file=" + file.Id + ",player=" + Player.GetHashCode() + ",play=" + SettingsService.Current.Stickers.PlayStickers + ",loop=" + SettingsService.Current.Stickers.IsLoopingEnabled);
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

        private void UpdateThumbnail(MessageViewModel message, File file)
        {
            if (file.Local.IsDownloadingCompleted)
            {
                Player.Thumbnail = PlaceholderHelper.GetWebPFrame(file.Local.Path);
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            // We can't recycle it as we must destroy CanvasAnimatedControl on Unload.
            if (Player.IsUnloaded)
            {
                return false;
            }

            if (content is MessageSticker sticker)
            {
                return sticker.Sticker.IsAnimatedCompat();
            }
            else if (content is MessageText text && text.LinkPreview != null && !primary)
            {
                return text.LinkPreview.GetSticker() != null && text.LinkPreview.GetSticker().IsAnimatedCompat();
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
            if (sticker == null)
            {
                return;
            }

            if (_message.Content is MessageText)
            {
                Player.Play();
            }
            else
            {
                _message.Delegate.OpenSticker(sticker);
            }
        }
    }
}
