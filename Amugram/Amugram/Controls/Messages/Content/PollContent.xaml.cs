using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Controls.Messages.Content
{
    public sealed partial class PollContent : StackPanel, IContent
    {
        private MessageViewModel _message;
        public MessageViewModel Message => _message;

        // One UI timer for all loaded polls. Unloaded rows unregister immediately.
        private static DispatcherTimer _timeoutTimer;
        private static readonly List<PollContent> TimedPolls = new List<PollContent>();

        private void StartTimeoutTimer()
        {
            if (!TimedPolls.Contains(this)) TimedPolls.Add(this);
            if (_timeoutTimer == null)
            {
                _timeoutTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                _timeoutTimer.Tick += (sender, args) =>
                {
                    for (int i = TimedPolls.Count - 1; i >= 0; i--)
                        TimedPolls[i].TimeoutTimer_Tick();
                };
            }
            if (!_timeoutTimer.IsEnabled) _timeoutTimer.Start();
        }

        private void StopTimeoutTimer()
        {
            TimedPolls.Remove(this);
            if (TimedPolls.Count == 0) _timeoutTimer?.Stop();
        }

        public PollContent(MessageViewModel message)
        {
            InitializeComponent();
            UpdateMessage(message);
        }

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_message != null) UpdateMessage(_message);
        }

        private void OnUnloaded(object sender, RoutedEventArgs e)
        {
            StopTimeoutTimer();
            UpdatePollBodyMedia(null);
        }

        private void UpdatePollBodyMedia(PollMedia media)
        {
            PollMediaThumbnail.Source = null;
            PollMediaThumbnail.Visibility = Visibility.Collapsed;
            PollMediaVideoBadge.Visibility = Visibility.Collapsed;
            PollMediaGlyph.Visibility = Visibility.Visible;
            PollMediaPreviewHost.Visibility = Visibility.Collapsed;

            File thumbnail = null;
            string mediaLabel = null;

            if (media is PollMediaPhoto photoMedia)
            {
                mediaLabel = Strings.Resources.AttachPhoto;
                PollMediaGlyph.Symbol = Symbol.Pictures;
                if (photoMedia.Photo?.Sizes != null && photoMedia.Photo.Sizes.Count > 0)
                {
                    var small = photoMedia.Photo.GetSmall();
                    thumbnail = small?.Photo?.Local?.IsDownloadingCompleted == true ? small.Photo :
                        photoMedia.Photo.Sizes
                            .Where(size => size.Width <= 320 && size.Height <= 320)
                            .Select(size => size.Photo)
                            .FirstOrDefault(file => file?.Local?.IsDownloadingCompleted == true);
                }
            }
            else if (media is PollMediaVideo videoMedia)
            {
                mediaLabel = Strings.Resources.AttachVideo;
                PollMediaGlyph.Symbol = Symbol.Video;
                PollMediaVideoBadge.Visibility = Visibility.Visible;
                thumbnail = videoMedia.Video?.Thumbnail?.File;

                // WebP decoding is unreliable on Windows 10 Mobile; retain the video glyph.
                if (videoMedia.Video?.Thumbnail?.Format is ThumbnailFormatWebp)
                {
                    thumbnail = null;
                }
            }
            else if (media is PollMediaAnimation)
            {
                mediaLabel = Strings.Resources.AttachGif;
                PollMediaGlyph.Symbol = Symbol.Play;
            }
            else if (media is PollMediaAudio)
            {
                mediaLabel = Strings.Resources.AttachMusic;
                PollMediaGlyph.Symbol = Symbol.MusicInfo;
            }
            else if (media is PollMediaDocument)
            {
                mediaLabel = Strings.Resources.AttachDocument;
                PollMediaGlyph.Symbol = Symbol.Document;
            }
            else if (media is PollMediaLink)
            {
                mediaLabel = Strings.Resources.LinkPreview;
                PollMediaGlyph.Symbol = Symbol.Link;
            }
            else if (media is PollMediaLocation || media is PollMediaVenue)
            {
                mediaLabel = Strings.Resources.AttachLocation;
                PollMediaGlyph.Symbol = Symbol.MapPin;
            }
            else if (media is PollMediaSticker)
            {
                mediaLabel = Strings.Resources.AttachSticker;
                PollMediaGlyph.Symbol = Symbol.Emoji;
            }

            if (mediaLabel == null)
            {
                return;
            }

            PollMediaPreviewHost.Visibility = Visibility.Visible;
            AutomationProperties.SetName(PollMediaPreviewHost, mediaLabel);

            if (thumbnail?.Local?.IsDownloadingCompleted != true ||
                string.IsNullOrWhiteSpace(thumbnail.Local.Path) ||
                thumbnail.Local.Path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ||
                !System.IO.File.Exists(thumbnail.Local.Path))
            {
                return;
            }

            try
            {
                var bitmap = new BitmapImage
                {
                    DecodePixelWidth = 72,
                    DecodePixelHeight = 72,
                    DecodePixelType = DecodePixelType.Logical
                };
                bitmap.UriSource = new Uri("file:///" + thumbnail.Local.Path.Replace("\\", "/"));
                PollMediaThumbnail.Source = bitmap;
                PollMediaThumbnail.Visibility = Visibility.Visible;
                PollMediaGlyph.Visibility = Visibility.Collapsed;
            }
            catch
            {
                // A missing or unsupported cached thumbnail falls back to the media glyph.
            }
        }

        private void PollMediaThumbnail_ImageFailed(object sender, ExceptionRoutedEventArgs e)
        {
            PollMediaThumbnail.Source = null;
            PollMediaThumbnail.Visibility = Visibility.Collapsed;
            PollMediaGlyph.Visibility = Visibility.Visible;
        }

        public void UpdateMessage(MessageViewModel message)
        {
            _message = message;

            var poll = message.Content as MessagePoll;
            if (poll == null)
            {
                UpdatePollBodyMedia(null);
                return;
            }

            UpdatePollBodyMedia(poll.Media);

            var results = PollPresentation.ShowResults(poll.Poll);
            var canVote = PollPresentation.CanVote(poll.Poll);
            var orderedOptions = PollPresentation.OrderedOptions(poll.Poll);

            if (poll.Poll.CloseDate != 0 && !poll.Poll.IsClosed)
            {
                var now = DateTime.Now.ToTimestamp();

                var diff = poll.Poll.CloseDate - now;
                if (diff > 0)
                {
                    TimeoutLabel.Visibility = Visibility.Visible;
                    Timeout.Text = TimeSpan.FromSeconds(diff).ToString("m\\:ss");

                    // A virtualized message can receive TDLib updates before it is
                    // attached to the visual tree. Keep its absolute deadline, but
                    // don't schedule UI wakeups until the control is visible again.
                    if (IsLoaded)
                    {
                        StartTimeoutTimer();
                    }
                }
                else
                {
                    StopTimeoutTimer();
                    TimeoutLabel.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                StopTimeoutTimer();
                TimeoutLabel.Visibility = Visibility.Collapsed;
            }

            TextBlockHelper.SetFormattedText(Question, poll.Poll.Question);
            TextBlockHelper.SetFormattedText(Description, poll.Description);
            Description.Visibility = string.IsNullOrEmpty(poll.Description?.Text) ? Visibility.Collapsed : Visibility.Visible;
            AddOption.Visibility = poll.CanAddOption && !poll.Poll.IsClosed ? Visibility.Visible : Visibility.Collapsed;
            Votes.Text = poll.Poll.TotalVoterCount > 0
                ? Locale.Declension(poll.Poll.Type is PollTypeQuiz ? "Answer" : "Vote", poll.Poll.TotalVoterCount)
                : poll.Poll.Type is PollTypeQuiz
                ? Strings.Resources.NoVotesQuiz
                : Strings.Resources.NoVotes;

            if (poll.Poll.Type is PollTypeRegular reg)
            {
                Type.Text = poll.Poll.IsClosed ? Strings.Resources.FinalResults : poll.Poll.IsAnonymous ? Strings.Resources.AnonymousPoll : Strings.Resources.PublicPoll;
                View.Visibility = results && poll.Poll.TotalVoterCount > 0 && poll.Poll.CanGetVoters ? Visibility.Visible : Visibility.Collapsed;
                Submit.Visibility = canVote && poll.Poll.AllowsMultipleAnswers ? Visibility.Visible : Visibility.Collapsed;
                Explanation.Visibility = Visibility.Collapsed;
            }
            else if (poll.Poll.Type is PollTypeQuiz quiz)
            {
                Type.Text = poll.Poll.IsClosed ? Strings.Resources.FinalResults : poll.Poll.IsAnonymous ? Strings.Resources.AnonymousQuizPoll : Strings.Resources.QuizPoll;
                View.Visibility = results && poll.Poll.TotalVoterCount > 0 && poll.Poll.CanGetVoters ? Visibility.Visible : Visibility.Collapsed;
                Submit.Visibility = Visibility.Collapsed;
                Explanation.Visibility = results && !string.IsNullOrEmpty(quiz.Explanation?.Text) ? Visibility.Visible : Visibility.Collapsed;
            }

            Votes.Visibility = View.Visibility == Visibility.Collapsed && Submit.Visibility == Visibility.Collapsed ? Visibility.Visible : Visibility.Collapsed;

            Submit.IsEnabled = false;
            while (Options.Children.Count > orderedOptions.Count)
                Options.Children.RemoveAt(Options.Children.Count - 1);
            for (int i = 0; i < orderedOptions.Count; i++)
            {
                var button = i < Options.Children.Count ? (PollOptionControl)Options.Children[i] : new PollOptionControl();
                button.Click -= Option_Click;
                button.Checked -= Option_Toggled;
                button.Unchecked -= Option_Toggled;
                button.UpdatePollOption(poll.Poll, orderedOptions[i]);
                if (poll.Poll.Type is PollTypeRegular && poll.Poll.AllowsMultipleAnswers)
                {
                    button.Checked += Option_Toggled;
                    button.Unchecked += Option_Toggled;
                }
                else button.Click += Option_Click;
                if (i >= Options.Children.Count) Options.Children.Add(button);
            }

            RecentVoters.Children.Clear();

            foreach (var sender in poll.Poll.RecentVoterIds)
            {
                if (!(sender is MessageSenderUser userSender))
                {
                    continue;
                }

                var user = message.ProtoService.GetUser(userSender.UserId);
                if (user == null)
                {
                    continue;
                }

                var picture = new ProfilePicture();
                picture.Source = PlaceholderHelper.GetUser(message.ProtoService, user, 16);
                picture.Width = 16;
                picture.Height = 16;

                if (RecentVoters.Children.Count > 0)
                {
                    picture.Margin = new Thickness(-6, -1, 0, 0);
                }
                else
                {
                    picture.Margin = new Thickness(0, -1, 0, 0);
                }

                RecentVoters.Children.Add(picture);
            }
        }

        private void TimeoutTimer_Tick()
        {
            var poll = _message?.Content as MessagePoll;
            if (poll == null)
            {
                StopTimeoutTimer();
                return;
            }

            var now = DateTime.Now.ToTimestamp();

            var diff = poll.Poll.CloseDate - now;
            if (diff > 0)
            {
                Timeout.Text = TimeSpan.FromSeconds(diff).ToString("m\\:ss");
            }
            else
            {
                StopTimeoutTimer();
                TimeoutLabel.Visibility = Visibility.Collapsed;
            }
        }

        public bool IsValid(MessageContent content, bool primary)
        {
            return content is MessagePoll;
        }

        private async void Option_Click(object sender, RoutedEventArgs e)
        {
            if (_message?.SchedulingState != null)
            {
                await MessagePopup.ShowAsync(Strings.Resources.MessageScheduledVote, Strings.Resources.AppName, Strings.Resources.OK);
                return;
            }

            var button = sender as PollOptionControl;
            if (button == null || button.IsChecked == null)
            {
                return;
            }

            var option = button.Tag as PollOption;
            if (option == null)
            {
                return;
            }

            var poll = _message?.Content as MessagePoll;
            if (poll == null)
            {
                return;
            }

            if (await ShowCountryRestrictionFeedbackAsync(poll.Poll))
                return;

            _message.Delegate.VotePoll(_message, new[] { option });
        }

        private async Task<bool> ShowCountryRestrictionFeedbackAsync(Poll poll)
        {
            if (!(poll?.VoteRestrictionReason is PollVoteRestrictionReasonCountryRestricted))
                return false;

            await MessagePopup.ShowAsync(BuildCountryRestrictionMessage(poll.CountryCodes), Strings.Resources.AppName, Strings.Resources.OK);
            return true;
        }

        internal static string BuildCountryRestrictionMessage(IEnumerable<string> countryCodes)
        {
            var countryNames = (countryCodes ?? Enumerable.Empty<string>())
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Select(code =>
                {
                    try
                    {
                        return new RegionInfo(code.Trim()).DisplayName;
                    }
                    catch (ArgumentException)
                    {
                        return code.Trim().ToUpperInvariant();
                    }
                })
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Distinct(StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            return countryNames.Count == 0
                ? Strings.Resources.PollCountryVoteRestrictedUnknown
                : string.Format(Strings.Resources.PollCountryVoteRestricted, string.Join(", ", countryNames));
        }

        private bool _addingOption;
        private async void AddOption_Click(object sender, RoutedEventArgs e)
        {
            if (_addingOption || !(_message?.Content is MessagePoll poll) || !poll.CanAddOption || poll.Poll.IsClosed) return;
            var message = _message;
            _addingOption = true;
            try
            {
                var dialog = new InputDialog { Title = Strings.Resources.AddAnOption, PrimaryButtonText = Strings.Resources.OK, SecondaryButtonText = Strings.Resources.Cancel };
                if (await dialog.ShowQueuedAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(dialog.Text)) return;
                var response = await message.ProtoService.SendAsync(new AddPollOption(message.ChatId, message.Id,
                    new InputPollOption(new FormattedText(dialog.Text.Trim(), new TextEntity[0]), null)));
                if (response is Error error && ReferenceEquals(_message, message))
                    await MessagePopup.ShowAsync(error.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            catch (Exception ex)
            {
                if (ReferenceEquals(_message, message))
                    await MessagePopup.ShowAsync(ex.Message, Strings.Resources.AppName, Strings.Resources.OK);
            }
            finally { _addingOption = false; }
        }

        private void Option_Toggled(object sender, RoutedEventArgs e)
        {
            Submit.IsEnabled = false;

            foreach (PollOptionControl button in Options.Children)
            {
                if (button.IsChecked == true && button.Tag is PollOption option)
                {
                    Submit.IsEnabled = true;
                }
            }
        }

        private async void Submit_Click(object sender, RoutedEventArgs e)
        {
            var options = new List<PollOption>();

            foreach (PollOptionControl button in Options.Children)
            {
                if (button.IsChecked == true && button.Tag is PollOption option)
                {
                    options.Add(option);
                }
            }

            var poll = _message?.Content as MessagePoll;
            if (poll == null)
            {
                return;
            }

            if (await ShowCountryRestrictionFeedbackAsync(poll.Poll))
                return;

            _message.Delegate.VotePoll(_message, options);
        }

        private void View_Click(object sender, RoutedEventArgs e)
        {
            _message.Delegate.OpenMedia(_message, null);
        }

        private void Explanation_Click(object sender, RoutedEventArgs e)
        {
            var poll = _message?.Content as MessagePoll;
            if (poll == null)
            {
                return;
            }

            var quiz = poll.Poll.Type as PollTypeQuiz;
            if (quiz == null)
            {
                return;
            }

            Window.Current.ShowTeachingTip(Explanation, quiz.Explanation, TeachingTipPlacementMode.TopLeft);
        }
    }
}
