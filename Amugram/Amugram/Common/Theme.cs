using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Amugram.Services;
using Amugram.Services.Settings;
using Windows.Foundation.Metadata;
using Windows.Storage;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;

namespace Amugram.Common
{
    public class Theme : ResourceDictionary
    {
        [ThreadStatic]
        public static Theme Current;

        private readonly ApplicationDataContainer isolatedStore;
        private readonly List<WeakReference<ResourceDictionary>> _outgoing = new List<WeakReference<ResourceDictionary>>();
        private Dictionary<string, SolidColorBrush> _paletteBrushes;
        private static int _externalResourceFailures;
        internal ElementTheme AppliedMode { get; private set; }

        public Theme()
        {
            try
            {
                isolatedStore = ApplicationData.Current.LocalSettings.CreateContainer("Theme", ApplicationDataCreateDisposition.Always);
                Current = this;

                this.Add("MessageServiceForegroundBrush", GetBrushOrDefault("MessageServiceForegroundBrush", Colors.White));
                this.Add("MessageServiceBackgroundBrush", GetBrushOrDefault("MessageServiceBackgroundBrush", Color.FromArgb(0x66, 0x7A, 0x8A, 0x96)));
                this.Add("MessageServiceBackgroundPressedBrush", GetBrushOrDefault("MessageServiceBackgroundPressedBrush", Color.FromArgb(0x88, 0x7A, 0x8A, 0x96)));

                this.Add("MessageServiceBackgroundColor", GetColorOrDefault("MessageServiceBackgroundBrush", Color.FromArgb(0x66, 0x7A, 0x8A, 0x96)));

                this.Add("MessageFontSize", GetValueOrDefault("MessageFontSize", ApiInfo.IsUniversalApiContract7Present ? 14d : 15d));

                var emojiSet = SettingsService.Current.Appearance.EmojiSet;
                // Legacy templates use EmojiThemeFontFamily for ordinary UI text as
                // well as emoji. Keep its original XAML text metrics independent of
                // the selected emoji pack. Apply the selected face only to glyphs.
                this.Add("EmojiThemeFontFamily", new FontFamily("XamlAutoFontFamily"));
                this.Add("SelectedEmojiFontFamily", CreateEmojiFontFamily(emojiSet.Id, emojiSet.Version));
            }
            catch { }
        }

        public static FontFamily CreateEmojiFontFamily(string id, int version)
        {
            switch (id)
            {
                case "microsoft":
                    return new FontFamily("XamlAutoFontFamily");
                case "apple":
                    return new FontFamily("ms-appx:///Assets/Emoji/apple.ttf#Segoe UI Emoji, Segoe UI");
                case "noto":
                    return new FontFamily("ms-appx:///Assets/Emoji/noto.ttf#Amugram Noto Emoji, Segoe UI");
                case "fluent":
                    return new FontFamily("ms-appx:///Assets/Emoji/fluent.ttf#Amugram Fluent Emoji, Segoe UI");
                default:
                    return new FontFamily($"ms-appdata:///local/emoji/{id}.{version}.ttf#Segoe UI Emoji, Segoe UI");
            }
        }

        public void Initialize()
        {
            var settings = SettingsService.Current.Appearance;
            if (settings.RequestedThemeType == TelegramThemeType.Custom && File.Exists(settings.RequestedThemeCustom))
            {
                InitializeCustom(settings.RequestedThemeCustom);
            }
            else if (ThemeAccentInfo.IsAccent(settings.RequestedThemeType))
            {
                Update(ThemeAccentInfo.FromAccent(settings.RequestedThemeType, settings.Accents[settings.RequestedThemeType]));
            }
            else
            {
                Update(settings.RequestedThemeType == TelegramThemeType.System);
            }
        }

        // Palette parsing and dependency resolution are pure CPU work. During cold
        // startup overlap that work with TDLib initialization instead of blocking
        // the UI dispatcher while the first frame and auth navigation are queued.
        public async Task InitializeForStartupAsync()
        {
            var settings = SettingsService.Current.Appearance;
            if (settings.RequestedThemeType == TelegramThemeType.Custom && File.Exists(settings.RequestedThemeCustom))
            {
                // Reading a user theme from storage can stall the UI dispatcher on
                // W10M. Parse the file on a worker and apply XAML resources here.
                var path = settings.RequestedThemeCustom;
                var flags = settings.RequestedTheme == ElementTheme.Light ? TelegramTheme.Light : TelegramTheme.Dark;
                var values = await Task.Run(() => ReadCustomPalette(path, flags));
                await ApplyPaletteForStartupAsync(values, false);
                UpdateCustomTitleBar();
                return;
            }

            IDictionary<string, Color> overrides = null;
            var system = false;
            if (ThemeAccentInfo.IsAccent(settings.RequestedThemeType))
            {
                overrides = ThemeAccentInfo.FromAccent(settings.RequestedThemeType, settings.Accents[settings.RequestedThemeType]).Values;
            }
            else
            {
                system = settings.RequestedThemeType == TelegramThemeType.System;
            }

            await ApplyPaletteForStartupAsync(overrides, system);
        }

        private void InitializeCustom(string path)
        {
            var flags = SettingsService.Current.Appearance.RequestedTheme == ElementTheme.Light ? TelegramTheme.Light : TelegramTheme.Dark;
            Update(ReadCustomPalette(path, flags));
            UpdateCustomTitleBar();
        }

        private static Dictionary<string, Color> ReadCustomPalette(string path, TelegramTheme flags)
        {
            var lines = File.ReadAllLines(path);
            var dict = new Dictionary<string, Color>();

            foreach (var line in lines)
            {
                if (line.StartsWith("name: "))
                {
                    continue;
                }
                else if (line.StartsWith("parent: "))
                {
                    flags = (TelegramTheme)int.Parse(line.Substring("parent: ".Length));
                }
                else if (line.Equals("!") || line.Equals("#") || string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }
                else
                {
                    var split = line.Split(':');
                    if (split.Length < 2)
                    {
                        continue;
                    }

                    var key = split[0].Trim();
                    var value = split[1].Trim();

                    if (value.StartsWith("#") && int.TryParse(value.Substring(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hexValue))
                    {
                        byte a = (byte)((hexValue & 0xff000000) >> 24);
                        byte r = (byte)((hexValue & 0x00ff0000) >> 16);
                        byte g = (byte)((hexValue & 0x0000ff00) >> 8);
                        byte b = (byte)(hexValue & 0x000000ff);

                        if (key.EndsWith("Brush"))
                        {
                            dict[key] = Color.FromArgb(a, r, g, b);
                        }
                        else if (key.EndsWith("Color"))
                        {
                            dict[key] = Color.FromArgb(a, r, g, b);
                        }
                    }
                }
            }

            return dict;
        }

        private static void UpdateCustomTitleBar()
        {
            if (ApiInfo.HasStatusBar)
            {
                try
                {
                    TLWindowContext.GetForCurrentView().UpdateTitleBar();
                }
                catch { }
            }
        }

        public void Update(bool systemTheme = false)
        {
            ApplyPalette(null, systemTheme);
        }

        public void Update(ThemeInfoBase info)
        {
            if (info is ThemeCustomInfo custom)
            {
                Update(custom.Values);
            }
            else if (info is ThemeAccentInfo colorized)
            {
                Update(colorized.Values);
            }
            else
            {
                Update(info is ThemeSystemInfo);
            }
        }

        private void Update(IDictionary<string, Color> values)
        {
            ApplyPalette(values, false);
        }

        private void ApplyPalette(IDictionary<string, Color> overrides, bool system)
        {
            var startupTimer = System.Diagnostics.Stopwatch.StartNew();
            var dark = SettingsService.Current.Appearance.GetCalculatedElementTheme() == ElementTheme.Dark;
            var values = overrides == null ? new Dictionary<string, Color>() : new Dictionary<string, Color>(overrides);
            if (system) values["SystemAccentColor"] = new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);
            // Resolve every dependency before touching live resources. A bad custom
            // palette cannot leave half the interface on the previous theme.
            var palette = ThemePalette.Resolve(dark, system, values);
            StartupDiagnostics.Trace("theme.palette.resolve ms=" + startupTimer.ElapsedMilliseconds + " resources=" + palette.Count);
            ApplyResolvedPalette(dark, overrides, palette, startupTimer);
        }

        private async Task ApplyPaletteForStartupAsync(IDictionary<string, Color> overrides, bool system)
        {
            var startupTimer = System.Diagnostics.Stopwatch.StartNew();
            var dark = SettingsService.Current.Appearance.GetCalculatedElementTheme() == ElementTheme.Dark;
            var values = overrides == null ? new Dictionary<string, Color>() : new Dictionary<string, Color>(overrides);
            if (system) values["SystemAccentColor"] = new Windows.UI.ViewManagement.UISettings().GetColorValue(Windows.UI.ViewManagement.UIColorType.Accent);

            var palette = await Task.Run(() => ThemePalette.Resolve(dark, system, values));
            StartupDiagnostics.Trace("theme.palette.resolve.worker ms=" + startupTimer.ElapsedMilliseconds + " resources=" + palette.Count);
            ApplyResolvedPalette(dark, overrides, palette, startupTimer);
        }

        private void ApplyResolvedPalette(bool dark, IDictionary<string, Color> overrides,
            Dictionary<string, ThemePalette.Value> palette, System.Diagnostics.Stopwatch startupTimer)
        {
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var measurePhases = StartupDiagnostics.IsMetricsWindowActive;
#endif
            if (overrides != null)
            {
                if (overrides.ContainsKey("PageBackgroundDarkBrush")) palette["AppBackgroundBrush"] = palette["PageBackgroundDarkBrush"];
                if (overrides.ContainsKey("ApplicationPageBackgroundThemeBrush")) palette["AppContentBackgroundBrush"] = palette["ApplicationPageBackgroundThemeBrush"];
            }
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var dictionaryStarted = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
            var loadDictionary = MergedDictionaries.Count == 0;
#endif
            if (MergedDictionaries.Count == 0)
                MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("ms-appx:///Themes/ThemeGreen.xaml") });
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var ownedStarted = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
            var dictionaryTicks = measurePhases ? ownedStarted - dictionaryStarted : 0L;
            long externalTicks = 0;
            var externalKeys = 0;
            long brushCreateTicks = 0;
            long resourceInsertTicks = 0;
#endif
            // Snapshot the outer theme dictionaries once. Enumerating WinRT values
            // for every application brush adds dispatcher work during cold start.
            var applicationThemeDictionaries = Application.Current.Resources.ThemeDictionaries.Values
                .OfType<ResourceDictionary>().ToArray();
            // The complete palette size is known before creating the live brushes.
            // Avoid repeated dictionary growth on the UI thread during startup.
            if (_paletteBrushes == null)
                _paletteBrushes = new Dictionary<string, SolidColorBrush>(palette.Count);
            foreach (var item in palette)
            {
                object resource;
                if (item.Value.IsBrush)
                {
                    // Resource lookup can return a brush from a merged framework
                    // dictionary. Own each live brush explicitly instead.
                    if (!_paletteBrushes.TryGetValue(item.Key, out var brush))
                    {
                        // Most palette brushes use full opacity. Initialize their
                        // color in one native brush construction and avoid a second
                        // WinRT property write for the default opacity on cold start.
#if DEBUG || AMUGRAM_DIAGNOSTICS
                        var brushStarted = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
#endif
                        brush = new SolidColorBrush(item.Value.Color);
                        if (item.Value.Opacity != 1)
                            brush.Opacity = item.Value.Opacity;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                        if (measurePhases) brushCreateTicks += System.Diagnostics.Stopwatch.GetTimestamp() - brushStarted;
                        var insertStarted = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
#endif
                        this[item.Key] = brush;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                        if (measurePhases) resourceInsertTicks += System.Diagnostics.Stopwatch.GetTimestamp() - insertStarted;
#endif
                        _paletteBrushes.Add(item.Key, brush);
                    }
                    else
                    {
                        // Avoid invalidating every XAML consumer when the palette is unchanged.
                        if (!brush.Color.Equals(item.Value.Color)) brush.Color = item.Value.Color;
                        if (brush.Opacity != item.Value.Opacity) brush.Opacity = item.Value.Opacity;
                    }
                    resource = brush;
                }
                else
                {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    var insertStarted = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
#endif
                    resource = this[item.Key] = item.Value.Color;
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    if (measurePhases) resourceInsertTicks += System.Diagnostics.Stopwatch.GetTimestamp() - insertStarted;
#endif
                }
                // StaticResource aliases can share ONE brush across unrelated
                // keys (including Transparent). Never recolor framework/merged
                // brushes by alias: the last key would change every other user.
                // Only these explicitly declared application brushes are owned.
                if (IsApplicationBrush(item.Key))
                {
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    var externalStarted = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
#endif
                    foreach (var dictionary in applicationThemeDictionaries)
                        UpdateExistingResource(dictionary, item.Key, resource);
#if DEBUG || AMUGRAM_DIAGNOSTICS
                    if (measurePhases)
                    {
                        externalTicks += System.Diagnostics.Stopwatch.GetTimestamp() - externalStarted;
                        externalKeys++;
                    }
#endif
                }
            }
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var ownedDone = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
#endif
            StartupDiagnostics.Trace("theme.palette.resources ms=" + startupTimer.ElapsedMilliseconds + " resources=" + palette.Count);
            AppliedMode = dark ? ElementTheme.Dark : ElementTheme.Light;
            StartupDiagnostics.Trace("theme.palette.applied mode=" + (dark ? "Dark" : "Light") + " resources=" + palette.Count);
#if DEBUG || AMUGRAM_DIAGNOSTICS
            var outgoingStarted = measurePhases ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
#endif
            for (int i = _outgoing.Count - 1; i >= 0; i--)
            {
                if (_outgoing[i].TryGetTarget(out var dictionary)) UpdateOutgoingResources(dictionary);
                else _outgoing.RemoveAt(i);
            }
#if DEBUG || AMUGRAM_DIAGNOSTICS
            if (measurePhases)
            {
                var outgoingTicks = System.Diagnostics.Stopwatch.GetTimestamp() - outgoingStarted;
                StartupDiagnostics.Trace("theme.palette.apply.phases dictionaryMs=" + PalettePhaseMilliseconds(dictionaryTicks)
                    + " dictionaryLoaded=" + loadDictionary
                    + " ownedMs=" + PalettePhaseMilliseconds(ownedDone - ownedStarted - externalTicks)
                    + " brushCreateMs=" + PalettePhaseMilliseconds(brushCreateTicks)
                    + " resourceInsertMs=" + PalettePhaseMilliseconds(resourceInsertTicks)
                    + " externalMs=" + PalettePhaseMilliseconds(externalTicks) + " externalKeys=" + externalKeys
                    + " outgoingMs=" + PalettePhaseMilliseconds(outgoingTicks) + " resources=" + palette.Count);
            }
#endif
        }

#if DEBUG || AMUGRAM_DIAGNOSTICS
        private static long PalettePhaseMilliseconds(long ticks) =>
            (long)(ticks * (1000.0 / System.Diagnostics.Stopwatch.Frequency));
#endif

        private static bool IsApplicationBrush(string key) => key == "AppBackgroundBrush"
            || key == "AppContentBackgroundBrush" || key == "ContentSpacerBrush"
            || key == "TelegramSeparatorBrush" || key.StartsWith("ExpanderButtonStyle", StringComparison.Ordinal);

        private static void UpdateExistingResource(ResourceDictionary dictionary, string key, object resource)
        {
            if (!(resource is SolidColorBrush brush)) return;
            try
            {
                if (dictionary.ContainsKey(key) && dictionary[key] is SolidColorBrush existing && !ReferenceEquals(existing, brush))
                {
                    var color = brush.Color;
                    var opacity = brush.Opacity;
                    if (!existing.Color.Equals(color)) existing.Color = color;
                    if (existing.Opacity != opacity) existing.Opacity = opacity;
                }
            }
            catch (Exception ex)
            {
                // Some framework resources are immutable too. Keep the owned
                // palette active; a framework brush must not abort app startup.
                if (System.Threading.Interlocked.Increment(ref _externalResourceFailures) <= 6)
                    StartupDiagnostics.Trace("theme.external.readonly key=" + key + " type=" + ex.GetType().Name + " hresult=" + ex.HResult);
            }
        }

        internal void RegisterOutgoingResources(ResourceDictionary dictionary)
        {
            if (dictionary.Source == null || !dictionary.Source.OriginalString.EndsWith("/OutgoingOverride.xaml", StringComparison.Ordinal)) return;
            if (!_outgoing.Any(reference => reference.TryGetTarget(out var target) && ReferenceEquals(target, dictionary)))
                _outgoing.Add(new WeakReference<ResourceDictionary>(dictionary));
            UpdateOutgoingResources(dictionary);
        }

        private void UpdateOutgoingResources(ResourceDictionary dictionary)
        {
            foreach (var key in dictionary.Keys.OfType<string>().ToArray())
            {
                if (!key.EndsWith("Brush") || !(dictionary[key] is SolidColorBrush brush)) continue;
                var colorKey = key.Substring(0, key.Length - 5) + "OutColor";
                if (this.ContainsKey(colorKey) && this[colorKey] is Color color) brush.Color = color;
            }
        }

        #region Settings

        public bool AddOrUpdateColor(string key, Color value)
        {
            bool valueChanged = false;

            //var hex = (value.A << 24) | (value.R << 16) | ((byte)(value.G >> 8) << 8) | ((byte)(value.B >> 8));
            var hex = (value.A << 24) | (value.R << 16) | (value.G << 8) | value.B;

            if (isolatedStore.Values.ContainsKey(key))
            {
                if ((int)isolatedStore.Values[key] != hex)
                {
                    isolatedStore.Values[key] = hex;
                    valueChanged = true;
                }
            }
            else
            {
                isolatedStore.Values.Add(key, hex);
                valueChanged = true;
            }

            if (valueChanged)
            {
                try
                {
                    if (this.ContainsKey(key))
                    {
                        this[key] = new SolidColorBrush(value);
                    }
                    else
                    {
                        this.Add(key, new SolidColorBrush(value));
                    }
                }
                catch { }
            }

            return valueChanged;
        }

        public bool AddOrUpdateValue(string key, Object value)
        {
            bool valueChanged = false;

            if (isolatedStore.Values.ContainsKey(key))
            {
                if (isolatedStore.Values[key] != value)
                {
                    isolatedStore.Values[key] = value;
                    valueChanged = true;
                }
            }
            else
            {
                isolatedStore.Values.Add(key, value);
                valueChanged = true;
            }

            if (valueChanged)
            {
                try
                {
                    if (this.ContainsKey(key))
                    {
                        this[key] = value;
                    }
                    else
                    {
                        this.Add(key, value);
                    }
                }
                catch { }
            }

            return valueChanged;
        }

        public Brush GetBrushOrDefault(string key, Color defaultValue)
        {
            return new SolidColorBrush(GetColorOrDefault(key, defaultValue));
        }

        public Color GetColorOrDefault(string key, Color defaultValue)
        {
            Color value;

            if (isolatedStore.Values.ContainsKey(key))
            {
                var hex = (int)isolatedStore.Values[key];
                value = Color.FromArgb((byte)((hex >> 24) & 0xff), (byte)((hex >> 16) & 0xff), (byte)((hex >> 8) & 0xff), (byte)(hex & 0xff));
            }
            else
            {
                value = defaultValue;
            }

            return value;
        }

        public valueType GetValueOrDefault<valueType>(string key, valueType defaultValue)
        {
            valueType value;

            if (isolatedStore.Values.ContainsKey(key))
            {
                value = (valueType)isolatedStore.Values[key];
            }
            else
            {
                value = defaultValue;
            }

            return value;
        }

        #endregion
    }
}
