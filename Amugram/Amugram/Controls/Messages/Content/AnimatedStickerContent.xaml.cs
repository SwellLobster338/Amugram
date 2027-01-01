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
        private int _boundFileId;
        private Uri _decoderSource;
        private bool _decoderReleased = true;
        public MessageViewModel Message => _message;

        public AnimatedStickerContent(MessageViewModel message)
        {
            InitializeComponent();
            InlineEmojiPlayback.Attach(Player, PlayDecoder, Player.Pause, stickerPlayback: true,
                canPlay: CanAutoPlay, releaseDecoder: ReleaseAnimationDecoder);
            UpdateMessage(message);
        }

        public void UpdateMessage(MessageViewModel message)
        {
            _message = message;

            var sticker = GetContent(message);
            var nextFileId = sticker?.StickerValue?.Id ?? 0;
            if (_boundFileId != nextFileId)
            {
                _boundFileId = nextFileId;
                var playRequested = Player.IsPlaybackRequested;
                Player.Pause();
                if (Player.Source != null) Player.Source = null;
                _decoderSource = null;
                _decoderReleased = true;
                Player.Thumbnail = null;
                if (playRequested && sticker != null && CanAutoPlay()) Player.Play();
            }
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
            if (sticker?.StickerValue == null || file == null || sticker.StickerValue.Id != _boundFileId)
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
                var source = UriEx.GetLocal(file.Local.Path);
                _decoderSource = source;
                if (_decoderReleased && Player.IsPlaybackRequested && CanAutoPlay())
                    PlayDecoder();
                else if (!_decoderReleased && !Equals(Player.Source, source))
                    Player.Source = source;
                if (CanAutoPlay()) InlineEmojiPlayback.Refresh();
                else Player.Pause();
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

        private bool CanAutoPlay()
        {
            var message = _message;
            return message != null && SettingsService.Current.Stickers.PlayStickers &&
                (message.Content is MessageAnimatedEmoji
                    ? DesktopPowerSavingPolicy.AutoPlayEmojiInChats
                    : DesktopPowerSavingPolicy.AutoPlayStickersInChats);
        }

        private void PlayDecoder()
        {
            if (_decoderReleased && _decoderSource != null)
            {
                _decoderReleased = false;
                Player.Source = _decoderSource;
            }
            Player.Play();
        }

        private bool ReleaseAnimationDecoder()
        {
            if (_decoderReleased) return true;
            if (Player.Source != null) _decoderSource = Player.Source;
            // A row still downloading has no decoder to release.
            _decoderReleased = true;
            if (Player.Source != null) Player.Source = null;
            return true;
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
                PlayDecoder();
            }
            else
            {
                _message.Delegate.OpenSticker(sticker);
            }
        }
    }
}
