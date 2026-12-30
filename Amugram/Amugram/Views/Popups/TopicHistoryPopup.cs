using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.Services.Factories;
using Amugram.Controls;
using Amugram.Controls.Gallery;
using Amugram.ViewModels;
using Amugram.ViewModels.Gallery;
using Windows.Storage;
using Windows.Storage.Pickers;
using TdExtensions = Amugram.Common.TdExtensions;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Markup;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Amugram.Views.Popups
{
    public sealed class TopicHistoryPopup : ModernFeaturePopup, IHandle<UpdateNewMessage>, IHandle<UpdateMessageSendSucceeded>, IHandle<UpdateMessageSendFailed>, IHandle<UpdateMessageContent>, IHandle<UpdateMessageInteractionInfo>, IHandle<UpdateDeleteMessages>
    {
        private readonly DirectMessagesChatTopic _direct;
        private readonly Chat _subscriberChat;
        private readonly Action<long, long> _openMessage;
        private readonly ListView _items = new ListView { SelectionMode = ListViewSelectionMode.None, IsItemClickEnabled = true };
        private readonly Grid _body = new Grid();
        private readonly List<Message> _messages = new List<Message>();
        private readonly TextBox _search = new TextBox { PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText357"), MinHeight = 44, Padding = new Thickness(12, 6, 12, 6) };
        private long _from;
        private bool _end;
        private bool _loading;
        private string _query = "";
        private StorageFile _attachment;
        private bool _asDocument;
        private bool _sending;
        private Message _replyTarget;
        private Action<Message> _setReply;
        private int _generation;
        private bool _scrollAttached;
        private IEventAggregator _aggregator;
        private readonly HashSet<long> _reactionRequests = new HashSet<long>();
        [Windows.UI.Xaml.Data.Bindable]
        public sealed class HistoryRow
        {
            public Message Message { get; set; }
            public RelayCommand ReplyCommand { get; set; }
            public string ReplyLabel { get; set; }
            public Visibility ReplyVisibility { get; set; }
            public string Text { get; set; }
            public string Context { get; set; }
            public Visibility ContextVisibility { get; set; }
            public string ReactionsSummary { get; set; }
            public Visibility ReactionsVisibility { get; set; }
            public IList<HistoryReaction> Reactions { get; set; }
            public Visibility ReactionButtonsVisibility { get; set; }
            public string ReplyQuote { get; set; }
            public Visibility ReplyQuoteVisibility { get; set; }
            public string Footer { get; set; }
            public FormattedText Formatted { get; set; }
            public HorizontalAlignment Alignment { get; set; }
            public ImageSource Thumbnail { get; set; }
            public Visibility ThumbnailVisibility { get; set; }
        }

        [Windows.UI.Xaml.Data.Bindable]
        public sealed class HistoryReaction
        {
            public FormattedText Formatted { get; set; }
            public Message Message { get; set; }
            public ReactionType Type { get; set; }
            public bool IsChosen { get; set; }
            public string Label { get; set; }
            public RelayCommand Command { get; set; }
        }

        public TopicHistoryPopup(IProtoService service, DirectMessagesChatTopic topic, string title, Action<long, long> openMessage)
            : this(service, title, openMessage)
        {
            _direct = topic;
            Composer(topic.ChatId, new MessageTopicDirectMessages(topic.Id), topic.CanSendUnpaidMessages);
        }

        public TopicHistoryPopup(IProtoService service, Chat chat, string title, Action<long, long> openMessage)
            : this(service, title, openMessage)
        {
            _subscriberChat = chat ?? throw new ArgumentNullException(nameof(chat));
            Composer(chat.Id, null, false);
        }

        private void Composer(long chatId, MessageTopic topicId, bool unpaid)
        {
            var input = new TextBox { PlaceholderText = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText358"), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap };
            input.MaxHeight = 120;
            var selected = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var composer = new MobileStackPanel { ItemSpacing = 6, Margin = new Thickness(12) };
            var replyLabel = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxLines = 2, TextTrimming = TextTrimming.CharacterEllipsis };
            var cancelReply = new Button { Content = new SymbolIcon(Symbol.Cancel), MinWidth = 44, MinHeight = 44 };
            Compact(cancelReply, Symbol.Cancel);
            var replyBar = new Grid { Visibility = Visibility.Collapsed };
            replyBar.ColumnDefinitions.Add(new ColumnDefinition()); replyBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(cancelReply, 1); replyBar.Children.Add(replyLabel); replyBar.Children.Add(cancelReply);
            composer.Children.Add(replyBar);
            _setReply = message =>
            {
                if (_sending || IsClosed) return;
                _replyTarget = message;
                replyBar.Visibility = message == null ? Visibility.Collapsed : Visibility.Visible;
                replyLabel.Text = message == null ? "" : message.Content.GetCaption()?.Text ?? ModernMessageHelper.Summary(message.Content) ?? message.Content.GetType().Name.Replace("Message", "");
            };
            cancelReply.Click += (s, e) => _setReply(null);
            composer.Children.Add(selected);
            Func<bool, Task> pick = async asDocument =>
            {
                if (_sending || IsClosed) return;
                try
                {
                var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.PicturesLibrary };
                foreach (var extension in asDocument ? new[] { "*" } : new[] { ".jpg", ".jpeg", ".png", ".mp4" }) picker.FileTypeFilter.Add(extension);
                var file = await picker.PickSingleFileAsync();
                if (!IsClosed && file != null) { _attachment = file; _asDocument = asDocument; selected.Text = file.Name; }
                }
                catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; }
            };
            var attach = new Button { Content = new SymbolIcon(Symbol.Attach), MinWidth = 48, MinHeight = 48 };
            Compact(attach, Symbol.Attach);
            var menu = new MenuFlyout();
            var media = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText359"), Icon = new SymbolIcon(Symbol.Pictures) };
            var document = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText360"), Icon = new SymbolIcon(Symbol.Document) };
            var clear = new MenuFlyoutItem { Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText361"), Icon = new SymbolIcon(Symbol.Cancel) };
            media.Click += async (s, e) => await pick(false); document.Click += async (s, e) => await pick(true);
            clear.Click += (s, e) => { if (!_sending) { _attachment = null; selected.Text = ""; } };
            menu.Items.Add(media); menu.Items.Add(document); menu.Items.Add(clear); attach.Flyout = menu;
            var send = Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText362"), async () =>
            {
                if (_sending || (string.IsNullOrWhiteSpace(input.Text) && _attachment == null)) return;
                _sending = true; input.IsEnabled = false; attach.IsEnabled = false;
                try
                {
                    var chat = await Request(new GetChat(chatId)) as Chat;
                    var cost = !unpaid && chat?.Type is ChatTypeSupergroup group ? Service.GetSupergroup(group.SupergroupId)?.PaidMessageStarCount ?? 0 : 0;
                    if (cost > 0 && await MessagePopup.ShowAsync(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText363") + cost + "?", Title, Strings.Resources.OK, Strings.Resources.Cancel) != ContentDialogResult.Primary) return;
                    if (IsClosed) return;
                    var caption = ModernMessageHelper.Text(input.Text.Trim());
                    InputMessageContent content;
                    if (_attachment == null) content = TdExtensions.CreateLegacyInputMessageText(caption, false, false);
                    else
                    {
                        var factory = TLContainer.Current.Resolve<IMessageFactory>(Service.SessionId);
                        var prepared = _asDocument ? await factory.CreateDocumentAsync(_attachment, true)
                            : _attachment.FileType.Equals(".mp4", StringComparison.OrdinalIgnoreCase) ? await factory.CreateVideoAsync(_attachment, false, false)
                            : await factory.CreatePhotoAsync(_attachment, false);
                        if (prepared == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText364"));
                        content = prepared.Delegate(prepared.InputFile, caption);
                    }
                    if (IsClosed) return;
                    var options = TdExtensions.CreateLegacyMessageSendOptions(false, false, null); options.PaidMessageStarCount = cost;
                    var reply = _replyTarget == null ? null : TdExtensions.CreateLegacyReplyTo(_replyTarget.Id);
                    var response = await Request(new SendMessage(chatId, topicId, reply, options, null, content)) as Message;
                    if (response?.SendingState is MessageSendingStateFailed failed) throw new InvalidOperationException(failed.Error?.Message ?? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText365"));
                    if (response == null) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText366"));
                    if (IsClosed) return;
                    input.Text = ""; _attachment = null; selected.Text = ""; _replyTarget = null;
                    replyBar.Visibility = Visibility.Collapsed; replyLabel.Text = "";
                    ++_generation; _from = 0; _end = false; _messages.Clear(); await LoadAsync();
                }
                finally { _sending = false; if (!IsClosed) { input.IsEnabled = true; attach.IsEnabled = true; } }
            });
            Panel.Children.Remove(send); Compact(send, Symbol.Send);
            send.Style = Application.Current.Resources["AccentButtonStyle"] as Style;
            var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(input, 1); Grid.SetColumn(send, 2); line.Children.Add(attach); line.Children.Add(input); line.Children.Add(send);
            composer.Children.Add(line); Grid.SetRow(composer, 2); _body.Children.Add(composer);
        }

        private TopicHistoryPopup(IProtoService service, string title, Action<long, long> openMessage) : base(service, title)
        {
            _openMessage = openMessage;
            _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); _body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); _body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var header = new MobileStackPanel { ItemSpacing = 6, Margin = new Thickness(12) };
            var line = new Grid(); line.ColumnDefinitions.Add(new ColumnDefinition()); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Windows.UI.Xaml.Automation.AutomationProperties.SetName(_search, _search.PlaceholderText);
            var search = Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText367"), async () => { ++_generation; _query = _search.Text.Trim(); _from = 0; _end = false; _messages.Clear(); await LoadAsync(); });
            var refresh = Action(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText368"), async () => { ++_generation; _query = ""; _search.Text = ""; _from = 0; _end = false; _messages.Clear(); await LoadAsync(); });
            Panel.Children.Remove(search); Panel.Children.Remove(refresh); Panel.Children.Remove(Status);
            Compact(search, Symbol.Find); Compact(refresh, Symbol.Refresh);
            Grid.SetColumn(search, 1); Grid.SetColumn(refresh, 2); line.Children.Add(_search); line.Children.Add(search); line.Children.Add(refresh); header.Children.Add(line); header.Children.Add(Status);
            _body.Children.Add(header); Grid.SetRow(_items, 1); _body.Children.Add(_items);
            _items.ItemTemplate = (DataTemplate)XamlReader.Load("<DataTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:common='using:Amugram.Common'><Border Background='{ThemeResource SystemControlBackgroundListLowBrush}' CornerRadius='8' Padding='12' Margin='0,4' HorizontalAlignment='{Binding Alignment}'><StackPanel><TextBlock Text='{Binding Context}' Visibility='{Binding ContextVisibility}' FontSize='12' Foreground='{ThemeResource SystemControlHighlightAccentBrush}' TextTrimming='CharacterEllipsis' Margin='0,0,0,3'/><Image Source='{Binding Thumbnail}' Visibility='{Binding ThumbnailVisibility}' Height='144' MaxWidth='320' Stretch='UniformToFill' HorizontalAlignment='Left'/><TextBlock Text='{Binding ReplyQuote}' Visibility='{Binding ReplyQuoteVisibility}' TextWrapping='WrapWholeWords' MaxLines='2' FontSize='12' Opacity='0.75' TextTrimming='CharacterEllipsis' Margin='0,4,0,0'/><TextBlock common:TextBlockHelper.FormattedText='{Binding Formatted}' TextWrapping='Wrap' Margin='0,4,0,0'/><ScrollViewer HorizontalScrollMode='Enabled' VerticalScrollMode='Disabled' HorizontalScrollBarVisibility='Hidden' VerticalScrollBarVisibility='Disabled' IsTabStop='False'><ItemsControl ItemsSource='{Binding Reactions}' Visibility='{Binding ReactionButtonsVisibility}' Margin='0,4,0,0'><ItemsControl.ItemsPanel><ItemsPanelTemplate><StackPanel Orientation='Horizontal'/></ItemsPanelTemplate></ItemsControl.ItemsPanel><ItemsControl.ItemTemplate><DataTemplate><Button Command='{Binding Command}' Tag='{Binding}' AutomationProperties.Name='{Binding Label}' MinHeight='44' MinWidth='48' Padding='8,2' Margin='0,0,4,0'><TextBlock common:TextBlockHelper.FormattedText='{Binding Formatted}'/></Button></DataTemplate></ItemsControl.ItemTemplate></ItemsControl></ScrollViewer><Button Content='{Binding ReplyLabel}' Command='{Binding ReplyCommand}' Visibility='{Binding ReplyVisibility}' MinHeight='44' HorizontalAlignment='Left'/><TextBlock Text='{Binding Footer}' FontSize='12' Opacity='0.6' Margin='0,6,0,0'/></StackPanel></Border></DataTemplate>");
            _items.ItemClick += async (s, e) => await OpenMessageAsync(((HistoryRow)e.ClickedItem).Message);
            _items.Loaded += (s, e) =>
            {
                if (_scrollAttached) return;
                var viewer = FindScroll(_items); if (viewer == null) return;
                _scrollAttached = true;
                viewer.ViewChanged += async (sender, args) =>
                {
                    if (!args.IsIntermediate && viewer.VerticalOffset < 160) { try { await LoadAsync(); } catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; } }
                };
            };
            Content = _body;
            Closed += (s, e) => { ++_generation; _attachment = null; _aggregator?.Unsubscribe(this); _items.ItemsSource = null; };
            Opened += async (s, e) =>
            {
                _aggregator = TLContainer.Current.Resolve<IEventAggregator>(Service.SessionId); _aggregator?.Unsubscribe(this); _aggregator?.Subscribe(this);
                try { await LoadAsync(); }
                catch (Exception ex) { if (!IsClosed) Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText228") + ex.Message; }
            };
        }

        private async Task LoadAsync()
        {
            if (_loading || _end || IsClosed) return;
            _loading = true;
            var generation = _generation;
            try
            {
                System.Collections.Generic.IList<Message> page;
                if (_query.Length > 0)
                {
                    var chatId = _direct?.ChatId ?? _subscriberChat.Id;
                    var found = await Request(new SearchChatMessages(chatId, _direct != null ? (MessageTopic)new MessageTopicDirectMessages(_direct.Id) : null, _query, null, _from, 0, 40, null)) as FoundChatMessages;
                    page = found?.Messages;
                }
                else
                {
                    var result = await Request(_direct != null ? (Function)new GetDirectMessagesChatTopicHistory(_direct.ChatId, _direct.Id, _from, 0, 40)
                        : new GetChatHistory(_subscriberChat.Id, _from, 0, 40, false)) as Messages;
                    page = result?.MessagesValue;
                }
                if (IsClosed || generation != _generation || page == null) return;
                var added = 0;
                foreach (var message in page)
                    if (message != null && !_messages.Any(x => x.Id == message.Id)) { _messages.Add(message); ++added; }
                if (page.Count > 0) _from = page.Where(x => x != null).Select(x => x.Id).DefaultIfEmpty(_from).Min();
                _end = added == 0;
                Status.Text = _end ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText369") : string.Empty;
                Render();
            }
            finally { _loading = false; if (!IsClosed && generation != _generation) await LoadAsync(); }
        }

        private static ScrollViewer FindScroll(DependencyObject element)
        {
            if (element is ScrollViewer scroll) return scroll;
            for (var i = 0; i < Windows.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(element); i++)
            {
                var found = FindScroll(Windows.UI.Xaml.Media.VisualTreeHelper.GetChild(element, i));
                if (found != null) return found;
            }
            return null;
        }

        private void Render()
        {
            if (IsClosed) return;
            var rows = new List<HistoryRow>();
            foreach (var message in _messages.OrderBy(x => x.Id))
            {
                var caption = message.Content.GetCaption();
                var text = caption?.Text ?? ModernMessageHelper.Summary(message.Content) ?? message.Content.GetType().Name.Replace("Message", "");
                if (!string.IsNullOrEmpty(_search.Text) && text.IndexOf(_search.Text, StringComparison.CurrentCultureIgnoreCase) < 0) continue;
                var state = message.SendingState is MessageSendingStateFailed failed ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText370") + failed.Error.Message
                    : message.SendingState is MessageSendingStatePending ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText371") : "";
                var kind = message.Content is MessagePhoto ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText372") : message.Content is MessageVideo ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText373") : message.Content is MessageDocument ? Amugram.Services.LocaleService.Current.GetString("Additional.BackportText374") : "";
                var thumbnail = GetCachedMediaThumbnail(message);
                var context = CreateContextText(Service, message);
                var reactions = CreateReactionsSummary(message.InteractionInfo);
                var reactionButtons = CreateReactionButtons(message);
                var replyQuote = CreateReplyQuote(message);
                rows.Add(new HistoryRow { Message = message, ReplyLabel = Strings.Resources.Reply, ReplyVisibility = message.SendingState == null ? Visibility.Visible : Visibility.Collapsed, ReplyCommand = message.SendingState == null ? new RelayCommand(() => _setReply?.Invoke(message)) : null, Text = kind + text, Context = context, ContextVisibility = string.IsNullOrEmpty(context) ? Visibility.Collapsed : Visibility.Visible, ReactionsSummary = reactions, ReactionsVisibility = string.IsNullOrEmpty(reactions) ? Visibility.Collapsed : Visibility.Visible, Reactions = reactionButtons, ReactionButtonsVisibility = reactionButtons.Count == 0 ? Visibility.Collapsed : Visibility.Visible, ReplyQuote = replyQuote, ReplyQuoteVisibility = string.IsNullOrEmpty(replyQuote) ? Visibility.Collapsed : Visibility.Visible, Formatted = CreateDisplayText(kind, caption, text), Footer = DateTimeOffset.FromUnixTimeSeconds(message.Date).LocalDateTime.ToString("g") + state, Alignment = message.IsOutgoing ? HorizontalAlignment.Right : HorizontalAlignment.Left, Thumbnail = thumbnail, ThumbnailVisibility = thumbnail == null ? Visibility.Collapsed : Visibility.Visible });
            }
            var viewer = FindScroll(_items);
            var bottom = viewer != null && viewer.ScrollableHeight - viewer.VerticalOffset < 80;
            var anchor = (_items.Items.FirstOrDefault() as HistoryRow)?.Message.Id;
            var first = _items.Items.Count == 0;
            _items.ItemsSource = rows;
            if ((first || bottom) && rows.Count > 0) _items.ScrollIntoView(rows[rows.Count - 1]);
            else if (anchor != null && rows.Count > 0 && rows[0].Message.Id != anchor) _items.ScrollIntoView(rows.FirstOrDefault(x => x.Message.Id == anchor));
            if (rows.Count == 0) Status.Text = Amugram.Services.LocaleService.Current.GetString("Additional.BackportText375");
        }
        private static FormattedText CreateDisplayText(string prefix, FormattedText caption, string plainText)
        {
            var captionText = caption?.Text;
            var value = (prefix ?? string.Empty) + (plainText ?? string.Empty);
            if (caption == null || string.IsNullOrEmpty(captionText) || caption.Entities == null || caption.Entities.Count == 0)
                return new FormattedText(value, new TextEntity[0]);

            var entities = new List<TextEntity>();
            foreach (var entity in caption.Entities)
            {
                if (entity == null || entity.Type == null || entity.Offset < 0 || entity.Length <= 0 || entity.Offset > captionText.Length - entity.Length) continue;
                // Keep link text readable, but don't add live Hyperlinks inside a row whose tap opens the message media.
                if (entity.Type is TextEntityTypeTextUrl || entity.Type is TextEntityTypeUrl) continue;
                entities.Add(new TextEntity((prefix ?? string.Empty).Length + entity.Offset, entity.Length, entity.Type));
            }
            return new FormattedText(value, entities);
        }
        private static string CreateContextText(IProtoService service, Message message)
        {
            if (service == null || message == null) return string.Empty;
            if (message.ForwardInfo != null)
            {
                var title = service.GetTitle(message.ForwardInfo);
                if (!string.IsNullOrWhiteSpace(title))
                    return string.Format(Amugram.Services.LocaleService.Current.GetString("Additional.TopicHistoryForwardContext"), title);
            }
            return string.Empty;
        }
        private static string CreateReactionsSummary(MessageInteractionInfo interactionInfo)
        {
            var reactions = interactionInfo?.Reactions?.Reactions;
            if (reactions == null || reactions.Count == 0) return string.Empty;

            var summary = new List<string>(6);
            foreach (var reaction in reactions)
            {
                var symbol = ReactionSymbol(reaction?.Type);
                if (reaction == null || reaction.TotalCount <= 0 || string.IsNullOrEmpty(symbol)) continue;
                summary.Add(symbol + " " + reaction.TotalCount);
                if (summary.Count == 6) break;
            }
            return string.Join("  ·  ", summary);
        }
        private IList<HistoryReaction> CreateReactionButtons(Message message)
        {
            var result = new List<HistoryReaction>();
            var reactions = message?.InteractionInfo?.Reactions?.Reactions;
            if (reactions == null) return result;
            foreach (var reaction in reactions)
            {
                var symbol = ReactionSymbol(reaction?.Type);
                if (reaction == null || reaction.TotalCount <= 0 || string.IsNullOrEmpty(symbol)) continue;
                result.Add(new HistoryReaction
                {
                    Message = message,
                    Type = reaction.Type,
                    IsChosen = reaction.IsChosen,
                    Label = (reaction.IsChosen ? "✓ " : "") + symbol + "  " + reaction.TotalCount,
                    Formatted = ReactionText(reaction.Type, reaction.IsChosen, reaction.TotalCount),
                    Command = new RelayCommand(() => ToggleReaction(message, reaction.Type, reaction.IsChosen))
                });
                if (result.Count == 6) break;
            }
            return result;
        }
        private static string ReactionSymbol(ReactionType type)
        {
            if (type is ReactionTypeEmoji emoji) return emoji.Emoji;
            if (type is ReactionTypeCustomEmoji custom && custom.CustomEmojiId != 0) return "★";
            return string.Empty;
        }
        private static FormattedText ReactionText(ReactionType type, bool chosen, int count)
        {
            var prefix = chosen ? "✓ " : "";
            var symbol = ReactionSymbol(type);
            var entities = new List<TextEntity>();
            if (type is ReactionTypeCustomEmoji custom && custom.CustomEmojiId != 0)
                entities.Add(new TextEntity(prefix.Length, symbol.Length, new TextEntityTypeCustomEmoji(custom.CustomEmojiId)));
            return new FormattedText(prefix + symbol + "  " + count, entities);
        }

        private static bool SameReaction(ReactionType first, ReactionType second)
        {
            if (first is ReactionTypeEmoji a && second is ReactionTypeEmoji b)
                return string.Equals(a.Emoji, b.Emoji, StringComparison.Ordinal);
            return first is ReactionTypeCustomEmoji x && second is ReactionTypeCustomEmoji y
                && x.CustomEmojiId == y.CustomEmojiId;
        }
        private void ToggleReaction(Message message, ReactionType type, bool isChosen)
        {
            ToggleReactionAsync(message, type, isChosen);
        }

        private async void ToggleReactionAsync(Message message, ReactionType type, bool isChosen)
        {
            if (message == null || string.IsNullOrEmpty(ReactionSymbol(type)) || IsClosed || !BelongsToChat(message)) return;
            var current = _messages.FirstOrDefault(x => x.Id == message.Id && BelongsToChat(x));
            if (current == null || !_reactionRequests.Add(current.Id)) return;

            var loadedReaction = current.InteractionInfo?.Reactions?.Reactions?.FirstOrDefault(x => x != null
                && x.TotalCount > 0 && SameReaction(x.Type, type));
            if (loadedReaction == null)
            {
                _reactionRequests.Remove(current.Id);
                return;
            }
            if (loadedReaction.IsChosen != isChosen)
            {
                _reactionRequests.Remove(current.Id);
                return;
            }

            var generation = _generation;
            try
            {
                var response = loadedReaction.IsChosen
                    ? await Service.SendAsync(new RemoveMessageReaction(current.ChatId, current.Id, loadedReaction.Type))
                    : await Service.SendAsync(new AddMessageReaction(current.ChatId, current.Id, loadedReaction.Type, false, true));
                if (!IsClosed && generation == _generation && response is Error error)
                    Status.Text = error.Message;
            }
            catch (Exception ex)
            {
                if (!IsClosed && generation == _generation) Status.Text = ex.Message;
            }
            finally { _reactionRequests.Remove(current.Id); }
        }
        private static string CreateReplyQuote(Message message)
        {
            var quote = (message?.ReplyTo as MessageReplyToMessage)?.Quote?.Text?.Text;
            if (string.IsNullOrWhiteSpace(quote)) return string.Empty;
            if (quote.Length > 160) quote = quote.Substring(0, 159) + "…";
            return string.Format(Amugram.Services.LocaleService.Current.GetString("Additional.TopicHistoryReplyQuote"), quote);
        }
        private ImageSource GetCachedMediaThumbnail(Message message)
        {
            if (message == null) return null;
            File file = null;
            var photo = (message.Content as MessagePhoto)?.Photo;
            var photoSize = photo?.GetSmall();
            if (photoSize != null) file = photoSize.Photo;
            // TdExtensions.GetThumbnail maps video and animation messages to their existing TDLib thumbnail files.
            else file = TdExtensions.GetThumbnail(message)?.File;
            if (file == null || !file.Local.IsDownloadingCompleted || string.IsNullOrEmpty(file.Local.Path)) return null;
            return new BitmapImage(new Uri(file.Local.Path, UriKind.Absolute)) { DecodePixelWidth = 320, DecodePixelType = DecodePixelType.Logical };
        }
        private bool BelongsToChat(Message message)
        {
            return message != null && message.ChatId == (_direct?.ChatId ?? _subscriberChat.Id)
                && (_direct == null || message.TopicId is MessageTopicDirectMessages topic && topic.DirectMessagesChatTopicId == _direct.Id);
        }
        private async void UpdateHistory(System.Action change)
        {
            try { await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => { if (!IsClosed) { change(); Render(); } }); }
            catch { }
        }
        private async void UpdateHistoryIf(System.Func<bool> change)
        {
            try { await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Normal, () => { if (!IsClosed && change()) Render(); }); }
            catch { }
        }
        public void Handle(UpdateNewMessage update)
        {
            if (BelongsToChat(update.Message)) UpdateHistory(() => { if (!_messages.Any(x => x.Id == update.Message.Id)) _messages.Add(update.Message); });
        }
        public void Handle(UpdateMessageSendSucceeded update)
        {
            if (BelongsToChat(update.Message)) UpdateHistory(() => { _messages.RemoveAll(x => x.Id == update.OldMessageId || x.Id == update.Message.Id); _messages.Add(update.Message); });
        }
        public void Handle(UpdateMessageSendFailed update)
        {
            if (BelongsToChat(update.Message)) UpdateHistory(() => { _messages.RemoveAll(x => x.Id == update.OldMessageId || x.Id == update.Message.Id); _messages.Add(update.Message); });
        }
        public void Handle(UpdateMessageContent update)
        {
            if (update.ChatId == (_direct?.ChatId ?? _subscriberChat.Id)) UpdateHistory(() => { var message = _messages.FirstOrDefault(x => x.Id == update.MessageId); if (message != null) message.Content = update.NewContent; });
        }
        public void Handle(UpdateMessageInteractionInfo update)
        {
            if (update == null || update.ChatId != (_direct?.ChatId ?? _subscriberChat?.Id)) return;
            UpdateHistoryIf(() =>
            {
                var message = _messages.FirstOrDefault(x => x.Id == update.MessageId && BelongsToChat(x));
                if (message == null) return false;
                message.InteractionInfo = update.InteractionInfo;
                return true;
            });
        }
        public void Handle(UpdateDeleteMessages update)
        {
            if (update.IsPermanent && update.ChatId == (_direct?.ChatId ?? _subscriberChat.Id)) UpdateHistory(() => _messages.RemoveAll(x => update.MessageIds.Contains(x.Id)));
        }
        private async Task OpenMessageAsync(Message message)
        {
                    try
                    {
                        if (message.Content is MessagePhoto || message.Content is MessageVideo || message.Content is MessageAnimation)
                            await GalleryView.GetForCurrentView().ShowAsync(new SingleGalleryViewModel(Service, TLContainer.Current.Resolve<IEventAggregator>(Service.SessionId), new GalleryMessage(Service, message)), () => _items);
                        else if (message.Content is MessageDocument document)
                        {
                            if (Service.GetChat(message.ChatId)?.HasProtectedContent == true || !message.CanBeSaved) throw new InvalidOperationException(Amugram.Services.LocaleService.Current.GetString("Additional.BackportText376"));
                            var file = await Service.GetFileAsync(document.Document.DocumentValue);
                            if (!IsClosed && file != null) await Windows.System.Launcher.LaunchFileAsync(file);
                        }
                        else if (message.Content is MessageStory story) await StoryPreviewWindow.ShowAsync(Service, story.StoryPosterChatId, story.StoryId);
                        else if (_openMessage != null) _openMessage(message.ChatId, message.Id);
                    }
                    catch (Exception ex) { if (!IsClosed) Status.Text = ex.Message; }
        }
    }
}
