using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Telegram.Td.Api;

namespace Amugram.Common
{
    public static class FormattedTextClipboard
    {
        public const string Format = "application/x-amugram-formatted-text-v1";

        public static string Encode(FormattedText text)
        {
            var entities = new JArray();
            foreach (var entity in text.Entities ?? new TextEntity[0])
            {
                if (entity?.Type == null) continue;
                var item = new JObject { ["offset"] = entity.Offset, ["length"] = entity.Length, ["type"] = entity.Type.GetType().Name };
                if (entity.Type is TextEntityTypeTextUrl url) item["url"] = url.Url;
                if (entity.Type is TextEntityTypeMentionName user) item["id"] = user.UserId;
                if (entity.Type is TextEntityTypeCustomEmoji emoji) item["id"] = emoji.CustomEmojiId;
                if (entity.Type is TextEntityTypePreCode code) item["language"] = code.Language;
                if (entity.Type is TextEntityTypeDateTime date)
                {
                    item["unix"] = date.UnixTime;
                    item["format"] = date.FormattingType?.GetType().Name;
                    if (date.FormattingType is DateTimeFormattingTypeAbsolute absolute)
                    {
                        item["time"] = absolute.TimePrecision?.GetType().Name;
                        item["date"] = absolute.DatePrecision?.GetType().Name;
                        item["weekday"] = absolute.ShowDayOfWeek;
                    }
                }
                entities.Add(item);
            }
            return entities.ToString(Newtonsoft.Json.Formatting.None);
        }

        private static DateTimePartPrecision Precision(string name) => name == nameof(DateTimePartPrecisionLong) ? (DateTimePartPrecision)new DateTimePartPrecisionLong()
            : name == nameof(DateTimePartPrecisionShort) ? (DateTimePartPrecision)new DateTimePartPrecisionShort() : new DateTimePartPrecisionNone();

        public static FormattedText Decode(string text, string data)
        {
            var entities = new List<TextEntity>();
            if (text == null || data == null || data.Length > 1048576) return new FormattedText(text ?? string.Empty, entities);
            try
            {
                foreach (var item in JArray.Parse(data))
                {
                    if (entities.Count >= 10000) break;
                    var start = (int?)item["offset"] ?? -1; var length = (int?)item["length"] ?? 0;
                    if (start < 0 || length <= 0 || (long)start + length > text.Length) continue;
                    TextEntityType type = null;
                    switch ((string)item["type"])
                    {
                        case nameof(TextEntityTypeBold): type = new TextEntityTypeBold(); break;
                        case nameof(TextEntityTypeItalic): type = new TextEntityTypeItalic(); break;
                        case nameof(TextEntityTypeUnderline): type = new TextEntityTypeUnderline(); break;
                        case nameof(TextEntityTypeStrikethrough): type = new TextEntityTypeStrikethrough(); break;
                        case nameof(TextEntityTypeSpoiler): type = new TextEntityTypeSpoiler(); break;
                        case nameof(TextEntityTypeBlockQuote): type = new TextEntityTypeBlockQuote(); break;
                        case nameof(TextEntityTypeExpandableBlockQuote): type = new TextEntityTypeExpandableBlockQuote(); break;
                        case nameof(TextEntityTypeCode): type = new TextEntityTypeCode(); break;
                        case nameof(TextEntityTypePre): type = new TextEntityTypePre(); break;
                        case nameof(TextEntityTypePreCode): type = new TextEntityTypePreCode((string)item["language"] ?? string.Empty); break;
                        case nameof(TextEntityTypeTextUrl): type = new TextEntityTypeTextUrl((string)item["url"] ?? string.Empty); break;
                        case nameof(TextEntityTypeMentionName): type = new TextEntityTypeMentionName((long?)item["id"] ?? 0); break;
                        case nameof(TextEntityTypeDateTime):
                            DateTimeFormattingType formatting = (string)item["format"] == nameof(DateTimeFormattingTypeRelative) ? (DateTimeFormattingType)new DateTimeFormattingTypeRelative()
                                : (string)item["format"] == nameof(DateTimeFormattingTypeAbsolute) ? new DateTimeFormattingTypeAbsolute(Precision((string)item["time"]), Precision((string)item["date"]), (bool?)item["weekday"] ?? false) : null;
                            type = new TextEntityTypeDateTime((int?)item["unix"] ?? 0, formatting); break;
                        case nameof(TextEntityTypeCustomEmoji): type = new TextEntityTypeCustomEmoji((long?)item["id"] ?? 0); break;
                    }
                    if (type != null) entities.Add(new TextEntity(start, length, type));
                }
            }
            catch (Exception) { entities.Clear(); }
            return new FormattedText(text, entities);
        }
    }
}
