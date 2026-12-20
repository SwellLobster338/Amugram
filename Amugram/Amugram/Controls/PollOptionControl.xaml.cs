using System;
using System.Linq;
using Telegram.Td.Api;
using Amugram.Common;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;
using Windows.System;

namespace Amugram.Controls
{
    public sealed partial class PollOptionControl : ToggleButton
    {
        private bool _allowToggle;
        private int _thumbnailGeneration;
        private BitmapImage _thumbnailSource;
        private RoutedEventHandler _thumbnailImageOpenedHandler;
        private ExceptionRoutedEventHandler _thumbnailImageFailedHandler;
        private Uri _pollMediaLinkUri;

        public PollOptionControl()
        {
            InitializeComponent();
            Loaded += PollOptionControl_Loaded;
            Unloaded += PollOptionControl_Unloaded;
        }

        public void UpdatePollOption(Poll poll, PollOption option)
        {
            var results = PollPresentation.ShowResults(poll);
            var canVote = PollPresentation.CanVote(poll);
            var correct = poll.Type is PollTypeQuiz quiz && quiz.CorrectOptionIds.Contains(PollPresentation.AnswerIndex(poll, option));
            var votePercentage = Math.Max(0, Math.Min(100, option.VotePercentage));

            this.IsThreeState = !canVote;
            this.IsChecked = canVote ? new bool?(option.IsChosen && poll.AllowsMultipleAnswers) : null;
            this.Tag = option;

            _allowToggle = poll.Type is PollTypeRegular && poll.AllowsMultipleAnswers && canVote;

            Ellipse.Opacity = results || option.IsBeingChosen ? 0 : 1;

            var resultRowHeight = results ? 4 : 0;
            if (OptionLayout.RowDefinitions[1].Height.Value != resultRowHeight)
            {
                OptionLayout.RowDefinitions[1].Height = new GridLength(resultRowHeight);
            }

            Percentage.Visibility = results ? Visibility.Visible : Visibility.Collapsed;
            Percentage.Text = $"{votePercentage}%";

            var voteLabel = Locale.Declension(poll.Type is PollTypeQuiz ? "Answer" : "Vote", option.VoterCount);
            ToolTipService.SetToolTip(Percentage, results ? voteLabel : null);

            TextBlockHelper.SetFormattedText(Text, option.Text);
            var mediaLabel = UpdateMediaPresentation(option);

            Zero.Visibility = results && votePercentage == 0 ? Visibility.Visible : Visibility.Collapsed;

            Votes.Maximum = 100;
            Votes.Value = results ? votePercentage : 0;
            Votes.Visibility = results ? Visibility.Visible : Visibility.Collapsed;

            LoadingVisualization.IsActive = option.IsBeingChosen;

            Tick.Visibility = (results && correct) || option.IsChosen ? Visibility.Visible : Visibility.Collapsed;

            if (option.IsChosen && poll.Type is PollTypeQuiz && !correct)
            {
                VisualStateManager.GoToState(LayoutRoot, "Wrong", false);
            }
            else
            {
                VisualStateManager.GoToState(LayoutRoot, "Normal", false);
            }

            var optionText = option.Text?.Text ?? string.Empty;
            var accessibleText = string.IsNullOrEmpty(mediaLabel) ? optionText : $"{mediaLabel}, {optionText}";
            AutomationProperties.SetName(this, results
                ? $"{accessibleText}, {voteLabel}, {votePercentage}%"
                : accessibleText);
        }

        private string UpdateMediaPresentation(PollOption option)
        {
            var generation = ++_thumbnailGeneration;
            ClearMediaThumbnail();

            MediaThumbnail.Visibility = Visibility.Collapsed;
            MediaGlyph.Visibility = Visibility.Visible;
            VideoBadge.Visibility = Visibility.Collapsed;
            MediaPreviewHost.Visibility = Visibility.Collapsed;

            File thumbnail = null;
            string mediaLabel = null;
            _pollMediaLinkUri = null;
            MediaLinkButton.Visibility = Visibility.Collapsed;
            if (option.Media is PollMediaPhoto photoMedia)
            {
                mediaLabel = Strings.Resources.AttachPhoto;
                MediaGlyph.Symbol = Symbol.Pictures;
                if (photoMedia.Photo?.Sizes != null && photoMedia.Photo.Sizes.Count > 0)
                {
                    thumbnail = photoMedia.Photo.GetSmall()?.Photo;
                }
            }
            else if (option.Media is PollMediaVideo videoMedia)
            {
                mediaLabel = Strings.Resources.AttachVideo;
                MediaGlyph.Symbol = Symbol.Video;
                VideoBadge.Visibility = Visibility.Visible;
                thumbnail = videoMedia.Video?.Thumbnail?.File;

                // Win10 Mobile's stock BitmapImage decoder does not reliably handle WebP.
                // Keep the video glyph visible instead of attempting a costly conversion.
                if (videoMedia.Video?.Thumbnail?.Format is ThumbnailFormatWebp)
                {
                    thumbnail = null;
                }
            }
            else if (option.Media is PollMediaAnimation)
            {
                mediaLabel = Strings.Resources.AttachGif;
                MediaGlyph.Symbol = Symbol.Play;
            }
            else if (option.Media is PollMediaAudio)
            {
                mediaLabel = Strings.Resources.AttachMusic;
                MediaGlyph.Symbol = Symbol.MusicInfo;
            }
            else if (option.Media is PollMediaDocument)
            {
                mediaLabel = Strings.Resources.AttachDocument;
                MediaGlyph.Symbol = Symbol.Document;
            }
            else if (option.Media is PollMediaLink linkMedia)
            {
                mediaLabel = Strings.Resources.LinkPreview;
                MediaGlyph.Symbol = Symbol.Link;
                _pollMediaLinkUri = ParsePollMediaLinkUri(linkMedia.Url);
                MediaLinkButton.Visibility = _pollMediaLinkUri == null ? Visibility.Collapsed : Visibility.Visible;
                MediaLinkButton.IsTabStop = _pollMediaLinkUri != null;
                AutomationProperties.SetName(MediaLinkButton,
                    Strings.Resources.LinkPreview + ", " + (option.Text?.Text ?? string.Empty));
            }
            else if (option.Media is PollMediaLocation || option.Media is PollMediaVenue)
            {
                mediaLabel = Strings.Resources.AttachLocation;
                MediaGlyph.Symbol = Symbol.MapPin;
            }
            else if (option.Media is PollMediaSticker)
            {
                mediaLabel = Strings.Resources.AttachSticker;
                MediaGlyph.Symbol = Symbol.Emoji;
            }

            if (mediaLabel == null)
            {
                return null;
            }

            MediaPreviewHost.Visibility = Visibility.Visible;
            if (thumbnail != null && thumbnail.Local?.IsDownloadingCompleted == true &&
                !string.IsNullOrWhiteSpace(thumbnail.Local.Path) &&
                !thumbnail.Local.Path.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) &&
                System.IO.File.Exists(thumbnail.Local.Path) && IsLoaded)
            {
                try
                {
                    var bitmap = new BitmapImage
                    {
                        DecodePixelWidth = 72,
                        DecodePixelHeight = 72,
                        DecodePixelType = DecodePixelType.Logical
                    };

                    _thumbnailSource = bitmap;
                    _thumbnailImageOpenedHandler = (sender, args) => PollOptionThumbnail_ImageOpened(bitmap, generation);
                    _thumbnailImageFailedHandler = (sender, args) => PollOptionThumbnail_ImageFailed(bitmap, generation);
                    bitmap.ImageOpened += _thumbnailImageOpenedHandler;
                    bitmap.ImageFailed += _thumbnailImageFailedHandler;
                    MediaThumbnail.Source = bitmap;
                    bitmap.UriSource = new System.Uri("file:///" + thumbnail.Local.Path.Replace("\\", "/"));
                }
                catch
                {
                    ClearMediaThumbnail();
                }
            }

            return mediaLabel;
        }

        private bool IsCurrentThumbnail(BitmapImage bitmap, int generation)
        {
            return generation == _thumbnailGeneration &&
                ReferenceEquals(_thumbnailSource, bitmap) &&
                ReferenceEquals(MediaThumbnail.Source, bitmap);
        }

        private void PollOptionThumbnail_ImageOpened(BitmapImage bitmap, int generation)
        {
            if (!IsCurrentThumbnail(bitmap, generation)) return;

            MediaThumbnail.Visibility = Visibility.Visible;
            MediaGlyph.Visibility = Visibility.Collapsed;
        }

        private void PollOptionThumbnail_ImageFailed(BitmapImage bitmap, int generation)
        {
            if (!IsCurrentThumbnail(bitmap, generation)) return;

            ClearMediaThumbnail();
            MediaThumbnail.Visibility = Visibility.Collapsed;
            MediaGlyph.Visibility = Visibility.Visible;
        }

        private void ClearMediaThumbnail()
        {
            if (_thumbnailSource != null)
            {
                if (_thumbnailImageOpenedHandler != null)
                {
                    _thumbnailSource.ImageOpened -= _thumbnailImageOpenedHandler;
                }

                if (_thumbnailImageFailedHandler != null)
                {
                    _thumbnailSource.ImageFailed -= _thumbnailImageFailedHandler;
                }
            }

            _thumbnailSource = null;
            _thumbnailImageOpenedHandler = null;
            _thumbnailImageFailedHandler = null;
            MediaThumbnail.Source = null;
        }

        private void PollOptionControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (Tag is PollOption option)
            {
                UpdateMediaPresentation(option);
            }
        }

        private void PollOptionControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _thumbnailGeneration++;
            _pollMediaLinkUri = null;
            ClearMediaThumbnail();
            MediaLinkButton.Visibility = Visibility.Collapsed;
            MediaThumbnail.Visibility = Visibility.Collapsed;
            MediaGlyph.Visibility = Visibility.Visible;
        }

        internal static Uri ParsePollMediaLinkUri(string value)
        {
            Uri uri;
            if (string.IsNullOrWhiteSpace(value) || !Uri.TryCreate(value.Trim(), UriKind.Absolute, out uri))
            {
                return null;
            }

            if ((!string.Equals(uri.Scheme, "http", StringComparison.OrdinalIgnoreCase) &&
                 !string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) ||
                string.IsNullOrWhiteSpace(uri.Host) || !string.IsNullOrEmpty(uri.UserInfo))
            {
                return null;
            }

            return uri;
        }

        private async void MediaLinkButton_Click(object sender, RoutedEventArgs e)
        {
            var uri = _pollMediaLinkUri;
            if (uri == null)
            {
                return;
            }

            try
            {
                await Launcher.LaunchUriAsync(uri);
            }
            catch
            {
                // Invalid or unavailable external targets must not interfere with voting.
            }
        }

        private void MediaLinkButton_PointerPressed(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            e.Handled = true;
        }

        private void MediaLinkButton_PointerReleased(object sender, Windows.UI.Xaml.Input.PointerRoutedEventArgs e)
        {
            e.Handled = true;
        }

        protected override void OnToggle()
        {
            if (!_allowToggle)
            {
                return;
            }

            base.OnToggle();
        }

        private Visibility ConvertCheckMark(bool? check)
        {
            return check == true ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
