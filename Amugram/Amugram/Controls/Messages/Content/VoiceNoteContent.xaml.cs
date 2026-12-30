using System;
using System.Runtime.CompilerServices;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.Media.Playback;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class VoiceNoteContent : Grid, IContentWithFile
    {
        private MessageViewModel _message;
        private bool _isLoaded;

        private sealed class RecognitionState { public bool Expanded = true; }
        private static readonly ConditionalWeakTable<MessageViewModel, RecognitionState> RecognitionStates =
            new ConditionalWeakTable<MessageViewModel, RecognitionState>();

        public MessageViewModel Message => _message;

        public VoiceNoteContent(MessageViewModel message)
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Progress.SeekCompleted += OnWaveformSeekCompleted;
            UpdateMessage(message);
        }

        public VoiceNoteContent()
        {
            InitializeComponent();
            Loaded += OnLoaded;
            Progress.SeekCompleted += OnWaveformSeekCompleted;
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = true;
            AttachPlaybackEvents();
            RefreshPlaybackContent();
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            _isLoaded = false;
            DetachPlaybackEvents();
        }

        private void AttachPlaybackEvents()
        {
            var service = _message?.PlaybackService;
            if (!_isLoaded || service == null) return;

            service.PropertyChanged -= OnCurrentItemChanged;
            service.PropertyChanged += OnCurrentItemChanged;
            service.PlaybackStateChanged -= OnPlaybackStateChanged;
            service.PlaybackStateChanged += OnPlaybackStateChanged;
            UpdatePositionSubscription();
        }

        private void DetachPlaybackEvents()
        {
            var service = _message?.PlaybackService;
            if (service == null) return;

            service.PropertyChanged -= OnCurrentItemChanged;
            service.PlaybackStateChanged -= OnPlaybackStateChanged;
            service.PositionChanged -= OnPositionChanged;
        }

        private void UpdatePositionSubscription()
        {
            var service = _message?.PlaybackService;
            if (service == null) return;

            service.PositionChanged -= OnPositionChanged;
            if (_isLoaded && Equals(_message, service.CurrentItem))
            {
                service.PositionChanged += OnPositionChanged;
            }
        }

        public void UpdateMessage(MessageViewModel message)
        {
            DetachPlaybackEvents();
            _message = message;
            AttachPlaybackEvents();

            var voiceNote = GetContent(message?.Content);
            UpdateRecognition(voiceNote?.SpeechRecognitionResult);
            if (voiceNote == null) return;

            Progress.UpdateWave(voiceNote);
            Progress.Minimum = 0;
            Progress.Maximum = Math.Max(1, voiceNote.Duration * 1000.0);
            UpdateDuration();
            UpdateFile(message, voiceNote.Voice);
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

        public void Mockup(MessageVoiceNote voiceNote)
        {
            Progress.UpdateWave(voiceNote.VoiceNote);
            Progress.Minimum = 0;
            Progress.Maximum = Math.Max(1, voiceNote.VoiceNote.Duration * 1000.0);
            Progress.Value = Progress.Maximum * 0.3;
            Subtitle.Text = FormatTime(TimeSpan.FromSeconds(1)) + " / " + FormatTime(TimeSpan.FromSeconds(3));
            Button.SetGlyph(0, MessageContentState.Pause);
        }

        private void OnCurrentItemChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            this.BeginOnUIThread(RefreshPlaybackContent);
        }

        private void OnPlaybackStateChanged(MediaPlaybackSession sender, object args)
        {
            this.BeginOnUIThread(RefreshPlaybackContent);
        }

        private void OnPositionChanged(MediaPlaybackSession sender, object args)
        {
            this.BeginOnUIThread(UpdatePosition);
        }

        private void RefreshPlaybackContent()
        {
            if (!_isLoaded || _message == null) return;
            var voiceNote = GetContent(_message.Content);
            if (voiceNote == null) return;

            UpdatePositionSubscription();
            UpdateFile(_message, voiceNote.Voice);
        }

        private void UpdateDuration()
        {
            var message = _message;
            var voiceNote = GetContent(message?.Content);
            if (message == null || voiceNote == null) return;

            Subtitle.Text = voiceNote.GetDuration();
            Progress.Maximum = Math.Max(1, voiceNote.Duration * 1000.0);
            Progress.Value = IsIncomingUnlistened(message, voiceNote) ? Progress.Maximum : 0;
            UpdateUnheardIndicator(message, voiceNote);
        }

        private static bool IsIncomingUnlistened(MessageViewModel message, VoiceNote voiceNote)
        {
            return message?.Content is MessageVoiceNote messageVoiceNote
                && ReferenceEquals(messageVoiceNote.VoiceNote, voiceNote)
                && !message.IsOutgoing
                && !messageVoiceNote.IsListened;
        }

        private void UpdateUnheardIndicator(MessageViewModel message, VoiceNote voiceNote)
        {
            UnheardIndicator.Visibility = IsIncomingUnlistened(message, voiceNote)
                ? Visibility.Visible
                : Visibility.Collapsed;
        }

        private void UpdatePosition()
        {
            var message = _message;
            if (message == null || !Equals(message, message.PlaybackService.CurrentItem)) return;

            var duration = message.PlaybackService.Duration.TotalMilliseconds;
            Progress.Maximum = Math.Max(1, duration);
            Progress.Value = Math.Max(0, Math.Min(Progress.Maximum, message.PlaybackService.Position.TotalMilliseconds));
            Subtitle.Text = FormatTime(message.PlaybackService.Position) + " / " + FormatTime(message.PlaybackService.Duration);
            UpdateUnheardIndicator(message, GetContent(message.Content));
        }

        private void OnWaveformSeekCompleted(object sender, EventArgs e)
        {
            var message = _message;
            if (message == null || !Equals(message, message.PlaybackService.CurrentItem)) return;

            var duration = message.PlaybackService.Duration.TotalMilliseconds;
            if (duration <= 0) return;
            message.PlaybackService.SetPosition(TimeSpan.FromMilliseconds(Math.Max(0, Math.Min(duration, Progress.Value))));
        }

        private string FormatTime(TimeSpan span)
        {
            return span.TotalHours >= 1 ? span.ToString("h\\:mm\\:ss") : span.ToString("mm\\:ss");
        }

        public void UpdateMessageContentOpened(MessageViewModel message)
        {
            if (!ReferenceEquals(message, _message)) return;
            UpdateDuration();
            if (message != null && Equals(message, message.PlaybackService.CurrentItem))
            {
                UpdatePosition();
            }
        }

        public void UpdateFile(MessageViewModel message, File file)
        {
            var voiceNote = GetContent(message?.Content);
            if (voiceNote == null || voiceNote.Voice.Id != file.Id) return;

            message.PlaybackService.PositionChanged -= OnPositionChanged;
            var size = Math.Max(file.Size, file.ExpectedSize);
            if (file.Local.IsDownloadingActive)
            {
                Button.SetGlyph(file.Id, MessageContentState.Downloading);
                Button.Progress = size > 0 ? (double)file.Local.DownloadedSize / size : 0;
                return;
            }

            if (file.Remote.IsUploadingActive || message.SendingState is MessageSendingStateFailed)
            {
                Button.SetGlyph(file.Id, MessageContentState.Uploading);
                Button.Progress = size > 0 ? (double)file.Remote.UploadedSize / size : 0;
                return;
            }

            if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
            {
                Button.SetGlyph(file.Id, MessageContentState.Download);
                Button.Progress = 0;
                if (message.Delegate.CanBeDownloaded(message))
                {
                    message.ProtoService.DownloadFile(file.Id, 32);
                }
                return;
            }

            if (Equals(message, message.PlaybackService.CurrentItem))
            {
                Button.SetGlyph(file.Id, message.PlaybackService.PlaybackState == MediaPlaybackState.Playing
                    ? MessageContentState.Pause : MessageContentState.Play);
                UpdatePosition();
                if (_isLoaded) message.PlaybackService.PositionChanged += OnPositionChanged;
            }
            else
            {
                Button.SetGlyph(file.Id, MessageContentState.Play);
                Button.Progress = 1;
                UpdateDuration();
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            if (content is MessageVoiceNote) return true;
            if (content is MessageText text && text.LinkPreview != null && !primary)
            {
                return text.LinkPreview.GetVoiceNote() != null;
            }
            return false;
        }

        private VoiceNote GetContent(MessageContent content)
        {
            if (content is MessageVoiceNote voiceNote) return voiceNote.VoiceNote;
            if (content is MessageText text && text.LinkPreview != null) return text.LinkPreview.GetVoiceNote();
            return null;
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            var voiceNote = GetContent(_message?.Content);
            if (voiceNote == null) return;

            var file = voiceNote.Voice;
            if (file.Local.IsDownloadingActive)
            {
                _message.ProtoService.CancelDownloadFile(file.Id);
            }
            else if (file.Remote.IsUploadingActive || _message.SendingState is MessageSendingStateFailed)
            {
                _message.ProtoService.Send(new DeleteMessages(_message.ChatId, new[] { _message.Id }, true));
            }
            else if (file.Local.CanBeDownloaded && !file.Local.IsDownloadingCompleted)
            {
                _message.PlaybackService.Enqueue(_message.Get());
            }
            else if (Equals(_message, _message.PlaybackService.CurrentItem))
            {
                if (_message.PlaybackService.PlaybackState == MediaPlaybackState.Playing) _message.PlaybackService.Pause();
                else _message.PlaybackService.Play();
            }
            else
            {
                _message.Delegate.PlayMessage(_message);
            }
        }
    }
}
