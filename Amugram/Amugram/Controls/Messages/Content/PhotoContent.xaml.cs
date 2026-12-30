using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class PhotoContent : AspectView, IContentWithFile
    {
        private const double UnconstrainedDecodeLimit = 640;

        private MessageViewModel _message;
        private long _textureGeneration;
        private long _textureFileId;
        private string _textureFilePath;
        public MessageViewModel Message => _message;

        public PhotoContent(MessageViewModel message)
        {
            InitializeComponent();
            UpdateMessage(message);
        }

        public PhotoContent()
        {
            InitializeComponent();
        }

        public void UpdateMessage(MessageViewModel message)
        {
            var previous = _message;
            _message = message;

            var photo = GetContent(message?.Content);
            if (photo == null)
            {
                Constraint = message;
                Background = null;
                ResetTexture();
                return;
            }

            Constraint = message;
            Background = null;

            var small = photo.GetSmall();
            var big = photo.GetBig();

            var keepCurrentTexture = previous != null && message != null &&
                previous.ChatId == message.ChatId && previous.Id == message.Id &&
                big?.Photo != null && _textureFileId == big.Photo.Id &&
                string.Equals(_textureFilePath, big.Photo.Local?.Path, StringComparison.Ordinal) &&
                HasTextureImage();
            if (!keepCurrentTexture)
            {
                ResetTexture();
            }

            //UpdateMessageContentOpened(message);

            if (small != null /*&& !big.Photo.Local.IsDownloadingCompleted*/ /*&& small.Photo.Id != big.Photo.Id*/)
            {
                UpdateThumbnail(message, small.Photo);
            }

            if (big != null)
            {
                UpdateFile(message, big.Photo);
            }
        }

        public void Mockup(MessagePhoto photo)
        {
            var big = photo?.Photo?.GetBig();
            if (big?.Photo == null)
            {
                ResetTexture();
                return;
            }

            Constraint = photo;
            Background = null;
            SetPhotoSource(big.Photo, ToDecodeDimension(big.Width), ToDecodeDimension(big.Height), false);

            Overlay.Opacity = 0;
            Button.Opacity = 0;
        }

        public void UpdateMessageContentOpened(MessageViewModel message)
        {
            if (message.Ttl > 0)
            {
                Timer.Maximum = message.Ttl;
                Timer.Value = DateTime.Now.AddSeconds(message.TtlExpiresIn);
            }
        }

        public void UpdateFile(MessageViewModel message, File file)
        {
            if (!IsCurrentMessage(message))
            {
                return;
            }

            var photo = GetContent(message?.Content);
            if (photo == null)
            {
                return;
            }

            var small = photo.GetSmall();
            var big = photo.GetBig();

            if (small != null && big != null && small.Photo.Id != big.Photo.Id && small.Photo.Id == file.Id)
            {
                UpdateThumbnail(message, file);
                return;
            }
            else if (big == null || big.Photo.Id != file.Id)
            {
                return;
            }

            var size = Math.Max(file.Size, file.ExpectedSize);
            if (file.Local.IsDownloadingActive)
            {
                //Button.Glyph = Icons.Cancel;
                Button.SetGlyph(file.Id, MessageContentState.Downloading);
                Button.Progress = (double)file.Local.DownloadedSize / size;

                Button.Opacity = 1;
                Overlay.Opacity = 0;
            }
            else if (file.Remote.IsUploadingActive || message.SendingState is MessageSendingStateFailed)
            {
                //Button.Glyph = Icons.Cancel;
                Button.SetGlyph(file.Id, MessageContentState.Uploading);
                Button.Progress = (double)file.Remote.UploadedSize / size;

                Button.Opacity = 1;
                Overlay.Opacity = 0;
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
            {
                //Button.Glyph = Icons.Download;
                Button.SetGlyph(file.Id, MessageContentState.Download);
                Button.Progress = 0;

                Button.Opacity = 1;
                Overlay.Opacity = 0;

                if (message.Delegate.CanBeDownloaded(message))
                {
                    _message.ProtoService.DownloadFile(file.Id, 32);
                }
            }
            else
            {
                if (message.IsSecret())
                {
                    //Button.Glyph = Icons.Ttl;
                    Button.SetGlyph(file.Id, MessageContentState.Ttl);
                    Button.Progress = 1;

                    Button.Opacity = 1;
                    Overlay.Opacity = 1;

                    Subtitle.Text = Locale.FormatTtl(message.Ttl, true);
                }
                else
                {
                    //Button.Glyph = message.SendingState is MessageSendingStatePending ? Icons.Confirm : Icons.Play;
                    Button.SetGlyph(file.Id, message.SendingState is MessageSendingStatePending && message.MediaAlbumId != 0 ? MessageContentState.Confirm : MessageContentState.Play);
                    Button.Progress = 1;

                    if (message.Content is MessageText text && text.LinkPreview?.GetEmbedUrlCompat()?.Length > 0 || (message.SendingState is MessageSendingStatePending && message.MediaAlbumId != 0))
                    {
                        Button.Opacity = 1;
                    }
                    else
                    {
                        Button.Opacity = 0;
                    }

                    Overlay.Opacity = 0;

                    SetPhotoSource(file, ToDecodeDimension(big.Width), ToDecodeDimension(big.Height), true);
                }
            }
        }

        private bool IsCurrentMessage(MessageViewModel message)
        {
            return message != null && _message != null &&
                message.ChatId == _message.ChatId && message.Id == _message.Id;
        }

        private void ResetTexture()
        {
            _textureGeneration++;
            _textureFileId = 0;
            _textureFilePath = null;
            Texture.Background = null;
        }

        private void SetPhotoSource(File file, uint sourceWidth, uint sourceHeight, bool fileUri)
        {
            var path = file?.Local?.Path;
            if (string.IsNullOrWhiteSpace(path))
            {
                ResetTexture();
                return;
            }

            if (_textureFileId == file.Id &&
                string.Equals(_textureFilePath, path, StringComparison.Ordinal) &&
                HasTextureImage())
            {
                return;
            }

            try
            {
                int decodeWidth;
                int decodeHeight;
                GetDecodePixelSize(sourceWidth, sourceHeight, MaxWidth, MaxHeight, out decodeWidth, out decodeHeight);

                var uri = fileUri ? new Uri("file:///" + path) : new Uri(path);
                var bitmap = new BitmapImage
                {
                    UriSource = uri,
                    DecodePixelWidth = decodeWidth,
                    DecodePixelHeight = decodeHeight,
                    DecodePixelType = DecodePixelType.Logical
                };

                var generation = ++_textureGeneration;
                bitmap.ImageFailed += (sender, args) =>
                {
                    if (generation == _textureGeneration && IsTextureImage(bitmap))
                    {
                        ResetTexture();
                    }
                };

                _textureFileId = file.Id;
                _textureFilePath = path;
                Texture.Background = new ImageBrush
                {
                    ImageSource = bitmap,
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center
                };
            }
            catch
            {
                ResetTexture();
            }
        }

        private bool HasTextureImage()
        {
            return Texture.Background is ImageBrush brush && brush.ImageSource != null;
        }

        private bool IsTextureImage(BitmapImage bitmap)
        {
            return Texture.Background is ImageBrush brush && ReferenceEquals(brush.ImageSource, bitmap);
        }

        private static uint ToDecodeDimension(int dimension)
        {
            return dimension > 0 ? (uint)dimension : 0;
        }

        private static void GetDecodePixelSize(uint sourceWidth, uint sourceHeight, double maxWidth, double maxHeight, out int decodeWidth, out int decodeHeight)
        {
            var widthLimit = double.IsNaN(maxWidth) || double.IsInfinity(maxWidth) || maxWidth <= 0
                ? UnconstrainedDecodeLimit : maxWidth;
            var heightLimit = double.IsNaN(maxHeight) || double.IsInfinity(maxHeight) || maxHeight <= 0
                ? UnconstrainedDecodeLimit : maxHeight;

            var width = sourceWidth > 0 ? sourceWidth : widthLimit;
            var height = sourceHeight > 0 ? sourceHeight : heightLimit;
            var scale = Math.Min(1d, Math.Min(widthLimit / width, heightLimit / height));

            decodeWidth = Math.Max(1, (int)Math.Ceiling(width * scale));
            decodeHeight = Math.Max(1, (int)Math.Ceiling(height * scale));
        }

        private void UpdateThumbnail(MessageViewModel message, File file)
        {
            // A late thumbnail update must not replace the full image already
            // assigned to this recycled message. ResetTexture clears the id
            // whenever the message or its full-size file changes.
            if (_textureFileId != 0 && HasTextureImage()) return;
            if (file.Local.IsDownloadingCompleted)
            {
                //Background = new ImageBrush { ImageSource = new BitmapImage(new Uri("file:///" + file.Local.Path)), Stretch = Stretch.UniformToFill };
                Background = null;
                Texture.Background = new ImageBrush
                {
                    ImageSource = PlaceholderHelper.GetBlurred(file.Local.Path, message.IsSecret() ? 15 : 3),
                    Stretch = Stretch.UniformToFill,
                    AlignmentX = AlignmentX.Center,
                    AlignmentY = AlignmentY.Center
                };
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            if (content is MessagePhoto photo)
            {
                return true;
            }
            else if (content is MessageGame game && !primary)
            {
                return game.Game.Photo != null;
            }
            else if (content is MessageText text && text.LinkPreview != null && !primary)
            {
                return text.LinkPreview.IsPhoto();
            }

            return false;
        }

        private Photo GetContent(MessageContent content)
        {
            if (content is MessagePhoto photo)
            {
                return photo.Photo;
            }
            else if (content is MessageGame game)
            {
                return game.Game.Photo;
            }
            else if (content is MessageText text && text.LinkPreview != null)
            {
                return text.LinkPreview.GetPhoto();
            }

            return null;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            var photo = GetContent(_message?.Content);
            if (photo == null)
            {
                return;
            }

            var big = photo.GetBig();
            if (big == null)
            {
                return;
            }

            if (_message.SendingState is MessageSendingStatePending)
            {
                return;
            }

            var file = big.Photo;
            if (file.Local.IsDownloadingActive)
            {
                _message.ProtoService.CancelDownloadFile(file.Id);
            }
            else if (file.Remote.IsUploadingActive || _message.SendingState is MessageSendingStateFailed)
            {
                _message.ProtoService.Send(new DeleteMessages(_message.ChatId, new[] { _message.Id }, true));
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive && !file.Local.IsDownloadingCompleted)
            {
                _message.ProtoService.DownloadFile(file.Id, 32);
            }
            else
            {
                if (_message.Content is MessageText text && text.LinkPreview?.GetEmbedUrlCompat()?.Length > 0)
                {
                    _message.Delegate.OpenUrl(text.LinkPreview.Url, false);
                }
                else
                {
                    _message.Delegate.OpenMedia(_message, this);
                }
            }
        }
    }
}
