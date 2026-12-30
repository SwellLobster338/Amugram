using System.Collections.Generic;
using Telegram.Td.Api;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.ViewModels;
using Amugram.ViewModels.Delegates;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace Amugram.Views.Popups
{
    public sealed partial class PollResultsPopup : ContentPopup
    {
        private readonly IProtoService _protoService;
        private readonly IMessageDelegate _delegate;
        private readonly Poll _poll;

        public Visibility ResultsVisibility => _poll.CanSeeResults && _poll.TotalVoterCount > 0 ? Visibility.Visible : Visibility.Collapsed;
        public Visibility ResultsUnavailableVisibility => _poll.CanSeeResults ? Visibility.Collapsed : Visibility.Visible;
        public Visibility ResultsEmptyVisibility => _poll.CanSeeResults && _poll.TotalVoterCount == 0 ? Visibility.Visible : Visibility.Collapsed;
        public string ResultsUnavailableText => Strings.Resources.Unavailable;
        public string ResultsEmptyText => _poll.Type is PollTypeQuiz ? Strings.Resources.NoVotesQuiz : Strings.Resources.NoVotes;

        public PollResultsPopup(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator, IMessageDelegate delegato, long chatId, long messageId, Poll poll)
        {
            _poll = poll;
            InitializeComponent();

            _protoService = protoService;
            _delegate = delegato;

            Title.Text = Strings.Resources.PollResults;
            Subtitle.Text = Locale.Declension(poll.Type is PollTypeQuiz ? "Answer" : "Vote", poll.TotalVoterCount);
            TextBlockHelper.SetFormattedText(Question, poll.Question);

            PrimaryButtonText = Strings.Resources.OK;

            var options = new List<PollResultViewModel>();
            foreach (var option in poll.Options)
            {
                options.Add(new PollResultViewModel(chatId, messageId, poll, option, protoService, cacheService, settingsService, aggregator));
            }

            Repeater.ItemsSource = options;
        }

        private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
        }

        private void ContentDialog_SecondaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
        {
        }

        private void OnElementPrepared(Microsoft.UI.Xaml.Controls.ItemsRepeater sender, Microsoft.UI.Xaml.Controls.ItemsRepeaterElementPreparedEventArgs args)
        {
            var item = sender.ItemsSourceView.GetAt(args.Index);
            if (item is PollVoter voter)
            {
                var button = args.Element as Button;
                var content = button.Content as Grid;

                var title = content.Children[1] as TextBlock;
                var user = voter.VoterId is MessageSenderUser senderUser ? _protoService.GetUser(senderUser.UserId) : null;
                var chat = voter.VoterId is MessageSenderChat senderChat ? _protoService.GetChat(senderChat.ChatId) : null;
                title.Text = user != null ? user.GetFullName() : chat?.Title ?? Strings.Resources.HiddenName;

                var timestamp = content.Children[2] as TextBlock;
                timestamp.Text = voter.Date > 0 ? System.DateTimeOffset.FromUnixTimeSeconds(voter.Date).LocalDateTime.ToString("g") : string.Empty;
                timestamp.Visibility = voter.Date > 0 ? Visibility.Visible : Visibility.Collapsed;
                var photo = content.Children[0] as ProfilePicture;
                photo.Source = user != null ? PlaceholderHelper.GetUser(_protoService, user, 36)
                    : chat != null ? PlaceholderHelper.GetChat(_protoService, chat, 36) : null;

                button.Tag = voter;
                button.Click -= User_Click;
                button.Click += User_Click;
            }
            else if (item is PollResultViewModel option)
            {
                var headered = args.Element as HeaderedControl;
                headered.Header = $"{option.Text} — {option.VotePercentage}%";
                headered.Footer = Locale.Declension(option.Type is PollTypeQuiz ? "Answer" : "Vote", option.VoterCount);
                headered.Visibility = option.VoterCount > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private void User_Click(object sender, RoutedEventArgs e)
        {
            if (sender is Button button && button.Tag is PollVoter voter)
            {
                if (voter.VoterId is MessageSenderUser user) _delegate.OpenUser(user.UserId);
                else if (voter.VoterId is MessageSenderChat chat) _delegate.OpenChat(chat.ChatId);
                Hide();
            }
        }
    }

    public class PollResultViewModel : TLViewModelBase
    {
        private readonly long _chatId;
        private readonly long _messageId;
        private readonly Poll _poll;
        private readonly PollOption _option;

        private int _offset;
        private int _remaining;
        private readonly HashSet<(bool IsChat, long Id)> _seenVoters = new HashSet<(bool, long)>();

        public PollResultViewModel(long chatId, long messageId, Poll poll, PollOption option, IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
            : base(protoService, cacheService, settingsService, aggregator)
        {
            _chatId = chatId;
            _messageId = messageId;
            _poll = poll;
            _option = option;

            Items = new MvxObservableCollection<PollVoter>();
            LoadMoreCommand = new RelayCommand(LoadMoreExecute);

            if (_option.VoterCount > 0) LoadMoreExecute();
        }

        public string Text => _option.Text.Text;
        public int VotePercentage => _option.VotePercentage;
        public int VoterCount => _option.VoterCount;

        public PollType Type => _poll.Type;

        public MvxObservableCollection<PollVoter> Items { get; private set; }

        public RelayCommand LoadMoreCommand { get; }
        private bool _loading;
        private bool _hasLoadError;

        public Visibility LoadingVisibility => _loading && !_hasLoadError ? Visibility.Visible : Visibility.Collapsed;
        public Visibility LoadErrorVisibility => _hasLoadError ? Visibility.Visible : Visibility.Collapsed;

        private async void LoadMoreExecute()
        {
            if (_loading) return;
            _loading = true;
            _hasLoadError = false;
            RaisePropertyChanged(() => LoadingVisibility);
            RaisePropertyChanged(() => LoadErrorVisibility);
            RaisePropertyChanged(() => LoadMoreLabel);
            try
            {
                var limit = _option.VoterCount <= 15 ? 15 : 10;
                limit = _offset > 0 ? 50 : limit;

                var response = await ProtoService.SendAsync(new GetPollVoters(_chatId, _messageId, PollPresentation.AnswerIndex(_poll, _option), _offset, limit));
                if (response is PollVoters voters)
                {
                    if (voters.Voters == null || (voters.Voters.Count == 0 && voters.TotalCount > _offset))
                        throw new System.InvalidOperationException();
                    foreach (var voter in voters.Voters)
                    {
                        if (voter.VoterId is MessageSenderUser user)
                        {
                            if (_seenVoters.Add((false, user.UserId))) Items.Add(voter);
                        }
                        else if (voter.VoterId is MessageSenderChat chat)
                        {
                            if (_seenVoters.Add((true, chat.ChatId))) Items.Add(voter);
                        }
                        else if (voter.VoterId != null)
                        {
                            Items.Add(voter);
                        }
                    }
                    _offset += voters.Voters.Count;
                    _remaining = voters.Voters.Count == 0 ? 0 : System.Math.Max(0, voters.TotalCount - _offset);
                    RaisePropertyChanged(() => LoadMoreLabel);
                    RaisePropertyChanged(() => LoadMoreVisibility);
                }
                else if (response is Error)
                {
                    _remaining = System.Math.Max(1, _option.VoterCount - _offset);
                    _hasLoadError = true;
                    RaisePropertyChanged(() => LoadMoreLabel);
                    RaisePropertyChanged(() => LoadMoreVisibility);
                    RaisePropertyChanged(() => LoadErrorVisibility);
                }
                else
                {
                    throw new System.InvalidOperationException();
                }
            }
            catch (System.Exception)
            {
                _remaining = System.Math.Max(1, _option.VoterCount - _offset);
                _hasLoadError = true;
                RaisePropertyChanged(() => LoadMoreLabel);
                RaisePropertyChanged(() => LoadMoreVisibility);
                RaisePropertyChanged(() => LoadErrorVisibility);
            }
            finally
            {
                _loading = false;
                RaisePropertyChanged(() => LoadingVisibility);
            }
        }

        public string LoadMoreLabel
        {
            get
            {
                if (_hasLoadError) return Strings.Resources.Retry;
                if (_remaining > 0)
                {
                    return Locale.Declension("ShowVotes", _remaining);
                }

                return null;
            }
        }

        public Visibility LoadMoreVisibility
        {
            get
            {
                return _remaining > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }
}
