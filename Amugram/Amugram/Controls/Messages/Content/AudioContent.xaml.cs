using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.Media.Playback;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class AudioContent : Grid, IContentWithFile
    {
        private MessageViewModel _message;
        private IPlaybackService _subscribedPlaybackService;
        private bool _isLoaded;
        private bool _updatingSeek;
        private bool _pointerSeeking;
        private uint _seekPointerId;
        public MessageViewModel Message => _message;

        public AudioContent(MessageViewModel message)
        {
            InitializeComponent();
            InitializeSeekInput();
            Loaded += OnLoaded;
            UpdateMessage(message);
        }

        public AudioContent()
        {
            InitializeComponent();
            InitializeSeekInput();
            Loaded += OnLoaded;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = true;
            AttachPlaybackEvents();

            var message = _message;
            var audio = GetContent(message?.Content);
            if (message != null && audio != null && Equals(message, message.PlaybackService.CurrentItem))
            {
                UpdatePlayback(message, audio, audio.AudioValue);
            }
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = false;
            _pointerSeeking = false;
            DetachPlaybackEvents();
        }

        private void AttachPlaybackEvents()
        {
            var playbackService = _message?.PlaybackService;
            if (!_isLoaded || playbackService == null)
            {
                return;
            }

            if (!ReferenceEquals(_subscribedPlaybackService, playbackService))
            {
                DetachPlaybackEvents();
                playbackService.PropertyChanged += OnCurrentItemChanged;
                playbackService.PlaybackStateChanged += OnPlaybackStateChanged;
                _subscribedPlaybackService = playbackService;
            }

            UpdatePositionSubscription();
        }

        private void DetachPlaybackEvents()
        {
            var playbackService = _subscribedPlaybackService;
            if (playbackService == null)
            {
                return;
            }

            playbackService.PropertyChanged -= OnCurrentItemChanged;
            playbackService.PlaybackStateChanged -= OnPlaybackStateChanged;
            playbackService.PositionChanged -= OnPositionChanged;
            _subscribedPlaybackService = null;
        }

        private void UpdatePositionSubscription()
        {
            var playbackService = _subscribedPlaybackService;
            if (playbackService == null)
            {
                return;
            }

            playbackService.PositionChanged -= OnPositionChanged;
            if (_isLoaded && _message != null && Equals(_message, playbackService.CurrentItem))
            {
                playbackService.PositionChanged += OnPositionChanged;
            }
        }

        public void UpdateMessage(MessageViewModel message)
        {
            if (!ReferenceEquals(_message?.PlaybackService, message?.PlaybackService))
            {
                DetachPlaybackEvents();
            }

            _message = message;
            _pointerSeeking = false;
            SeekSlider.Visibility = Visibility.Collapsed;
            AttachPlaybackEvents();

            var audio = GetContent(message.Content);
            if (audio == null)
            {
                return;
            }

            Title.Text = audio.GetTitle();
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(SeekSlider, Title.Text);
            Subtitle.Text = audio.GetDuration();

            if (audio.AlbumCoverThumbnail != null)
            {
                UpdateThumbnail(message, audio.AlbumCoverThumbnail, audio.AlbumCoverThumbnail.File);
            }
            else
            {
                Texture.Background = null;
                Button.Style = App.Current.Resources["InlineFileButtonStyle"] as Style;
            }

            UpdateFile(message, audio.AudioValue);
        }

        public void Mockup(MessageAudio audio)
        {
            Title.Text = audio.Audio.GetTitle();
            Subtitle.Text = audio.Audio.GetDuration() + ", " + FileSizeConverter.Convert(4190000);

            Button.SetGlyph(0, MessageContentState.Download);
        }

        #region Playback

        private void OnCurrentItemChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            this.BeginOnUIThread(() => RefreshPlaybackContent());
        }

        private void OnPlaybackStateChanged(MediaPlaybackSession sender, object args)
        {
            this.BeginOnUIThread(() => RefreshPlaybackContent());
        }

        private void RefreshPlaybackContent()
        {
            if (!_isLoaded)
            {
                return;
            }

            var message = _message;
            var audio = GetContent(message?.Content);
            if (message == null || audio == null)
            {
                return;
            }

            UpdatePositionSubscription();
            UpdateFile(message, audio.AudioValue);
        }

        private void OnPositionChanged(MediaPlaybackSession sender, object args)
        {
            this.BeginOnUIThread(UpdatePosition);
        }

        private void UpdateDuration()
        {
            var message = _message;
            if (message == null)
            {
                return;
            }

            var audio = GetContent(message.Content);
            if (audio == null)
            {
                return;
            }

            if (message.Content is MessageAudio audioMessage)
            {
                Subtitle.Text = audio.GetDuration();
            }
            else
            {
                Subtitle.Text = audio.GetDuration();
            }
        }

        private void UpdatePosition()
        {
            var message = _message;
            if (message == null)
            {
                return;
            }

            if (message.Equals(message.PlaybackService.CurrentItem) /*&& !_pressed*/)
            {
                if (_pointerSeeking) return;
                Subtitle.Text = FormatTime(message.PlaybackService.Position) + " / " + FormatTime(message.PlaybackService.Duration);
                var duration = message.PlaybackService.Duration.TotalSeconds;
                _updatingSeek = true;
                try
                {
                    SeekSlider.Maximum = Math.Max(1, duration);
                    SeekSlider.Value = Math.Max(0, Math.Min(duration, message.PlaybackService.Position.TotalSeconds));
                    SeekSlider.Visibility = duration > 0 ? Visibility.Visible : Visibility.Collapsed;
                }
                finally { _updatingSeek = false; }
            }
        }

        private void SeekSlider_ValueChanged(object sender, Windows.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
        {
            if (_updatingSeek) return;
            if (_pointerSeeking)
            {
                var message = _message;
                if (message != null && Equals(message, message.PlaybackService.CurrentItem))
                    Subtitle.Text = FormatTime(TimeSpan.FromSeconds(e.NewValue)) + " / " + FormatTime(message.PlaybackService.Duration);
                return;
            }
            CommitSeek(e.NewValue);
        }

        private void InitializeSeekInput()
        {
            SeekSlider.AddHandler(UIElement.PointerPressedEvent, new Windows.UI.Xaml.Input.PointerEventHandler(SeekPointerPressed), true);
            SeekSlider.AddHandler(UIElement.PointerReleasedEvent, new Windows.UI.Xaml.Input.PointerEventHandler(SeekPointerFinished), true);
            SeekSlider.AddHandler(UIElement.PointerCaptureLostEvent, new Windows.UI.Xaml.Input.PointerEventHandler(SeekPointerFinished), true);
            SeekSlider.AddHandler(UIElement.PointerCanceledEvent, new Windows.UI.Xaml.Input.PointerEventHandler(SeekPointerCanceled), true);
        }

        private void SeekPointerPressed(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            _pointerSeeking = true;
            _seekPointerId = e.Pointer.PointerId;
        }

        private void SeekPointerFinished(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_pointerSeeking || _seekPointerId != e.Pointer.PointerId) return;
            _pointerSeeking = false;
            CommitSeek(SeekSlider.Value);
        }

        private void SeekPointerCanceled(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            if (!_pointerSeeking || _seekPointerId != e.Pointer.PointerId) return;
            _pointerSeeking = false;
            UpdatePosition();
        }

        private void CommitSeek(double value)
        {
            var message = _message;
            if (!_isLoaded || message == null || !Equals(message, message.PlaybackService.CurrentItem)) return;
            var duration = message.PlaybackService.Duration.TotalSeconds;
            if (duration > 0)
                message.PlaybackService.SetPosition(TimeSpan.FromSeconds(Math.Max(0, Math.Min(duration, value))));
        }

        private string FormatTime(TimeSpan span)
        {
            if (span.TotalHours >= 1)
            {
                return ((long)span.TotalHours).ToString() + ":" + span.ToString("mm\\:ss");
            }
            else
            {
                return span.ToString("mm\\:ss");
            }
        }

        #endregion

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
            var audio = GetContent(message.Content);
            if (audio == null)
            {
                return;
            }

            if (audio.AlbumCoverThumbnail != null && audio.AlbumCoverThumbnail.File.Id == file.Id)
            {
                UpdateThumbnail(message, audio.AlbumCoverThumbnail, file);
                return;
            }
            else if (audio.AudioValue.Id != file.Id)
            {
                return;
            }

            var size = Math.Max(file.Size, file.ExpectedSize);
            if (file.Local.IsDownloadingActive)
            {
                FileButton target;
                if (SettingsService.Current.IsStreamingEnabled)
                {
                    target = Download;
                    DownloadPanel.Visibility = Visibility.Visible;
                }
                else
                {
                    target = Button;
                    DownloadPanel.Visibility = Visibility.Collapsed;
                }

                target.SetGlyph(file.Id, MessageContentState.Downloading);
                target.Progress = (double)file.Local.DownloadedSize / size;

                Subtitle.Text = string.Format("{0} / {1}", FileSizeConverter.Convert(file.Local.DownloadedSize, size), FileSizeConverter.Convert(size));
            }
            else if (file.Remote.IsUploadingActive || message.SendingState is MessageSendingStateFailed)
            {
                DownloadPanel.Visibility = Visibility.Collapsed;

                Button.SetGlyph(file.Id, MessageContentState.Uploading);
                Button.Progress = (double)file.Remote.UploadedSize / size;

                Subtitle.Text = string.Format("{0} / {1}", FileSizeConverter.Convert(file.Remote.UploadedSize, size), FileSizeConverter.Convert(size));
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
            {
                FileButton target;
                if (SettingsService.Current.IsStreamingEnabled)
                {
                    target = Download;
                    DownloadPanel.Visibility = Visibility.Visible;
                }
                else
                {
                    target = Button;
                    DownloadPanel.Visibility = Visibility.Collapsed;
                }

                target.SetGlyph(file.Id, MessageContentState.Download);
                target.Progress = 0;

                Subtitle.Text = audio.GetDuration() + " - " + FileSizeConverter.Convert(size);

                if (message.Delegate.CanBeDownloaded(message))
                {
                    _message.ProtoService.DownloadFile(file.Id, 32);
                }
            }
            else
            {
                DownloadPanel.Visibility = Visibility.Collapsed;

                if (!SettingsService.Current.IsStreamingEnabled)
                {
                    UpdatePlayback(message, audio, file);
                }
            }

            if (SettingsService.Current.IsStreamingEnabled && !file.Remote.IsUploadingActive)
            {
                UpdatePlayback(message, audio, file);
            }
        }

        private void UpdatePlayback(MessageViewModel message, Audio audio, File file)
        {
            if (Equals(message, message.PlaybackService.CurrentItem))
            {
                if (message.PlaybackService.PlaybackState != MediaPlaybackState.Paused && message.PlaybackService.PlaybackState != MediaPlaybackState.None)
                {
                    Button.SetGlyph(file.Id, MessageContentState.Pause);
                }
                else
                {
                    Button.SetGlyph(file.Id, MessageContentState.Play);
                }

                UpdatePosition();
            }
            else
            {
                SeekSlider.Visibility = Visibility.Collapsed;
                Button.SetGlyph(file.Id, MessageContentState.Play);
                Button.Progress = 1;

                if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted && !file.Local.IsDownloadingActive && !file.Remote.IsUploadingActive)
                {
                    Subtitle.Text = audio.GetDuration() + " - " + FileSizeConverter.Convert(Math.Max(file.Size, file.ExpectedSize));
                }
                else
                {
                    Subtitle.Text = audio.GetDuration();
                }
            }

            UpdatePositionSubscription();

            Button.Progress = 1;
        }

        private void UpdateThumbnail(MessageViewModel message, Thumbnail thumbnail, File file)
        {
            if (file.Local.IsDownloadingCompleted)
            {
                double ratioX = (double)48 / thumbnail.Width;
                double ratioY = (double)48 / thumbnail.Height;
                double ratio = Math.Max(ratioX, ratioY);

                var width = (int)(thumbnail.Width * ratio);
                var height = (int)(thumbnail.Height * ratio);

                Texture.Background = new ImageBrush { ImageSource = new BitmapImage(new Uri("file:///" + file.Local.Path)) { DecodePixelWidth = width, DecodePixelHeight = height }, Stretch = Stretch.UniformToFill, AlignmentX = AlignmentX.Center, AlignmentY = AlignmentY.Center };
                Button.Style = App.Current.Resources["ImmersiveFileButtonStyle"] as Style;
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingActive)
            {
                message.ProtoService.DownloadFile(file.Id, 1);

                Texture.Background = null;
                Button.Style = App.Current.Resources["InlineFileButtonStyle"] as Style;
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            if (content is MessageAudio)
            {
                return true;
            }
            else if (content is MessageText text && text.LinkPreview != null && !primary)
            {
                return text.LinkPreview.GetAudio() != null;
            }

            return false;
        }

        private Audio GetContent(MessageContent content)
        {
            if (content is MessageAudio audio)
            {
                return audio.Audio;
            }
            else if (content is MessageText text && text.LinkPreview != null)
            {
                return text.LinkPreview.GetAudio();
            }

            return null;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            if (SettingsService.Current.IsStreamingEnabled)
            {

            }
            else
            {
                Download_Click(null, null);
                return;
            }

            var audio = GetContent(_message?.Content);
            if (audio == null)
            {
                return;
            }

            if (_message.Equals(_message.PlaybackService.CurrentItem))
            {
                if (_message.PlaybackService.PlaybackState == MediaPlaybackState.Playing)
                {
                    _message.PlaybackService.Pause();
                }
                else
                {
                    _message.PlaybackService.Play();
                }
            }
            else
            {
                _message.PlaybackService.Enqueue(_message.Get());
            }
        }

        private void Download_Click(object sender, RoutedEventArgs e)
        {
            var audio = GetContent(_message?.Content);
            if (audio == null)
            {
                return;
            }

            var file = audio.AudioValue;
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
                if (_message.Equals(_message.PlaybackService.CurrentItem))
                {
                    if (_message.PlaybackService.PlaybackState == MediaPlaybackState.Playing)
                    {
                        _message.PlaybackService.Pause();
                    }
                    else
                    {
                        _message.PlaybackService.Play();
                    }
                }
                else
                {
                    _message.PlaybackService.Enqueue(_message.Get());
                }
            }
        }
    }
}
