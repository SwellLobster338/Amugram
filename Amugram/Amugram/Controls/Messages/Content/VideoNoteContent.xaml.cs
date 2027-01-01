using System;
using System.Runtime.CompilerServices;
using System.Numerics;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.UI.Composition;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class VideoNoteContent : AspectView, IContentWithFile, IContentWithMask
    {
        private MessageViewModel _message;
        private sealed class RecognitionState { public bool Expanded = true; }
        private static readonly ConditionalWeakTable<MessageViewModel, RecognitionState> RecognitionStates =
            new ConditionalWeakTable<MessageViewModel, RecognitionState>();
        private sealed class SendEntranceState { public bool Played; }
        private static readonly ConditionalWeakTable<MessageViewModel, SendEntranceState> SendEntranceStates =
            new ConditionalWeakTable<MessageViewModel, SendEntranceState>();
        public MessageViewModel Message => _message;

        private void VideoNoteContent_Loaded(object sender, RoutedEventArgs e)
        {
            var message = _message;
            if (message == null || !message.IsOutgoing || !(message.Content is MessageVideoNote) ||
                !(message.SendingState is MessageSendingStatePending)) return;
            var state = SendEntranceStates.GetValue(message, key => new SendEntranceState());
            if (state.Played) return;
            state.Played = true;
            if (!new Windows.UI.ViewManagement.UISettings().AnimationsEnabled) return;
            var visual = ElementCompositionPreview.GetElementVisual(VideoSurface);
            visual.CenterPoint = new Vector3((float)VideoSurface.ActualWidth / 2,
                (float)VideoSurface.ActualHeight / 2, 0);
            var compositor = visual.Compositor;
            var scale = compositor.CreateVector3KeyFrameAnimation();
            scale.InsertKeyFrame(0, new Vector3(0.9f, 0.9f, 1));
            scale.InsertKeyFrame(1, Vector3.One);
            scale.Duration = TimeSpan.FromMilliseconds(220);
            var fade = compositor.CreateScalarKeyFrameAnimation();
            fade.InsertKeyFrame(0, 0.35f);
            fade.InsertKeyFrame(1, 1);
            fade.Duration = TimeSpan.FromMilliseconds(160);
            visual.StartAnimation("Scale", scale);
            visual.StartAnimation("Opacity", fade);
        }

        private void VideoSurface_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            // Keep the thumbnail and playback host square even when the
            // available space is constrained by a narrow phone layout.
            var side = Math.Min(e.NewSize.Width, e.NewSize.Height);
            OldSDK.Width = side;
            OldSDK.Height = side;
        }

        public VideoNoteContent(MessageViewModel message)
        {
            InitializeComponent();
            UpdateMessage(message);
            Loaded += VideoNoteContent_Loaded;

            // The media player already renders the video-note frame as a circle.
            // Keep its host transparent on every OS version so older phones do
            // not paint the rectangular theme surface behind that round frame.
            OldSDK.Background = null;
        }



        public void UpdateMessage(MessageViewModel message)
        {
            _message = message;

            var videoNote = GetContent(message.Content);
            UpdateRecognition(videoNote?.SpeechRecognitionResult);
            if (videoNote == null)
            {
                return;
            }

            VideoSurface.Constraint = message;
            Texture.ImageSource = null;

            if (message.Content is MessageVideoNote videoNoteMessage)
            {
                Subtitle.Text = videoNote.GetDuration() + (videoNoteMessage.IsViewed ? string.Empty : " ●");
            }
            else
            {
                Subtitle.Text = videoNote.GetDuration();
            }

            if (videoNote.Thumbnail != null)
            {
                UpdateThumbnail(message, videoNote.Thumbnail, videoNote.Thumbnail.File);
            }

            UpdateFile(message, videoNote.Video);
        }

        private void UpdateRecognition(SpeechRecognitionResult result)
        {
            RecognitionPanel.Visibility = result == null ? Visibility.Collapsed : Visibility.Visible;
            RecognitionText.Text = result is SpeechRecognitionResultText text ? text.Text
                : result is SpeechRecognitionResultPending pending ? pending.PartialText
                : result is SpeechRecognitionResultError error ? error.Error?.Message ?? string.Empty : string.Empty;
            var expanded = _message != null && RecognitionStates.GetValue(_message, key => new RecognitionState()).Expanded;
            RecognitionText.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            RecognitionToggle.Content = result is SpeechRecognitionResultPending
                ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText331")
                : Amugram.Services.LocaleService.Current.GetString("Additional.BackportText329");
        }

        private void RecognitionToggle_Click(object sender, RoutedEventArgs e)
        {
            if (_message == null) return;
            var state = RecognitionStates.GetValue(_message, key => new RecognitionState());
            state.Expanded = !state.Expanded;
            RecognitionText.Visibility = state.Expanded ? Visibility.Visible : Visibility.Collapsed;
        }

        public void UpdateMessageContentOpened(MessageViewModel message)
        {
            if (message.Content is MessageVideoNote videoNote)
            {
                Subtitle.Text = videoNote.VideoNote.GetDuration() + (videoNote.IsViewed ? string.Empty : " ●");
            }
        }

        public void UpdateFile(MessageViewModel message, File file)
        {
            var videoNote = GetContent(message.Content);
            if (videoNote == null)
            {
                return;
            }

            if (videoNote.Thumbnail != null && videoNote.Thumbnail.File.Id == file.Id)
            {
                UpdateThumbnail(message, videoNote.Thumbnail, file);
                return;
            }
            else if (videoNote.Video.Id != file.Id)
            {
                return;
            }

            var size = Math.Max(file.Size, file.ExpectedSize);
            if (file.Local.IsDownloadingActive)
            {
                //Button.Glyph = Icons.Cancel;
                Button.SetGlyph(file.Id, MessageContentState.Downloading);
                Button.Progress = (double)file.Local.DownloadedSize / size;
            }
            else if (file.Remote.IsUploadingActive || message.SendingState is MessageSendingStateFailed)
            {
                //Button.Glyph = Icons.Cancel;
                Button.SetGlyph(file.Id, MessageContentState.Uploading);
                Button.Progress = (double)file.Remote.UploadedSize / size;
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
            {
                //Button.Glyph = Icons.Download;
                Button.SetGlyph(file.Id, MessageContentState.Download);
                Button.Progress = 0;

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
                }
                else
                {
                    //Button.Glyph = Icons.Play;
                    Button.SetGlyph(file.Id, MessageContentState.Play);
                    Button.Progress = 1;
                }
            }
        }

        private void UpdateThumbnail(MessageViewModel message, Thumbnail thumbnail, File file)
        {
            if (file.Local.IsDownloadingCompleted)
            {
                //Texture.Source = new BitmapImage(new Uri("file:///" + file.Local.Path));
                // TDLib supplies a video-note thumbnail; keep its actual detail
                // instead of applying the blurred placeholder filter.
                Texture.ImageSource = new Windows.UI.Xaml.Media.Imaging.BitmapImage(UriEx.GetLocal(file.Local.Path));
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            if (content is MessageVideoNote)
            {
                return true;
            }
            else if (content is MessageText text && text.LinkPreview != null && !primary)
            {
                return text.LinkPreview.GetVideoNote() != null;
            }

            return false;
        }

        private VideoNote GetContent(MessageContent content)
        {
            if (content is MessageVideoNote videoNote)
            {
                return videoNote.VideoNote;
            }
            else if (content is MessageText text && text.LinkPreview != null)
            {
                return text.LinkPreview.GetVideoNote();
            }

            return null;
        }

        public CompositionBrush GetAlphaMask()
        {
            if (Holder is Shape shape)
            {
                return shape.GetAlphaMask();
            }

            return null;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            var videoNote = GetContent(_message.Content);
            if (videoNote == null)
            {
                return;
            }

            var file = videoNote.Video;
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

        private void Progress_Tapped(object sender, Windows.UI.Xaml.Input.TappedRoutedEventArgs e)
        {
            Button_Click(sender, e);
        }
    }
}
