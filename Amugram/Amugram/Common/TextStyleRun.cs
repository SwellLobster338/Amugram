using System;
using System.Collections.Generic;
using System.Linq;
using Telegram.Td.Api;

namespace Amugram.Common
{
    public class TextStyleRun
    {
        public TextStyle Flags { get; set; }

        public int Start { get; set; }
        public int Offset => Start;

        public int End { get; set; }
        public int Length => End - Start;

        public TextEntityType Type { get; set; }

        public TextStyleRun()
        {

        }

        private TextStyleRun(TextStyleRun run)
        {
            Flags = run.Flags;
            Start = run.Start;
            End = run.End;
            Type = run.Type;
        }

        public bool HasFlag(TextStyle flag)
        {
            return Flags.HasFlag(flag);
        }

        private void Merge(TextStyleRun run)
        {
            Flags |= run.Flags;
            if (Type == null && run.Type != null)
            {
                Type = run.Type;
            }
        }

        public static IList<TextStyleRun> GetRuns(FormattedText formatted)
        {
            return formatted == null ? new List<TextStyleRun>() : GetRuns(formatted.Text, formatted.Entities);
        }

        public static IList<TextStyleRun> GetRuns(string text, IList<TextEntity> entities)
        {
            if (string.IsNullOrEmpty(text) || entities == null || entities.Count == 0) return Array.Empty<TextStyleRun>();
            var result = new List<TextStyleRun>();
            var ranges = new List<TextStyleRun>();
            var boundaries = new SortedSet<int>();
            foreach (var entity in entities)
            {
                if (entity?.Type == null || entity.Length <= 0 || entity.Offset < 0 || entity.Offset >= text.Length) continue;
                var end = (int)Math.Min(text.Length, (long)entity.Offset + entity.Length);
                var type = entity.Type;
                var flags = type is TextEntityTypeBold ? TextStyle.Bold
                    : type is TextEntityTypeItalic ? TextStyle.Italic
                    : type is TextEntityTypeUnderline ? TextStyle.Underline
                    : type is TextEntityTypeStrikethrough ? TextStyle.Strikethrough
                    : type is TextEntityTypeSpoiler ? TextStyle.Spoiler
                    : type is TextEntityTypeCode || type is TextEntityTypePre || type is TextEntityTypePreCode ? TextStyle.Monospace
                    : type is TextEntityTypeBlockQuote || type is TextEntityTypeExpandableBlockQuote ? TextStyle.Quote
                    : type is TextEntityTypeMentionName ? TextStyle.Mention : TextStyle.Url;
                var semantic = flags == TextStyle.Bold || flags == TextStyle.Italic || flags == TextStyle.Underline
                    || flags == TextStyle.Strikethrough || flags == TextStyle.Quote ? null : type;
                ranges.Add(new TextStyleRun { Start = entity.Offset, End = end, Flags = flags, Type = semantic });
                boundaries.Add(entity.Offset); boundaries.Add(end);
            }
            var points = boundaries.ToArray();
            for (var i = 0; i + 1 < points.Length; i++)
            {
                var segment = new TextStyleRun { Start = points[i], End = points[i + 1] };
                foreach (var range in ranges)
                {
                    if (range.Start > segment.Start || range.End < segment.End) continue;
                    segment.Flags |= range.Flags;
                    if (SemanticPriority(range.Type) > SemanticPriority(segment.Type)) segment.Type = range.Type;
                }
                if (segment.Flags != 0 || segment.Type != null) result.Add(segment);
            }
            return result;
        }

        private static int SemanticPriority(TextEntityType type)
        {
            if (type == null) return 0;
            if (type is TextEntityTypeCustomEmoji) return 100;
            if (type is TextEntityTypeDateTime) return 90;
            if (type is TextEntityTypeSpoiler) return 1;
            return 50;
        }

        public static IList<TextEntity> GetEntities(string text, IList<TextStyleRun> runs)
        {
            var results = new List<TextEntity>();

            foreach (var run in runs)
            {
                if (run.HasFlag(TextStyle.Quote))
                {
                    CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypeBlockQuote());
                }

                if (run.HasFlag(TextStyle.Monospace))
                {
                    var part = text.Substring(run.Offset, run.Length);
                    if (run.Type is TextEntityTypePreCode preCode)
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypePreCode(preCode.Language));
                    }
                    else if (run.Type is TextEntityTypePre || part.Contains('\v') || part.Contains('\r') || part.Contains('\n'))
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypePre());
                    }
                    else
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypeCode());
                    }
                }
                else
                {
                    if (run.HasFlag(TextStyle.Bold))
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypeBold());
                    }
                    if (run.HasFlag(TextStyle.Italic))
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypeItalic());
                    }
                    if (run.HasFlag(TextStyle.Strikethrough))
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypeStrikethrough());
                    }
                    if (run.HasFlag(TextStyle.Underline))
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypeUnderline());
                    }
                    if (run.HasFlag(TextStyle.Spoiler))
                    {
                        CreateOrMerge(run.Offset, run.Length, results, new TextEntityTypeSpoiler());
                    }

                    if (run.Type != null && !(run.Type is TextEntityTypeSpoiler))
                    {
                        CreateOrMerge(run.Offset, run.Length, results, run.Type);
                    }
                }
            }

            return results;
        }

        private static void CreateOrMerge(int offset, int length, IList<TextEntity> entities, TextEntityType type)
        {
            if (type is TextEntityTypeCustomEmoji || type is TextEntityTypeDateTime) { entities.Add(new TextEntity(offset, length, type)); return; }
            var last = entities.LastOrDefault(x => x.Length + x.Offset == offset && AreEquals(x.Type, type));
            if (last != null)
            {
                last.Length += length;
            }
            else
            {
                entities.Add(new TextEntity(offset, length, type));
            }
        }

        internal static bool AreEquals(TextEntityType x, TextEntityType y)
        {
            if (x == null || y == null) return x == y;
            if (x is TextEntityTypeCustomEmoji xe && y is TextEntityTypeCustomEmoji ye) return xe.CustomEmojiId == ye.CustomEmojiId;
            if (x is TextEntityTypePreCode xc && y is TextEntityTypePreCode yc) return xc.Language == yc.Language;
            if (x is TextEntityTypeDateTime xd && y is TextEntityTypeDateTime yd)
            {
                if (xd.UnixTime != yd.UnixTime || xd.FormattingType?.GetType() != yd.FormattingType?.GetType()) return false;
                if (xd.FormattingType is DateTimeFormattingTypeAbsolute xa && yd.FormattingType is DateTimeFormattingTypeAbsolute ya)
                    return xa.ShowDayOfWeek == ya.ShowDayOfWeek && xa.TimePrecision?.GetType() == ya.TimePrecision?.GetType() && xa.DatePrecision?.GetType() == ya.DatePrecision?.GetType();
                return true;
            }
            if (x is TextEntityTypeTextUrl xTextUrl && y is TextEntityTypeTextUrl yTextUrl)
            {
                return string.Equals(xTextUrl.Url, yTextUrl.Url, StringComparison.OrdinalIgnoreCase);
            }
            else if (x is TextEntityTypeMentionName xMentionName && y is TextEntityTypeMentionName yMentionName)
            {
                return int.Equals(xMentionName.UserId, yMentionName.UserId);
            }

            return x.GetType() == y.GetType();
        }
    }

    [Flags]
    public enum TextStyle
    {
        Bold = 1,
        Italic = 2,
        Monospace = 4,
        Strikethrough = 8,
        Underline = 16,
        Spoiler = 32,
        Mention = 64,
        Url = 128,
        Quote = 256,

        // Compatibility alias for older renderers still checking this name.
        BlockQuote = Quote
    }
}
