using System;
using System.Collections.Generic;
using Windows.UI;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    // A bounded, allocation-conscious lexer for displayed code. Unknown languages
    // stay plain, and the original text is never changed.
    public static class CodeSyntaxHighlighter
    {
        private static readonly HashSet<string> Keywords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "abstract", "and", "as", "async", "await", "bool", "boolean", "break", "case", "catch", "class", "const", "continue",
            "def", "default", "del", "do", "double", "elif", "else", "enum", "except", "export", "extends", "false", "finally",
            "float", "fn", "for", "foreach", "from", "function", "if", "import", "in", "int", "interface", "is", "let", "local",
            "long", "namespace", "new", "nil", "none", "not", "null", "or", "package", "pass", "private", "public", "raise", "return",
            "select", "static", "string", "struct", "switch", "throw", "true", "try", "type", "undefined", "using", "var", "void",
            "while", "with", "yield", "where", "insert", "update", "delete", "join", "into", "values", "param", "parameter"
        };

        public static bool Apply(Span target, string text, string language, Brush foreground)
        {
            if (target == null || string.IsNullOrEmpty(text) || text.Length > 16000) return false;
            var lang = (language ?? string.Empty).Trim().ToLowerInvariant();
            bool hash = lang == "python" || lang == "py" || lang == "powershell" || lang == "ps1" || lang == "bash" || lang == "sh" || lang == "shell" || lang == "ruby" || lang == "rb";
            bool sql = lang == "sql";
            bool slash = lang == "c" || lang == "cpp" || lang == "c++" || lang == "csharp" || lang == "c#" || lang == "cs" || lang == "java" || lang == "javascript" || lang == "js" || lang == "typescript" || lang == "ts" || lang == "json" || lang == "go" || lang == "rust" || lang == "swift" || lang == "kotlin" || lang == "php";
            if (!hash && !sql && !slash) return false;

            var color = (foreground as SolidColorBrush)?.Color ?? Colors.Black;
            bool darkText = color.R * 0.299 + color.G * 0.587 + color.B * 0.114 < 135;
            var keyword = Brush(darkText ? 0x7040A0u : 0xD5A5FFu);
            var literal = Brush(darkText ? 0x176B3Au : 0x8ED6A6u);
            var number = Brush(darkText ? 0x98501Bu : 0xFFC180u);
            var comment = Brush(darkText ? 0x526877u : 0xA7BBC8u);
            int start = 0, index = 0, count = 0;
            while (index < text.Length)
            {
                int begin = index;
                Brush brush = null;
                char c = text[index++];
                if (c == '\'' || c == '"' || (c == '`' && slash))
                {
                    while (index < text.Length)
                    {
                        char next = text[index++];
                        if (next == '\\' && index < text.Length) { index++; continue; }
                        if (next == c) break;
                        if (next == '\n' && c != '`') break;
                    }
                    brush = literal;
                }
                else if ((hash && c == '#') || ((slash || sql) && c == (sql ? '-' : '/') && index < text.Length && text[index] == c))
                {
                    while (index < text.Length && text[index] != '\n') index++;
                    brush = comment;
                }
                else if (slash && c == '/' && index < text.Length && text[index] == '*')
                {
                    index++;
                    while (index < text.Length && !(text[index] == '*' && index + 1 < text.Length && text[index + 1] == '/')) index++;
                    index = Math.Min(text.Length, index + 2);
                    brush = comment;
                }
                else if (char.IsDigit(c))
                {
                    while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] == '.' || text[index] == '_')) index++;
                    brush = number;
                }
                else if (char.IsLetter(c) || c == '_')
                {
                    while (index < text.Length && (char.IsLetterOrDigit(text[index]) || text[index] == '_')) index++;
                    if (Keywords.Contains(text.Substring(begin, index - begin))) brush = keyword;
                }
                if (brush == null) continue;
                if (++count > 600) { target.Inlines.Clear(); return false; }
                if (begin > start) target.Inlines.Add(new Run { Text = text.Substring(start, begin - start) });
                target.Inlines.Add(new Run { Text = text.Substring(begin, index - begin), Foreground = brush });
                start = index;
            }
            if (start < text.Length) target.Inlines.Add(new Run { Text = text.Substring(start) });
            return true;
        }

        private static SolidColorBrush Brush(uint rgb)
        {
            return new SolidColorBrush(Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        }
    }
}
