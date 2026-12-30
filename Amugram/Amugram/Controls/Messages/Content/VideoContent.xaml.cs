using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Converters;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class VideoContent : AspectView, IContentWithFile
    {
        private MessageViewModel _message;
        private int _thumbnailFileId;
        private string _thumbnailPath;
        private ImageSource _thumbnailSource;
        public MessageViewModel Message => _message;

        public VideoContent(MessageViewModel message)
        {
            InitializeComponent();
            UpdateMessage(message);
        }

        public void UpdateMessage(MessageViewModel message)
        {
            var video = GetContent(message.Content);
            if (video == null)
            {
                _message = message;
                Texture.Background = null;
                _thumbnailSource = null;
                _thumbnailFileId = 0;
                _thumbnailPath = null;
                return;
            }

            var thumbnailFile = video.Thumbnail?.File;
            if (thumbnailFile == null || !(video.Thumbnail.Format is ThumbnailFormatJpeg)
                || _thumbnailFileId != thumbnailFile.Id
                || !string.Equals(_thumbnailPath, thumbnailFile.Local.Path, StringComparison.Ordinal))
            {
                _thumbnailSource = null;
                _thumbnailFileId = 0;
                _thumbnailPath = null;
            }

            _message = message;
            Constraint = message;
            SetTextureSource(_thumbnailSource);

            if (video.Thumbnail != null)
            {
                UpdateThumbnail(message, video.Thumbnail, video.Thumbnail.File);
            }

            UpdateFile(message, video.VideoValue);
        }

        public void UpdateMessageContentOpened(MessageViewModel message)
        {
            if (message.Ttl > 0)
            {
                //Timer.Maximum = message.Ttl;
                //Timer.Value = DateTime.Now.AddSeconds(message.TtlExpiresIn);
            }
        }

        public void UpdateFile(MessageViewModel message, File file)
        {
            if (message == null || _message == null || message.ChatId != _message.ChatId || message.Id != _message.Id)
            {
                return;
            }

            // A recycled row may receive a late wrapper for the same message id.
            // Keep the current binding's content and policy as the source of truth.
            message = _message;

            var video = GetContent(message.Content);
            if (video == null)
            {
                return;
            }

            if (video.Thumbnail != null && video.Thumbnail.File.Id == file.Id)
            {
                UpdateThumbnail(message, video.Thumbnail, file);
                return;
            }
            else if (video.VideoValue.Id != file.Id)
            {
                return;
            }

            if (message.IsSecret())
            {
                Overlay.ProgressVisibility = Visibility.Collapsed;

                // A video can report an unknown size while its transfer is starting.
                var size = Math.Max(1L, Math.Max(file.Size, file.ExpectedSize));
                if (file.Local.IsDownloadingActive)
                {
                    Button.SetGlyph(file.Id, MessageContentState.Downloading);
                    Button.Progress = SafeProgress(file.Local.DownloadedSize, size);

                    Subtitle.Text = string.Format("{0} / {1}", FileSizeConverter.Convert(file.Local.DownloadedSize, size), FileSizeConverter.Convert(size));
                }
                else if (file.Remote.IsUploadingActive || message.SendingState is MessageSendingStateFailed)
                {
                    var generating = file.Local.DownloadedSize < size;

                    Button.SetGlyph(file.Id, MessageContentState.Uploading);
                    Button.Progress = SafeProgress(generating ? file.Local.DownloadedSize : file.Remote.UploadedSize, size);

                    if (generating)
                    {
                        Subtitle.Text = string.Format("{0}%", file.Local.DownloadedSize);
                    }
                    else
                    {
                        Subtitle.Text = string.Format("{0} / {1}", FileSizeConverter.Convert(file.Remote.UploadedSize, size), FileSizeConverter.Convert(size));
                    }
                }
                else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
                {
                    Button.SetGlyph(file.Id, MessageContentState.Download);
                    Button.Progress = 0;

                    Subtitle.Text = string.Format("{0}, {1}", Locale.FormatTtl(message.Ttl, true), FileSizeConverter.Convert(size));

                    if (message.Delegate.CanBeDownloaded(message))
                    {
                        _message.ProtoService.DownloadFile(file.Id, 32);
                    }
                }
                else
                {
                    Button.SetGlyph(file.Id, MessageContentState.Ttl);
                    Button.Progress = 1;

                    Subtitle.Text = Locale.FormatTtl(message.Ttl, true);
                }
            }
            else
            {
                var size = Math.Max(1L, Math.Max(file.Size, file.ExpectedSize));
                if (file.Local.IsDownloadingActive)
                {
                    Button.SetGlyph(file.Id, MessageContentState.Play);
                    Button.Progress = 0;
                    Overlay.SetGlyph(file.Id, MessageContentState.Downloading);
                    Overlay.Progress = SafeProgress(file.Local.DownloadedSize, size);
                    Overlay.ProgressVisibility = Visibility.Visible;

                    Subtitle.Text = video.GetDuration();
                }
                else if (file.Remote.IsUploadingActive || message.SendingState is MessageSendingStateFailed)
                {
                    var generating = file.Local.DownloadedSize < size;

                    Button.SetGlyph(file.Id, MessageContentState.Uploading);
                    Button.Progress = SafeProgress(generating ? file.Local.DownloadedSize : file.Remote.UploadedSize, size);
                    Overlay.ProgressVisibility = Visibility.Collapsed;

                    if (generating)
                    {
                        Subtitle.Text = video.GetDuration();
                    }
                    else
                    {
                        Subtitle.Text = video.GetDuration();
                    }
                }
                else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
                {
                    Button.SetGlyph(file.Id, MessageContentState.Play);
                    Button.Progress = 0;
                    Overlay.SetGlyph(file.Id, MessageContentState.Download);
                    Overlay.Progress = 0;
                    Overlay.ProgressVisibility = Visibility.Visible;

                    Subtitle.Text = video.GetDuration();

                    if (message.Delegate.CanBeDownloaded(message))
                    {
                        _message.ProtoService.DownloadFile(file.Id, 32);
                    }
                }
                else
                {
                    Button.SetGlyph(file.Id, message.SendingState is MessageSendingStatePending && message.MediaAlbumId != 0 ? MessageContentState.Confirm : MessageContentState.Play);
                    Button.Progress = 0;
                    Overlay.Progress = 1;
                    Overlay.ProgressVisibility = Visibility.Collapsed;

                    Subtitle.Text = video.GetDuration();
                }
            }

            // The overlay shows duration and transfer status on top of the video.
            // Keep its UI Automation name in sync so a screen reader announces the
            // same useful state that is visible on the narrow phone layout.
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(Overlay, Subtitle.Text);
        }

        private void UpdateThumbnail(MessageViewModel message, Thumbnail thumbnail, File file)
        {
            if (file.Local.IsDownloadingCompleted && thumbnail.Format is ThumbnailFormatJpeg)
            {
                if (_thumbnailSource == null || _thumbnailFileId != file.Id
                    || !string.Equals(_thumbnailPath, file.Local.Path, StringComparison.Ordinal))
                {
                    // Keep one thumbnail image per recycled content control. UpdateMessage
                    // can run repeatedly for the same row, and decoding the same file again
                    // synchronously would block the UI thread each time.
                    // Video thumbnails are already intentionally low-cost previews.
                    // Blurring them again made the first frame look out of focus.
                    _thumbnailSource = new Windows.UI.Xaml.Media.Imaging.BitmapImage(UriEx.GetLocal(file.Local.Path));
                    _thumbnailFileId = file.Id;
                    _thumbnailPath = file.Local.Path;
                }

                SetTextureSource(_thumbnailSource);
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        private void SetTextureSource(ImageSource source)
        {
            Texture.Background = source == null ? null : new ImageBrush
            {
                ImageSource = source,
                Stretch = Stretch.UniformToFill,
                AlignmentX = AlignmentX.Center,
                AlignmentY = AlignmentY.Center
            };
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            if (content is MessageVideo)
            {
                return true;
            }
            else if (content is MessageText text && text.LinkPreview != null && !primary)
            {
                return text.LinkPreview.GetVideo() != null;
            }

            return false;
        }

        private Video GetContent(MessageContent content)
        {
            if (content is MessageVideo video)
            {
                return video.Video;
            }
            else if (content is MessageText text && text.LinkPreview != null)
            {
                return text.LinkPreview.GetVideo();
            }

            return null;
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
            var video = GetContent(_message.Content);
            if (video == null)
            {
                return;
            }

            if (_message.IsSecret())
            {
                return;
            }

            var file = video.VideoValue;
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
                _message.Delegate.OpenMedia(_message, this);
            }
        }

        private void Play_Click(object sender, RoutedEventArgs e)
        {
            var video = GetContent(_message.Content);
            if (video == null)
            {
                return;
            }

            if (_message.IsSecret())
            {
                var file = video.VideoValue;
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
                    _message.Delegate.OpenMedia(_message, this);
                }
            }
            else
            {
                var file = video.VideoValue;
                if (file.Remote.IsUploadingActive || _message.SendingState is MessageSendingStateFailed)
                {
                    _message.ProtoService.Send(new DeleteMessages(_message.ChatId, new[] { _message.Id }, true));
                }
                else
                {
                    if (_message.SendingState is MessageSendingStatePending)
                    {
                        return;
                    }

                    _message.Delegate.OpenMedia(_message, this);
                }
            }
        }
    }
}
