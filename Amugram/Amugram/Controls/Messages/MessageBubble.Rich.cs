using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.ViewModels;
using Amugram.Controls.Messages.Content;
using Amugram.Services;
using Amugram.Views.Popups;
using Windows.UI;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
using Windows.UI.Xaml.Shapes;

namespace Amugram.Controls.Messages
{
    public sealed partial class MessageBubble
    {
        private int _richTextGeneration;
        private readonly List<IContentWithFile> _richMedia = new List<IContentWithFile>();
        private IContentWithFile[] _richMediaSnapshot;
        private readonly Dictionary<string, FrameworkElement> _richAnchors = new Dictionary<string, FrameworkElement>();
        private static readonly object RichRequestLock = new object();
        private static readonly ConditionalWeakTable<RichMessage, RichRequest> RichRequests = new ConditionalWeakTable<RichMessage, RichRequest>();
        private sealed class RichRequest { public Task<BaseObject> Task; }
        private double RichWidth => Math.Max(100, Math.Min(420, Window.Current.Bounds.Width - 56));
        private double RichFontSize => (double)App.Current.Resources["MessageFontSize"];

        private void UpdateRichMessageBlocks(MessageViewModel message, MessageRichMessage content)
        {
            if (MessageBlocks == null) { FindName(nameof(MessageBlocks)); Grid.SetRow(MessageBlocks, Grid.GetRow(Message)); }
            MessageBlocks.Children.Clear(); _richMedia.Clear(); _richMediaSnapshot = null; _richAnchors.Clear();
            MessageBlocks.MaxWidth = RichWidth;
            MessageBlocks.FlowDirection = content.Message.IsRtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            foreach (var block in content.Message.Blocks ?? new PageBlock[0])
            {
                var view = BuildRichBlock(message, block);
                if (view != null) { view.Margin = new Thickness(0, 0, 0, 8); MessageBlocks.Children.Add(view); }
            }
            MessageBlocks.Visibility = Visibility.Visible; Message.Visibility = Visibility.Collapsed;
            _placeholderVertical = false;
            var row = Grid.GetRow(MessageBlocks);
            if (Grid.GetRow(Footer) == row) Grid.SetRow(Footer, row >= 4 ? 5 : row + 1);
            if (!content.Message.IsFull) FetchFullRichMessage(message, content, _richTextGeneration);
        }

        private async void FetchFullRichMessage(MessageViewModel message, MessageRichMessage content, int generation)
        {
            var requestKey = content.Message;
            RichRequest request = null;
            try
            {
                lock (RichRequestLock)
                    request = RichRequests.GetValue(requestKey, key => new RichRequest {
                        Task = message.ProtoService.SendAsync(new GetFullRichMessage(message.ChatId, message.Id)) });
                var response = await request.Task;
                if (response is RichMessage full)
                {
                    if (full.IsFull && _message == message && generation == _richTextGeneration)
                    {
                        content.Message = full;
                        if (message.Delegate is DialogViewModel dialog) dialog.RegisterRichMessageFiles(message);
                        UpdateMessageText(message);
                        StartupDiagnostics.Trace("richmessage.full chat=" + message.ChatId + " message=" + message.Id + " blocks=" + full.Blocks.Count);
                    }
                    else if (!full.IsFull)
                    {
                        RemoveRichRequest(requestKey, request);
                        StartupDiagnostics.Trace("richmessage.fullUnexpected=partial");
                    }
                }
                else if (response is Error error)
                {
                    RemoveRichRequest(requestKey, request);
                    StartupDiagnostics.Trace("richmessage.fullError=" + error.Code + ":" + error.Message);
                }
                else
                {
                    RemoveRichRequest(requestKey, request);
                    StartupDiagnostics.Trace("richmessage.fullUnexpected=" + (response?.GetType().Name ?? "null"));
                }
            }
            catch (Exception error)
            {
                // Failed requests are shared between virtualized cells. Remove
                // only this exact task so a late failure cannot evict a newer
                // retry registered for the same RichMessage.
                RemoveRichRequest(requestKey, request);
                StartupDiagnostics.Trace("richmessage.error=" + error.Message);
            }
        }

        private static void RemoveRichRequest(RichMessage key, RichRequest request)
        {
            if (key == null || request == null) return;
            lock (RichRequestLock)
            {
                if (RichRequests.TryGetValue(key, out var current) && ReferenceEquals(current, request))
                    RichRequests.Remove(key);
            }
        }

        private static void ScrollRichAnchor(FrameworkElement destination)
        {
            DependencyObject parent = destination;
            while ((parent = VisualTreeHelper.GetParent(parent)) != null)
            {
                if (parent is ScrollViewer scroll && scroll.Content is UIElement content)
                {
                    var point = destination.TransformToVisual(content).TransformPoint(new Windows.Foundation.Point());
                    scroll.ChangeView(null, Math.Max(0, point.Y), null);
                    break;
                }
            }
        }

        private RichTextBlock RichTextView(MessageViewModel message, RichText text, double? font = null)
        {
            var block = new RichTextBlock { Foreground = GetBrush("MessageForegroundBrush"),
                FontSize = font ?? RichFontSize, TextWrapping = TextWrapping.Wrap, MaxWidth = RichWidth,
                IsTextSelectionEnabled = true, TextAlignment = TextAlignment.DetectFromContent };
            block.ContextMenuOpening += Message_ContextMenuOpening;
            var paragraph = new Paragraph(); var span = new Span(); paragraph.Inlines.Add(span); block.Blocks.Add(paragraph);
            AppendModernRichText(message, span, text, block);
            return block;
        }

        private void AppendModernRichText(MessageViewModel message, Span target, RichText text, RichTextBlock host)
        {
            if (text == null) return;
            if (text is RichTexts concat) { foreach (var child in concat.Texts) AppendModernRichText(message, target, child, host); return; }
            if (text is RichTextBold || text is RichTextItalic || text is RichTextUnderline || text is RichTextStrikethrough || text is RichTextFixed)
            {
                Span style = text is RichTextUnderline ? (Span)new Underline() : new Span();
                if (text is RichTextBold) style.FontWeight = FontWeights.SemiBold;
                if (text is RichTextItalic) style.FontStyle = FontStyle.Italic;
                if (text is RichTextStrikethrough) style.TextDecorations = TextDecorations.Strikethrough;
                if (text is RichTextFixed) style.FontFamily = new FontFamily("Consolas");
                target.Inlines.Add(style); AppendModernRichText(message, style, RichMessageText.Read(text, "Text") as RichText, host); return;
            }
            if (text is RichTextDateTime date)
            {
                // A null formatting type means the original *rich* text must
                // remain unchanged, including links, styles and custom emoji.
                if (date.FormattingType == null) { AppendModernRichText(message, target, date.Text, host); return; }
                var run = new Run { Text = RichMessageText.FormatDate(date.UnixTime, date.FormattingType, null) };
                target.Inlines.Add(run);
                if (date.FormattingType is DateTimeFormattingTypeRelative)
                    TrackRichRelativeDate(host, run, date);
                return;
            }
            if (text is RichTextSpoiler spoiler)
            {
                // In the W10M RichTextBlock, text-selection gestures take
                // precedence over Hyperlink.Click and turn a tap on the
                // concealed text into a selection handle. The spoiler link is
                // the sole interaction for this block, so keep its body out of
                // the selection gesture recognizer.
                host.IsTextSelectionEnabled = false;
                var link = new Hyperlink { Foreground = GetBrush("MessageForegroundBrush"), UnderlineStyle = UnderlineStyle.None };
                var plain = RichMessageText.Format(spoiler.Text).Text;
                link.Inlines.Add(new Run { Text = new FormattedText(plain, new[] { new TextEntity(0, plain.Length, new TextEntityTypeSpoiler()) }).ReplaceSpoilers(false) });
                var revealed = false;
                link.Click += (sender, args) => {
                    if (revealed) return; revealed = true;
                    var index = target.Inlines.IndexOf(link); if (index < 0) return;
                    var visible = new Span(); AppendModernRichText(message, visible, spoiler.Text, host);
                    target.Inlines.RemoveAt(index); target.Inlines.Insert(index, visible);
                };
                target.Inlines.Add(link); return;
            }
            Action activate = null;
            if (text is RichTextUrl url) activate = () => message.Delegate.OpenUrl(url.Url, true);
            else if (text is RichTextMention mention) activate = () => message.Delegate.OpenUsername(mention.Username);
            else if (text is RichTextMentionName named) activate = () => message.Delegate.OpenUser(named.UserId);
            else if (text is RichTextHashtag hashtag) activate = () => message.Delegate.OpenHashtag(hashtag.Hashtag);
            else if (text is RichTextCashtag cashtag) activate = () => message.Delegate.OpenHashtag(cashtag.Cashtag);
            else if (text is RichTextBankCardNumber card) activate = () => message.Delegate.OpenBankCardNumber(card.BankCardNumber);
            else if (text is RichTextBotCommand command) activate = () => message.Delegate.SendBotCommand(command.BotCommand);
            else if (text is RichTextEmailAddress email) activate = () => message.Delegate.OpenUrl("mailto:" + email.EmailAddress, false);
            else if (text is RichTextPhoneNumber phone) activate = () => message.Delegate.OpenUrl("tel:" + phone.PhoneNumber, false);
            else if (text is RichTextReferenceLink referenceLink) activate = () => {
                if (_richAnchors.TryGetValue(referenceLink.ReferenceName, out var destination)) ScrollRichAnchor(destination);
                else if (!string.IsNullOrEmpty(referenceLink.Url)) message.Delegate.OpenUrl(referenceLink.Url, true);
            };
            if (activate != null)
            {
                var link = new Hyperlink { Foreground = GetBrush("MessageForegroundLinkBrush"), UnderlineStyle = UnderlineStyle.None };
                AppendModernRichText(message, link, RichMessageText.Read(text, "Text") as RichText, host);
                link.Click += (sender, args) => activate(); target.Inlines.Add(link); return;
            }
            if (text is RichTextDiff diff)
            {
                var old = new Span { TextDecorations = TextDecorations.Strikethrough, Foreground = new SolidColorBrush(Color.FromArgb(255, 215, 90, 90)) };
                AppendModernRichText(message, old, diff.OldText, host); target.Inlines.Add(old);
                var current = new Span { Foreground = new SolidColorBrush(Color.FromArgb(255, 65, 170, 90)) };
                AppendModernRichText(message, current, diff.Text, host); target.Inlines.Add(current); return;
            }
            if (text is RichTextMathematicalExpression formula)
            {
                if (MathExpressionView.TryCreate(formula.Expression, GetBrush("MessageForegroundBrush"), host.FontSize, out var math))
                    target.Inlines.Add(new InlineUIContainer { Child = math });
                else
                    target.Inlines.Add(new Run { Text = FormatRichMath(formula.Expression), FontFamily = new FontFamily("Consolas") });
                return;
            }
            if (text is RichTextButton button)
            {
                target.Inlines.Add(new InlineUIContainer { Child = RichButton(message, button.Button) }); return;
            }
            if (text is RichTextCustomEmoji emoji)
            {
                var size = Math.Max(12, host.FontSize * 1.25);
                var holder = CustomEmojiInlineHelper.CreateInlinePlaceholder(size, emoji.AlternativeText);
                target.Inlines.Add(new InlineUIContainer { Child = holder });
                CustomEmojiInlineHelper.LoadAsync(message, new Dictionary<long, List<ContentControl>> {
                    { emoji.CustomEmojiId, new List<ContentControl> { holder } } }, size, false); return;
            }
            if (text is RichTextIcon icon && icon.Document?.DocumentValue != null)
            {
                // RichTextIcon is a real document-backed inline image. It has
                // no plain-text field, so the generic RichMessageText fallback
                // silently discarded it. Track it with the other rich media so
                // the image is refreshed when TDLib reports the download.
                var inlineIcon = new RichInlineIcon(message, icon.Document.DocumentValue,
                    icon.Width > 0 ? icon.Width : (int)Math.Ceiling(host.FontSize),
                    icon.Height > 0 ? icon.Height : (int)Math.Ceiling(host.FontSize));
                _richMedia.Add(inlineIcon);
                _richMediaSnapshot = null;
                target.Inlines.Add(new InlineUIContainer { Child = inlineIcon });
                return;
            }
            if (text is RichTextSubscript || text is RichTextSuperscript)
            {
                // W10M has no inline BaselineAlignment property. A small
                // inline text host supplies the required baseline offset.
                var child = RichTextView(message, RichMessageText.Read(text, "Text") as RichText, host.FontSize * .75);
                child.Margin = text is RichTextSubscript ? new Thickness(0, 5, 0, -5) : new Thickness(0, -5, 0, 5);
                target.Inlines.Add(new InlineUIContainer { Child = child }); return;
            }
            if (text is RichTextMarked marked)
            {
                target.Inlines.Add(new InlineUIContainer { Child = new Border {
                    Background = new SolidColorBrush(Color.FromArgb(80, 255, 200, 30)), CornerRadius = new CornerRadius(2),
                    Child = RichTextView(message, marked.Text, host.FontSize) } }); return;
            }
            if (text is RichTextAnchor anchor)
            {
                // Keep the marker at the inline position. Mapping it to the
                // containing RichTextBlock made reference links jump only to
                // the start of a long paragraph instead of their anchor.
                var marker = new Border { Width = 0, Height = 0, IsHitTestVisible = false };
                _richAnchors[anchor.Name] = marker;
                target.Inlines.Add(new InlineUIContainer { Child = marker });
                return;
            }
            if (text is RichTextAnchorLink anchorLink && string.IsNullOrEmpty(anchorLink.Url))
            {
                var link = new Hyperlink { UnderlineStyle = UnderlineStyle.None, Foreground = GetBrush("MessageForegroundLinkBrush") };
                AppendModernRichText(message, link, anchorLink.Text, host);
                link.Click += (s, e) => { if (_richAnchors.TryGetValue(anchorLink.AnchorName, out var destination)) ScrollRichAnchor(destination); };
                target.Inlines.Add(link); return;
            }
            if (text is RichTextReference reference)
            {
                var marker = new Border { Width = 0, Height = 0, IsHitTestVisible = false };
                _richAnchors[reference.Name] = marker;
                target.Inlines.Add(new InlineUIContainer { Child = marker });
                AppendModernRichText(message, target, reference.Text, host);
                return;
            }
            // The normal entity renderer handles nested styles, links,
            // spoilers, dates and UTF-16 offsets consistently across both paths.
            bool ignored;
            var formatted = RichMessageText.Format(text);
            ReplaceEntities(message, target, formatted.Text, formatted.Entities, out ignored, host);
        }

        private FrameworkElement BuildRichBlock(MessageViewModel message, PageBlock block)
        {
            if (block == null) return null;
            if (block is PageBlockTitle title) { var text = RichTextView(message, title.Title, RichFontSize * 1.55); text.FontWeight = FontWeights.SemiBold; return text; }
            if (block is PageBlockHeader header) { var text = RichTextView(message, header.Header, RichFontSize * 1.3); text.FontWeight = FontWeights.SemiBold; return text; }
            if (block is PageBlockSubheader subheader) { var text = RichTextView(message, subheader.Subheader, RichFontSize * 1.12); text.FontWeight = FontWeights.SemiBold; return text; }
            if (block is PageBlockSubtitle subtitle) return RichTextView(message, subtitle.Subtitle, RichFontSize * 1.12);
            if (block is PageBlockKicker kicker) return RichTextView(message, kicker.Kicker, RichFontSize - 1);
            if (block is PageBlockFooter footer) return RichTextView(message, footer.Footer, RichFontSize - 1);
            if (block is PageBlockThinking thinking) return RichCard(RichTextView(message, thinking.Text), true);
            if (block is PageBlockEmbeddedPost embeddedPost) { var panel = RichChildren(message, embeddedPost.Blocks); AddRichCaption(message, panel, embeddedPost.Caption); return RichCard(panel, true); }
            if (block is PageBlockParagraph paragraph) return RichTextView(message, paragraph.Text);
            if (block is PageBlockSectionHeading heading)
            {
                var text = RichTextView(message, heading.Text, RichFontSize * (heading.Size <= 1 ? 1.55 : heading.Size == 2 ? 1.3 : 1.12));
                text.FontWeight = FontWeights.SemiBold; return text;
            }
            if (block is PageBlockPreformatted code)
            {
                var text = RichTextView(message, code.Text, Math.Max(10, RichFontSize - 1)); text.FontFamily = new FontFamily("Consolas");
                text.TextWrapping = TextWrapping.NoWrap;
                var highlighted = new Span();
                if (code.Text is RichTextPlain && CodeSyntaxHighlighter.Apply(highlighted, code.Text.ToPlainText(), code.Language, GetBrush("MessageForegroundBrush")))
                {
                    text.Blocks.Clear();
                    var codeParagraph = new Paragraph();
                    codeParagraph.Inlines.Add(highlighted);
                    text.Blocks.Add(codeParagraph);
                }
                return RichCard(WithCodeHeader(text, code.Language, code.Text?.ToPlainText()), true);
            }
            if (block is PageBlockDivider) return new Border { Height = 1, Background = GetBrush("MessageForegroundBrush"), Opacity = .25, Width = RichWidth };
            if (block is PageBlockTable table) return RichTable(message, table);
            if (block is PageBlockButtonRow buttons)
            {
                var row = new Grid { MaxWidth = RichWidth, HorizontalAlignment = RichHorizontal(buttons.Align) };
                var i = 0;
                foreach (var button in buttons.Buttons)
                {
                    row.ColumnDefinitions.Add(new ColumnDefinition());
                    var view = RichButton(message, button); view.Margin = new Thickness(2, 0, 2, 0); Grid.SetColumn(view, i++); row.Children.Add(view);
                }
                return row;
            }
            if (block is PageBlockList list)
            {
                var panel = new StackPanel();
                foreach (var item in list.Items)
                {
                    var row = new Grid(); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); row.ColumnDefinitions.Add(new ColumnDefinition());
                    FrameworkElement marker = item.HasCheckbox ? RichCheckbox(item.IsChecked) : new TextBlock {
                        Text = string.IsNullOrEmpty(item.Label) ? "•" : item.Label,
                        FontSize = RichFontSize, Foreground = GetBrush("MessageForegroundBrush"), Margin = new Thickness(0, 0, 8, 0) };
                    row.Children.Add(marker); var body = RichChildren(message, item.Blocks); Grid.SetColumn(body, 1); row.Children.Add(body); panel.Children.Add(row);
                }
                return panel;
            }
            if (block is PageBlockDetails details)
            {
                var body = RichChildren(message, details.Blocks); body.Visibility = details.IsOpen ? Visibility.Visible : Visibility.Collapsed;
                // The header is the button's label. On Mobile a selectable
                // RichTextBlock otherwise consumes the tap before Click.
                var detailsHeader = RichTextView(message, details.Header);
                detailsHeader.IsTextSelectionEnabled = false;
                detailsHeader.IsHitTestVisible = false;
                var panel = new StackPanel(); var button = new Button { Content = detailsHeader, HorizontalAlignment = HorizontalAlignment.Stretch };
                button.Click += (s, e) => body.Visibility = body.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                panel.Children.Add(button); panel.Children.Add(body); return RichCard(panel, false);
            }
            if (block is PageBlockBlockQuote quote)
            {
                var panel = RichChildren(message, quote.Blocks); if (quote.Credit != null) panel.Children.Add(RichTextView(message, quote.Credit, RichFontSize - 1));
                return RichCard(panel, true);
            }
            if (block is PageBlockExpandableBlockQuote expandable)
            {
                var text = RichTextView(message, expandable.Text, RichFontSize - 1); text.MaxLines = 3;
                var panel = new StackPanel(); panel.Children.Add(text);
                if (expandable.Credit != null) panel.Children.Add(RichTextView(message, expandable.Credit, RichFontSize - 1));
                var button = new Button { Content = LocaleService.Current.GetString("Additional.RichShowMore"), Visibility = Visibility.Collapsed };
                var expanded = false;
                // HasOverflowContent is only reliable after the text has been
                // measured. Recheck on reflow (rotation, font/width changes)
                // without subscribing to every layout pass indefinitely.
                EventHandler<object> afterLayout = null;
                afterLayout = (s, e) => {
                    text.LayoutUpdated -= afterLayout;
                    button.Visibility = expanded || text.HasOverflowContent ? Visibility.Visible : Visibility.Collapsed;
                };
                Action checkAfterLayout = () => {
                    button.Visibility = expanded || text.HasOverflowContent ? Visibility.Visible : Visibility.Collapsed;
                    text.LayoutUpdated -= afterLayout; text.LayoutUpdated += afterLayout;
                };
                text.Loaded += (s, e) => checkAfterLayout();
                text.Unloaded += (s, e) => text.LayoutUpdated -= afterLayout;
                text.SizeChanged += (s, e) => checkAfterLayout();
                button.Click += (s, e) => {
                    expanded = !expanded;
                    text.MaxLines = expanded ? 0 : 3;
                    button.Content = LocaleService.Current.GetString(expanded ? "Additional.RichShowLess" : "Additional.RichShowMore");
                    checkAfterLayout();
                };
                panel.Children.Add(button); return RichCard(panel, true);
            }
            if (block is PageBlockPullQuote pull) { var panel = new StackPanel(); panel.Children.Add(RichTextView(message, pull.Text)); if (pull.Credit != null) panel.Children.Add(RichTextView(message, pull.Credit, RichFontSize - 1)); return RichCard(panel, true); }
            if (block is PageBlockCover cover) return BuildRichBlock(message, cover.Cover);
            if (block is PageBlockCollage collage)
            {
                var grid = new Grid { Width = RichWidth }; grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.ColumnDefinitions.Add(new ColumnDefinition());
                var index = 0;
                foreach (var child in collage.Blocks)
                {
                    var view = BuildRichBlock(message, child); if (view == null) continue;
                    if (index % 2 == 0) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    view.MaxWidth = RichWidth / 2 - 4; view.Margin = new Thickness(2);
                    Grid.SetRow(view, index / 2); Grid.SetColumn(view, index % 2); grid.Children.Add(view); index++;
                }
                var panel = new StackPanel(); panel.Children.Add(grid); AddRichCaption(message, panel, collage.Caption); return panel;
            }
            if (block is PageBlockSlideshow slideshow)
            {
                var items = new List<FrameworkElement>();
                foreach (var child in slideshow.Blocks) { var view = BuildRichBlock(message, child); if (view != null) items.Add(view); }
                var flip = new Amugram.Controls.RichSlideshowView(items) { Height = RichWidth, MaxWidth = RichWidth };
                var panel = new StackPanel(); panel.Children.Add(flip); AddRichCaption(message, panel, slideshow.Caption); return panel;
            }
            if (block is PageBlockAnchor anchor) { var marker = new Border { Height = 0 }; _richAnchors[anchor.Name] = marker; return marker; }
            if (block is PageBlockPhoto photo && photo.Photo != null) return RichMedia(message, new MessagePhoto { Photo = photo.Photo, HasSpoiler = photo.HasSpoiler }, photo.Caption, photo.HasSpoiler);
            if (block is PageBlockVideo video && video.Video != null) return RichMedia(message, new MessageVideo { Video = video.Video, HasSpoiler = video.HasSpoiler }, video.Caption, video.HasSpoiler);
            if (block is PageBlockAnimation animation && animation.Animation != null) return RichMedia(message, new MessageAnimation { Animation = animation.Animation, HasSpoiler = animation.HasSpoiler }, animation.Caption, animation.HasSpoiler);
            if (block is PageBlockAudio audio && audio.Audio != null) return RichMedia(message, new MessageAudio { Audio = audio.Audio }, audio.Caption, false);
            if (block is PageBlockDocument document && document.Document != null) return RichMedia(message, new MessageDocument { Document = document.Document }, document.Caption, false);
            if (block is PageBlockVoiceNote voice && voice.VoiceNote != null) return RichMedia(message, new MessageVoiceNote { VoiceNote = voice.VoiceNote }, voice.Caption, false);
            if (block is PageBlockMap map) return RichMedia(message, new MessageLocation { Location = map.Location }, map.Caption, false);
            if (block is PageBlockMathematicalExpression formula)
            {
                // Render supported math with real stacked XAML layout. Unknown
                // LaTeX commands keep the readable formatter/source fallback.
                if (MathExpressionView.TryCreate(formula.Expression, GetBrush("MessageForegroundBrush"), RichFontSize, out var math))
                    return RichCard(math, false);
                return RichCard(new TextBlock { Text = FormatRichMath(formula.Expression), FontFamily = new FontFamily("Consolas"), FontSize = RichFontSize,
                    Foreground = GetBrush("MessageForegroundBrush"), TextWrapping = TextWrapping.Wrap }, false);
            }
            // Instant View-only blocks and future nodes preserve their text
            // instead of silently dropping a whole section of a message.
            var fallback = RichMessageText.Preview(new RichMessage { Blocks = new[] { block } });
            if (string.IsNullOrWhiteSpace(fallback.Text)) return null;
            var fallbackBlock = new RichTextBlock { FontSize = RichFontSize, Foreground = GetBrush("MessageForegroundBrush"), TextWrapping = TextWrapping.Wrap };
            var p = new Paragraph(); var span = new Span(); p.Inlines.Add(span); fallbackBlock.Blocks.Add(p);
            bool ignored; ReplaceEntities(message, span, fallback.Text, fallback.Entities, out ignored, fallbackBlock); return fallbackBlock;
        }

        private StackPanel RichChildren(MessageViewModel message, IEnumerable<PageBlock> blocks)
        {
            var panel = new StackPanel { MaxWidth = RichWidth };
            foreach (var child in blocks ?? new PageBlock[0]) { var view = BuildRichBlock(message, child); if (view != null) { view.Margin = new Thickness(0, 0, 0, 6); panel.Children.Add(view); } }
            return panel;
        }

        private Border RichCard(UIElement child, bool quote)
        {
            return new Border { Child = child, BorderBrush = GetBrush("MessageForegroundLinkBrush"), BorderThickness = quote ? new Thickness(3, 0, 0, 0) : new Thickness(1),
                Background = new SolidColorBrush(Color.FromArgb(24, 128, 128, 128)), Padding = new Thickness(8), CornerRadius = new CornerRadius(5), MaxWidth = RichWidth };
        }

        private static HorizontalAlignment RichHorizontal(PageBlockHorizontalAlignment alignment) => alignment is PageBlockHorizontalAlignmentCenter
            ? HorizontalAlignment.Center : alignment is PageBlockHorizontalAlignmentRight ? HorizontalAlignment.Right : HorizontalAlignment.Left;

        private FrameworkElement RichTable(MessageViewModel message, PageBlockTable table)
        {
            var placements = RichTablePlacement.Layout(table.Cells);
            var columns = placements.Count == 0 ? 0 : placements.Max(p => p.Column + p.ColumnSpan);
            var rows = placements.Count == 0 ? 0 : placements.Max(p => p.Row + p.RowSpan);
            var grid = new Grid { Width = Math.Max(RichWidth, columns * 60), MinWidth = 100 };
            for (var i = 0; i < rows; i++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var i = 0; i < columns; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            foreach (var placement in placements)
            {
                var cell = placement.Cell;
                var text = RichTextView(message, cell.Text, Math.Max(10, RichFontSize - 1));
                var padding = table.IsCompact ? 5 : 9;
                text.MaxWidth = Math.Max(20, grid.Width / Math.Max(1, columns) * placement.ColumnSpan - padding * 2);
                text.HorizontalAlignment = HorizontalAlignment.Stretch;
                text.TextAlignment = cell.Align is PageBlockHorizontalAlignmentCenter ? TextAlignment.Center : cell.Align is PageBlockHorizontalAlignmentRight ? TextAlignment.Right : TextAlignment.Left;
                text.VerticalAlignment = cell.Valign is PageBlockVerticalAlignmentMiddle ? VerticalAlignment.Center : cell.Valign is PageBlockVerticalAlignmentBottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
                if (cell.IsHeader) text.FontWeight = FontWeights.SemiBold;
                var border = new Border { Child = text, Padding = new Thickness(padding),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(80, 128, 128, 128)), BorderThickness = new Thickness(table.IsBordered ? .5 : 0),
                    Background = cell.IsHeader || (table.IsStriped && placement.Row % 2 == 1) ? new SolidColorBrush(Color.FromArgb(24, 128, 128, 128)) : null };
                Grid.SetRow(border, placement.Row); Grid.SetColumn(border, placement.Column);
                Grid.SetRowSpan(border, placement.RowSpan); Grid.SetColumnSpan(border, placement.ColumnSpan); grid.Children.Add(border);
            }
            var scroll = new ScrollViewer { Content = grid, HorizontalScrollMode = ScrollMode.Enabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollMode = ScrollMode.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled, MaxWidth = RichWidth };
            var panel = new StackPanel(); if (table.Caption != null) panel.Children.Add(RichTextView(message, table.Caption)); panel.Children.Add(scroll); return panel;
        }

        private Button RichButton(MessageViewModel message, InlineButton button)
        {
            var label = RichTextView(message, button.Text, 15); label.Foreground = new SolidColorBrush(Colors.White);
            var view = new Button { Content = label, Padding = new Thickness(10, 7, 10, 7), HorizontalAlignment = HorizontalAlignment.Stretch,
                Background = GetBrush("MessageForegroundLinkBrush"), MinHeight = 40 };
            if (button.Style is ButtonStylePrimary)
            {
                view.Background = GetBrush("TelegramBackgroundAccentBrush");
                label.Foreground = ReplyMarkupPanel.ContrastingForeground(view.Background);
            }
            else if (button.Style is ButtonStyleDanger) view.Background = new SolidColorBrush(Color.FromArgb(255, 190, 45, 45));
            else if (button.Style is ButtonStyleSuccess) view.Background = new SolidColorBrush(Color.FromArgb(255, 40, 140, 80));
            else if (button.Style is ButtonStyleLink) { view.Background = new SolidColorBrush(Colors.Transparent); label.Foreground = GetBrush("MessageForegroundLinkBrush"); }
            view.IsEnabled = !(button.Type is InlineKeyboardButtonTypeDisabled);
            view.Click += async (s, e) =>
            {
                if (button.Type is InlineKeyboardButtonTypeCopyText copy) MessageHelper.CopyText(copy.Text);
                else if (button.Type is InlineKeyboardButtonTypeUser user) message.Delegate.OpenUser(user.UserId);
                else if (button.Type is InlineKeyboardButtonTypeCallbackWithPassword)
                    await MessagePopup.ShowAsync(LocaleService.Current.GetString("Additional.RichUnsupportedAction"), Strings.Resources.AppName, Strings.Resources.OK);
                else message.Delegate.OpenInlineButton(message, new InlineKeyboardButton { Text = button.Text.ToPlainText(), Type = button.Type });
            };
            return view;
        }

        private static string FormatRichMath(string source)
        {
            if (string.IsNullOrEmpty(source)) return source ?? string.Empty;
            return LatexReadableFormatter.TryFormat(source, out var readable) ? readable : source;
        }

        private sealed class RichRelativeDate
        {
            public Run Run;
            public RichTextDateTime Date;
        }

        private static readonly HashSet<RichRelativeDate> RichRelativeDates = new HashSet<RichRelativeDate>();
        private static DispatcherTimer _richRelativeDateTimer;

        private static void TrackRichRelativeDate(RichTextBlock host, Run run, RichTextDateTime date)
        {
            var entry = new RichRelativeDate { Run = run, Date = date };
            host.Loaded += (s, e) => SetRichRelativeDateActive(entry, true);
            host.Unloaded += (s, e) => SetRichRelativeDateActive(entry, false);
            // A spoiler can reveal a new date in a host which is already loaded.
            if (host.ActualHeight > 0) SetRichRelativeDateActive(entry, true);
        }

        private static void SetRichRelativeDateActive(RichRelativeDate entry, bool active)
        {
            if (active)
            {
                if (!RichRelativeDates.Add(entry)) return;
                entry.Run.Text = RichMessageText.FormatDate(entry.Date.UnixTime, entry.Date.FormattingType, null);
            }
            else if (!RichRelativeDates.Remove(entry)) return;
            ScheduleRichRelativeDates();
        }

        private static void RefreshRichRelativeDates()
        {
            _richRelativeDateTimer?.Stop();
            foreach (var entry in RichRelativeDates)
            {
                var formatted = RichMessageText.FormatDate(entry.Date.UnixTime, entry.Date.FormattingType, null);
                if (entry.Run.Text != formatted) entry.Run.Text = formatted;
            }
            ScheduleRichRelativeDates();
        }

        private static void ScheduleRichRelativeDates()
        {
            _richRelativeDateTimer?.Stop();
            if (RichRelativeDates.Count == 0) return;
            if (_richRelativeDateTimer == null)
            {
                _richRelativeDateTimer = new DispatcherTimer();
                _richRelativeDateTimer.Tick += (s, e) => RefreshRichRelativeDates();
            }
            var now = DateTimeOffset.Now.ToUnixTimeSeconds();
            long delay = 3600;
            foreach (var entry in RichRelativeDates)
                delay = Math.Min(delay, RichRelativeDateDelay(entry.Date.UnixTime, now));
            _richRelativeDateTimer.Interval = TimeSpan.FromSeconds(Math.Max(1, delay));
            _richRelativeDateTimer.Start();
        }

        // Match FormatDate's unit boundaries. One shared timer wakes at the
        // next visible change, and stops entirely when all hosts unload.
        private static long RichRelativeDateDelay(long timestamp, long now)
        {
            var delta = timestamp - now;
            var seconds = Math.Abs(delta);
            if (seconds < 5) return delta >= 0 ? delta + 5 : 5 - seconds;
            long unit, lower, upper;
            if (seconds < 60) { unit = 1; lower = 5; upper = 60; }
            else if (seconds < 3600) { unit = 60; lower = 60; upper = 3600; }
            else if (seconds < 86400) { unit = 3600; lower = 3600; upper = 86400; }
            else if (seconds < 604800) { unit = 86400; lower = 86400; upper = 604800; }
            else if (seconds < 2592000) { unit = 604800; lower = 604800; upper = 2592000; }
            else if (seconds < 31536000) { unit = 2592000; lower = 2592000; upper = 31536000; }
            else { unit = 31536000; lower = 31536000; upper = long.MaxValue; }
            return Math.Max(1, delta > 0
                ? Math.Min(seconds % unit + 1, seconds - lower + 1)
                : Math.Min(unit - seconds % unit, upper - seconds));
        }

        private FrameworkElement RichCheckbox(bool isChecked)
        {
            var foreground = GetBrush("MessageForegroundBrush");
            var cell = new Grid { Width = 18, Height = 18, Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            cell.Children.Add(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(2),
                BorderThickness = new Thickness(1.5), BorderBrush = foreground,
                Background = isChecked ? GetBrush("TelegramBackgroundAccentBrush") : new SolidColorBrush(Colors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            if (isChecked)
            {
                var check = new PathGeometry();
                var figure = new PathFigure { StartPoint = new Windows.Foundation.Point(3.2, 8.2), IsClosed = false, IsFilled = false };
                figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(6.5, 11) });
                figure.Segments.Add(new LineSegment { Point = new Windows.Foundation.Point(13.5, 4) });
                check.Figures.Add(figure);
                cell.Children.Add(new Path { Data = check, Stroke = new SolidColorBrush(Colors.White), StrokeThickness = 2,
                    StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    Width = 18, Height = 18, IsHitTestVisible = false });
            }
            return cell;
        }

        private void AddRichCaption(MessageViewModel message, StackPanel panel, PageBlockCaption caption)
        {
            if (caption?.Text != null) panel.Children.Add(RichTextView(message, caption.Text));
            if (caption?.Credit != null) panel.Children.Add(RichTextView(message, caption.Credit, Math.Max(10, RichFontSize - 1)));
        }

        private FrameworkElement RichMedia(MessageViewModel message, MessageContent content, PageBlockCaption caption, bool spoiler)
        {
            var original = message.Get();
            var model = new MessageViewModel(message.ProtoService, message.PlaybackService, message.Delegate,
                new Message { Id = message.Id, ChatId = message.ChatId, Date = message.Date, SenderId = original.SenderId, IsOutgoing = original.IsOutgoing, Content = content });
            FrameworkElement view = content is MessagePhoto ? (FrameworkElement)new PhotoContent(model)
                : content is MessageVideo ? new VideoContent(model) : content is MessageAnimation ? new AnimationContent(model)
                : content is MessageLocation ? new LocationContent(model) : content is MessageAudio ? new AudioContent(model) : content is MessageVoiceNote ? new VoiceNoteContent(model) : (FrameworkElement)new DocumentContent(model);
            view.MaxWidth = RichWidth;
            if (view is IContentWithFile files)
            {
                _richMedia.Add(files);
                _richMediaSnapshot = null;
            }
            var panel = new StackPanel();
            if (spoiler)
            {
                var grid = new Grid(); grid.Children.Add(view); view.Opacity = 0;
                var reveal = new Button { Content = LocaleService.Current.GetString("Additional.RichReveal"), HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
                reveal.Click += (s, e) => { view.Opacity = 1; grid.Children.Remove(reveal); }; grid.Children.Add(reveal); panel.Children.Add(grid);
            }
            else panel.Children.Add(view);
            AddRichCaption(message, panel, caption); return panel;
        }

        private sealed class RichInlineIcon : ContentControl, IContentWithFile
        {
            private readonly File _file;
            private readonly MessageViewModel _message;
            private readonly Image _image;

            public MessageViewModel Message => _message;

            public RichInlineIcon(MessageViewModel message, File file, int width, int height)
            {
                _message = message;
                _file = file;
                var requestedWidth = Math.Max(1, width);
                var requestedHeight = Math.Max(1, height);
                var scale = Math.Min(1d, 128d / Math.Max(requestedWidth, requestedHeight));
                Width = Math.Max(1, requestedWidth * scale);
                Height = Math.Max(1, requestedHeight * scale);
                VerticalAlignment = VerticalAlignment.Center;
                IsHitTestVisible = false;
                _image = new Image { Stretch = Windows.UI.Xaml.Media.Stretch.Uniform };
                Content = _image;
                Refresh(file);
            }

            public void UpdateMessage(MessageViewModel message) { }
            public bool IsValid(MessageContent content, bool primary) => false;
            public void UpdateMessageContentOpened(MessageViewModel message) { }

            public void UpdateFile(MessageViewModel message, File file)
            {
                if (file != null && file.Id == _file.Id) Refresh(file);
            }

            private void Refresh(File file)
            {
                if (file?.Local?.IsDownloadingCompleted == true && !string.IsNullOrEmpty(file.Local.Path))
                {
                    try { _image.Source = new BitmapImage(new Uri("file:///" + file.Local.Path.Replace('\\', '/'))); }
                    catch { _image.Source = null; }
                }
                else if (file?.Local?.CanBeDownloaded == true && !file.Local.IsDownloadingActive)
                {
                    _message.ProtoService.DownloadFile(file.Id, 1);
                }
            }
        }
    }
}
