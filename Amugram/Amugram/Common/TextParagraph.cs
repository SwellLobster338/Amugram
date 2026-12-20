using System;
using System.Collections.Generic;
using Telegram.Td.Api;

namespace Amugram.Common
{
    public enum TextParagraphKind
    {
        Plain,
        Quote,
        Code
    }

    public class TextParagraph
    {
        public TextParagraph(string text, IList<TextEntity> entities, TextParagraphKind kind, string language, bool isExpandable = false)
        {
            Text = text;
            Entities = entities;
            Kind = kind;
            Language = language;
            IsExpandable = isExpandable;
        }

        public string Text { get; private set; }
        public IList<TextEntity> Entities { get; private set; }
        public TextParagraphKind Kind { get; private set; }
        public string Language { get; private set; }
        public bool IsExpandable { get; private set; }
    }

    public static class TextParagraphs
    {
        public static bool IsBlock(TextEntityType type)
        {
            return type is TextEntityTypeBlockQuote
                || type is TextEntityTypeExpandableBlockQuote
                || type is TextEntityTypePre
                || type is TextEntityTypePreCode;
        }

        public static bool HasBlocks(FormattedText text)
        {
            if (text == null || text.Entities == null)
            {
                return false;
            }

            foreach (var entity in text.Entities)
            {
                if (entity != null && IsBlock(entity.Type))
                {
                    return true;
                }
            }

            return false;
        }

        public static IList<TextParagraph> Split(string text, IList<TextEntity> entities)
        {
            var result = new List<TextParagraph>();

            if (string.IsNullOrEmpty(text))
            {
                return result;
            }

            if (entities == null)
            {
                entities = new TextEntity[0];
            }

            var blocks = new List<TextEntity>();

            foreach (var entity in entities)
            {
                if (entity == null || !IsBlock(entity.Type))
                {
                    continue;
                }

                if (entity.Offset < 0 || entity.Length <= 0 || entity.Offset + entity.Length > text.Length)
                {
                    continue;
                }

                blocks.Add(entity);
            }

            blocks.Sort((x, y) => x.Offset.CompareTo(y.Offset));

            var previous = 0;

            for (var i = 0; i < blocks.Count; i++)
            {
                var block = blocks[i];

                if (block.Offset < previous)
                {
                    continue;
                }

                AddPlain(result, text, entities, previous, block.Offset, i > 0, true);

                var end = block.Offset + block.Length;
                result.Add(Create(
                    text,
                    entities,
                    block.Offset,
                    end,
                    KindOf(block.Type),
                    LanguageOf(block.Type),
                    block.Type is TextEntityTypeExpandableBlockQuote));

                previous = end;
            }

            AddPlain(result, text, entities, previous, text.Length, blocks.Count > 0, false);
            return result;
        }

        private static void AddPlain(
            IList<TextParagraph> result,
            string text,
            IList<TextEntity> entities,
            int start,
            int end,
            bool afterBlock,
            bool beforeBlock)
        {
            if (afterBlock && start < end && text[start] == '\r')
            {
                start++;
            }

            if (afterBlock && start < end && text[start] == '\n')
            {
                start++;
            }

            if (beforeBlock && end > start && text[end - 1] == '\n')
            {
                end--;

                if (end > start && text[end - 1] == '\r')
                {
                    end--;
                }
            }

            if (end > start)
            {
                result.Add(Create(text, entities, start, end, TextParagraphKind.Plain, null));
            }
        }

        private static TextParagraph Create(
            string text,
            IList<TextEntity> entities,
            int start,
            int end,
            TextParagraphKind kind,
            string language,
            bool isExpandable = false)
        {
            var sub = new List<TextEntity>();

            foreach (var entity in entities)
            {
                if (entity == null || IsBlock(entity.Type))
                {
                    continue;
                }

                var from = Math.Max(entity.Offset, start);
                var to = Math.Min(entity.Offset + entity.Length, end);

                if (to > from)
                {
                    sub.Add(new TextEntity(from - start, to - from, entity.Type));
                }
            }

            return new TextParagraph(
                text.Substring(start, end - start),
                sub,
                kind,
                language,
                isExpandable);
        }

        private static TextParagraphKind KindOf(TextEntityType type)
        {
            return type is TextEntityTypeBlockQuote || type is TextEntityTypeExpandableBlockQuote
                ? TextParagraphKind.Quote
                : TextParagraphKind.Code;
        }

        private static string LanguageOf(TextEntityType type)
        {
            var preCode = type as TextEntityTypePreCode;
            return preCode != null ? preCode.Language : null;
        }
    }
}
