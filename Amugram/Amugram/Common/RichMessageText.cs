using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using Telegram.Td.Api;
using Amugram.Services;

namespace Amugram.Common
{
    // Shared text projection for rich bubbles, previews, copy and accessibility.
    // Offsets are always UTF-16. A custom emoji keeps its id even when it comes
    // from a table, button or nested quote instead of a MessageText entity.
    public static class RichMessageText
    {
        public static FormattedText Format(RichText value)
        {
            var text = new StringBuilder();
            var entities = new List<TextEntity>();
            Append(value, text, entities, 0);
            return new FormattedText(text.ToString(), entities);
        }

        public static FormattedText Preview(RichMessage message, int maxCharacters = int.MaxValue)
        {
            var text = new StringBuilder();
            var entities = new List<TextEntity>();
            if (message?.Blocks != null)
                foreach (var block in message.Blocks) AppendBlock(block, text, entities, 0, maxCharacters);
            return new FormattedText(text.ToString(), entities);
        }

        // Mirrors Unigram's PageBlockHelper.GetPreviewText for the virtualized
        // chat list. Keep this projection bounded and preserve rich-text entity
        // offsets so custom emoji and styles stay aligned with the visible text.
        public static FormattedText PreviewForChatList(RichMessage message, int maxCharacters = 150)
        {
            var builder = new ChatListPreviewBuilder(maxCharacters);
            if (message?.Blocks != null) builder.AppendBlocks(message.Blocks, 0);
            return builder.ToFormattedText();
        }

        private sealed class ChatListPreviewBuilder
        {
            private const string Separator = "  ";
            private const int MaxDepth = 32;
            private const int MaxItems = 256;
            private readonly StringBuilder _text = new StringBuilder();
            private readonly List<TextEntity> _entities = new List<TextEntity>();
            private readonly int _maxCharacters;
            private bool _truncated;
            private int _visited;

            public ChatListPreviewBuilder(int maxCharacters)
            {
                _maxCharacters = Math.Max(1, Math.Min(1024, maxCharacters));
            }

            public FormattedText ToFormattedText()
            {
                _text.Replace('\r', ' ').Replace('\n', ' ');
                return new FormattedText(_text.ToString(), _entities);
            }

            public void AppendBlocks(object blocks, int depth)
            {
                var list = blocks as IEnumerable;
                if (list == null || depth > MaxDepth) return;
                var index = 0;
                foreach (var block in list)
                {
                    if (_truncated || ++_visited > MaxItems) break;
                    var start = _text.Length;
                    if (index > 0) AppendText(Separator);
                    var contentStart = _text.Length;
                    AppendBlock(block, depth + 1);
                    if (!_truncated && _text.Length == contentStart)
                    {
                        _text.Length = start;
                    }
                    else index++;
                    ClipIfNeeded();
                }
            }

            private void AppendBlock(object block, int depth)
            {
                if (block == null || depth > MaxDepth || _truncated) return;
                var name = block.GetType().Name;
                switch (name)
                {
                    case "PageBlockTitle": AppendStyled(Read(block, "Title") as RichText, new TextEntityTypeBold(), depth); return;
                    case "PageBlockHeader": AppendStyled(Read(block, "Header") as RichText, new TextEntityTypeBold(), depth); return;
                    case "PageBlockSubheader": AppendStyled(Read(block, "Subheader") as RichText, new TextEntityTypeBold(), depth); return;
                    case "PageBlockSectionHeading": AppendStyled(Read(block, "Text") as RichText, new TextEntityTypeBold(), depth); return;
                    case "PageBlockPullQuote":
                        AppendStyled(Read(block, "Text") as RichText, new TextEntityTypeBold(), depth);
                        return;
                    case "PageBlockParagraph":
                    case "PageBlockFooter":
                    case "PageBlockKicker":
                    case "PageBlockSubtitle":
                    case "PageBlockThinking":
                    case "PageBlockPreformatted":
                        AppendRich(Read(block, name == "PageBlockSubtitle" ? "Subtitle" : name == "PageBlockFooter" ? "Footer" : name == "PageBlockKicker" ? "Kicker" : "Text") as RichText, depth);
                        return;
                    case "PageBlockBlockQuote":
                        AppendBlocks(Read(block, "Blocks"), depth + 1);
                        return;
                    case "PageBlockExpandableBlockQuote":
                        var quoteBlocks = Read(block, "Blocks");
                        if (quoteBlocks != null) AppendBlocks(quoteBlocks, depth + 1);
                        else AppendRich(Read(block, "Text") as RichText, depth);
                        return;
                    case "PageBlockDetails":
                        AppendRich(Read(block, "Header") as RichText, depth);
                        return;
                    case "PageBlockAuthorDate":
                        AppendRich(Read(block, "Author") as RichText, depth);
                        return;
                    case "PageBlockMathematicalExpression":
                        AppendText(Read(block, "Expression") as string);
                        return;
                    case "PageBlockMap":
                        AppendText(Strings.Resources.Map);
                        var mapCaption = Read(block, "Caption");
                        AppendCaptionText(mapCaption, depth);
                        return;
                    case "PageBlockList":
                        AppendList(Read(block, "Items"), depth + 1);
                        return;
                    case "PageBlockTable":
                        var tableCaption = Read(block, "Caption") as RichText;
                        if (tableCaption == null) AppendText(LocaleService.Current.GetString("Additional.ChatPreviewTable"));
                        else AppendRich(tableCaption, depth);
                        return;
                    case "PageBlockAudio":
                        AppendAudio(Read(block, "Audio"));
                        return;
                    case "PageBlockDocument":
                        var document = Read(block, "Document");
                        var documentName = Read(document, "FileName") as string;
                        AppendText(!string.IsNullOrEmpty(documentName) ? documentName : Strings.Resources.AttachDocument);
                        return;
                    case "PageBlockCover":
                        AppendBlock(Read(block, "Cover"), depth + 1);
                        return;
                    case "PageBlockPhoto": AppendText(Strings.Resources.AttachPhoto); return;
                    case "PageBlockVideo": AppendText(Strings.Resources.AttachVideo); return;
                    case "PageBlockAnimation": AppendText(Strings.Resources.AttachGif); return;
                    case "PageBlockVoiceNote": AppendText(Strings.Resources.AttachAudio); return;
                    case "PageBlockCollage": AppendText(LocaleService.Current.GetString("Additional.ChatPreviewCollage")); return;
                    case "PageBlockSlideshow": AppendText(LocaleService.Current.GetString("Additional.ChatPreviewSlideshow")); return;
                    case "PageBlockUnsupported": AppendText(Strings.Resources.UnsupportedAttachment); return;
                    case "PageBlockButtonRow":
                        AppendButtons(Read(block, "Buttons"), depth + 1);
                        return;
                    case "PageBlockCaption":
                        AppendRich(Read(block, "Text") as RichText, depth);
                        return;
                    case "PageBlockEmbeddedPost":
                        AppendRich(Read(block, "Author") as RichText, depth);
                        AppendBlocks(Read(block, "Blocks"), depth + 1);
                        return;
                    case "PageBlockRelatedArticles":
                        AppendRich(Read(block, "Header") as RichText, depth);
                        return;
                    case "PageBlockChatLink":
                        AppendText(Read(block, "Title") as string);
                        return;
                    default:
                        // Keep unknown future text-bearing blocks readable without
                        // reflecting into file/media graphs or loading their assets.
                        AppendRich(Read(block, "Text") as RichText, depth);
                        return;
                }
            }

            private void AppendCaptionText(object caption, int depth)
            {
                var text = Read(caption, "Text") as RichText;
                if (text != null)
                {
                    if (_text.Length > 0) AppendText(Separator);
                    AppendRich(text, depth + 1);
                }
            }

            private void AppendList(object items, int depth)
            {
                var list = items as IEnumerable;
                if (list == null) return;
                var index = 0;
                foreach (var item in list)
                {
                    if (_truncated || ++_visited > MaxItems) break;
                    var start = _text.Length;
                    if (index > 0) AppendText(Separator);
                    var value = Read(item, "Value") is int number ? number : 0;
                    var label = Read(item, "Label") as string;
                    var checkbox = Read(item, "HasCheckbox") is bool hasCheckbox && hasCheckbox;
                    if (value != 0)
                    {
                        if (string.IsNullOrEmpty(label)) label = value.ToString(CultureInfo.CurrentCulture);
                        AppendText(label.EndsWith(".", StringComparison.Ordinal) ? label + " " : label + ". ");
                        if (checkbox) AppendCheckbox(Equals(Read(item, "IsChecked"), true));
                    }
                    else if (checkbox) AppendCheckbox(Equals(Read(item, "IsChecked"), true));
                    else AppendText("• ");
                    AppendBlocks(Read(item, "Blocks"), depth + 1);
                    if (!_truncated && _text.Length == start)
                    {
                        _text.Length = start;
                    }
                    else if (_text.Length > start) index++;
                    ClipIfNeeded();
                }
            }

            private void AppendButtons(object buttons, int depth)
            {
                var list = buttons as IEnumerable;
                if (list == null) return;
                var index = 0;
                foreach (var button in list)
                {
                    if (_truncated || ++_visited > MaxItems) break;
                    var start = _text.Length;
                    if (index > 0) AppendText(Separator);
                    AppendRich(Read(button, "Text") as RichText, depth + 1);
                    if (!_truncated && _text.Length == start)
                    {
                        _text.Length = start;
                    }
                    else if (_text.Length > start) index++;
                    ClipIfNeeded();
                }
            }

            private void AppendAudio(object audio)
            {
                if (audio == null) { AppendText(Strings.Resources.AttachAudio); return; }
                var title = Read(audio, "Title") as string;
                var performer = Read(audio, "Performer") as string;
                var fileName = Read(audio, "FileName") as string;
                if (!string.IsNullOrEmpty(performer) && !string.IsNullOrEmpty(title)) AppendText(performer + " – " + title);
                else if (!string.IsNullOrEmpty(title)) AppendText(title);
                else AppendText(!string.IsNullOrEmpty(fileName) ? fileName : Strings.Resources.AttachAudio);
            }

            private void AppendCheckbox(bool isChecked)
            {
                AppendText(isChecked ? "☑ " : "☐ ");
            }

            private void AppendStyled(RichText value, TextEntityType type, int depth)
            {
                var start = _text.Length;
                AppendRich(value, depth + 1);
                if (_text.Length > start) _entities.Add(new TextEntity(start, _text.Length - start, type));
            }

            private void AppendRich(RichText value, int depth)
            {
                if (value == null || depth > MaxDepth || _truncated) return;
                // One look-ahead code unit lets the builder distinguish an
                // exactly-full excerpt from text that needs an ellipsis.
                Append(value, _text, _entities, depth, _maxCharacters + 2);
                ClipIfNeeded();
            }

            private void AppendText(string value)
            {
                if (string.IsNullOrEmpty(value) || _truncated) return;
                var remaining = _maxCharacters + 1 - _text.Length;
                if (remaining <= 0) { ClipIfNeeded(); return; }
                var length = Math.Min(value.Length, remaining);
                if (length > 0 && length < value.Length && char.IsHighSurrogate(value[length - 1])) length--;
                _text.Append(value, 0, length);
                if (length < value.Length) ClipIfNeeded();
            }

            private void ClipIfNeeded()
            {
                // A preview exactly at the limit is complete. Only replace its
                // final character when an additional code unit was observed.
                if (_truncated || _text.Length <= _maxCharacters) return;
                var length = _maxCharacters - 1;
                if (length > 0 && char.IsHighSurrogate(_text[length - 1])) length--;
                for (var i = _entities.Count - 1; i >= 0; i--)
                {
                    var entity = _entities[i];
                    if (entity.Offset >= length)
                    {
                        _entities.RemoveAt(i);
                    }
                    else if ((long)entity.Offset + entity.Length > length)
                    {
                        if (entity.Type is TextEntityTypeCustomEmoji)
                        {
                            length = entity.Offset;
                            _entities.RemoveAt(i);
                        }
                        else entity.Length = length - entity.Offset;
                    }
                }
                _text.Length = length;
                if (_maxCharacters > 0) _text.Append('\u2026');
                _truncated = true;
            }
        }

        private static void Append(RichText value, StringBuilder text, List<TextEntity> entities, int depth, int maxCharacters = int.MaxValue)
        {
            if (value == null || depth > 64 || text.Length >= maxCharacters) return;
            var start = text.Length;
            TextEntityType type = null;
            if (value is RichTextPlain plain) { AppendLimited(plain.Text, text, maxCharacters); return; }
            if (value is RichTexts concat) { foreach (var child in concat.Texts) { if (text.Length >= maxCharacters) break; Append(child, text, entities, depth + 1, maxCharacters); } return; }
            if (value is RichTextCustomEmoji emoji)
            {
                var alternative = string.IsNullOrEmpty(emoji.AlternativeText) ? "\uFFFC" : emoji.AlternativeText;
                // A bounded preview must not split a surrogate pair or a ZWJ
                // sequence. The replacement still carries the emoji id.
                if (alternative.Length > maxCharacters - text.Length) alternative = "\uFFFC";
                text.Append(alternative);
                type = new TextEntityTypeCustomEmoji(emoji.CustomEmojiId);
            }
            else if (value is RichTextMathematicalExpression formula) { AppendLimited(formula.Expression, text, maxCharacters); return; }
            else if (value is RichTextDateTime date)
            {
                // Without a formatting type TDLib requires the original rich
                // text, including its nested entities, to remain unchanged.
                if (date.FormattingType == null) { Append(date.Text, text, entities, depth + 1, maxCharacters); return; }
                var formatted = FormatDate(date.UnixTime, date.FormattingType, date.Text?.ToPlainText());
                AppendLimited(formatted, text, maxCharacters);
                // Preserve the timestamp and formatting for copy and for the
                // message renderer. A clipped preview remains plain text.
                if (text.Length - start == formatted.Length)
                    type = new TextEntityTypeDateTime(date.UnixTime, date.FormattingType);
            }
            else
            {
                if (value is RichTextBold) type = new TextEntityTypeBold();
                else if (value is RichTextItalic) type = new TextEntityTypeItalic();
                else if (value is RichTextUnderline) type = new TextEntityTypeUnderline();
                else if (value is RichTextStrikethrough) type = new TextEntityTypeStrikethrough();
                else if (value is RichTextSpoiler) type = new TextEntityTypeSpoiler();
                // This TDLib build has no TextEntityTypeMarked. RichMessage
                // rendering handles RichTextMarked directly, while this text
                // projection preserves its child without inventing an API type.
                else if (value is RichTextFixed) type = new TextEntityTypeCode();
                else if (value is RichTextUrl url) type = new TextEntityTypeTextUrl(url.Url);
                else if (value is RichTextMentionName mention) type = new TextEntityTypeMentionName(mention.UserId);
                else if (value is RichTextMention) type = new TextEntityTypeMention();
                else if (value is RichTextHashtag) type = new TextEntityTypeHashtag();
                else if (value is RichTextCashtag) type = new TextEntityTypeCashtag();
                else if (value is RichTextBankCardNumber) type = new TextEntityTypeBankCardNumber();
                else if (value is RichTextBotCommand) type = new TextEntityTypeBotCommand();
                else if (value is RichTextEmailAddress) type = new TextEntityTypeEmailAddress();
                else if (value is RichTextPhoneNumber) type = new TextEntityTypePhoneNumber();
                else if (value is RichTextAnchorLink anchor) type = new TextEntityTypeTextUrl(anchor.Url);
                else if (value is RichTextReferenceLink reference) type = new TextEntityTypeTextUrl(reference.Url);
                var child = Read(value, "Text") as RichText;
                if (value is RichTextButton button) child = button.Button?.Text;
                Append(child, text, entities, depth + 1, maxCharacters);
            }
            if (type != null && text.Length > start) entities.Add(new TextEntity(start, text.Length - start, type));
        }

        private static void AppendLimited(string value, StringBuilder text, int maxCharacters)
        {
            if (string.IsNullOrEmpty(value)) return;
            var length = Math.Min(value.Length, Math.Max(0, maxCharacters - text.Length));
            if (length > 0 && length < value.Length && char.IsHighSurrogate(value[length - 1])) length--;
            if (length > 0) text.Append(value, 0, length);
        }

        public static object Read(object value, string property)
        {
            return value?.GetType().GetRuntimeProperty(property)?.GetValue(value);
        }

        private static void AppendBlock(object value, StringBuilder text, List<TextEntity> entities, int depth, int maxCharacters)
        {
            if (value == null || depth > 64 || text.Length >= maxCharacters) return;
            if (value is RichText rich) { Append(rich, text, entities, depth + 1, maxCharacters); return; }
            if (value is IEnumerable list) { foreach (var child in list) AppendBlock(child, text, entities, depth + 1, maxCharacters); return; }
            if (value is PageBlockAnchor) return;
            var start = text.Length;
            foreach (var name in new[] { "Text", "Title", "Subtitle", "Header", "Subheader", "Kicker", "Footer", "Author", "Expression", "Label", "Blocks", "Items", "Cells", "Buttons", "Cover", "Caption", "Credit" })
            {
                var child = Read(value, name);
                if (child is string literal && !string.IsNullOrEmpty(literal)) AppendLimited(literal, text, maxCharacters);
                else AppendBlock(child, text, entities, depth + 1, maxCharacters);
            }
            if (text.Length > start && text.Length < maxCharacters && text[text.Length - 1] != '\n') text.Append('\n');
        }

        public static string FormatDate(int unixTime, DateTimeFormattingType formatting, string fallback)
        {
            if (formatting == null) return fallback ?? string.Empty;
            var date = DateTimeOffset.FromUnixTimeSeconds(unixTime).LocalDateTime;
            if (formatting is DateTimeFormattingTypeAbsolute absolute)
            {
                var parts = new List<string>();
                if (absolute.ShowDayOfWeek) parts.Add(date.ToString("dddd"));
                if (!(absolute.DatePrecision is DateTimePartPrecisionNone))
                    parts.Add(date.ToString(absolute.DatePrecision is DateTimePartPrecisionLong ? "D" : "d"));
                if (!(absolute.TimePrecision is DateTimePartPrecisionNone))
                    parts.Add(date.ToString(absolute.TimePrecision is DateTimePartPrecisionLong ? "T" : "t"));
                return string.Join(" ", parts);
            }
            var delta = (long)unixTime - DateTimeOffset.Now.ToUnixTimeSeconds();
            var seconds = Math.Abs(delta);
            if (seconds < 5) return LocaleService.Current.GetString("Additional.RichTimeNow");
            var unit = seconds < 60 ? "Seconds" : seconds < 3600 ? "Minutes" : seconds < 86400 ? "Hours"
                : seconds < 604800 ? "Days" : seconds < 2592000 ? "Weeks" : seconds < 31536000 ? "Months" : "Years";
            var divisor = seconds < 60 ? 1 : seconds < 3600 ? 60 : seconds < 86400 ? 3600
                : seconds < 604800 ? 86400 : seconds < 2592000 ? 604800 : seconds < 31536000 ? 2592000 : 31536000;
            var label = Locale.Declension(unit, (int)Math.Max(1, seconds / divisor));
            return string.Format(LocaleService.Current.GetString(delta > 0 ? "Additional.RichTimeFuture" : "Additional.RichTimePast"), label);
        }
    }
    public sealed class RichTablePlacement
    {
        public PageBlockTableCell Cell { get; set; }
        public int Row { get; set; }
        public int Column { get; set; }
        public int RowSpan { get; set; }
        public int ColumnSpan { get; set; }

        public static List<RichTablePlacement> Layout(IEnumerable<IEnumerable<PageBlockTableCell>> rows)
        {
            var result = new List<RichTablePlacement>();
            var occupied = new HashSet<int>();
            var row = 0;
            foreach (var cells in rows ?? new PageBlockTableCell[0][])
            {
                if (row >= 512) break;
                var column = 0;
                foreach (var cell in cells ?? new PageBlockTableCell[0])
                {
                    if (cell == null) continue;
                    var width = Math.Max(1, Math.Min(64, cell.Colspan));
                    var height = Math.Max(1, Math.Min(512 - row, cell.Rowspan));
                    while (column + width <= 64)
                    {
                        var free = true;
                        for (var x = column; x < column + width; x++)
                            if (occupied.Contains(row * 64 + x)) { free = false; break; }
                        if (free) break;
                        column++;
                    }
                    if (column + width > 64) break;
                    for (var y = row; y < row + height; y++)
                        for (var x = column; x < column + width; x++) occupied.Add(y * 64 + x);
                    result.Add(new RichTablePlacement { Cell = cell, Row = row, Column = column, RowSpan = height, ColumnSpan = width });
                    column += width;
                }
                row++;
            }
            return result;
        }
    }

}
