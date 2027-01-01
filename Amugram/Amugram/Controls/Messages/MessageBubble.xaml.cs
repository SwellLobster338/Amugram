using Microsoft.UI.Xaml.Controls;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls.Messages.Content;
using Amugram.Converters;
using Amugram.Services;
using Amugram.ViewModels;
using Windows.Foundation;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Text;
using Windows.UI.ViewManagement;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Hosting;
using Windows.UI.Xaml.Media;
using Point = Windows.Foundation.Point;

namespace Amugram.Controls.Messages
{
    public sealed partial class MessageBubble : StackPanel
    {
        private MessageViewModel _message;
        private Run _plainTextRun;
        private LineBreak _plainTextBreak;

        private bool _placeholder;
        private bool _placeholderVertical;
        private double _maxWidth;

        private string _query;
        private long _revealedSpoilerMessageId;

        public MessageBubble()
        {
            Loaded += OnBubbleLoaded;
            InitializeComponent();
        }

        private void OnBubbleLoaded(object sender, RoutedEventArgs args)
        {
            if (Resources.Source == null || !Resources.Source.OriginalString.EndsWith("/OutgoingOverride.xaml", StringComparison.Ordinal))
                return;

            Theme.Current?.RegisterOutgoingResources(Resources);
            // The nested UserControl can resolve ThemeResource against the app
            // dictionary before the outgoing template supplies its resources.
            // Light media deliberately has no bubble background. Restoring the
            // outgoing brush here paints a rectangle behind stickers when a
            // recycled row loads after its light visual state was applied.
            var content = _message?.GeneratedContent ?? _message?.Content;
            var lightMedia = content is MessageSticker || content is MessageDice ||
                content is MessageVideoNote || content is MessageBigEmoji;
            if (!lightMedia && !(ContentPanel.Background is LinearGradientBrush))
                ContentPanel.Background = GetBrush("MessageBackgroundBrush");
            Message.Foreground = GetBrush("MessageForegroundBrush");
            Footer.Foreground = Footer.Stroke = GetBrush("MessageSubtleLabelBrush");
            ApplyReplyColors();
        }

        private void ApplyReplyColors()
        {
            if (Reply != null && Resources.ContainsKey("MessageForegroundBrush"))
                Reply.ApplyBubbleColors(GetBrush("MessageForegroundBrush"), GetBrush("MessageSubtleForegroundBrush"),
                    GetBrush("MessageHeaderForegroundBrush"), GetBrush("MessageHeaderBorderBrush"));
        }
        public void UpdateQuery(string text)
        {
            _query = text;
        }

        public void UpdateKnockout(double top, double bottom)
        {
            var gradient = ContentPanel.Background as LinearGradientBrush;
            if (gradient == null)
            {
                ContentPanel.Background = gradient = new LinearGradientBrush();
                //gradient.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0xF0, 0xFD, 0xDF), Offset = 0 });
                //gradient.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0xFF, 0xF8, 0xEA, 0x8F), Offset = 1 });
                gradient.GradientStops.Add(new GradientStop { Color =Color.FromArgb(0xff, 0xea, 0x27, 0x39), Offset = 0d / 6d });
                gradient.GradientStops.Add(new GradientStop { Color =Color.FromArgb(0xff, 0xdb, 0x3a, 0xd2), Offset = 1d / 6d });
                gradient.GradientStops.Add(new GradientStop { Color =Color.FromArgb(0xff, 0x30, 0x51, 0xe3), Offset = 2d / 6d });
                gradient.GradientStops.Add(new GradientStop { Color =Color.FromArgb(0xff, 0x49, 0xc5, 0xed), Offset = 3d / 6d });
                gradient.GradientStops.Add(new GradientStop { Color =Color.FromArgb(0xff, 0x80, 0xc8, 0x64), Offset = 4d / 6d });
                gradient.GradientStops.Add(new GradientStop { Color =Color.FromArgb(0xff, 0xfc, 0xde, 0x65), Offset = 5d / 6d });
                gradient.GradientStops.Add(new GradientStop { Color =Color.FromArgb(0xff, 0xfc, 0x96, 0x4d), Offset = 6d / 6d });
            }

            gradient.StartPoint = new Point(0, top);
            gradient.EndPoint = new Point(0, bottom);
        }

#if DEBUG || AMUGRAM_DIAGNOSTICS
        // UI-thread only. The caller resets these counters at the start of a navigation
        // and reads them once after the first populated render opportunity.
        private static readonly long[] _diagnosticPhaseTicks = new long[8];
        private static int _diagnosticUpdates;
        private static readonly long[] _diagnosticContentTicks = new long[3];

        private static void RecordDiagnosticPhase(int phase, ref long started)
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp();
            _diagnosticPhaseTicks[phase] += now - started;
            started = now;
            if (phase == 7) _diagnosticUpdates++;
        }

        internal static void ResetDiagnosticUpdateTiming()
        {
            Array.Clear(_diagnosticPhaseTicks, 0, _diagnosticPhaseTicks.Length);
            _diagnosticUpdates = 0;
            Array.Clear(_diagnosticContentTicks, 0, _diagnosticContentTicks.Length);
        }

        internal static string GetDiagnosticUpdateTiming()
        {
            var frequency = System.Diagnostics.Stopwatch.Frequency;
            string[] names = { "attach", "header", "reply", "content", "spoiler", "interaction", "footer", "markup" };
            var result = new StringBuilder(" updates=").Append(_diagnosticUpdates);
            for (int i = 0; i < names.Length; i++)
                result.Append(' ').Append(names[i]).Append("Ms=").Append(_diagnosticPhaseTicks[i] * 1000L / frequency);
            string[] contentNames = { "layout", "text", "media" };
            for (int i = 0; i < contentNames.Length; i++)
                result.Append(" content.").Append(contentNames[i]).Append("Ms=").Append(_diagnosticContentTicks[i] * 1000L / frequency);
            return result.ToString();
        }
#endif
        public void UpdateMessage(MessageViewModel message)
        {
            _message = message;
            Tag = message;

            if (message != null)
            {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                var phaseStarted = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
                UpdateAttach(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(0, ref phaseStarted);
#endif
                UpdateMessageHeader(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(1, ref phaseStarted);
#endif
                UpdateMessageReply(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(2, ref phaseStarted);
#endif
                UpdateMessageContent(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(3, ref phaseStarted);
#endif
                var content = message.GeneratedContent ?? message.Content;
                if (content is MessageVideoNote || content is MessageSticker ||
                    content is MessageDice || content is MessageBigEmoji)
                {
                    // Floating media has no speech bubble to establish its
                    // edge. A reply can be wider than the media itself.
                    Media.HorizontalAlignment = message.IsOutgoing
                        ? HorizontalAlignment.Right
                        : HorizontalAlignment.Left;
                }
                else
                {
                    Media.HorizontalAlignment = HorizontalAlignment.Stretch;
                }
                UpdateMediaSpoiler(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(4, ref phaseStarted);
#endif
                UpdateMessageInteractionInfo(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(5, ref phaseStarted);
#endif

                Footer.UpdateMessage(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(6, ref phaseStarted);
#endif
                UpdateMarkup(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                RecordDiagnosticPhase(7, ref phaseStarted);
#endif
            }
            else
            {
                _plainTextRun = null;
                _plainTextBreak = null;
                Span.Inlines.Clear();
                HideMessageBlocks();
                Media.Child = null;
                if (ReactionsScroll != null)
                {
                    ReactionsPanel.Children.Clear();
                    ReactionsPanel.Visibility = Visibility.Collapsed;
                    ReactionsScroll.Visibility = Visibility.Collapsed;
                }
                Markup?.Update(null, null);
            }

            if (_highlight != null)
            {
                _highlight.StopAnimation("Opacity");
                _highlight.Opacity = 0;
            }
        }

        public string GetAutomationName()
        {
            if (_message == null)
            {
                return null;
            }

            return UpdateAutomation(_message);
        }

        public string UpdateAutomation(MessageViewModel message)
        {
            var chat = message.GetChat();
            var content = message.GeneratedContent ?? message.Content;
            
            var title = string.Empty;
            var senderBot = false;

            if (message.IsSaved())
            {
                title = message.ProtoService.GetTitle(message.ForwardInfo);
            }
            else if (chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup supergroup && !supergroup.IsChannel)
            {
                if (message.IsOutgoing)
                {
                    title = null;
                }
                else if (message.ProtoService.TryGetUser(message.SenderId, out User senderUser))
                {
                    senderBot = senderUser.Type is UserTypeBot;
                    title = senderUser.GetFullName();
                }
                else if (message.ProtoService.TryGetChat(message.SenderId, out Chat senderChat))
                {
                    title = message.ProtoService.GetTitle(senderChat);
                }
            }

            var builder = new StringBuilder();
            if (title?.Length > 0)
            {
                builder.AppendLine($"{title}. ");
            }

            if (message.ReplyToMessage != null)
            {
                if (message.ProtoService.TryGetUser(message.ReplyToMessage.SenderId, out User replyUser))
                {
                    builder.AppendLine($"{Strings.Resources.AccDescrReplying} {replyUser.GetFullName()}. ");
                }
                else if (message.ProtoService.TryGetChat(message.ReplyToMessage.SenderId, out Chat replyChat))
                {
                    builder.AppendLine($"{Strings.Resources.AccDescrReplying} {message.ProtoService.GetTitle(replyChat)}. ");
                }
            }

            builder.Append(Automation.GetSummary(message.ProtoService, message.Get(), true));

            if (message.AuthorSignature.Length > 0)
            {
                builder.Append($"{message.AuthorSignature}, ");
            }

            if (message.EditDate != 0 && message.ViaBotUserId == 0 && !senderBot && !(message.ReplyMarkup is ReplyMarkupInlineKeyboard))
            {
                builder.Append($"{Strings.Resources.EditedMessage}, ");
            }

            var date = string.Format(Strings.Resources.TodayAtFormatted, BindConvert.Current.ShortTime.Format(Utils.UnixTimestampToDateTime(message.Date)));
            if (message.IsOutgoing)
            {
                builder.Append(string.Format(Strings.Resources.AccDescrSentDate, date));
            }
            else
            {
                builder.Append(string.Format(Strings.Resources.AccDescrReceivedDate, date));
            }

            builder.Append(". ");

            var maxId = 0L;
            if (chat != null)
            {
                maxId = chat.LastReadOutboxMessageId;
            }

            if (message.SendingState is MessageSendingStateFailed)
            {
            }
            else if (message.SendingState is MessageSendingStatePending)
            {
            }
            else if (message.Id <= maxId)
            {
                builder.Append(Strings.Resources.AccDescrMsgRead);
            }
            else
            {
                builder.Append(Strings.Resources.AccDescrMsgUnread);
            }

            builder.Append(".");

            return builder.ToString();
        }

        public void UpdateAttach(MessageViewModel message, bool wide = false)
        {
            //var topLeft = 15d;
            //var topRight = 15d;
            //var bottomRight = 15d;
            //var bottomLeft = 15d;
            var radius = SettingsService.Current.Appearance.BubbleRadius;
            var small = radius < 4 ? radius : 4;

            var topLeft = radius;
            var topRight = radius;
            var bottomRight = radius;
            var bottomLeft = radius;

            if (message.IsOutgoing && !message.IsChannelPost && !wide)
            {
                if (message.IsFirst && message.IsLast)
                {
                }
                else if (message.IsFirst)
                {
                    bottomRight = small;
                }
                else if (message.IsLast)
                {
                    topRight = small;
                }
                else
                {
                    topRight = small;
                    bottomRight = small;
                }
            }
            else
            {
                if (message.IsFirst && message.IsLast)
                {
                }
                else if (message.IsFirst)
                {
                    bottomLeft = small;
                }
                else if (message.IsLast)
                {
                    topLeft = small;
                }
                else
                {
                    topLeft = small;
                    bottomLeft = small;
                }
            }

            var content = message.GeneratedContent ?? message.Content;
            if (message.ReplyMarkup is ReplyMarkupInlineKeyboard)
            {
                if (content is MessageSticker || content is MessageDice || content is MessageVideoNote || content is MessageBigEmoji)
                {
                    ContentPanel.CornerRadius = new CornerRadius();
                }
                else
                {
                    ContentPanel.CornerRadius = new CornerRadius(topLeft, topRight, small, small);
                }

                if (Markup != null)
                {
                    Markup.CornerRadius = new CornerRadius(small, small, bottomRight, bottomLeft);
                }
            }
            else if (content is MessageSticker || content is MessageDice || content is MessageVideoNote || content is MessageBigEmoji)
            {
                ContentPanel.CornerRadius = new CornerRadius();
            }
            else
            {
                ContentPanel.CornerRadius = new CornerRadius(topLeft, topRight, bottomRight, bottomLeft);
            }

            Margin = new Thickness(0, message.IsFirst ? 2 : 1, 0, message.IsLast ? 2 : 1);


            //UpdateMessageContent(message, true);
        }

        public void UpdateMessageReply(MessageViewModel message)
        {
            if (Reply == null && message.ReplyToMessageId != 0 && message.ReplyToMessageState != ReplyToMessageState.Hidden)
            {
                FindName("Reply");
            }

            if (Reply != null)
            {
                ApplyReplyColors();
                Reply.UpdateMessageReply(message);
            }
        }

        public void UpdateMessageHeader(MessageViewModel message)
        {
            // Member badges are only used for group/saved-message headers.
            // Avoid constructing their Border and TextBlock for private chat rows.
            if (AdminBadge == null && message != null)
            {
                var chatType = message.GetChat()?.Type;
                if (message.IsSaved() || (chatType is ChatTypeBasicGroup || chatType is ChatTypeSupergroup))
                    FindName(nameof(AdminBadge));
            }

            var paragraph = HeaderParagraph;
            var admin = AdminLabel;
            var parent = Header;

            paragraph.Inlines.Clear();
            // Message bubbles are recycled. Invalidate the old holder before
            // detaching it so an outstanding emoji load cannot update a new row.
            if (HeaderEmojiStatusHost.Child is ContentControl oldStatus)
                oldStatus.Tag = null;
            HeaderEmojiStatusHost.Child = null;
            HeaderEmojiStatusHost.Visibility = Visibility.Collapsed;
            HeaderNamePanel.Margin = new Thickness(0);
            Grid.SetRow(HeaderNamePanel, 0);
            if (ForwardPhoto != null) Grid.SetRow(ForwardPhoto, 0);
            if (ForwardContextLabel != null)
            {
                ForwardContextLabel.Text = string.Empty;
                ForwardContextLabel.Visibility = Visibility.Collapsed;
            }

            if (ForwardPhoto != null)
            {
                ForwardPhoto.Visibility = Visibility.Collapsed;
                HeaderLabel.Margin = new Thickness(0, 0, 0, 2);
            }

            if (message == null)
            {
                return;
            }

            var chat = message.GetChat();
            var content = message.GeneratedContent ?? message.Content;

            var singleLargeEmoji = SettingsService.Current.IsLargeEmojiEnabled && content is MessageText mt && MayContainEmoji(mt.Text.Text) && Emoji.TryCountEmojis(mt.Text.Text, out int emojiCount, 3) && emojiCount > 0;
            var sticker = content is MessageSticker;
            var light = singleLargeEmoji || sticker || content is MessageDice || content is MessageVideoNote || content is MessageBigEmoji;
            var shown = false;

            if (!light && message.IsFirst && !message.IsOutgoing && !message.IsChannelPost && (chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup))
            {
                if (message.IsSaved())
                {
                    var title = string.Empty;
                    var foreground = default(SolidColorBrush);

                    if (message.ForwardInfo?.Origin is MessageOriginUser fromUser)
                    {
                        title = message.ProtoService.GetUser(fromUser.SenderUserId)?.GetFullName();
                        foreground = PlaceholderHelper.GetBrush(fromUser.SenderUserId);
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
                    {
                        title = message.ProtoService.GetTitle(message.ProtoService.GetChat(fromChat.SenderChatId));
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
                    {
                        title = message.ProtoService.GetTitle(message.ProtoService.GetChat(fromChannel.ChatId));
                    }
                    else if (message.ImportInfo != null)
                    {
                        title = message.ImportInfo.SenderName;
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginHiddenUser fromHiddenUser)
                    {
                        title = fromHiddenUser.SenderName;
                    }

                    var hyperlink = new Hyperlink();
                    hyperlink.Inlines.Add(new Run { Text = title ?? string.Empty });
                    hyperlink.UnderlineStyle = UnderlineStyle.None;
                    hyperlink.Click += (s, args) => FwdFrom_Click(message);

                    if (foreground != null)
                    {
                        hyperlink.Foreground = foreground;
                    }

                    paragraph.Inlines.Add(hyperlink);
                    shown = true;
                }
                else if (message.ProtoService.TryGetUser(message.SenderId, out User senderUser))
                {
                    var hyperlink = new Hyperlink();
                    hyperlink.Inlines.Add(new Run { Text = senderUser.GetFullName() });
                    hyperlink.UnderlineStyle = UnderlineStyle.None;
                    hyperlink.Foreground = PlaceholderHelper.GetBrush(senderUser.Id);
                    hyperlink.Click += (s, args) => From_Click(message);

                    paragraph.Inlines.Add(hyperlink);
                    AppendEmojiStatus(message, senderUser, paragraph, 18);
                    shown = true;
                }
                else if (message.ProtoService.TryGetChat(message.SenderId, out Chat senderChat))
                {
                    var hyperlink = new Hyperlink();
                    hyperlink.Inlines.Add(new Run { Text = senderChat.Title });
                    hyperlink.UnderlineStyle = UnderlineStyle.None;
                    hyperlink.Foreground = PlaceholderHelper.GetBrush(senderChat.Id);
                    hyperlink.Click += (s, args) => From_Click(message);

                    paragraph.Inlines.Add(hyperlink);
                    AppendEmojiStatus(message, senderChat, paragraph, 18);
                    shown = true;
                }
            }
            else if (!light && message.IsChannelPost && chat.Type is ChatTypeSupergroup && message.ForwardInfo == null)
            {
                var hyperlink = new Hyperlink();
                hyperlink.Inlines.Add(new Run { Text = message.ProtoService.GetTitle(chat) });
                hyperlink.UnderlineStyle = UnderlineStyle.None;
                //hyperlink.Foreground = Convert.Bubble(message.ChatId);
                hyperlink.Click += (s, args) => From_Click(message);

                paragraph.Inlines.Add(hyperlink);
                AppendEmojiStatus(message, chat, paragraph, 18);
                shown = false;
            }
            else if (!light && message.IsFirst && message.IsSaved())
            {
                var title = string.Empty;
                var foreground = default(SolidColorBrush);

                if (message.ForwardInfo?.Origin is MessageOriginUser fromUser)
                {
                    title = message.ProtoService.GetUser(fromUser.SenderUserId)?.GetFullName();
                    foreground = PlaceholderHelper.GetBrush(fromUser.SenderUserId);
                }
                else if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
                {
                    title = message.ProtoService.GetTitle(message.ProtoService.GetChat(fromChat.SenderChatId));
                }
                else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
                {
                    title = message.ProtoService.GetTitle(message.ProtoService.GetChat(fromChannel.ChatId));
                }
                else if (message.ImportInfo != null)
                {
                    title = message.ImportInfo.SenderName;
                }
                else if (message.ForwardInfo?.Origin is MessageOriginHiddenUser fromHiddenUser)
                {
                    title = fromHiddenUser.SenderName;
                }

                var hyperlink = new Hyperlink();
                hyperlink.Inlines.Add(new Run { Text = title ?? string.Empty });
                hyperlink.UnderlineStyle = UnderlineStyle.None;
                hyperlink.Click += (s, args) => FwdFrom_Click(message);

                if (foreground != null)
                {
                    hyperlink.Foreground = foreground;
                }

                paragraph.Inlines.Add(hyperlink);
                shown = true;
            }

            if (shown)
            {
                // Role/prefix text is rendered by AdminBadge below. Keeping it out
                // of the same TextBlock prevents it from running into the nickname
                // on the narrow Windows Phone layout.
            }

            var forward = false;
            var dedicatedForwardHeader = false;

            if (message.ForwardInfo != null && !sticker && !message.IsSaved())
            {
                var hasHeaderContent = paragraph.Inlines.Count > 0;
                if (paragraph.Inlines.Count > 0)
                {
                    paragraph.Inlines.Add(new LineBreak());
                }

                if (message.ForwardInfo.PublicServiceAnnouncementType.Length > 0)
                {
                    var type = LocaleService.Current.GetString("PsaMessage_" + message.ForwardInfo.PublicServiceAnnouncementType);
                    if (type.Length > 0)
                    {
                        paragraph.Inlines.Add(new Run { Text = type, FontWeight = FontWeights.Normal });
                    }
                    else
                    {
                        paragraph.Inlines.Add(new Run { Text = Strings.Resources.PsaMessageDefault, FontWeight = FontWeights.Normal });
                    }

                    FindName(nameof(PsaInfo));
                    PsaInfo.Visibility = Visibility.Visible;
                }
                else
                {
                    var context = string.Format(
                        LocaleService.Current.GetString("Additional.TopicHistoryForwardContext"), string.Empty).TrimEnd();
                    if (!hasHeaderContent)
                    {
                        if (ForwardContextLabel == null) FindName(nameof(ForwardContextLabel));
                        if (ForwardContextLabel != null)
                        {
                            ForwardContextLabel.Text = context;
                            ForwardContextLabel.Visibility = Visibility.Visible;
                            Grid.SetRow(HeaderNamePanel, 1);
                            // ForwardPhoto is lazy-loaded below when the origin has an
                            // avatar. It can still be null here while a recycled row
                            // is being rebound during channel scrolling.
                            if (ForwardPhoto != null) Grid.SetRow(ForwardPhoto, 1);
                            dedicatedForwardHeader = true;
                        }
                    }

                    if (!dedicatedForwardHeader)
                    {
                        paragraph.Inlines.Add(new Run { Text = context, FontWeight = FontWeights.Normal });
                        paragraph.Inlines.Add(new LineBreak());
                    }

                    if (PsaInfo != null)
                    {
                        PsaInfo.Visibility = Visibility.Collapsed;
                    }
                }

                if (message.ForwardInfo.PublicServiceAnnouncementType.Length > 0)
                {
                    paragraph.Inlines.Add(new LineBreak());
                    paragraph.Inlines.Add(new Run { Text = Strings.Resources.From + " ", FontWeight = FontWeights.Normal });
                }

                var title = string.Empty;
                var bold = true;

                if (message.ForwardInfo?.Origin is MessageOriginUser || message.ForwardInfo?.Origin is MessageOriginChat || message.ForwardInfo?.Origin is MessageOriginChannel)
                {
                    if (message.ForwardInfo?.Origin is MessageOriginUser photoUserOrigin &&
                        message.ProtoService.GetUser(photoUserOrigin.SenderUserId) is User photoUser)
                    {
                        var duplicatesVisibleSender = message.SenderId is MessageSenderUser visibleSender
                            && visibleSender.UserId == photoUserOrigin.SenderUserId;

                        if (!duplicatesVisibleSender)
                        {
                            if (ForwardPhoto == null) FindName(nameof(ForwardPhoto));
                            ForwardPhoto.Source = PlaceholderHelper.GetUser(message.ProtoService, photoUser, 22);
                            ForwardPhoto.Visibility = Visibility.Visible;
                        }
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginChat photoChatOrigin &&
                        message.ProtoService.GetChat(photoChatOrigin.SenderChatId) is Chat photoChat)
                    {
                        if (ForwardPhoto == null) FindName(nameof(ForwardPhoto));
                        ForwardPhoto.Source = PlaceholderHelper.GetChat(message.ProtoService, photoChat, 22);
                        ForwardPhoto.Visibility = Visibility.Visible;
                    }
                    else if (message.ForwardInfo?.Origin is MessageOriginChannel photoChannelOrigin &&
                        message.ProtoService.GetChat(photoChannelOrigin.ChatId) is Chat photoChannel)
                    {
                        if (ForwardPhoto == null) FindName(nameof(ForwardPhoto));
                        ForwardPhoto.Source = PlaceholderHelper.GetChat(message.ProtoService, photoChannel, 22);
                        ForwardPhoto.Visibility = Visibility.Visible;
                    }
                }

                if (message.ForwardInfo?.Origin is MessageOriginUser fromUser)
                {
                    title = message.ProtoService.GetUser(fromUser.SenderUserId)?.GetFullName();
                }
                else if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
                {
                    title = message.ProtoService.GetTitle(message.ProtoService.GetChat(fromChat.SenderChatId));
                }
                else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
                {
                    title = message.ProtoService.GetTitle(message.ProtoService.GetChat(fromChannel.ChatId));
                }
                else if (message.ImportInfo != null)
                {
                    title = message.ImportInfo.SenderName;
                }
                else if (message.ForwardInfo?.Origin is MessageOriginHiddenUser fromHiddenUser)
                {
                    title = fromHiddenUser.SenderName;
                    bold = false;
                }

                if (ForwardPhoto?.Visibility == Visibility.Visible)
                {
                    HeaderNamePanel.Margin = new Thickness(28, 0, 0, 0);
                    if (dedicatedForwardHeader)
                    {
                        Grid.SetRow(ForwardPhoto, 1);
                    }
                }

                var hyperlink = new Hyperlink();
                hyperlink.Inlines.Add(new Run { Text = title, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal });
                hyperlink.UnderlineStyle = UnderlineStyle.None;
                hyperlink.Foreground = light ? new SolidColorBrush(Colors.White) : GetBrush("MessageHeaderForegroundBrush");
                hyperlink.Click += (s, args) => FwdFrom_Click(message);

                paragraph.Inlines.Add(hyperlink);

                if (message.ForwardInfo?.Origin is MessageOriginUser forwardedUser &&
                    message.ProtoService.GetUser(forwardedUser.SenderUserId) is User forwardedStatusUser)
                {
                    AppendEmojiStatus(message, forwardedStatusUser, paragraph, 18);
                }

                if (message.ForwardInfo?.Origin is MessageOriginChannel forwardedChannel &&
                    message.ProtoService.GetChat(forwardedChannel.ChatId) is Chat forwardedChat)
                {
                    AppendEmojiStatus(message, forwardedChat, paragraph, 18);
                }

                forward = true;
            }
            else if (PsaInfo != null)
            {
                PsaInfo.Visibility = Visibility.Collapsed;
            }

            //if (message.HasViaBotId && message.ViaBot != null && !message.ViaBot.IsDeleted && message.ViaBot.HasUsername)
            var viaBot = message.ProtoService.GetUser(message.ViaBotUserId);
            if (viaBot != null && viaBot.Type is UserTypeBot && !string.IsNullOrEmpty(viaBot.GetActiveUsername()))
            {
                var hyperlink = new Hyperlink();
                hyperlink.Inlines.Add(new Run { Text = paragraph.Inlines.Count > 0 ? " via @" : "via @", FontWeight = FontWeights.Normal });
                hyperlink.Inlines.Add(new Run { Text = viaBot.GetActiveUsername() });
                hyperlink.UnderlineStyle = UnderlineStyle.None;
                hyperlink.Foreground = light ? new SolidColorBrush(Colors.White) : GetBrush("MessageHeaderForegroundBrush");
                hyperlink.Click += (s, args) => ViaBot_Click(message);

                if (paragraph.Inlines.Count > 0 && !forward)
                {
                    paragraph.Inlines.Insert(1, hyperlink);
                }
                else
                {
                    paragraph.Inlines.Add(hyperlink);
                }
            }

            if (paragraph.Inlines.Count > 0)
            {
                var title = message.Delegate.GetAdminTitle(message);
                if (admin != null && shown && !message.IsOutgoing && message.Delegate != null && !string.IsNullOrEmpty(title))
                {
                    admin.Text = title;
                    admin.Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0x34, 0xC7, 0x59));

                    if (AdminBadge != null)
                    {
                        AdminBadge.Background = new SolidColorBrush(Color.FromArgb(0x22, 0x34, 0xC7, 0x59));
                        AdminBadge.Visibility = Visibility.Visible;
                    }
                }
                else if (admin != null && shown && !message.IsChannelPost && message.SenderId is MessageSenderChat && message.ForwardInfo != null)
                {
                    // A channel identity is not an administrator rank. Keep it
                    // neutral instead of inheriting the green admin color from
                    // a recycled message bubble.
                    admin.Text = Strings.Resources.DiscussChannel;
                    admin.Foreground = new SolidColorBrush(Color.FromArgb(0xFF, 0x8E, 0x8E, 0x93));

                    if (AdminBadge != null)
                    {
                        AdminBadge.Background = new SolidColorBrush(Color.FromArgb(0x22, 0x8E, 0x8E, 0x93));
                        AdminBadge.Visibility = Visibility.Visible;
                    }
                }
                else if (admin != null)
                {
                    admin.Visibility = Visibility.Collapsed;
                    if (AdminBadge != null)
                    {
                        AdminBadge.Visibility = Visibility.Collapsed;
                    }
                }

                UpdateMemberTagAsync(message, admin, shown);

                paragraph.Inlines.Add(new Run { Text = " " });
                HeaderLabel.Visibility = Visibility.Visible;
                parent.Visibility = Visibility.Visible;
            }
            else
            {
                if (admin != null)
                {
                    admin.Visibility = Visibility.Collapsed;
                }

                HeaderLabel.Visibility = Visibility.Collapsed;
                parent.Visibility = (message.ReplyToMessageId != 0 && message.ReplyToMessageState != ReplyToMessageState.Hidden) ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private async void UpdateMemberTagAsync(MessageViewModel message, TextBlock label, bool shown)
        {
            if (!shown || label == null || message == null || message.IsOutgoing || message.IsChannelPost)
            {
                return;
            }

            var chat = message.GetChat();
            if (chat == null || !(chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup))
            {
                return;
            }

            if (!(message.SenderId is MessageSenderUser sender))
            {
                return;
            }

            // Even when the legacy administrator cache already supplied a
            // title, query the actual ChatMember. The old cache doesn't expose
            // whether a custom title belongs to the owner, which made custom
            // owner tags appear green like administrators.
            var existing = message.Delegate?.GetAdminTitle(message);

            var expectedMessage = message;
            var response = await message.ProtoService.SendAsync(
                new GetChatMember(chat.Id, new MessageSenderUser(sender.UserId)));

            if (!ReferenceEquals(_message, expectedMessage))
            {
                return;
            }

            if (response is ChatMember member)
            {
                var tag = !string.IsNullOrEmpty(member.Tag) ? member.Tag : existing;
                if (string.IsNullOrEmpty(tag))
                {
                    return;
                }

                label.Text = tag;

                Color color;
                if (member.Status is ChatMemberStatusCreator)
                {
                    // Modern Telegram owner/member-tag violet.
                    color = Color.FromArgb(0xFF, 0x65, 0x60, 0xF6);
                }
                else if (member.Status is ChatMemberStatusAdministrator)
                {
                    color = Color.FromArgb(0xFF, 0x75, 0xC8, 0x73);
                }
                else
                {
                    color = Color.FromArgb(0xFF, 0x8E, 0x8E, 0x93);
                }

                label.Foreground = new SolidColorBrush(color);
                label.Visibility = Visibility.Visible;

                if (AdminBadge != null)
                {
                    AdminBadge.Background = new SolidColorBrush(Color.FromArgb(
                        0x26,
                        color.R,
                        color.G,
                        color.B));
                    AdminBadge.Visibility = Visibility.Visible;
                }
            }
        }

        private void ViaBot_Click(MessageViewModel message)
        {
            message.Delegate.OpenViaBot(message.ViaBotUserId);
        }

        private static object GetPropertyValueCompat(object instance, string propertyName)
        {
            if (instance == null)
            {
                return null;
            }

            var typeInfo = instance.GetType().GetTypeInfo();
            while (typeInfo != null)
            {
                var property = typeInfo.GetDeclaredProperty(propertyName);
                if (property != null)
                {
                    return property.GetValue(instance);
                }

                var baseType = typeInfo.BaseType;
                typeInfo = baseType != null ? baseType.GetTypeInfo() : null;
            }

            return null;
        }

        private static long GetEmojiStatusCustomEmojiId(object owner)
        {
            // Keep message headers on the exact same compatibility path as
            // ChatCell/ProfilePage. TDLib 1.8.67 exposes ordinary emoji status
            // and upgraded-gift status through slightly different generated
            // shapes, so one shared resolver avoids the "works in profile but
            // not in chat" split.
            return CustomEmojiInlineHelper.GetEmojiStatusCustomEmojiId(owner);
        }

        private void AppendEmojiStatus(MessageViewModel message, object owner, Paragraph target, double size)
        {
            var customEmojiId = GetEmojiStatusCustomEmojiId(owner);
            if (customEmojiId == 0 || message == null || target == null)
            {
                return;
            }

            try
            {
                var holder = CustomEmojiInlineHelper.CreatePlaceholder(string.Empty, size);
                // CustomEmojiInlineHelper rejects late async results unless the
                // holder is still bound to this exact emoji. Inline message-header
                // holders used to miss this Tag, so the sticker was resolved but
                // never painted.
                holder.Tag = customEmojiId;

                var targets = new Dictionary<long, List<ContentControl>>
                {
                    [customEmojiId] = new List<ContentControl> { holder }
                };

                // InlineUIContainer overlaps the start of a no-wrap hyperlink
                // on W10M. Reserve a real grid column after the measured name.
                HeaderEmojiStatusHost.Child = holder;
                HeaderEmojiStatusHost.Visibility = Visibility.Visible;
                CustomEmojiInlineHelper.LoadAsync(message, targets, size);
            }
            catch
            {
            }
        }

        private void FwdFrom_Click(MessageViewModel message)
        {
            if (message.ForwardInfo?.Origin is MessageOriginUser fromUser)
            {
                message.Delegate.OpenUser(fromUser.SenderUserId);
            }
            else if (message.ForwardInfo?.Origin is MessageOriginChat fromChat)
            {
                message.Delegate.OpenChat(fromChat.SenderChatId, true);
            }
            else if (message.ForwardInfo?.Origin is MessageOriginChannel fromChannel)
            {
                // TODO: verify if this is sufficient
                message.Delegate.OpenChat(fromChannel.ChatId, fromChannel.MessageId);
            }
            else if (message.ForwardInfo?.Origin is MessageOriginHiddenUser fromHiddenUser)
            {
                Window.Current.ShowTeachingTip(HeaderLabel, Strings.Resources.HidAccount);
                //await MessagePopup.ShowAsync(Strings.Resources.HidAccount, Strings.Resources.AppName, Strings.Resources.OK);
            }
        }

        private void From_Click(MessageViewModel message)
        {
            if (message.ProtoService.TryGetChat(message.SenderId, out Chat senderChat))
            {
                if (senderChat.Type is ChatTypeSupergroup supergroup && supergroup.IsChannel)
                {
                    message.Delegate.OpenChat(senderChat.Id);
                }
                else
                {
                    message.Delegate.OpenChat(senderChat.Id, true);
                }
            }
            else if (message.SenderId is MessageSenderUser senderUser)
            {
                message.Delegate.OpenUser(senderUser.UserId);
            }
        }

        private void UpdateMarkup(MessageViewModel message)
        {
            if (Markup == null && message?.ReplyMarkup is ReplyMarkupInlineKeyboard)
            {
                FindName(nameof(Markup));
                // UpdateAttach may have run before the lazy panel existed.
                UpdateAttach(message);
            }
            Markup?.Update(message, message?.ReplyMarkup);
        }

        public void UpdateMessageState(MessageViewModel message)
        {
            Footer.UpdateMessageState(message);
        }

        public void UpdateMessageEdited(MessageViewModel message)
        {
            Footer.UpdateMessageEdited(message);
            UpdateMarkup(message);
        }

        public void UpdateMessageIsPinned(MessageViewModel message)
        {
            Footer.UpdateMessageIsPinned(message);
        }

        public void UpdateMessageInteractionInfo(MessageViewModel message)
        {
            var info = message.InteractionInfo?.ReplyInfo;
            if (info == null || !message.IsChannelPost)
            {
                if (Thread != null)
                {
                    Thread.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                if (Thread == null)
                {
                    FindName(nameof(Thread));
                }

                RecentRepliers.Children.Clear();

                foreach (var sender in info.RecentReplierIds)
                {
                    var picture = new ProfilePicture();
                    picture.Width = 24;
                    picture.Height = 24;
                    picture.IsEnabled = false;

                    if (message.ProtoService.TryGetUser(sender, out User user))
                    {
                        picture.Source = PlaceholderHelper.GetUser(message.ProtoService, user, 24);
                    }
                    else if (message.ProtoService.TryGetChat(sender, out Chat chat))
                    {
                        picture.Source = PlaceholderHelper.GetChat(message.ProtoService, chat, 24);
                    }

                    if (RecentRepliers.Children.Count > 0)
                    {
                        picture.Margin = new Thickness(-10, 0, 0, 0);
                    }

                    Canvas.SetZIndex(picture, -RecentRepliers.Children.Count);
                    RecentRepliers.Children.Add(picture);
                }

                ThreadGlyph.Visibility = RecentRepliers.Children.Count > 0
                    ? Visibility.Collapsed
                    : Visibility.Visible;

                ThreadLabel.Text = info.ReplyCount > 0
                    ? Locale.Declension("Comments", info.ReplyCount)
                    : Strings.Resources.LeaveAComment;

                Thread.Visibility = Visibility.Visible;
                var content = message.GeneratedContent ?? message.Content;
                var floating = content is MessageSticker || content is MessageDice || content is MessageVideoNote || content is MessageBigEmoji;
                // Floating media uses a separate comment action, like current
                // clients; a full comment bar belongs only to a normal bubble.
                Grid.SetColumn(Thread, floating ? 2 : 1);
                Grid.SetRow(Thread, floating ? 3 : 6);
                Thread.Width = floating ? 44 : double.NaN;
                Thread.Height = floating ? 44 : double.NaN;
                Thread.Margin = floating ? new Thickness(8, 0, 0, 0) : new Thickness(-10, 4, -10, -6);
                Thread.VerticalAlignment = floating ? VerticalAlignment.Bottom : VerticalAlignment.Stretch;
                Thread.HorizontalAlignment = floating ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
                Thread.HorizontalContentAlignment = floating ? HorizontalAlignment.Center : HorizontalAlignment.Stretch;
                Thread.Background = floating ? GetBrush("MessageServiceBackgroundBrush") : null;
                ThreadGlyph.Visibility = floating ? Visibility.Visible : ThreadGlyph.Visibility;
                ThreadLabel.Visibility = floating ? Visibility.Collapsed : Visibility.Visible;
                RecentRepliers.Visibility = floating ? Visibility.Collapsed : Visibility.Visible;
                ThreadArrow.Visibility = floating ? Visibility.Collapsed : Visibility.Visible;
                ThreadBody.BorderThickness = floating ? new Thickness(0) : new Thickness(0, 1, 0, 0);
                ThreadBody.Padding = floating ? new Thickness(0) : new Thickness(10, 4, 10, 4);
                Windows.UI.Xaml.Automation.AutomationProperties.SetName(Thread, ThreadLabel.Text);
            }

            UpdateMessageReactions(message);
            Footer.UpdateMessageInteractionInfo(message);
        }

        private sealed class ReactionButtonTag
        {
            public MessageViewModel Message;
            public ReactionType Type;
            public bool IsChosen;
            public bool? KeyboardWasVisible;
        }


        private void UpdateMessageReactions(MessageViewModel message)
        {
            var reactions = message?.InteractionInfo?.Reactions?.Reactions;
            if (ReactionsScroll == null && reactions != null && reactions.Count > 0)
                FindName(nameof(ReactionsScroll));

            if (ReactionsScroll != null)
            {
                ReactionsPanel.Children.Clear();
                ReactionsPanel.Visibility = Visibility.Collapsed;
                ReactionsScroll.Visibility = Visibility.Collapsed;
            }
            if (reactions == null || reactions.Count == 0)
            {
                return;
            }

            var customTargets = new Dictionary<long, List<ContentControl>>();
            var shown = 0;

            foreach (var reaction in reactions)
            {
                if (reaction == null || reaction.TotalCount <= 0 || shown >= 6)
                {
                    continue;
                }

                var accentBrush = reaction.IsChosen
                    ? GetBrush("MessageForegroundLinkBrush")
                    : GetBrush("TelegramSeparatorMediumBrush");
                var fillBrush = reaction.IsChosen
                    ? new SolidColorBrush(Color.FromArgb(0x20, 0x42, 0xA5, 0xE8))
                    : new SolidColorBrush(Color.FromArgb(0x12, 0x80, 0x80, 0x80));

                var button = new Button
                {
                    MinWidth = 0,
                    MinHeight = 0,
                    Height = 28,
                    Padding = new Thickness(0),
                    Margin = new Thickness(0, 0, 6, 0),
                    BorderThickness = new Thickness(0),
                    Background = new SolidColorBrush(Colors.Transparent),
                    HorizontalAlignment = HorizontalAlignment.Left,
                    AllowFocusOnInteraction = false,
                    IsTabStop = false,
                    Tag = new ReactionButtonTag
                    {
                        Message = message,
                        Type = reaction.Type,
                        IsChosen = reaction.IsChosen
                    }
                };

                var row = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    VerticalAlignment = VerticalAlignment.Center
                };

                if (reaction.Type is ReactionTypeEmoji emoji)
                {
                    row.Children.Add(new TextBlock
                    {
                        Text = emoji.Emoji,
                        FontFamily = App.Current.Resources["SelectedEmojiFontFamily"] as FontFamily,
                        FontSize = 16,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }
                else if (reaction.Type is ReactionTypeCustomEmoji customEmoji)
                {
                    var holder = CustomEmojiInlineHelper.CreatePlaceholder(string.Empty, 18);
                    row.Children.Add(holder);

                    if (!customTargets.TryGetValue(customEmoji.CustomEmojiId, out var holders))
                    {
                        holders = new List<ContentControl>();
                        customTargets[customEmoji.CustomEmojiId] = holders;
                    }

                    holders.Add(holder);
                }
                else
                {
                    row.Children.Add(new TextBlock
                    {
                        Text = "★",
                        FontSize = 15,
                        VerticalAlignment = VerticalAlignment.Center
                    });
                }

                row.Children.Add(new TextBlock
                {
                    Text = reaction.TotalCount.ToString(),
                    Margin = new Thickness(4, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Foreground = reaction.IsChosen
                        ? GetBrush("MessageForegroundLinkBrush")
                        : GetBrush("MessageForegroundBrush"),
                    FontSize = 13
                });

                var chrome = new Border
                {
                    CornerRadius = new CornerRadius(14),
                    Padding = new Thickness(8, 2, 8, 2),
                    BorderThickness = new Thickness(1),
                    BorderBrush = accentBrush,
                    Background = fillBrush,
                    Child = row
                };

                button.Content = chrome;
                button.PointerPressed += (s, e) =>
                {
                    if (button.Tag is ReactionButtonTag pressed)
                        pressed.KeyboardWasVisible = InputPane.GetForCurrentView().OccludedRect.Height > 0;
                };
                button.Click += ReactionButton_Click;
                ReactionsPanel.Children.Add(button);
                shown++;
            }

            if (shown > 0)
            {
                ReactionsPanel.Visibility = Visibility.Visible;
                ReactionsScroll.Visibility = Visibility.Visible;
                CustomEmojiInlineHelper.LoadAsync(message, customTargets, 18);
            }
        }

        private async void ReactionButton_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button button) || !(button.Tag is ReactionButtonTag tag) ||
                tag.Message == null || tag.Type == null)
            {
                return;
            }

            if (tag.IsChosen)
            {
                tag.Message.ProtoService.Send(
                    new RemoveMessageReaction(tag.Message.ChatId, tag.Message.Id, tag.Type));
            }
            else
            {
                tag.Message.ProtoService.Send(
                    new AddMessageReaction(tag.Message.ChatId, tag.Message.Id, tag.Type, false, true));
            }
            if (tag.KeyboardWasVisible == false)
            {
                ListViewBase target = null;
                for (var parent = VisualTreeHelper.GetParent(button); parent != null; parent = VisualTreeHelper.GetParent(parent))
                    if (parent is ListViewBase list) { target = list; break; }
                await Dispatcher.RunAsync(Windows.UI.Core.CoreDispatcherPriority.Low, () =>
                {
                    target?.Focus(Windows.UI.Xaml.FocusState.Programmatic);
                    InputPane.GetForCurrentView().TryHide();
                });
            }
        }

        public void UpdateMessageContentOpened(MessageViewModel message)
        {
            if (Media.Child is IContentWithFile content && content.IsValid(message.GeneratedContent ?? message.Content, true))
            {
                content.UpdateMessageContentOpened(message);
            }
        }

        public void UpdateMessageContent(MessageViewModel message, bool padding = false)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var contentStart = System.Diagnostics.Stopwatch.GetTimestamp();
#endif
            string display = null;

            //if (message == null || message.Media == null || message.Media is TLMessageMediaEmpty || empty)
            var content = message.GeneratedContent ?? message.Content;
            if (content is MessageText text && text.LinkPreview == null)
            {
                display = text.Text.Text;

                SetMediaMargin(new Thickness(0));
                _placeholder = true;
                var singleLargeEmoji = SettingsService.Current.IsLargeEmojiEnabled && content is MessageText mt && MayContainEmoji(mt.Text.Text) && Emoji.TryCountEmojis(mt.Text.Text, out int emojiCount, 3) && emojiCount > 0;
                if (singleLargeEmoji)
                    FooterToLightMedia(message.IsOutgoing && !message.IsChannelPost && !message.IsSaved());
                else
                    FooterToNormal();
                SetFooterRow(2);
                SetTextRow(2);
            }
            else if (IsFullMedia(content))
            {
                var left = -10;
                var top = -4;
                var right = -10;
                var bottom = -6;

                var chat = message.GetChat();
                if (message.IsFirst && !message.IsOutgoing && !message.IsChannelPost && (chat.Type is ChatTypeBasicGroup || chat.Type is ChatTypeSupergroup))
                {
                    top = 4;
                }
                if (message.IsFirst && message.IsSaved())
                {
                    top = 4;
                }
                if ((message.ForwardInfo != null && !message.IsSaved()) || message.ViaBotUserId != 0 || (message.ReplyToMessageId != 0 && message.ReplyToMessageState != ReplyToMessageState.Hidden) || message.IsChannelPost)
                {
                    top = 4;
                }

                var caption = content is MessageVenue || content.HasCaption();
                if (caption)
                {
                    FooterToNormal();
                    bottom = 4;
                }
                else if (content is MessageCall || (content is MessageLocation location && location.GetLivePeriodCompat() > 0 && BindConvert.Current.DateTime(message.Date + location.GetLivePeriodCompat()) > DateTime.Now))
                {
                    FooterToHidden();
                }
                else
                {
                    FooterToMedia();
                }

                SetMediaMargin(new Thickness(left, top, right, bottom));
                _placeholder = caption;
                SetFooterRow(caption ? 4 : 3);
                SetTextRow(caption ? 4 : 2);
            }
            else if (content is MessageSticker || content is MessageDice || content is MessageVideoNote || content is MessageBigEmoji)
            {
            //    ContentPanel.Padding = new Thickness(0);
            //    Media.Margin = new Thickness(0);

            //    if (message.IsOutgoing && !message.IsChannelPost)
            //    {
            //        FooterToLightMedia(true);
            //        Grid.SetRow(Footer, 3);
            //        SetTextRow(2);
            //        Panel.Placeholder = false;
            //    }
            //    else
            //    {
            //        FooterToLightMedia(false);
            //        Grid.SetRow(Footer, content is MessageBigEmoji ? 2 : 3);
            //        SetTextRow(2);
            //        Panel.Placeholder = content is MessageBigEmoji;
            //    }
            //}
                SetMediaMargin(new Thickness(0));
                _placeholder = false;
                FooterToLightMedia(message.IsOutgoing && !message.IsChannelPost && !message.IsSaved());
                SetFooterRow(3);
                SetTextRow(2);
            }
            else if ((content is MessageText LinkPreview && LinkPreview.LinkPreview != null) || content is MessageGame || (content is MessageContact contact && !string.IsNullOrEmpty(contact.Contact.Vcard)))
            {
                SetMediaMargin(new Thickness(0));
                _placeholder = false;
                FooterToNormal();
                SetFooterRow(4);
                SetTextRow(2);
            }
            else if (content is MessagePoll)
            {
                SetMediaMargin(new Thickness(0));
                _placeholder = false;
                FooterToNormal();
                SetFooterRow(3);
                SetTextRow(2);
            }
            else if (content is MessageInvoice invoice)
            {
                var caption = invoice.ProductInfo?.Photo == null;

                SetMediaMargin(new Thickness(0));
                _placeholder = caption;
                FooterToNormal();
                SetFooterRow(caption ? 3 : 4);
                SetTextRow(2);
            }
            else /*if (IsInlineMedia(message.Media))*/
            {
                var caption = content.HasCaption();
                //if (message.Media is ITLMessageMediaCaption captionMedia)
                //{
                //    display = captionMedia.Caption;
                //    caption = !string.IsNullOrWhiteSpace(captionMedia.Caption);
                //}

                if (content is MessageCall)
                {
                    FooterToHidden();
                }
                else
                {
                    FooterToNormal();
                }

                SetMediaMargin(new Thickness(0, 4, 0, caption ? 8 : 2));
                _placeholder = caption;
                SetFooterRow(caption ? 4 : 3);
                SetTextRow(caption ? 4 : 2);
            }

            //if (display != null)
            //{
            //    var direction = NativeUtils.GetDirectionality(display);
            //    if (direction == 2)
            //    {
            //        Message.FlowDirection = FlowDirection.RightToLeft;
            //        Footer.HorizontalAlignment = HorizontalAlignment.Left;
            //    }
            //    else
            //    {
            //        Message.FlowDirection = FlowDirection.LeftToRight;
            //        Footer.HorizontalAlignment = HorizontalAlignment.Right;
            //    }
            //}

            if (padding)
            {
                return;
            }

#if DEBUG || AMUGRAM_DIAGNOSTICS
            var textStart = System.Diagnostics.Stopwatch.GetTimestamp();
            _diagnosticContentTicks[0] += textStart - contentStart;
#endif
            UpdateMessageText(message);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var mediaStart = System.Diagnostics.Stopwatch.GetTimestamp();
            _diagnosticContentTicks[1] += mediaStart - textStart;
#endif

            // Plain text has no media. Avoid probing every media content type and
            // repeatedly crossing the XAML boundary for an empty Border child.
            if (content is MessageText plainText && plainText.LinkPreview == null)
            {
                if (Media.Child != null) Media.Child = null;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                _diagnosticContentTicks[2] += System.Diagnostics.Stopwatch.GetTimestamp() - mediaStart;
#endif
                return;
            }
            if (Media.Child is IContent media && media.IsValid(content, true))
            {
                media.UpdateMessage(message);
            }
            else
            {
                if (content is MessageText textMessage && textMessage.LinkPreview != null)
                {
                    if (textMessage.LinkPreview.IsSmallPhoto())
                    {
                        Media.Child = new WebPageSmallPhotoContent(message);
                    }
                    else
                    {
                        Media.Child = new WebPageContent(message);
                    }
                }
                else if (content is MessageAlbum)
                {
                    Media.Child = new AlbumContent(message);
                }
                else if (content is MessageAnimation)
                {
                    Media.Child = new AnimationContent(message);
                }
                else if (content is MessageAudio)
                {
                    Media.Child = new AudioContent(message);
                }
                else if (content is MessageCall)
                {
                    Media.Child = new CallContent(message);
                }
                else if (content is MessageContact)
                {
                    Media.Child = new ContactContent(message);
                }
                else if (content is MessageDice)
                {
                    Media.Child = new DiceContent(message);
                }
                else if (content is MessageDocument)
                {
                    Media.Child = new DocumentContent(message);
                }
                else if (content is MessageGame)
                {
                    Media.Child = new GameContent(message);
                }
                else if (content is MessageInvoice invoice)
                {
                    if (invoice.ProductInfo?.Photo == null)
                    {
                        Media.Child = new InvoiceContent(message);
                    }
                    else
                    {
                        Media.Child = new InvoicePhotoContent(message);
                    }
                }
                else if (content is MessageLocation)
                {
                    Media.Child = new LocationContent(message);
                }
                else if (content is MessagePhoto)
                {
                    Media.Child = new PhotoContent(message);
                }
                else if (content is MessageGift || content is MessageUpgradedGift)
                {
                    Media.Child = new GiftContent(message);
                }
                else if (content is MessagePaidMedia)
                {
                    Media.Child = new PaidMediaContent(message);
                }
                else if (content is MessageChecklist)
                {
                    Media.Child = new ChecklistContent(message);
                }
                else if (content is MessagePoll)
                {
                    Media.Child = new PollContent(message);
                }
                else if (content is MessageBigEmoji bigEmoji)
                {
                    // Old RichTextBlock cannot reliably measure a paragraph
                    // consisting entirely of UI inlines. Give emoji-only
                    // messages their own measured media host.
                    var row = new StackPanel { Orientation = Orientation.Horizontal };
                    var targets = new Dictionary<long, List<ContentControl>>();
                    var previous = 0;
                    foreach (var entity in (bigEmoji.Text.Entities ?? new TextEntity[0]).Where(x => x?.Type is TextEntityTypeCustomEmoji).OrderBy(x => x.Offset))
                    {
                        if (entity.Offset < previous || entity.Offset < 0 || entity.Length <= 0 || (long)entity.Offset + entity.Length > bigEmoji.Text.Text.Length) continue;
                        if (entity.Offset > previous) row.Children.Add(CreateEmojiAwareTextBlock(bigEmoji.Text.Text.Substring(previous, entity.Offset - previous), 32));
                        var id = ((TextEntityTypeCustomEmoji)entity.Type).CustomEmojiId;
                        var holder = CustomEmojiInlineHelper.CreatePlaceholder(bigEmoji.Text.Text.Substring(entity.Offset, entity.Length), 40);
                        if (!targets.TryGetValue(id, out var holders)) targets[id] = holders = new List<ContentControl>();
                        holders.Add(holder); row.Children.Add(holder);
                        previous = entity.Offset + entity.Length;
                    }
                    if (previous < bigEmoji.Text.Text.Length) row.Children.Add(CreateEmojiAwareTextBlock(bigEmoji.Text.Text.Substring(previous), 32));
                    Media.Child = row;
                    CustomEmojiInlineHelper.LoadAsync(message, targets, 40, false);
                }
                else if (content is MessageSticker sticker)
                {
                    if (sticker.Sticker.IsAnimatedCompat())
                    {
                        Media.Child = new AnimatedStickerContent(message);
                    }
                    else if (sticker.Sticker.IsVideoStickerCompat())
                    {
                        Media.Child = new VideoStickerContent(message);
                    }
                    else
                    {
                        Media.Child = new StickerContent(message);
                    }
                }
                else if (content is MessageVenue)
                {
                    Media.Child = new VenueContent(message);
                }
                else if (content is MessageVideo)
                {
                    Media.Child = new VideoContent(message);
                }
                else if (content is MessageVideoNote)
                {
                    Media.Child = new VideoNoteContent(message);
                }
                else if (content is MessageVoiceNote)
                {
                    Media.Child = new VoiceNoteContent(message);
                }
                else if (content != null && content.GetType().Name == "MessageStory")
                {
                    Media.Child = new Amugram.Controls.Messages.Content.StoryContent(message);
                }
                else
                {
                    if (Media.Child != null) Media.Child = null;
                }
            }
#if DEBUG || AMUGRAM_DIAGNOSTICS
            _diagnosticContentTicks[2] += System.Diagnostics.Stopwatch.GetTimestamp() - mediaStart;
#endif
        }

        private void UpdateMediaSpoiler(MessageViewModel message)
        {
            var content = message?.GeneratedContent ?? message?.Content;
            var hasSpoiler =
                (content is MessagePhoto photo && photo.HasSpoiler) ||
                (content is MessageVideo video && video.HasSpoiler);

            var hidden = hasSpoiler && _revealedSpoilerMessageId != message.Id;

            if (hidden && SpoilerOverlay == null) FindName(nameof(SpoilerOverlay));
            if (SpoilerOverlay != null)
                SpoilerOverlay.Visibility = hidden ? Visibility.Visible : Visibility.Collapsed;
            var opacity = hidden ? 0.08 : 1;
            if (Media.Opacity != opacity) Media.Opacity = opacity;

            if (SpoilerOverlayLabel != null)
            {
                SpoilerOverlayLabel.Text =
                    SettingsService.Current.LanguagePackId?.StartsWith("ru", StringComparison.OrdinalIgnoreCase) == true
                        ? "Нажмите, чтобы посмотреть"
                        : "Tap to reveal";
            }
        }

        private void SpoilerOverlay_Tapped(object sender, Windows.UI.Xaml.Input.TappedRoutedEventArgs e)
        {
            if (_message == null)
            {
                return;
            }

            _revealedSpoilerMessageId = _message.Id;
            UpdateMediaSpoiler(_message);
        }

        public void UpdateFile(MessageViewModel message, File file)
        {
            if (_richMedia.Count > 0)
            {
                var snapshot = _richMediaSnapshot ?? (_richMediaSnapshot = _richMedia.ToArray());
                foreach (var rich in snapshot) rich.UpdateFile(rich.Message, file);
            }
            if (Media.Child is IContentWithFile content)
            {
                content.UpdateFile(message, file);
            }

            if (Reply != null)
            {
                Reply.UpdateFile(message, file);
            }
        }

        private void UpdateMessageText(MessageViewModel message)
        {
            _richTextGeneration++;
            _richMedia.Clear();
            _richMediaSnapshot = null;

            IList<EmojiFontFallback.TextSegment> plainSegments = null;
            // Keep the native Run for unformatted text when the container is
            // reused. This avoids tearing down and rebuilding the inline tree.
            // Emoji fallback, entities and translations still use the full path.
            if (message.TranslatedText == null
                && (message.GeneratedContent ?? message.Content) is MessageText plain
                && plain.LinkPreview == null && !string.IsNullOrEmpty(plain.Text?.Text)
                && (plain.Text.Entities == null || plain.Text.Entities.Count == 0)
                && (!MayContainEmoji(plain.Text.Text) || (plainSegments = EmojiFontFallback.SplitSelectedEmoji(plain.Text.Text)) == null))
            {
                var value = plain.Text.Text;
                if (_plainTextRun == null)
                {
                    if (Span.Inlines.Count != 0) Span.Inlines.Clear();
                    _plainTextBreak = null;
                    _plainTextRun = new Run { Text = value };
                    Span.Inlines.Add(_plainTextRun);
                }
                else if (_plainTextRun.Text != value)
                {
                    _plainTextRun.Text = value;
                }

                HideMessageBlocks();
                if (Message.Visibility != Visibility.Visible) Message.Visibility = Visibility.Visible;
                FinishTextLayout(message, Span, value, out var plainAdjust);
                _placeholderVertical = plainAdjust;
                if (plainAdjust && _plainTextBreak == null)
                {
                    _plainTextBreak = new LineBreak();
                    Span.Inlines.Add(_plainTextBreak);
                }
                else if (!plainAdjust && _plainTextBreak != null)
                {
                    Span.Inlines.Remove(_plainTextBreak);
                    _plainTextBreak = null;
                }
                return;
            }

            _plainTextRun = null;
            _plainTextBreak = null;
            if (Span.Inlines.Count != 0) Span.Inlines.Clear();
            Span.FontSize = Message.FontSize;

            var result = false;
            var adjust = false;
            FormattedText formatted = null;

            var content = message.GeneratedContent ?? message.Content;

            if (content is MessageText text)
            {
                formatted = text.Text;
            }
            else if (content is MessageRichMessage richMessage)
            {
                if (richMessage.Message != null) { UpdateRichMessageBlocks(message, richMessage); return; }
            }
            else if (content is MessageAlbum album)
            {
                formatted = album.Caption;
            }
            else if (content is MessageAnimation animation)
            {
                formatted = animation.Caption;
            }
            else if (content is MessageAudio audio)
            {
                formatted = audio.Caption;
            }
            else if (content is MessageDocument document)
            {
                formatted = document.Caption;
            }
            else if (content is MessagePhoto photo)
            {
                formatted = photo.Caption;
            }
            else if (content is MessageVideo video)
            {
                formatted = video.Caption;
            }
            else if (content is MessageVoiceNote voiceNote)
            {
                formatted = voiceNote.Caption;
            }
            else if (content is MessagePaidMedia paidMedia)
            {
                formatted = paidMedia.Caption;
            }
            else if (content is MessageChecklistTasksDone || content is MessageChecklistTasksAdded)
            {
                result = GetEntities(message, Span, ModernMessageHelper.Summary(content), out adjust);
            }
            else if (content is MessageUnsupported)
            {
                result = GetEntities(message, Span, Strings.Resources.UnsupportedMedia, out adjust);
            }
            else if (content is MessageVenue venue)
            {
                Span.Inlines.Add(new Run { Text = venue.Venue.Title, FontWeight = FontWeights.SemiBold });
                Span.Inlines.Add(new LineBreak());
                Span.Inlines.Add(new Run { Text = venue.Venue.Address });
                result = true;
            }
            else if (content is MessageBigEmoji bigEmoji)
            {
                // Rendered in Media, with an explicit width and height.
                result = false;
            }

            if (message.TranslatedText != null) formatted = message.TranslatedText;
            if (formatted != null)
            {
                if (TryRenderWholeQuote(message, formatted))
                {
                    return;
                }

                if (TextParagraphs.HasBlocks(formatted))
                {
                    UpdateMessageBlocks(message, formatted);
                    return;
                }

                result = ReplaceEntities(message, Span, formatted, out adjust, plainSegments);
            }

            HideMessageBlocks();
            Message.Visibility = result ? Visibility.Visible : Visibility.Collapsed;

            _placeholderVertical = adjust;
            if (adjust)
            {
                Span.Inlines.Add(new LineBreak());
            }
        }

        private bool TryRenderWholeQuote(MessageViewModel message, FormattedText text)
        {
            if (text?.Entities == null || string.IsNullOrEmpty(text.Text))
            {
                return false;
            }

            TextEntity quote = null;
            var expandable = false;

            foreach (var entity in text.Entities)
            {
                if (entity.Offset == 0 && entity.Length >= text.Text.Length)
                {
                    if (entity.Type is TextEntityTypeExpandableBlockQuote)
                    {
                        quote = entity;
                        expandable = true;
                        break;
                    }

                    if (entity.Type is TextEntityTypeBlockQuote)
                    {
                        quote = entity;
                    }
                }
            }

            if (quote == null)
            {
                return false;
            }

            if (MessageBlocks == null)
            {
                FindName(nameof(MessageBlocks));
                Grid.SetRow(MessageBlocks, Grid.GetRow(Message));
            }

            MessageBlocks.Children.Clear();

            var rich = new RichTextBlock
            {
                Style = Message.Style,
                Foreground = GetBrush("MessageForegroundBrush"),
                TextAlignment = TextAlignment.DetectFromContent,
                TextWrapping = TextWrapping.Wrap
            };
            rich.ContextMenuOpening += Message_ContextMenuOpening;

            var nested = text.Entities
                .Where(x => !(x.Type is TextEntityTypeBlockQuote) && !(x.Type is TextEntityTypeExpandableBlockQuote))
                .ToArray();

            var span = new Span();
            bool ignored;
            ReplaceEntities(message, span, text.Text, nested, out ignored, rich);

            var paragraph = new Paragraph();
            paragraph.Inlines.Add(span);
            rich.Blocks.Add(paragraph);

            var body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            body.ColumnDefinitions.Add(new ColumnDefinition());

            var bar = new Border
            {
                Width = 3,
                Background = GetBrush("MessageHeaderBorderBrush"),
                CornerRadius = new CornerRadius(2),
                Margin = new Thickness(0, 1, 8, 1)
            };
            body.Children.Add(bar);

            Grid.SetColumn(rich, 1);
            body.Children.Add(rich);

            TextBlock expandMarker = null;
            if (expandable)
            {
                body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                expandMarker = new TextBlock
                {
                    Text = "▸",
                    Foreground = GetBrush("MessageHeaderBorderBrush"),
                    FontSize = 13,
                    Margin = new Thickness(6, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Top
                };
                Grid.SetColumn(expandMarker, 2);
                body.Children.Add(expandMarker);
            }

            var border = new Border
            {
                Background = MakeTranslucentBrush("MessageHeaderBorderBrush", 0x18),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 4, 7, 4),
                Margin = new Thickness(0, 4, 0, 4),
                Child = body
            };

            if (expandable)
            {
                rich.MaxLines = 3;
                var expanded = false;
                border.Tapped += (sender, args) =>
                {
                    expanded = !expanded;
                    rich.MaxLines = expanded ? 0 : 3;
                    if (expandMarker != null)
                    {
                        expandMarker.Text = expanded ? "▾" : "▸";
                    }
                    args.Handled = true;
                };
            }

            MessageBlocks.Children.Add(border);
            MessageBlocks.Visibility = Visibility.Visible;
            Message.Visibility = Visibility.Collapsed;
            _placeholderVertical = false;

            var blockRow = Grid.GetRow(MessageBlocks);
            if (Grid.GetRow(Footer) == blockRow)
            {
                Grid.SetRow(Footer, blockRow >= 4 ? 5 : blockRow + 1);
            }

            return true;
        }

        private void UpdateMessageBlocks(MessageViewModel message, FormattedText text)
        {
            if (MessageBlocks == null)
            {
                FindName(nameof(MessageBlocks));
                Grid.SetRow(MessageBlocks, Grid.GetRow(Message));
            }

            MessageBlocks.Children.Clear();

            foreach (var paragraph in TextParagraphs.Split(text.Text, text.Entities))
            {
                MessageBlocks.Children.Add(CreateMessageBlock(message, paragraph));
            }

            MessageBlocks.Visibility = MessageBlocks.Children.Count > 0
                ? Visibility.Visible
                : Visibility.Collapsed;

            // Normal RichTextBlock messages intentionally share a grid row with
            // MessageFooter and reserve space for it in OnSizeChanged().
            // Blockquote/code messages use a separate StackPanel, so that old
            // footer-reservation logic cannot measure them and the timestamp
            // overlaps the last line of the block.
            //
            // Put the footer on the next free row for block-rendered text.
            // Text-only: row 2 -> footer row 3.
            // Media caption: row 4 -> footer row 5.
            var blockRow = Grid.GetRow(MessageBlocks);
            if (Grid.GetRow(Footer) == blockRow)
            {
                Grid.SetRow(Footer, blockRow >= 4 ? 5 : blockRow + 1);
            }

            MessageBlocks.Margin = new Thickness(0, 0, 0, 2);
            Message.Visibility = Visibility.Collapsed;
            _placeholderVertical = false;
        }

        private void HideMessageBlocks()
        {
            if (MessageBlocks != null)
            {
                MessageBlocks.Children.Clear();
                MessageBlocks.Visibility = Visibility.Collapsed;
            }
        }

        private FrameworkElement CreateMessageBlock(MessageViewModel message, TextParagraph paragraph)
        {
            var block = new RichTextBlock
            {
                Style = Message.Style,
                Foreground = GetBrush("MessageForegroundBrush"),
                TextAlignment = TextAlignment.DetectFromContent,
                TextWrapping = TextWrapping.Wrap
            };

            block.ContextMenuOpening += Message_ContextMenuOpening;

            Span local;

            if (paragraph.Kind == TextParagraphKind.Code)
            {
                block.TextWrapping = TextWrapping.NoWrap;
                var data = paragraph.Text;
                var code = new Span();
                if (!CodeSyntaxHighlighter.Apply(code, data, paragraph.Language, GetBrush("MessageForegroundBrush")))
                    code.Inlines.Add(new Run { Text = data });

                block.FontFamily = new FontFamily("Consolas");
                block.FontSize = Math.Max(10, (double)App.Current.Resources["MessageFontSize"] - 1);
                block.IsTextSelectionEnabled = true;
                local = code;
            }
            else
            {
                local = new Span();
                bool ignored;
                ReplaceEntities(message, local, paragraph.Text, paragraph.Entities, out ignored, block);

                // A Telegram quote is a container, not an italic style.
                // Preserve italic only when the original entity explicitly asks
                // for it; otherwise quoted body text stays normal like desktop.
            }

            var body = new Paragraph();
            body.Inlines.Add(local);
            block.Blocks.Add(body);

            if (paragraph.Kind == TextParagraphKind.Plain)
            {
                return block;
            }

            var border = new Border
            {
                BorderBrush = GetBrush("MessageHeaderBorderBrush"),
                BorderThickness = new Thickness(3, 0, 0, 0),
                Margin = new Thickness(0, 5, 0, 4),
                CornerRadius = new CornerRadius(4)
            };

            if (paragraph.Kind == TextParagraphKind.Quote)
            {
                border.Background = MakeTranslucentBrush("MessageHeaderBorderBrush", 0x18);
                border.Padding = new Thickness(8, 3, 6, 3);
                border.Child = paragraph.IsExpandable
                    ? WithExpandableQuotation(block)
                    : WithQuotationMark(block);
            }
            else
            {
                border.Background = MakeTranslucentBrush("MessageForegroundBrush", 0x14);
                border.Padding = new Thickness(8, 5, 7, 7);
                border.Child = WithCodeHeader(block, paragraph.Language, paragraph.Text);
            }

            return border;
        }

        private Brush MakeTranslucentBrush(string key, byte alpha)
        {
            var solid = GetBrush(key) as SolidColorBrush;
            var color = solid?.Color ?? Colors.Gray;
            return new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
        }

        private FrameworkElement WithQuotationMark(RichTextBlock block)
        {
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var mark = new TextBlock
            {
                Text = "”",
                Foreground = GetBrush("MessageHeaderBorderBrush"),
                FontWeight = FontWeights.SemiBold,
                FontSize = 21,
                Margin = new Thickness(4, -6, 0, 0),
                VerticalAlignment = VerticalAlignment.Top,
                IsHitTestVisible = false
            };

            Grid.SetColumn(mark, 1);
            grid.Children.Add(block);
            grid.Children.Add(mark);
            return grid;
        }

        private FrameworkElement WithExpandableQuotation(RichTextBlock block)
        {
            // Current Amugram keeps expandable quotes at three lines and uses a
            // dedicated expand control. A plain Grid.Tapped handler is unreliable
            // on old UWP because RichTextBlock/Hyperlink children can consume the
            // pointer event before it reaches the Grid.
            block.MaxLines = 3;
            block.TextTrimming = TextTrimming.CharacterEllipsis;

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var expand = new Button
            {
                Content = "▸",
                Foreground = GetBrush("MessageHeaderBorderBrush"),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                FontWeight = FontWeights.SemiBold,
                FontSize = 14,
                Padding = new Thickness(0),
                Margin = new Thickness(4, 0, -4, 0),
                Width = 28,
                Height = 28,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top
            };

            Grid.SetColumn(expand, 1);
            grid.Children.Add(block);
            grid.Children.Add(expand);

            var expanded = false;
            expand.Click += (sender, args) =>
            {
                expanded = !expanded;
                block.MaxLines = expanded ? 0 : 3;
                expand.Content = expanded ? "▾" : "▸";
            };

            return grid;
        }

        private FrameworkElement WithCodeHeader(RichTextBlock block, string language, string code)
        {
            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition());
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            if (!string.IsNullOrEmpty(language))
            {
                header.Children.Add(new TextBlock
                {
                    Text = language,
                    Foreground = GetBrush("MessageHeaderForegroundBrush"),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            var copy = new Button
            {
                Content = Strings.Resources.Copy,
                Foreground = GetBrush("MessageHeaderForegroundBrush"),
                Background = new SolidColorBrush(Colors.Transparent),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 3, 0, 3),
                FontSize = 12,
                IsEnabled = !string.IsNullOrEmpty(code)
            };
            copy.Click += (sender, args) => MessageHelper.CopyText(code);
            Grid.SetColumn(copy, 1);
            header.Children.Add(copy);

            var stack = new StackPanel();
            stack.Children.Add(header);
            var scroll = new ScrollViewer
            {
                Content = block,
                MaxWidth = RichWidth,
                HorizontalScrollMode = ScrollMode.Enabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            stack.Children.Add(scroll);
            return stack;
        }

        private void SetMediaMargin(Thickness margin)
        {
            if (!Media.Margin.Equals(margin)) Media.Margin = margin;
        }

        private void SetFooterRow(int row)
        {
            if (Grid.GetRow(Footer) != row) Grid.SetRow(Footer, row);
        }

        private void SetTextRow(int row)
        {
            if (Grid.GetRow(Message) != row) Grid.SetRow(Message, row);

            if (MessageBlocks != null && Grid.GetRow(MessageBlocks) != row)
            {
                Grid.SetRow(MessageBlocks, row);
            }
        }

        // TDLib 1.8.67 can return long/structured channel posts as
        // MessageRichMessage instead of MessageText. Older Amugram Mobile had no
        // renderer for this content type, which made those posts appear empty.
        private bool GetEntities(MessageViewModel message, Span span, string text, out bool adjust)
        {
            if (string.IsNullOrEmpty(text))
            {
                //Message.Visibility = Visibility.Collapsed;
                adjust = false;
                return false;
            }
            else
            {
                //Message.Visibility = Visibility.Visible;

                var response = message.ProtoService.Execute(new GetTextEntities(text));
                if (response is TextEntities entities)
                {
                    return ReplaceEntities(message, span, text, entities.Entities, out adjust);
                }

                AppendEmojiAwareInlines(Span.Inlines, text);

                adjust = false;
                return true;
            }
        }

        private bool ReplaceEntities(MessageViewModel message, Span span, FormattedText text, out bool adjust, IList<EmojiFontFallback.TextSegment> selectedSegments = null)
        {
            if (text == null)
            {
                adjust = false;
                return false;
            }

            return ReplaceEntities(message, span, text.Text, text.Entities, out adjust, selectedSegments: selectedSegments);
        }

        private bool ReplaceEntities(MessageViewModel message, Span span, string text, IList<TextEntity> entities, out bool adjust, RichTextBlock host = null, double? customEmojiSize = null, IList<EmojiFontFallback.TextSegment> selectedSegments = null)
        {
            if (string.IsNullOrEmpty(text))
            {
                adjust = false;
                return false;
            }

            if (host == null)
            {
                host = Message;
            }

            if (entities == null || entities.Count == 0)
            {
                // Plain text has no style runs, quotes or custom emoji targets.
                if (selectedSegments == null)
                {
                    AppendEmojiAwareInlines(span.Inlines, text);
                }
                else
                {
                    // Reuse the fallback scan already performed by the plain-text path.
                    foreach (var segment in selectedSegments)
                    {
                        var run = new Run { Text = text.Substring(segment.Start, segment.Length) };
                        if (segment.FontFamily != null) run.FontFamily = segment.FontFamily;
                        span.Inlines.Add(run);
                    }
                }
                return FinishTextLayout(message, span, text, out adjust);
            }

            var emojiSize = customEmojiSize ?? Math.Max(12, host.FontSize * 1.25);
            var runs = TextStyleRun.GetRuns(text, entities);
            var previous = 0;
            var customEmojiTargets = new Dictionary<long, List<ContentControl>>();
            var quoteStarts = new Dictionary<int, bool>();

            foreach (var sourceEntity in entities)
            {
                if (sourceEntity?.Type is TextEntityTypeBlockQuote)
                {
                    quoteStarts[sourceEntity.Offset] = false;
                }
                else if (sourceEntity?.Type is TextEntityTypeExpandableBlockQuote)
                {
                    quoteStarts[sourceEntity.Offset] = true;
                }
            }

            foreach (var entity in runs)
            {
                if (entity.Offset > previous)
                {
                    AppendEmojiAwareInlines(span.Inlines, text.Substring(previous, entity.Offset - previous));
                }

                if (entity.Length + entity.Offset > text.Length)
                {
                    previous = entity.Offset + entity.Length;
                    continue;
                }

                if (entity.Type is TextEntityTypeCustomEmoji customEmoji)
                {
                    // Preserve an emoji attached directly to a word. WJ is
                    // display-only: original text/entities stay unchanged.
                    if (entity.Offset > 0 && char.IsLetterOrDigit(text[entity.Offset - 1])
                        && !entities.Any(e => e.Type is TextEntityTypeCustomEmoji && e.Offset <= entity.Offset - 1 && entity.Offset - 1 < e.Offset + e.Length))
                        span.Inlines.Add(new Run { Text = "\u2060" });
                    var holder = CustomEmojiInlineHelper.CreateInlinePlaceholder(emojiSize, text.Substring(entity.Offset, entity.Length));

                    if (!customEmojiTargets.TryGetValue(customEmoji.CustomEmojiId, out var holders))
                    {
                        holders = new List<ContentControl>();
                        customEmojiTargets[customEmoji.CustomEmojiId] = holders;
                    }

                    holders.Add(holder);
                    if (entity.HasFlag(TextStyle.Spoiler))
                    {
                        var conceal = new Button { Content = "••", Width = holder.Width, Height = holder.Height, Padding = new Thickness(0) };
                        var slot = new Grid { Width = holder.Width, Height = holder.Height };
                        holder.Visibility = Visibility.Collapsed; slot.Children.Add(holder); slot.Children.Add(conceal);
                        conceal.Click += (sender, args) => { holder.Visibility = Visibility.Visible; slot.Children.Remove(conceal); };
                        span.Inlines.Add(new InlineUIContainer { Child = slot });
                    }
                    else span.Inlines.Add(new InlineUIContainer { Child = holder });
                    var nextOffset = entity.Offset + entity.Length;
                    if (nextOffset < text.Length && char.IsLetterOrDigit(text[nextOffset])
                        && !entities.Any(e => e.Type is TextEntityTypeCustomEmoji && e.Offset <= nextOffset && nextOffset < e.Offset + e.Length))
                        span.Inlines.Add(new Run { Text = "\u2060" });
                }
                else if (entity.Type is TextEntityTypeDateTime timestamp)
                {
                    var value = RichMessageText.FormatDate(timestamp.UnixTime, timestamp.FormattingType, text.Substring(entity.Offset, entity.Length));
                    var run = new Run { Text = value };
                    if (entity.HasFlag(TextStyle.Bold)) run.FontWeight = FontWeights.SemiBold;
                    if (entity.HasFlag(TextStyle.Italic)) run.FontStyle = FontStyle.Italic;
                    if (entity.HasFlag(TextStyle.Underline)) run.TextDecorations |= TextDecorations.Underline;
                    if (entity.HasFlag(TextStyle.Strikethrough)) run.TextDecorations |= TextDecorations.Strikethrough;
                    if (entity.HasFlag(TextStyle.Spoiler))
                    {
                        run.Text = new FormattedText(value, new[] { new TextEntity(0, value.Length, new TextEntityTypeSpoiler()) }).ReplaceSpoilers(false);
                        var reveal = new Hyperlink { Foreground = GetBrush("MessageForegroundBrush"), UnderlineStyle = UnderlineStyle.None };
                        reveal.Inlines.Add(run); reveal.Click += (sender, args) => run.Text = value; span.Inlines.Add(reveal);
                    }
                    else span.Inlines.Add(run);
                }
                else if (entity.HasFlag(TextStyle.Monospace))
                {
                    var data = text.Substring(entity.Offset, entity.Length);
                    var hyperlink = new Hyperlink { Foreground = GetBrush("MessageForegroundBrush"), UnderlineStyle = UnderlineStyle.None };
                    var run = new Run { Text = data, FontFamily = new FontFamily("Consolas") };
                    if (entity.HasFlag(TextStyle.Bold)) run.FontWeight = FontWeights.SemiBold;
                    if (entity.HasFlag(TextStyle.Italic)) run.FontStyle = FontStyle.Italic;
                    if (entity.HasFlag(TextStyle.Underline)) run.TextDecorations |= TextDecorations.Underline;
                    if (entity.HasFlag(TextStyle.Strikethrough)) run.TextDecorations |= TextDecorations.Strikethrough;
                    var concealed = entity.HasFlag(TextStyle.Spoiler);
                    if (concealed) run.Text = new FormattedText(data, new[] { new TextEntity(0, data.Length, new TextEntityTypeSpoiler()) }).ReplaceSpoilers(false);
                    hyperlink.Click += (sender, args) => { if (concealed) { concealed = false; run.Text = data; } else MessageHelper.CopyText(data); };
                    hyperlink.Inlines.Add(run); span.Inlines.Add(hyperlink);
                }
                else
                {
                    var local = span;

                    if (entity.HasFlag(TextStyle.Mention) || entity.HasFlag(TextStyle.Url))
                    {
                        if (entity.Type is TextEntityTypeMentionName || entity.Type is TextEntityTypeTextUrl)
                        {
                            var hyperlink = new Hyperlink();
                            object data;
                            if (entity.Type is TextEntityTypeTextUrl textUrl)
                            {
                                data = textUrl.Url;
                                MessageHelper.SetEntityData(hyperlink, textUrl.Url);
                                MessageHelper.SetEntityType(hyperlink, entity.Type);

                                ToolTipService.SetToolTip(hyperlink, textUrl.Url);
                            }
                            else if (entity.Type is TextEntityTypeMentionName mentionName)
                            {
                                data = mentionName.UserId;
                            }

                            hyperlink.Click += (s, args) => Entity_Click(message, entity.Type, null);
                            hyperlink.Foreground = GetBrush("MessageForegroundLinkBrush");
                            //hyperlink.Foreground = foreground;

                            span.Inlines.Add(hyperlink);
                            local = hyperlink;
                        }
                        else
                        {
                            var hyperlink = new Hyperlink();
                            var original = entities.FirstOrDefault(x => x?.Type != null && x.Type.GetType() == entity.Type.GetType() && x.Offset >= 0 && (long)x.Offset + x.Length <= text.Length && x.Offset <= entity.Offset && x.Offset + x.Length >= entity.End);

                            var data = text.Substring(entity.Offset, entity.Length);

                            if (original != null)
                            {
                                data = text.Substring(original.Offset, original.Length);
                            }

                            hyperlink.Click += (s, args) => Entity_Click(message, entity.Type, data);
                            hyperlink.Foreground = GetBrush("MessageForegroundLinkBrush");
                            //hyperlink.Foreground = foreground;

                            //if (entity.Type is TextEntityTypeUrl || entity.Type is TextEntityTypeEmailAddress || entity.Type is TextEntityTypeBankCardNumber)
                            {
                                MessageHelper.SetEntityData(hyperlink, data);
                                MessageHelper.SetEntityType(hyperlink, entity.Type);
                            }

                            span.Inlines.Add(hyperlink);
                            local = hyperlink;
                        }
                    }

                    if (entity.HasFlag(TextStyle.Spoiler))
                    {
                        var spoilerLink = new Hyperlink
                        {
                            Foreground = GetBrush("MessageForegroundBrush"),
                            UnderlineStyle = UnderlineStyle.None
                        };

                        span.Inlines.Add(spoilerLink);
                        local = spoilerLink;
                    }

                    if (entity.HasFlag(TextStyle.BlockQuote) && quoteStarts.TryGetValue(entity.Offset, out bool expandableQuote))
                    {
                        local.Inlines.Add(new Run
                        {
                            Text = expandableQuote ? "▸┃ " : "┃ ",
                            Foreground = GetBrush("MessageForegroundLinkBrush"),
                            FontWeight = FontWeights.SemiBold
                        });
                    }

                    var run = new Run { Text = text.Substring(entity.Offset, entity.Length) };

                    if (entity.HasFlag(TextStyle.Spoiler) && local is Hyperlink spoiler)
                    {
                        // W10M 15254 does not reliably implement RichTextBlock
                        // TextHighlighters despite reporting the API contract.
                        var revealed = run.Text;
                        var obscured = new FormattedText(
                            revealed,
                            new[] { new TextEntity(0, revealed.Length, new TextEntityTypeSpoiler()) });

                        run.Text = obscured.ReplaceSpoilers(false);
                        var hidden = true;
                        spoiler.Click += (s, args) => {
                            if (hidden) { hidden = false; run.Text = revealed; }
                            else if (!(entity.Type is TextEntityTypeSpoiler) && entity.Type != null)
                            {
                                var original = entities.FirstOrDefault(x => x?.Type != null && x.Type.GetType() == entity.Type.GetType() && x.Offset >= 0 && (long)x.Offset + x.Length <= text.Length && x.Offset <= entity.Offset && x.Offset + x.Length >= entity.End);
                                Entity_Click(message, entity.Type, original == null ? revealed : text.Substring(original.Offset, original.Length));
                            }
                        };
                    }

                    if (entity.HasFlag(TextStyle.Bold))
                    {
                        run.FontWeight = FontWeights.SemiBold;
                    }
                    if (entity.HasFlag(TextStyle.Italic))
                    {
                        run.FontStyle |= FontStyle.Italic;
                    }
                    if (entity.HasFlag(TextStyle.Underline))
                    {
                        run.TextDecorations |= TextDecorations.Underline;
                    }
                    if (entity.HasFlag(TextStyle.Strikethrough))
                    {
                        run.TextDecorations |= TextDecorations.Strikethrough;
                    }
                    if (entity.HasFlag(TextStyle.BlockQuote))
                    {
                        // Quote identity is rendered by the explicit marker above.
                        // Keep nested italic only when Telegram supplied an Italic entity.
                    }

                    if (entity.HasFlag(TextStyle.Spoiler)) local.Inlines.Add(run);
                    else AppendEmojiAwareInlines(local.Inlines, run);

                    if (entity.Type is TextEntityTypeHashtag)
                    {
                        var data = text.Substring(entity.Offset, entity.Length);
                        var hex = data.TrimStart('#');

                        if ((hex.Length == 6 || hex.Length == 8) && int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int rgba))
                        {
                            byte r, g, b, a;
                            if (hex.Length == 8)
                            {
                                r = (byte)((rgba & 0xff000000) >> 24);
                                g = (byte)((rgba & 0x00ff0000) >> 16);
                                b = (byte)((rgba & 0x0000ff00) >> 8);
                                a = (byte)(rgba & 0x000000ff);
                            }
                            else
                            {
                                r = (byte)((rgba & 0xff0000) >> 16);
                                g = (byte)((rgba & 0x00ff00) >> 8);
                                b = (byte)(rgba & 0x0000ff);
                                a = 0xFF;
                            }

                            var color = Color.FromArgb(a, r, g, b);
                            var border = new Border
                            {
                                Width = 12,
                                Height = 12,
                                Margin = new Thickness(4, 4, 0, -2),
                                Background = new SolidColorBrush(color)
                            };

                            span.Inlines.Add(new InlineUIContainer { Child = border });
                        }
                    }
                }

                previous = entity.Offset + entity.Length;
            }

            if (text.Length > previous)
            {
                AppendEmojiAwareInlines(span.Inlines, text.Substring(previous));
            }

            if (customEmojiTargets.Count > 0)
            {
                CustomEmojiInlineHelper.LoadAsync(message, customEmojiTargets, emojiSize, true);
            }

            //if (string.IsNullOrWhiteSpace(_query))
            //{
            //    Message.TextHighlighters.Clear();
            //}
            //else
            //{
            //    var find = text.IndexOf(_query, StringComparison.OrdinalIgnoreCase);
            //    if (find != -1)
            //    {
            //        var highligher = new TextHighlighter();
            //        highligher.Foreground = new SolidColorBrush(Colors.White);
            //        highligher.Background = new SolidColorBrush(Colors.Orange);
            //        highligher.Ranges.Add(new TextRange { StartIndex = find, Length = _query.Length });

            //        Message.TextHighlighters.Add(highligher);
            //    }
            //    else
            //    {
            //        Message.TextHighlighters.Clear();
            //    }
            //}

            return FinishTextLayout(message, span, text, out adjust);
        }

        private bool FinishTextLayout(MessageViewModel message, Span span, string text, out bool adjust)
        {
            if (AdjustEmojis(span, text))
            {
                SetMessageFlowDirection(FlowDirection.LeftToRight);
                adjust = (message.ReplyToMessageId == 0 || message.ReplyToMessageState == ReplyToMessageState.Hidden) && message.Content is MessageText;
            }
            else if (ApiInfo.FlowDirection == FlowDirection.LeftToRight && MessageHelper.IsAnyCharacterRightToLeft(text))
            {
                //Footer.HorizontalAlignment = HorizontalAlignment.Left;
                //span.Inlines.Add(new LineBreak());
                SetMessageFlowDirection(FlowDirection.RightToLeft);
                adjust = true;
            }
            else if (ApiInfo.FlowDirection == FlowDirection.RightToLeft && !MessageHelper.IsAnyCharacterRightToLeft(text))
            {
                //Footer.HorizontalAlignment = HorizontalAlignment.Left;
                //span.Inlines.Add(new LineBreak());
                SetMessageFlowDirection(FlowDirection.LeftToRight);
                adjust = true;
            }
            else
            {
                //Footer.HorizontalAlignment = HorizontalAlignment.Right;
                SetMessageFlowDirection(ApiInfo.FlowDirection);
                adjust = false;
            }

            return true;
        }

        private void SetMessageFlowDirection(FlowDirection direction)
        {
            if (Message.FlowDirection != direction)
                Message.FlowDirection = direction;
        }
        private static void AppendEmojiAwareInlines(InlineCollection target, string text)
        {
            EmojiFontFallback.AppendSelectedEmojiInlines(target, text);
        }

        private static void AppendEmojiAwareInlines(InlineCollection target, Run styled)
        {
            var segments = EmojiFontFallback.SplitSelectedEmoji(styled.Text);
            if (segments == null)
            {
                target.Add(styled);
                return;
            }

            foreach (var segment in segments)
            {
                var run = new Run
                {
                    Text = styled.Text.Substring(segment.Start, segment.Length),
                    FontWeight = styled.FontWeight,
                    FontStyle = styled.FontStyle,
                    Foreground = styled.Foreground,
                    TextDecorations = styled.TextDecorations
                };
                if (segment.FontFamily != null) run.FontFamily = segment.FontFamily;
                else if (styled.FontFamily != null) run.FontFamily = styled.FontFamily;
                target.Add(run);
            }
        }

        private static TextBlock CreateEmojiAwareTextBlock(string text, double fontSize)
        {
            var block = new TextBlock { FontSize = fontSize, TextWrapping = TextWrapping.NoWrap };
            EmojiFontFallback.ApplySelectedEmoji(block, text);
            return block;
        }
        // A Unicode emoji below U+2000 must start with copyright or registered
        // sign, or include a variation/keycap character above this range.
        // Avoid initializing the emoji font tables for ordinary text.
        private string _emojiProbeText;
        private bool _emojiProbeResult;

        private bool MayContainEmoji(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            if (ReferenceEquals(text, _emojiProbeText)) return _emojiProbeResult;
            _emojiProbeText = text;
            _emojiProbeResult = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '\u2000' || c == '\u00A9' || c == '\u00AE') return _emojiProbeResult = true;
            }
            return false;
        }

        private bool AdjustEmojis(Span span, string text)
        {
            if (SettingsService.Current.IsLargeEmojiEnabled && MayContainEmoji(text) && Emoji.TryCountEmojis(text, out int count, 3))
            {
                switch (count)
                {
                    case 1:
                        //Message.TextAlignment = TextAlignment.Center;
                        if (span.FontSize != 32) span.FontSize = 32;
                        return true;
                    case 2:
                        //Message.TextAlignment = TextAlignment.Center;
                        if (span.FontSize != 28) span.FontSize = 28;
                        return true;
                    case 3:
                        //Message.TextAlignment = TextAlignment.Center;
                        if (span.FontSize != 24) span.FontSize = 24;
                        return true;
                }
            }

            var fontSize = (double)App.Current.Resources["MessageFontSize"];
            if (span.FontSize != fontSize) span.FontSize = fontSize;
            return false;
        }

        private Brush GetBrush(string key)
        {
            if (Resources.TryGetValue(key, out object value))
            {
                return value as SolidColorBrush;
            }

            return App.Current.Resources[key] as SolidColorBrush;
        }

        private void Entity_Click(MessageViewModel message, TextEntityType type, string data)
        {
            if (type is TextEntityTypeBotCommand)
            {
                message.Delegate.SendBotCommand(data);
            }
            else if (type is TextEntityTypeEmailAddress)
            {
                message.Delegate.OpenUrl("mailto:" + data, false);
            }
            else if (type is TextEntityTypePhoneNumber)
            {
                message.Delegate.OpenUrl("tel:" + data, false);
            }
            else if (type is TextEntityTypeHashtag || type is TextEntityTypeCashtag)
            {
                message.Delegate.OpenHashtag(data);
            }
            else if (type is TextEntityTypeMention)
            {
                message.Delegate.OpenUsername(data);
            }
            else if (type is TextEntityTypeMentionName mentionName)
            {
                message.Delegate.OpenUser(mentionName.UserId);
            }
            else if (type is TextEntityTypeTextUrl textUrl)
            {
                message.Delegate.OpenUrl(textUrl.Url, true);
            }
            else if (type is TextEntityTypeUrl)
            {
                message.Delegate.OpenUrl(data, false);
            }
            else if (type is TextEntityTypeBankCardNumber)
            {
                message.Delegate.OpenBankCardNumber(data);
            }
            else if (type is TextEntityTypeCode || type is TextEntityTypePre || type is TextEntityTypePreCode)
            {
                MessageHelper.CopyText(data);
            }
        }

        private void GoToLayoutState(string state)
        {
            // The group belongs to ContentPanel in the XAML, and can be changed
            // by other code. Consult its current state rather than caching a name
            // across recycling or template changes.
            var groups = VisualStateManager.GetVisualStateGroups(ContentPanel);
            if (groups.Count > 0 && groups[0].CurrentState?.Name == state) return;
            VisualStateManager.GoToState(LayoutRoot, state, false);
        }
        private void FooterToLightMedia(bool isOut)
        {
            GoToLayoutState(isOut ? "LightStateOut" : "LightState");

            if (Reply != null)
            {
                VisualStateManager.GoToState(Reply.Content as UserControl, "LightState", false);
            }
        }

        private void FooterToMedia()
        {
            GoToLayoutState("MediaState");

            if (Reply != null)
            {
                VisualStateManager.GoToState(Reply.Content as UserControl, "Normal", false);
            }
        }

        private void FooterToHidden()
        {
            GoToLayoutState("HiddenState");

            if (Reply != null)
            {
                VisualStateManager.GoToState(Reply.Content as UserControl, "Normal", false);
            }
        }

        private void FooterToNormal()
        {
            GoToLayoutState("Normal");

            if (Reply != null)
            {
                VisualStateManager.GoToState(Reply.Content as UserControl, "Normal", false);
            }
        }

        private void OnSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (!SettingsService.Current.Diagnostics.BubbleMeasureAlpha)
            {
                return;
            }

            var message = _message;
            if (message == null)
            {
                return;
            }

            var content = message.GeneratedContent ?? message.Content;
            if (Message.Visibility == Visibility.Visible && _placeholder)
            {
                var footerWidth = Footer.ActualWidth - 5;

                // For some reason ActualWidth isn't reporting the correct value:
                // it seems instead to report the width of the inner text.
                var width = Message.RenderSize.Width;
                var rect = Message.ContentEnd.GetCharacterRect(LogicalDirection.Forward);

                var diff = width - rect.Right;
                if (diff < footerWidth /*|| _placeholderVertical*/)
                {
                    // Sometimes rect.Right is slightly higher than width, because of layout rounding.
                    // This, in some (not so) rare conditions causes a layout cycle.
                    width = Math.Max(width, rect.Right);

                    if (Message.ActualHeight < rect.Height * 2 && width + footerWidth < _maxWidth - ContentPanel.Padding.Left - ContentPanel.Padding.Right /*&& !_placeholderVertical*/)
                    {
                        Message.Margin = new Thickness(0, 0, footerWidth, 0);
                    }
                    else
                    {
                        Message.Margin = new Thickness(0, 0, 0, Footer.ActualHeight);
                    }

                    return;
                }
            }

            Message.Margin = new Thickness();
        }

        private SpriteVisual _highlight;

        public void Highlight()
        {
            var message = _message;
            if (message == null)
            {
                return;
            }

            var overlay = _highlight;
            if (overlay == null)
            {
                _highlight = overlay = Window.Current.Compositor.CreateSpriteVisual();
            }

            FrameworkElement target;
            if (Media.Child is IContentWithMask)
            {
                ElementCompositionPreview.SetElementChildVisual(ContentPanel, null);
                ElementCompositionPreview.SetElementChildVisual(Media, overlay);
                target = Media;
            }
            else
            {
                ElementCompositionPreview.SetElementChildVisual(Media, null);
                ElementCompositionPreview.SetElementChildVisual(ContentPanel, overlay);
                target = ContentPanel;
            }

            //Media.Content is IContentWithMask ? Media : (FrameworkElement)ContentPanel;

            //var overlay = ElementCompositionPreview.GetElementChildVisual(target) as SpriteVisual;
            //if (overlay == null)
            //{
            //    overlay = ElementCompositionPreview.GetElementVisual(this).Compositor.CreateSpriteVisual();
            //    ElementCompositionPreview.SetElementChildVisual(target, overlay);
            //}

            var settings = new UISettings();
            var fill = overlay.Compositor.CreateColorBrush(settings.GetColorValue(UIColorType.Accent));
            var brush = (CompositionBrush)fill;

            if (Media.Child is IContentWithMask withMask)
            {
                var alpha = withMask.GetAlphaMask();
                if (alpha != null)
                {
                    var mask = overlay.Compositor.CreateMaskBrush();
                    mask.Source = brush;
                    mask.Mask = alpha;

                    brush = mask;
                }
            }

            overlay.Size = new System.Numerics.Vector2((float)target.ActualWidth, (float)target.ActualHeight);
            overlay.Opacity = 0f;
            overlay.Brush = brush;

            var animation = overlay.Compositor.CreateScalarKeyFrameAnimation();
            animation.Duration = TimeSpan.FromSeconds(2);
            animation.InsertKeyFrame(300f / 2000f, 0.4f);
            animation.InsertKeyFrame(1700f / 2000f, 0.4f);
            animation.InsertKeyFrame(1, 0);

            overlay.StartAnimation("Opacity", animation);
        }

        #region Actions

        private void PsaInfo_Click(object sender, RoutedEventArgs e)
        {
            var message = _message;
            if (message == null)
            {
                return;
            }

            var type = LocaleService.Current.GetString("PsaMessageInfo_" + message.ForwardInfo.PublicServiceAnnouncementType);
            if (string.IsNullOrEmpty(type))
            {
                type = Strings.Resources.PsaMessageInfoDefault;
            }

            var entities = message.ProtoService.Execute(new GetTextEntities(type)) as TextEntities;
            Window.Current.ShowTeachingTip(PsaInfo, new FormattedText(type, entities.Entities), TeachingTipPlacementMode.TopLeft);
        }

        private void Thread_Click(object sender, RoutedEventArgs e)
        {
            var message = _message;
            if (message == null)
            {
                return;
            }

            message.Delegate.OpenThread(message);
        }

        private void Reply_Click(object sender, RoutedEventArgs e)
        {
            var message = _message;
            if (message == null)
            {
                return;
            }

            message.Delegate.OpenReply(message);
        }

        private void ReplyMarkup_ButtonClick(object sender, ReplyMarkupInlineButtonClickEventArgs e)
        {
            var message = _message;
            if (message == null)
            {
                return;
            }

            message.Delegate.OpenInlineButton(message, e.Button);
        }

        #endregion

        public void Mockup(string message, bool outgoing, DateTime date, bool first = true, bool last = true)
        {
            UpdateMockup(outgoing, first, last);

            Header.Visibility = Visibility.Collapsed;

            Footer.Mockup(outgoing, date);

            Media.Margin = new Thickness(0);
            _placeholder = true;
            FooterToNormal();
            Grid.SetRow(Footer, 2);
            SetTextRow(2);

            Span.Inlines.Clear();
            AppendEmojiAwareInlines(Span.Inlines, message);

            if (ApiInfo.FlowDirection == FlowDirection.LeftToRight && MessageHelper.IsAnyCharacterRightToLeft(message))
            {
                Span.Inlines.Add(new LineBreak());
            }
            else if (ApiInfo.FlowDirection == FlowDirection.RightToLeft && !MessageHelper.IsAnyCharacterRightToLeft(message))
            {
                Span.Inlines.Add(new LineBreak());
            }

            UpdateMockup();
        }

        public void Mockup(string message, string forwarded, bool link, bool outgoing, DateTime date, bool first = true, bool last = true)
        {
            UpdateMockup(outgoing, first, last);

            Header.Visibility = Visibility.Collapsed;

            Footer.Mockup(outgoing, date);

            Media.Margin = new Thickness(0);
            _placeholder = true;
            FooterToNormal();
            Grid.SetRow(Footer, 2);
            SetTextRow(2);
            Span.Inlines.Clear();
            AppendEmojiAwareInlines(Span.Inlines, message);

            if (ApiInfo.FlowDirection == FlowDirection.LeftToRight && MessageHelper.IsAnyCharacterRightToLeft(message))
            {
                Span.Inlines.Add(new LineBreak());
            }
            else if (ApiInfo.FlowDirection == FlowDirection.RightToLeft && !MessageHelper.IsAnyCharacterRightToLeft(message))
            {
                Span.Inlines.Add(new LineBreak());
            }

            HeaderParagraph.Inlines.Add(new Run { Text = Strings.Resources.ForwardedMessage, FontWeight = FontWeights.Normal });
            HeaderParagraph.Inlines.Add(new LineBreak());
            HeaderParagraph.Inlines.Add(new Run { Text = Strings.Resources.From + " ", FontWeight = FontWeights.Normal });

            var hyperlink = new Hyperlink();
            AppendEmojiAwareInlines(hyperlink.Inlines, forwarded);
            hyperlink.UnderlineStyle = UnderlineStyle.None;
            hyperlink.Foreground = GetBrush("MessageHeaderForegroundBrush");
            //hyperlink.Click += (s, args) => FwdFrom_Click(message);

            HeaderParagraph.Inlines.Add(hyperlink);

            Header.Visibility = Visibility.Visible;
            HeaderLabel.Visibility = Visibility.Visible;

            UpdateMockup();
        }

        public void Mockup(string message, string sender, string reply, bool outgoing, DateTime date, bool first = true, bool last = true)
        {
            UpdateMockup(outgoing, first, last);

            Header.Visibility = Visibility.Visible;
            HeaderLabel.Visibility = Visibility.Collapsed;
            if (AdminLabel != null) AdminLabel.Visibility = Visibility.Collapsed;
            if (AdminBadge != null)
            {
                AdminBadge.Visibility = Visibility.Collapsed;
            }

            FindName("Reply");

            Reply.Visibility = Visibility.Visible;
            Reply.Mockup(sender, reply);

            Footer.Mockup(outgoing, date);

            Media.Margin = new Thickness(0);
            _placeholder = true;
            FooterToNormal();
            Grid.SetRow(Footer, 2);
            SetTextRow(2);
            Span.Inlines.Clear();
            AppendEmojiAwareInlines(Span.Inlines, message);

            if (ApiInfo.FlowDirection == FlowDirection.LeftToRight && MessageHelper.IsAnyCharacterRightToLeft(message))
            {
                Span.Inlines.Add(new LineBreak());
            }
            else if (ApiInfo.FlowDirection == FlowDirection.RightToLeft && !MessageHelper.IsAnyCharacterRightToLeft(message))
            {
                Span.Inlines.Add(new LineBreak());
            }

            UpdateMockup();
        }

        public void Mockup(MessageContent content, bool outgoing, DateTime date, bool first = true, bool last = true)
        {
            UpdateMockup(outgoing, first, last);

            Header.Visibility = Visibility.Collapsed;
            Message.Visibility = Visibility.Collapsed;

            Footer.Mockup(outgoing, date);

            Media.Margin = new Thickness(0, 4, 0, 2);
            _placeholder = false;
            FooterToNormal();
            Grid.SetRow(Footer, 3);
            SetTextRow(2);

            if (content is MessageVoiceNote voiceNote)
            {
                var presenter = new VoiceNoteContent();
                presenter.Mockup(voiceNote);

                Media.Child = presenter;
            }
            else if (content is MessageAudio audio)
            {
                var presenter = new AudioContent();
                presenter.Mockup(audio);

                Media.Child = presenter;
            }
            Span.Inlines.Clear();

            UpdateMockup();
        }

        public void Mockup(MessageContent content, string caption, bool outgoing, DateTime date, bool first = true, bool last = true)
        {
            UpdateMockup(outgoing, first, last);

            Header.Visibility = Visibility.Collapsed;

            Footer.Mockup(outgoing, date);

            Media.Margin = new Thickness(-10, -4, -10, 4);
            _placeholder = true;
            FooterToNormal();
            Grid.SetRow(Footer, 4);
            SetTextRow(4);

            if (content is MessagePhoto photo)
            {
                var presenter = new PhotoContent();
                presenter.Mockup(photo);

                Media.Child = presenter;
            }
            Span.Inlines.Clear();
            Span.Inlines.Add(new Run { Text = caption });

            if (ApiInfo.FlowDirection == FlowDirection.LeftToRight && MessageHelper.IsAnyCharacterRightToLeft(caption))
            {
                Span.Inlines.Add(new LineBreak());
            }
            else if (ApiInfo.FlowDirection == FlowDirection.RightToLeft && !MessageHelper.IsAnyCharacterRightToLeft(caption))
            {
                Span.Inlines.Add(new LineBreak());
            }

            UpdateMockup();
        }

        public void UpdateMockup()
        {
            Span.FontSize = (double)App.Current.Resources["MessageFontSize"];
            ContentPanel.CornerRadius = new CornerRadius(SettingsService.Current.Appearance.BubbleRadius);
            // Preview bubbles have no MessageViewModel, so the normal footer
            // layout path does not run. Give the timestamp its own row.
            Grid.SetRow(Footer, 5);
            Message.Margin = new Thickness();
        }

        private void UpdateMockup(bool outgoing, bool first, bool last)
        {
            _plainTextRun = null;
            _plainTextBreak = null;
            var topLeft = 15d;
            var topRight = 15d;
            var bottomRight = 15d;
            var bottomLeft = 15d;

            if (outgoing)
            {
                if (first && last)
                {
                }
                else if (first)
                {
                    bottomRight = 4;
                }
                else if (last)
                {
                    topRight = 4;
                }
                else
                {
                    topRight = 4;
                    bottomRight = 4;
                }
            }
            else
            {
                if (first && last)
                {
                }
                else if (first)
                {
                    bottomLeft = 4;
                }
                else if (last)
                {
                    topLeft = 4;
                }
                else
                {
                    topLeft = 4;
                    bottomLeft = 4;
                }
            }

            ContentPanel.CornerRadius = new CornerRadius(topLeft, topRight, bottomRight, bottomLeft);
            Margin = new Thickness(outgoing ? 50 : 12, first ? 2 : 1, outgoing ? 12 : 50, last ? 2 : 1);
        }





        protected override Size MeasureOverride(Size availableSize)
        {
            var maxWidth = Math.Min(availableSize.Width, Math.Min(double.IsNaN(Width) ? double.PositiveInfinity : Width, MaxWidth));

            var availableWidth = Math.Min(availableSize.Width, Math.Min(double.IsNaN(Width) ? double.PositiveInfinity : Width, 320));
            var availableHeight = Math.Min(availableSize.Height, Math.Min(double.IsNaN(Height) ? double.PositiveInfinity : Height, 420));

            var ttl = false;
            var width = 0.0;
            var height = 0.0;

            var constraint = Tag;
            if (constraint is MessageViewModel viewModel)
            {
                ttl = viewModel.Ttl > 0;
                constraint = viewModel.GeneratedContent ?? viewModel.Content;
            }
            else if (constraint is Message message)
            {
                ttl = message.GetTtlCompat() > 0;
                constraint = message.Content;
            }

            if (constraint is MessageAnimation animationMessage)
            {
                constraint = animationMessage.Animation;
            }
            else if (constraint is MessageInvoice invoiceMessage)
            {
                constraint = invoiceMessage.ProductInfo?.Photo;
            }
            else if (constraint is MessageLocation locationMessage)
            {
                constraint = locationMessage.Location;
            }
            else if (constraint is MessagePhoto photoMessage)
            {
                constraint = photoMessage.Photo;
            }
            else if (constraint is MessageSticker stickerMessage)
            {
                constraint = stickerMessage.Sticker;
            }
            else if (constraint is MessageVenue venueMessage)
            {
                constraint = venueMessage.Venue;
            }
            else if (constraint is MessageVideo videoMessage)
            {
                constraint = videoMessage.Video;
            }
            else if (constraint is MessageVideoNote videoNoteMessage)
            {
                constraint = videoNoteMessage.VideoNote;
            }
            else if (constraint is MessageChatChangePhoto chatChangePhoto)
            {
                constraint = chatChangePhoto.Photo;
            }
            else if (constraint is MessageAlbum album)
            {
                if (album.Messages.Count == 1)
                {
                    if (album.Messages[0].Content is MessagePhoto photoContent)
                    {
                        constraint = photoContent.Photo;
                    }
                    else if (album.Messages[0].Content is MessageVideo videoContent)
                    {
                        constraint = videoContent.Video;
                    }
                }
                else if (album.IsMedia)
                {
                    var positions = album.GetPositionsForWidth(availableWidth + MessageAlbum.ITEM_MARGIN);
                    width = positions.Item2.Width - MessageAlbum.ITEM_MARGIN;
                    height = positions.Item2.Height;

                    goto Calculate; //goto...
                }
            }

            if (constraint is Animation animation)
            {
                width = animation.Width;
                height = animation.Height;

                goto Calculate;
            }
            else if (constraint is Location location)
            {
                width = 320;
                height = 200;

                goto Calculate;
            }
            else if (constraint is Photo photo)
            {
                if (ttl)
                {
                    width = 240;
                    height = 240;
                }
                else if (photo.Sizes.Count > 0)
                {
                    width = photo.Sizes[photo.Sizes.Count - 1].Width;
                    height = photo.Sizes[photo.Sizes.Count - 1].Height;
                }

                goto Calculate;
            }
            else if (constraint is Sticker sticker)
            {
                // We actually don't have to calculate bubble width for stickers,
                // As it might be wider due to reply
                //width = sticker.Width;
                //height = sticker.Height;

                //goto Calculate;
            }
            else if (constraint is Venue venue)
            {
                width = 320;
                height = 200;

                goto Calculate;
            }
            else if (constraint is Video video)
            {
                if (ttl)
                {
                    width = 240;
                    height = 240;
                }
                else
                {
                    width = video.Width;
                    height = video.Height;
                }

                goto Calculate;
            }
            else if (constraint is VideoNote videoNote)
            {
                // We actually don't have to calculate bubble width for video notes,
                // As it might be wider due to reply/forward
                //width = 200;
                //height = 200;

                //goto Calculate;
            }

            //if (constraint is MessageText)
            //{
            //    Message.Measure(new Size(availableSize.Width - 20, availableSize.Height));
            //    return base.MeasureOverride(new Size(Message.DesiredSize.Width + 20, availableSize.Height));
            //}

            _maxWidth = maxWidth;
            return base.MeasureOverride(availableSize);

            Calculate:

            if (Footer.DesiredSize.IsEmpty)
                Footer.Measure(availableSize);

            width = Math.Max(Footer.DesiredSize.Width + /*margin left*/ 8 + /*padding right*/ 6 + /*margin right*/ 6, Math.Max(width, 96));

            if (width > availableWidth || height > availableHeight)
            {
                var ratioX = availableWidth / width;
                var ratioY = availableHeight / height;
                var ratio = Math.Min(ratioX, ratioY);

                _maxWidth = Math.Max(96, width * ratio);
                return base.MeasureOverride(new Size(Math.Max(96, width * ratio), availableSize.Height));
            }
            else
            {
                _maxWidth = Math.Max(96, width);
                return base.MeasureOverride(new Size(Math.Max(96, width), availableSize.Height));
            }
        }

        private void Message_ContextMenuOpening(object sender, ContextMenuEventArgs e)
        {
            e.Handled = true;
        }

        private static bool IsFullMedia(MessageContent content, bool width = false)
        {
            switch (content)
            {
                case MessageLocation location:
                case MessageVenue venue:
                case MessagePhoto photo:
                case MessageVideo video:
                case MessageAnimation animation:
                    return true;
                case MessageAlbum album:
                    return album.IsMedia;
                case MessageInvoice invoice:
                    return width && invoice.ProductInfo?.Photo != null;
                default:
                    return false;
            }
        }
    }
}

