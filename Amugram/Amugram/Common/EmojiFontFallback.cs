using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Amugram.Services;
using Amugram.Services.Settings;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    // Generated against the bundled Fluent and Noto font cmap/GSUB tables.
    // Keep the ranges and sequence keys in sync when either font asset changes.
    internal static class EmojiFontFallback
    {
        internal struct TextSegment
        {
            public int Start { get; }
            public int Length { get; }
            public FontFamily FontFamily { get; }
            public bool UseNoto => ReferenceEquals(FontFamily, NotoFamily);
            public TextSegment(int start, int length, bool useNoto) { Start = start; Length = length; FontFamily = useNoto ? NotoFamily : null; }
            public TextSegment(int start, int length, FontFamily fontFamily) { Start = start; Length = length; FontFamily = fontFamily; }
        }

        private struct CodepointRange
        {
            public int First { get; }
            public int Last { get; }
            public CodepointRange(int first, int last) { First = first; Last = last; }
        }

        private static readonly CodepointRange[] NotoOnlyRanges =
        {
            new CodepointRange(0x23, 0x23),
            new CodepointRange(0x2A, 0x2A),
            new CodepointRange(0x30, 0x39),
            new CodepointRange(0xA9, 0xA9),
            new CodepointRange(0xAE, 0xAE),
            new CodepointRange(0x203C, 0x203C),
            new CodepointRange(0x2049, 0x2049),
            new CodepointRange(0x20E3, 0x20E3),
            new CodepointRange(0x2122, 0x2122),
            new CodepointRange(0x2139, 0x2139),
            new CodepointRange(0x2194, 0x2199),
            new CodepointRange(0x21A9, 0x21AA),
            new CodepointRange(0x2328, 0x2328),
            new CodepointRange(0x23CF, 0x23CF),
            new CodepointRange(0x23ED, 0x23EF),
            new CodepointRange(0x23F1, 0x23F2),
            new CodepointRange(0x23F8, 0x23FA),
            new CodepointRange(0x24C2, 0x24C2),
            new CodepointRange(0x25AA, 0x25AB),
            new CodepointRange(0x25B6, 0x25B6),
            new CodepointRange(0x25C0, 0x25C0),
            new CodepointRange(0x25FB, 0x25FC),
            new CodepointRange(0x2600, 0x2604),
            new CodepointRange(0x260E, 0x260E),
            new CodepointRange(0x2611, 0x2611),
            new CodepointRange(0x2618, 0x2618),
            new CodepointRange(0x2620, 0x2620),
            new CodepointRange(0x2622, 0x2623),
            new CodepointRange(0x2626, 0x2626),
            new CodepointRange(0x262A, 0x262A),
            new CodepointRange(0x262E, 0x262F),
            new CodepointRange(0x2638, 0x263A),
            new CodepointRange(0x265F, 0x2660),
            new CodepointRange(0x2663, 0x2663),
            new CodepointRange(0x2665, 0x2666),
            new CodepointRange(0x2668, 0x2668),
            new CodepointRange(0x267B, 0x267B),
            new CodepointRange(0x267E, 0x267E),
            new CodepointRange(0x2692, 0x2692),
            new CodepointRange(0x2694, 0x2694),
            new CodepointRange(0x2697, 0x2697),
            new CodepointRange(0x2699, 0x2699),
            new CodepointRange(0x269B, 0x269C),
            new CodepointRange(0x26A0, 0x26A0),
            new CodepointRange(0x26A7, 0x26A7),
            new CodepointRange(0x26B0, 0x26B1),
            new CodepointRange(0x26C8, 0x26C8),
            new CodepointRange(0x26CF, 0x26CF),
            new CodepointRange(0x26D1, 0x26D1),
            new CodepointRange(0x26D3, 0x26D3),
            new CodepointRange(0x26E9, 0x26E9),
            new CodepointRange(0x26F0, 0x26F1),
            new CodepointRange(0x26F4, 0x26F4),
            new CodepointRange(0x26F7, 0x26F8),
            new CodepointRange(0x2702, 0x2702),
            new CodepointRange(0x2709, 0x2709),
            new CodepointRange(0x270F, 0x270F),
            new CodepointRange(0x2712, 0x2712),
            new CodepointRange(0x2714, 0x2714),
            new CodepointRange(0x2716, 0x2716),
            new CodepointRange(0x271D, 0x271D),
            new CodepointRange(0x2721, 0x2721),
            new CodepointRange(0x2733, 0x2734),
            new CodepointRange(0x2744, 0x2744),
            new CodepointRange(0x2747, 0x2747),
            new CodepointRange(0x2763, 0x2764),
            new CodepointRange(0x2934, 0x2935),
            new CodepointRange(0x2B05, 0x2B07),
            new CodepointRange(0x3030, 0x3030),
            new CodepointRange(0x303D, 0x303D),
            new CodepointRange(0x3297, 0x3297),
            new CodepointRange(0x3299, 0x3299),
            new CodepointRange(0x1F170, 0x1F171),
            new CodepointRange(0x1F17E, 0x1F17F),
            new CodepointRange(0x1F1E6, 0x1F1FF),
            new CodepointRange(0x1F202, 0x1F202),
            new CodepointRange(0x1F237, 0x1F237),
            new CodepointRange(0x1F321, 0x1F321),
            new CodepointRange(0x1F324, 0x1F32C),
            new CodepointRange(0x1F336, 0x1F336),
            new CodepointRange(0x1F37D, 0x1F37D),
            new CodepointRange(0x1F396, 0x1F397),
            new CodepointRange(0x1F399, 0x1F39B),
            new CodepointRange(0x1F39E, 0x1F39F),
            new CodepointRange(0x1F3CD, 0x1F3CE),
            new CodepointRange(0x1F3D4, 0x1F3DF),
            new CodepointRange(0x1F3F3, 0x1F3F3),
            new CodepointRange(0x1F3F5, 0x1F3F5),
            new CodepointRange(0x1F3F7, 0x1F3F7),
            new CodepointRange(0x1F43F, 0x1F43F),
            new CodepointRange(0x1F441, 0x1F441),
            new CodepointRange(0x1F46A, 0x1F46D),
            new CodepointRange(0x1F48F, 0x1F48F),
            new CodepointRange(0x1F491, 0x1F491),
            new CodepointRange(0x1F4FD, 0x1F4FD),
            new CodepointRange(0x1F549, 0x1F54A),
            new CodepointRange(0x1F56F, 0x1F570),
            new CodepointRange(0x1F573, 0x1F573),
            new CodepointRange(0x1F576, 0x1F579),
            new CodepointRange(0x1F587, 0x1F587),
            new CodepointRange(0x1F58A, 0x1F58D),
            new CodepointRange(0x1F5A5, 0x1F5A5),
            new CodepointRange(0x1F5A8, 0x1F5A8),
            new CodepointRange(0x1F5B1, 0x1F5B2),
            new CodepointRange(0x1F5BC, 0x1F5BC),
            new CodepointRange(0x1F5C2, 0x1F5C4),
            new CodepointRange(0x1F5D1, 0x1F5D3),
            new CodepointRange(0x1F5DC, 0x1F5DE),
            new CodepointRange(0x1F5E1, 0x1F5E1),
            new CodepointRange(0x1F5E3, 0x1F5E3),
            new CodepointRange(0x1F5E8, 0x1F5E8),
            new CodepointRange(0x1F5EF, 0x1F5EF),
            new CodepointRange(0x1F5F3, 0x1F5F3),
            new CodepointRange(0x1F5FA, 0x1F5FA),
            new CodepointRange(0x1F6CB, 0x1F6CB),
            new CodepointRange(0x1F6CD, 0x1F6CF),
            new CodepointRange(0x1F6D8, 0x1F6D9),
            new CodepointRange(0x1F6E0, 0x1F6E5),
            new CodepointRange(0x1F6E9, 0x1F6E9),
            new CodepointRange(0x1F6F0, 0x1F6F0),
            new CodepointRange(0x1F6F3, 0x1F6F3),
            new CodepointRange(0x1FA89, 0x1FA8F),
            new CodepointRange(0x1FABE, 0x1FABE),
            new CodepointRange(0x1FAC6, 0x1FAC6),
            new CodepointRange(0x1FAC8, 0x1FAC8),
            new CodepointRange(0x1FACC, 0x1FACD),
            new CodepointRange(0x1FADC, 0x1FADD),
            new CodepointRange(0x1FADF, 0x1FADF),
            new CodepointRange(0x1FAE9, 0x1FAEB),
            new CodepointRange(0x1FAEF, 0x1FAEF),
            new CodepointRange(0x1FAF9, 0x1FAFA),
            new CodepointRange(0xFE82B, 0xFE82B)
        };

        private static readonly HashSet<string> NotoOnlySequences = new HashSet<string>(
            @"26D3-FE0F-200D-1F4A5;
            26F9-FE0F-200D-2640-FE0F;
            26F9-FE0F-200D-2642-FE0F;
            2764-FE0F-200D-1F525;
            2764-FE0F-200D-1FA79;
            1F344-200D-1F7EB;
            1F34B-200D-1F7E9;
            1F3C3-200D-2640-FE0F;
            1F3C3-200D-2640-FE0F-200D-27A1-FE0F;
            1F3C3-200D-2642-FE0F;
            1F3C3-200D-2642-FE0F-200D-27A1-FE0F;
            1F3C3-200D-27A1-FE0F;
            1F3C4-200D-2640-FE0F;
            1F3C4-200D-2642-FE0F;
            1F3CA-200D-2640-FE0F;
            1F3CA-200D-2642-FE0F;
            1F3CB-FE0F-200D-2640-FE0F;
            1F3CB-FE0F-200D-2642-FE0F;
            1F3CC-FE0F-200D-2640-FE0F;
            1F3CC-FE0F-200D-2642-FE0F;
            1F3F3-FE0F-200D-26A7-FE0F;
            1F3F3-FE0F-200D-1F308;
            1F3F4-200D-2620-FE0F;
            1F408-200D-2B1B;
            1F415-200D-1F9BA;
            1F426-200D-2B1B;
            1F426-200D-1F525;
            1F43B-200D-2744-FE0F;
            1F441-200D-1F5E8;
            1F468-200D-2695-FE0F;
            1F468-200D-2696-FE0F;
            1F468-200D-2708-FE0F;
            1F468-200D-2764-FE0F-200D-1F468;
            1F468-200D-2764-FE0F-200D-1F48B-200D-1F468;
            1F468-200D-1F466;
            1F468-200D-1F466-200D-1F466;
            1F468-200D-1F467;
            1F468-200D-1F467-200D-1F466;
            1F468-200D-1F467-200D-1F467;
            1F468-200D-1F468-200D-1F466;
            1F468-200D-1F468-200D-1F466-200D-1F466;
            1F468-200D-1F468-200D-1F467;
            1F468-200D-1F468-200D-1F467-200D-1F466;
            1F468-200D-1F468-200D-1F467-200D-1F467;
            1F468-200D-1F469-200D-1F466;
            1F468-200D-1F469-200D-1F466-200D-1F466;
            1F468-200D-1F469-200D-1F467;
            1F468-200D-1F469-200D-1F467-200D-1F466;
            1F468-200D-1F469-200D-1F467-200D-1F467;
            1F468-200D-1F9AF-200D-27A1-FE0F;
            1F468-200D-1F9BC-200D-27A1-FE0F;
            1F468-200D-1F9BD-200D-27A1-FE0F;
            1F469-200D-2695-FE0F;
            1F469-200D-2696-FE0F;
            1F469-200D-2708-FE0F;
            1F469-200D-2764-FE0F-200D-1F468;
            1F469-200D-2764-FE0F-200D-1F469;
            1F469-200D-2764-FE0F-200D-1F48B-200D-1F468;
            1F469-200D-2764-FE0F-200D-1F48B-200D-1F469;
            1F469-200D-1F466;
            1F469-200D-1F466-200D-1F466;
            1F469-200D-1F467;
            1F469-200D-1F467-200D-1F466;
            1F469-200D-1F467-200D-1F467;
            1F469-200D-1F469-200D-1F466;
            1F469-200D-1F469-200D-1F466-200D-1F466;
            1F469-200D-1F469-200D-1F467;
            1F469-200D-1F469-200D-1F467-200D-1F466;
            1F469-200D-1F469-200D-1F467-200D-1F467;
            1F469-200D-1F9AF-200D-27A1-FE0F;
            1F469-200D-1F9BC-200D-27A1-FE0F;
            1F469-200D-1F9BD-200D-27A1-FE0F;
            1F46E-200D-2640-FE0F;
            1F46E-200D-2642-FE0F;
            1F46F-200D-2640-FE0F;
            1F46F-200D-2642-FE0F;
            1F470-200D-2640-FE0F;
            1F470-200D-2642-FE0F;
            1F471-200D-2640-FE0F;
            1F471-200D-2642-FE0F;
            1F473-200D-2640-FE0F;
            1F473-200D-2642-FE0F;
            1F477-200D-2640-FE0F;
            1F477-200D-2642-FE0F;
            1F481-200D-2640-FE0F;
            1F481-200D-2642-FE0F;
            1F482-200D-2640-FE0F;
            1F482-200D-2642-FE0F;
            1F486-200D-2640-FE0F;
            1F486-200D-2642-FE0F;
            1F487-200D-2640-FE0F;
            1F487-200D-2642-FE0F;
            1F575-FE0F-200D-2640-FE0F;
            1F575-FE0F-200D-2642-FE0F;
            1F62E-200D-1F4A8;
            1F635-200D-1F4AB;
            1F636-200D-1F32B-FE0F;
            1F642-200D-2194-FE0F;
            1F642-200D-2195-FE0F;
            1F645-200D-2640-FE0F;
            1F645-200D-2642-FE0F;
            1F646-200D-2640-FE0F;
            1F646-200D-2642-FE0F;
            1F647-200D-2640-FE0F;
            1F647-200D-2642-FE0F;
            1F64B-200D-2640-FE0F;
            1F64B-200D-2642-FE0F;
            1F64D-200D-2640-FE0F;
            1F64D-200D-2642-FE0F;
            1F64E-200D-2640-FE0F;
            1F64E-200D-2642-FE0F;
            1F6A3-200D-2640-FE0F;
            1F6A3-200D-2642-FE0F;
            1F6B4-200D-2640-FE0F;
            1F6B4-200D-2642-FE0F;
            1F6B5-200D-2640-FE0F;
            1F6B5-200D-2642-FE0F;
            1F6B6-200D-2640-FE0F;
            1F6B6-200D-2640-FE0F-200D-27A1-FE0F;
            1F6B6-200D-2642-FE0F;
            1F6B6-200D-2642-FE0F-200D-27A1-FE0F;
            1F6B6-200D-27A1-FE0F;
            1F926-200D-2640-FE0F;
            1F926-200D-2642-FE0F;
            1F935-200D-2640-FE0F;
            1F935-200D-2642-FE0F;
            1F937-200D-2640-FE0F;
            1F937-200D-2642-FE0F;
            1F938-200D-2640-FE0F;
            1F938-200D-2642-FE0F;
            1F939-200D-2640-FE0F;
            1F939-200D-2642-FE0F;
            1F93C-200D-2640-FE0F;
            1F93C-200D-2642-FE0F;
            1F93D-200D-2640-FE0F;
            1F93D-200D-2642-FE0F;
            1F93E-200D-2640-FE0F;
            1F93E-200D-2642-FE0F;
            1F9B8-200D-2640-FE0F;
            1F9B8-200D-2642-FE0F;
            1F9B9-200D-2640-FE0F;
            1F9B9-200D-2642-FE0F;
            1F9CD-200D-2640-FE0F;
            1F9CD-200D-2642-FE0F;
            1F9CE-200D-2640-FE0F;
            1F9CE-200D-2640-FE0F-200D-27A1-FE0F;
            1F9CE-200D-2642-FE0F;
            1F9CE-200D-2642-FE0F-200D-27A1-FE0F;
            1F9CE-200D-27A1-FE0F;
            1F9CF-200D-2640-FE0F;
            1F9CF-200D-2642-FE0F;
            1F9D1-200D-2695-FE0F;
            1F9D1-200D-2696-FE0F;
            1F9D1-200D-2708-FE0F;
            1F9D1-200D-1F9AF-200D-27A1-FE0F;
            1F9D1-200D-1F9BC-200D-27A1-FE0F;
            1F9D1-200D-1F9BD-200D-27A1-FE0F;
            1F9D1-200D-1F9D1-200D-1F9D2;
            1F9D1-200D-1F9D1-200D-1F9D2-200D-1F9D2;
            1F9D1-200D-1F9D2;
            1F9D1-200D-1F9D2-200D-1F9D2;
            1F9D1-200D-1FA70;
            1F9D4-200D-2640-FE0F;
            1F9D4-200D-2642-FE0F;
            1F9D6-200D-2640-FE0F;
            1F9D6-200D-2642-FE0F;
            1F9D7-200D-2640-FE0F;
            1F9D7-200D-2642-FE0F;
            1F9D8-200D-2640-FE0F;
            1F9D8-200D-2642-FE0F;
            1F9D9-200D-2640-FE0F;
            1F9D9-200D-2642-FE0F;
            1F9DA-200D-2640-FE0F;
            1F9DA-200D-2642-FE0F;
            1F9DB-200D-2640-FE0F;
            1F9DB-200D-2642-FE0F;
            1F9DC-200D-2640-FE0F;
            1F9DC-200D-2642-FE0F;
            1F9DD-200D-2640-FE0F;
            1F9DD-200D-2642-FE0F;
            1F9DE-200D-2640-FE0F;
            1F9DE-200D-2642-FE0F;
            1F9DF-200D-2640-FE0F;
            1F9DF-200D-2642-FE0F".Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(sequence => sequence.Trim()));

        private static readonly string[] NotoOnlySequenceText = NotoOnlySequences
            .Select(DecodeKey)
            .Where(sequence => sequence.Length > 0)
            .ToArray();
        private static readonly Dictionary<int, string[]> NotoSequencesByFirstCodepoint = BuildSequenceIndex(NotoOnlySequenceText);
        private static readonly string[] AllEmojiSequenceText = Emoji.GetAllEmojiSequences()
            .Where(sequence => !string.IsNullOrEmpty(sequence))
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(sequence => sequence.Length)
            .ToArray();
        private static readonly Dictionary<int, string[]> AllEmojiSequencesByFirstCodepoint = BuildSequenceIndex(AllEmojiSequenceText);
        private static readonly HashSet<int> EmojiScalarCandidates = BuildEmojiScalarCandidates(AllEmojiSequenceText);

        private static readonly FontFamily MicrosoftFamily = new FontFamily("XamlAutoFontFamily");
        private static readonly FontFamily AppleFamily = new FontFamily("ms-appx:///Assets/Emoji/apple.ttf#Segoe UI Emoji");
        private static readonly FontFamily NotoFamily = new FontFamily("ms-appx:///Assets/Emoji/noto.ttf#Amugram Noto Emoji");
        private static readonly FontFamily FluentFamily = new FontFamily("ms-appx:///Assets/Emoji/fluent.ttf#Amugram Fluent Emoji");
        private static readonly object DownloadedFamilyGate = new object();
        private static readonly Dictionary<string, FontFamily> DownloadedFamilies = new Dictionary<string, FontFamily>();

        internal static FontFamily GetFamily(string value)
        {
            var emojiSet = SettingsService.Current.Appearance.EmojiSet;
            if (string.Equals(emojiSet.Id, "fluent", StringComparison.Ordinal)
                && IsNotoOnly(value))
            {
                return NotoFamily;
            }

            // Emoji cells contain only emoji sequences, so use the selected face
            // directly and avoid a comma-list that can remap digits on W10M.
            switch (emojiSet.Id)
            {
                case "microsoft":
                    return MicrosoftFamily;
                case "apple":
                    return AppleFamily;
                case "noto":
                    return NotoFamily;
                case "fluent":
                    return FluentFamily;
                default:
                    var key = emojiSet.Id + "." + emojiSet.Version.ToString(CultureInfo.InvariantCulture);
                    lock (DownloadedFamilyGate)
                    {
                        if (!DownloadedFamilies.TryGetValue(key, out var family))
                        {
                            family = new FontFamily($"ms-appdata:///local/emoji/{key}.ttf#Segoe UI Emoji");
                            DownloadedFamilies.Add(key, family);
                        }
                        return family;
                    }
            }
        }

        internal static FontFamily NotoFontFamily => NotoFamily;

        // Splits UTF-16 text into plain-text and emoji grapheme fragments. Plain
        // fragments have a null face and inherit the normal UI font. The current
        // emoji face is attached only to emoji fragments.
        internal static IList<TextSegment> SplitSelectedEmoji(string value)
        {
            if (string.IsNullOrEmpty(value)) return null;

            var result = new List<TextSegment>();
            var plainStart = 0;
            for (int index = 0; index < value.Length;)
            {
                char first = value[index];
                if (first < 0x80 && first != '#' && first != '*' && (first < '0' || first > '9'))
                {
                    index++;
                    continue;
                }

                int matchLength = FindSelectedEmojiSequence(value, index);
                if (matchLength == 0)
                {
                    int codepoint;
                    int codepointLength;
                    ReadCodepoint(value, index, out codepoint, out codepointLength);
                    int followingIndex = index + codepointLength;
                    bool textPresentation = followingIndex < value.Length && value[followingIndex] == '\uFE0E';
                    if (EmojiScalarCandidates.Contains(codepoint) && !textPresentation)
                    {
                        matchLength = codepointLength;
                        while (index + matchLength < value.Length)
                        {
                            int next;
                            int nextLength;
                            ReadCodepoint(value, index + matchLength, out next, out nextLength);
                            if (next == 0xFE0F || (next >= 0x1F3FB && next <= 0x1F3FF)
                                || (next >= 0xE0020 && next <= 0xE007F))
                            {
                                matchLength += nextLength;
                            }
                            else if (next == 0x200D && index + matchLength + nextLength < value.Length)
                            {
                                matchLength += nextLength;
                                int joined;
                                int joinedLength;
                                ReadCodepoint(value, index + matchLength, out joined, out joinedLength);
                                if (EmojiScalarCandidates.Contains(joined)) matchLength += joinedLength;
                                else break;
                            }
                            else break;
                        }
                    }
                }

                if (matchLength <= 0)
                {
                    int ignored;
                    ReadCodepoint(value, index, out ignored, out matchLength);
                    index += matchLength;
                    continue;
                }

                if (index > plainStart) result.Add(new TextSegment(plainStart, index - plainStart, (FontFamily)null));
                var emoji = value.Substring(index, matchLength);
                result.Add(new TextSegment(index, matchLength, GetFamily(emoji)));
                index += matchLength;
                plainStart = index;
            }

            if (plainStart < value.Length) result.Add(new TextSegment(plainStart, value.Length - plainStart, (FontFamily)null));
            return result.Any(segment => segment.FontFamily != null) ? result : null;
        }

        internal static void ApplySelectedEmoji(TextBlock block, string value)
        {
            if (block == null) return;
            block.Inlines.Clear();
            block.Text = string.Empty;
            AppendSelectedEmojiInlines(block.Inlines, value);
        }

        internal static void AppendSelectedEmojiInlines(InlineCollection target, string value)
        {
            if (target == null || string.IsNullOrEmpty(value)) return;
            var segments = SplitSelectedEmoji(value);
            if (segments == null)
            {
                target.Add(new Run { Text = value });
                return;
            }

            foreach (var segment in segments)
            {
                var run = new Run { Text = value.Substring(segment.Start, segment.Length) };
                if (segment.FontFamily != null) run.FontFamily = segment.FontFamily;
                target.Add(run);
            }
        }

        // Splits only the emoji sequences missing from Fluent. Text around an
        // emoji stays in the app's normal face, so digits and punctuation never
        // inherit an emoji font. Offsets and lengths are UTF-16, as required by
        // XAML Text/Run and Telegram entity ranges.
        internal static IList<TextSegment> SplitFluentFallback(string value)
        {
            if (string.IsNullOrEmpty(value)
                || !string.Equals(SettingsService.Current.Appearance.EmojiSet.Id, "fluent", StringComparison.Ordinal))
                return null;

            var result = new List<TextSegment>();
            var plainStart = 0;
            for (int index = 0; index < value.Length;)
            {
                // Most chat text is ASCII. Leave it in one plain run and avoid
                // both emoji prefix lookup and range search for each character.
                char first = value[index];
                if (first < 0x80 && first != '#' && first != '*' && (first < '0' || first > '9'))
                {
                    index++;
                    continue;
                }

                int matchLength = FindNotoSequence(value, index);
                if (matchLength == 0)
                {
                    int codepoint;
                    int codepointLength;
                    ReadCodepoint(value, index, out codepoint, out codepointLength);
                    if (IsNotoOnlyCodepoint(codepoint) && IsEmojiScalarCandidate(value, index, codepoint, codepointLength))
                    {
                        matchLength = codepointLength;
                        while (index + matchLength < value.Length)
                        {
                            int next;
                            int nextLength;
                            ReadCodepoint(value, index + matchLength, out next, out nextLength);
                            if (next == 0xFE0F || (next >= 0x1F3FB && next <= 0x1F3FF)) matchLength += nextLength;
                            else break;
                        }
                    }
                }

                if (matchLength <= 0)
                {
                    int ignored;
                    ReadCodepoint(value, index, out ignored, out matchLength);
                    index += matchLength;
                    continue;
                }

                if (index > plainStart) result.Add(new TextSegment(plainStart, index - plainStart, false));
                result.Add(new TextSegment(index, matchLength, true));
                index += matchLength;
                plainStart = index;
            }

            if (plainStart < value.Length) result.Add(new TextSegment(plainStart, value.Length - plainStart, false));
            return result.Any(segment => segment.UseNoto) ? result : null;
        }

        private static int FindNotoSequence(string value, int index)
        {
            int baseCodepoint;
            int baseLength;
            ReadCodepoint(value, index, out baseCodepoint, out baseLength);
            if (baseCodepoint == 0x23 || baseCodepoint == 0x2A || (baseCodepoint >= 0x30 && baseCodepoint <= 0x39))
            {
                var next = index + baseLength;
                if (next < value.Length && value[next] == '\uFE0F') next++;
                if (next < value.Length && value[next] == '\u20E3') return next + 1 - index;
                return 0;
            }

            if (!NotoSequencesByFirstCodepoint.TryGetValue(baseCodepoint, out var candidates)) return 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                var sequence = candidates[i];
                if (sequence.Length <= value.Length - index
                    && string.CompareOrdinal(value, index, sequence, 0, sequence.Length) == 0)
                    return sequence.Length;
            }
            return 0;
        }

        private static int FindSelectedEmojiSequence(string value, int index)
        {
            int codepoint;
            int ignoredLength;
            ReadCodepoint(value, index, out codepoint, out ignoredLength);
            if (codepoint == 0x23 || codepoint == 0x2A || (codepoint >= 0x30 && codepoint <= 0x39))
            {
                int end = index + ignoredLength;
                if (end < value.Length && value[end] == '\uFE0F') end++;
                if (end < value.Length && value[end] == '\u20E3') return end + 1 - index;
                return 0;
            }

            if (!AllEmojiSequencesByFirstCodepoint.TryGetValue(codepoint, out var candidates)) return 0;
            for (int i = 0; i < candidates.Length; i++)
            {
                var sequence = candidates[i];
                if (sequence.Length <= value.Length - index
                    && string.CompareOrdinal(value, index, sequence, 0, sequence.Length) == 0)
                    return sequence.Length;
            }
            return 0;
        }

        private static HashSet<int> BuildEmojiScalarCandidates(IEnumerable<string> sequences)
        {
            var result = new HashSet<int>();
            foreach (var sequence in sequences)
            {
                if (string.IsNullOrEmpty(sequence)) continue;
                int first;
                int firstLength;
                ReadCodepoint(sequence, 0, out first, out firstLength);
                if (first == 0x23 || first == 0x2A || (first >= 0x30 && first <= 0x39)) continue;
                // Only a standalone fully-qualified picker item establishes
                // default emoji presentation. Text-default BMP symbols that
                // occur only with VS16 stay ordinary text without that selector.
                if (firstLength != sequence.Length) continue;
                result.Add(first);
            }
            return result;
        }

        private static string DecodeKey(string key)
        {
            var builder = new StringBuilder();
            foreach (var part in key.Split(new[] { '-' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(part, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int codepoint)
                    || codepoint < 0 || codepoint > 0x10FFFF) return string.Empty;
                builder.Append(char.ConvertFromUtf32(codepoint));
            }
            return builder.ToString();
        }

        private static void ReadCodepoint(string value, int index, out int codepoint, out int length)
        {
            if (char.IsHighSurrogate(value[index]) && index + 1 < value.Length && char.IsLowSurrogate(value[index + 1]))
            {
                codepoint = char.ConvertToUtf32(value[index], value[index + 1]);
                length = 2;
            }
            else
            {
                codepoint = value[index];
                length = 1;
            }
        }

        private static bool IsEmojiScalarCandidate(string value, int index, int codepoint, int length)
        {
            // ASCII keycap bases are ordinary text unless the complete keycap
            // sequence is present. The exact sequences above handle that case.
            if (codepoint == 0x23 || codepoint == 0x2A || (codepoint >= 0x30 && codepoint <= 0x39)) return false;
            // A standalone text-default BMP symbol needs VS16 to be rendered as
            // emoji. Emoji-presentation scalars and supplementary emoji are safe.
            if (codepoint < 0x1F000 && codepoint != 0x20E3)
            {
                int nextIndex = index + length;
                if (nextIndex >= value.Length || value[nextIndex] != '\uFE0F') return false;
                return true;
            }
            return true;
        }

        private static bool IsNotoOnlyCodepoint(int codepoint)
        {
            int low = 0;
            int high = NotoOnlyRanges.Length - 1;
            while (low <= high)
            {
                int middle = low + ((high - low) / 2);
                if (codepoint < NotoOnlyRanges[middle].First) high = middle - 1;
                else if (codepoint > NotoOnlyRanges[middle].Last) low = middle + 1;
                else return true;
            }
            return false;
        }

        private static Dictionary<int, string[]> BuildSequenceIndex(IEnumerable<string> sequences)
        {
            return sequences
                .GroupBy(sequence => char.ConvertToUtf32(sequence, 0))
                .ToDictionary(group => group.Key, group => group.OrderByDescending(sequence => sequence.Length).ToArray());
        }

        internal static bool IsNotoOnly(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            var key = BuildKey(value);
            if (key.Length == 0) return false;
            if (NotoOnlySequences.Contains(key)) return true;

            var hasEmojiContent = false;
            var hasNotoOnlyCodepoint = false;
            for (int i = 0; i < value.Length;)
            {
                int codepoint;
                if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    codepoint = char.ConvertToUtf32(value[i], value[i + 1]);
                    i += 2;
                }
                else
                {
                    codepoint = value[i++];
                }

                if (codepoint == 0x20E3)
                {
                    hasEmojiContent = true;
                    hasNotoOnlyCodepoint = true;
                    continue;
                }

                if (codepoint == 0x200D || codepoint == 0xFE0E || codepoint == 0xFE0F)
                    continue;

                // Keycap base characters appear in EmojiData only as part of a
                // complete keycap sequence. Do not select Noto for plain text.
                if (codepoint == 0x23 || codepoint == 0x2A || (codepoint >= 0x30 && codepoint <= 0x39))
                    continue;

                hasEmojiContent = true;

                if (IsNotoOnlyCodepoint(codepoint)) hasNotoOnlyCodepoint = true;
            }

            return hasEmojiContent && hasNotoOnlyCodepoint;
        }

        private static string BuildKey(string value)
        {
            var key = new StringBuilder(value.Length * 4);
            for (int i = 0; i < value.Length;)
            {
                int codepoint;
                if (char.IsHighSurrogate(value[i]) && i + 1 < value.Length && char.IsLowSurrogate(value[i + 1]))
                {
                    codepoint = char.ConvertToUtf32(value[i], value[i + 1]);
                    i += 2;
                }
                else
                {
                    codepoint = value[i++];
                }

                if (key.Length > 0) key.Append('-');
                key.Append(codepoint.ToString("X", CultureInfo.InvariantCulture));
            }
            return key.ToString();
        }
    }

    public sealed class EmojiFontFamilyConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language)
            => EmojiFontFallback.GetFamily(value as string);

        public object ConvertBack(object value, Type targetType, object parameter, string language)
            => DependencyProperty.UnsetValue;
    }
}
