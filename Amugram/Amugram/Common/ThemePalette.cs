using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Windows.UI;

namespace Amugram.Common
{
    // Android's keyed palette/update model adapted to XAML: resolve a complete
    // snapshot first, then mutate the existing brushes instead of replacing them.
    internal static class ThemePalette
    {
        internal sealed class Value
        {
            internal Color Color;
            internal bool IsBrush;
            internal double Opacity = 1;
        }
        private static readonly Lazy<XDocument> Definitions = new Lazy<XDocument>(() => XDocument.Load(
            Path.Combine(Windows.ApplicationModel.Package.Current.InstalledLocation.Path, "Assets", "Themes", "Palette.xml")));

        // Load the packaged XML while native services and the splash are starting.
        // Resolve still owns error handling if the package resource cannot be read.
        internal static void Warmup()
        {
            try { var definitions = Definitions.Value; }
            catch { }
        }

        internal static Dictionary<string, Value> Resolve(bool dark, bool system, IDictionary<string, Color> overrides)
        {
            var palette = Definitions.Value.Root.Elements("palette").First(p =>
                (string)p.Attribute("source") == (system ? "ThemeSystem" : "ThemeGreen") &&
                (string)p.Attribute("mode") == (dark ? "Dark" : "Light"));
            return Resolve(palette, overrides);
        }

        internal static Dictionary<string, Value> Resolve(XElement palette, IDictionary<string, Color> overrides)
        {
            var entries = palette.Elements("r").ToDictionary(p => (string)p.Attribute("k"));
            var result = new Dictionary<string, Value>(entries.Count);
            var visiting = new HashSet<string>();
            Func<string, Value> resolve = null;
            resolve = key =>
            {
                if (result.TryGetValue(key, out var cached)) return cached;
                if (!visiting.Add(key)) throw new InvalidDataException("Cyclic theme resource: " + key);
                Value value = null;
                if (overrides != null && overrides.TryGetValue(key, out var custom))
                    value = new Value { Color = custom, IsBrush = IsBrushKey(key, entries) };
                else if (entries.TryGetValue(key, out var entry))
                {
                    var type = (string)entry.Attribute("t");
                    var text = (string)entry.Attribute("v");
                    if (type == "c")
                    {
                        if (TryColor(text, out var color)) value = new Value { Color = color };
                        else if (text != key) value = resolve(text);
                    }
                    else if (type == "a") value = resolve(text);
                    else
                    {
                        Value colorValue = TryColor(text, out var color) ? new Value { Color = color } : resolve(text);
                        if (colorValue != null) value = new Value { Color = colorValue.Color, IsBrush = true,
                            Opacity = double.Parse((string)entry.Attribute("o") ?? "1", CultureInfo.InvariantCulture) };
                    }
                }
                visiting.Remove(key);
                if (value != null) result[key] = value;
                return value;
            };
            foreach (var key in entries.Keys) resolve(key);
            if (overrides != null) foreach (var key in overrides.Keys) resolve(key);
            return result;
        }

        private static bool TryColor(string text, out Color color)
        {
            if (text == "Transparent") { color = Colors.Transparent; return true; }
            if (text == "White") { color = Colors.White; return true; }
            if (text == "Black") { color = Colors.Black; return true; }
            if (text != null && text.StartsWith("#") && (text.Length == 7 || text.Length == 9)
                && uint.TryParse(text.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var bits))
            {
                color = Color.FromArgb(text.Length == 7 ? (byte)255 : (byte)(bits >> 24), (byte)(bits >> 16), (byte)(bits >> 8), (byte)bits);
                return true;
            }
            color = default(Color); return false;
        }

        private static bool IsBrushKey(string key, Dictionary<string, XElement> entries)
        {
            if (key.EndsWith("Brush")) return true;
            var seen = new HashSet<string>();
            while (seen.Add(key) && entries.TryGetValue(key, out var entry))
            {
                var type = (string)entry.Attribute("t");
                if (type != "a") return type == "b";
                key = (string)entry.Attribute("v");
            }
            return false;
        }
    }
}
