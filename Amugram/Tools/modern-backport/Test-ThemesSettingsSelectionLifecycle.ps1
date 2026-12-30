$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$codePath = Join-Path $app 'Views/Settings/SettingsThemesPage.xaml.cs'
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$signature = 'internal static bool IsThemeSelected('
$start = $codeText.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Production selection lifecycle helper was not found.' }
$open = $codeText.IndexOf('{', $start)
if ($open -lt 0) { throw 'Production selection helper has no body.' }
$depth = 0
$end = -1
for ($i = $open; $i -lt $codeText.Length; $i++) {
    if ($codeText[$i] -eq '{') { $depth++ }
    elseif ($codeText[$i] -eq '}') {
        $depth--
        if ($depth -eq 0) { $end = $i + 1; break }
    }
}
if ($end -lt 0) { throw 'Production selection helper body is incomplete.' }
$method = $codeText.Substring($start, $end - $start).Replace('internal static bool', 'public static bool')

$fixture = @'
using System;
using System.Collections.Generic;
using Windows.UI;
using Windows.UI.Xaml;
using Amugram.Services;
using Amugram.Services.Settings;

namespace Windows.UI.Xaml { public enum ElementTheme { Default, Light, Dark } }
namespace Windows.UI {
    public struct Color : IEquatable<Color> {
        public byte A, R, G, B;
        public static Color FromArgb(byte a, byte r, byte g, byte b) { return new Color { A = a, R = r, G = g, B = b }; }
        public bool Equals(Color other) { return A == other.A && R == other.R && G == other.G && B == other.B; }
        public override bool Equals(object value) { return value is Color && Equals((Color)value); }
        public override int GetHashCode() { return A * 16777216 + R * 65536 + G * 256 + B; }
        public static bool operator ==(Color left, Color right) { return left.Equals(right); }
        public static bool operator !=(Color left, Color right) { return !left.Equals(right); }
    }
}
namespace Amugram.Services.Settings {
    [Flags] public enum TelegramTheme { Light = 2, Dark = 4 }
    public enum TelegramThemeType { Classic = 0, Day = 1, Night = 2, Tinted = 3, Custom = 4, System = 5 }
    public class AppearanceSettings {
        public TelegramThemeType RequestedThemeType { get; set; }
        public ElementTheme RequestedTheme { get; set; }
        public string RequestedThemeCustom { get; set; }
        public ThemeSettingsBase Accents { get; } = new ThemeSettingsBase();
    }
    public class ThemeSettingsBase {
        private readonly Dictionary<TelegramThemeType, Color> _colors = new Dictionary<TelegramThemeType, Color>();
        public Color this[TelegramThemeType type] { get { return _colors.TryGetValue(type, out var value) ? value : default(Color); } set { _colors[type] = value; } }
    }
}
namespace Amugram.Services {
    using Amugram.Services.Settings;
    public abstract class ThemeInfoBase { public string Name { get; set; } public TelegramTheme Parent { get; set; } }
    public sealed class ThemeCustomInfo : ThemeInfoBase { public string Path { get; set; } }
    public sealed class ThemeAccentInfo : ThemeInfoBase { public TelegramThemeType Type { get; set; } public Color AccentColor { get; set; } }
    public sealed class ThemeSystemInfo : ThemeInfoBase { }
    public sealed class ThemeBundledInfo : ThemeInfoBase { }
}
namespace Amugram.Views.Settings {
    using Amugram.Services;
    using Amugram.Services.Settings;
    public static class SelectionLifecycleHarness {
'@ + "`r`n" + $method + @'
    }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp -ErrorAction Stop

function Assert-Selection($theme, $appearance, [bool]$expected, [string]$caseName) {
    $actual = [Amugram.Views.Settings.SelectionLifecycleHarness]::IsThemeSelected($theme, $appearance)
    if ($actual -ne $expected) { throw "${caseName}: expected selected=$expected, got selected=$actual." }
}

$light = [Amugram.Services.Settings.TelegramTheme]::Light
$dark = [Amugram.Services.Settings.TelegramTheme]::Dark
$classic = New-Object Amugram.Services.ThemeBundledInfo
$classic.Parent = $light
$night = New-Object Amugram.Services.ThemeBundledInfo
$night.Parent = $dark
$day = New-Object Amugram.Services.ThemeAccentInfo
$day.Type = [Amugram.Services.Settings.TelegramThemeType]::Day
$day.Parent = $light
$dayColor = [Windows.UI.Color]::FromArgb(255, 40, 100, 160)
$day.AccentColor = $dayColor
$tinted = New-Object Amugram.Services.ThemeAccentInfo
$tinted.Type = [Amugram.Services.Settings.TelegramThemeType]::Tinted
$tinted.Parent = $dark
$tinted.AccentColor = $dayColor
$system = New-Object Amugram.Services.ThemeSystemInfo
$custom = New-Object Amugram.Services.ThemeCustomInfo
$custom.Path = 'C:\Themes\personal.attheme'

$appearance = New-Object Amugram.Services.Settings.AppearanceSettings
$appearance.RequestedThemeType = [Amugram.Services.Settings.TelegramThemeType]::Classic
$appearance.RequestedTheme = [Windows.UI.Xaml.ElementTheme]::Light
Assert-Selection $classic $appearance $true 'Classic light theme is selected'
Assert-Selection $day $appearance $false 'Day accent is not falsely selected by light mode alone'
Assert-Selection $system $appearance $false 'System theme is not falsely selected by light mode'

$appearance.RequestedThemeType = [Amugram.Services.Settings.TelegramThemeType]::Day
$appearance.Accents[[Amugram.Services.Settings.TelegramThemeType]::Day] = $dayColor
Assert-Selection $day $appearance $true 'Current day accent is selected'
$dayOther = New-Object Amugram.Services.ThemeAccentInfo
$dayOther.Type = [Amugram.Services.Settings.TelegramThemeType]::Day
$dayOther.AccentColor = [Windows.UI.Color]::FromArgb(255, 10, 20, 30)
Assert-Selection $dayOther $appearance $false 'Stale day accent swatch is not selected'
Assert-Selection $tinted $appearance $false 'Same accent color from another theme family is not selected'

$appearance.RequestedThemeType = [Amugram.Services.Settings.TelegramThemeType]::Night
$appearance.RequestedTheme = [Windows.UI.Xaml.ElementTheme]::Dark
Assert-Selection $night $appearance $true 'Night bundled theme is selected by type and mode'
$appearance.RequestedThemeType = [Amugram.Services.Settings.TelegramThemeType]::Tinted
$appearance.Accents[[Amugram.Services.Settings.TelegramThemeType]::Tinted] = $dayColor
Assert-Selection $tinted $appearance $true 'Tinted accent is selected by family and color'
Assert-Selection $night $appearance $false 'Night bundled theme is not selected while tinted accent is active'

$appearance.RequestedThemeType = [Amugram.Services.Settings.TelegramThemeType]::System
$appearance.RequestedTheme = [Windows.UI.Xaml.ElementTheme]::Default
Assert-Selection $system $appearance $true 'System theme is selected in system mode'
$appearance.RequestedTheme = [Windows.UI.Xaml.ElementTheme]::Dark
Assert-Selection $system $appearance $false 'System theme requires the default element mode'

$appearance.RequestedThemeType = [Amugram.Services.Settings.TelegramThemeType]::Custom
$appearance.RequestedThemeCustom = 'c:\themes\PERSONAL.ATTHEME'
Assert-Selection $custom $appearance $true 'Custom theme path match is case insensitive'
$otherCustom = New-Object Amugram.Services.ThemeCustomInfo
$otherCustom.Path = 'C:\Themes\different.attheme'
Assert-Selection $otherCustom $appearance $false 'Another custom theme path is not selected'
$appearance.RequestedThemeType = [Amugram.Services.Settings.TelegramThemeType]::Classic
$appearance.RequestedTheme = [Windows.UI.Xaml.ElementTheme]::Light
Assert-Selection $custom $appearance $false 'A stale custom path is not selected under a built-in type'
Assert-Selection $classic $appearance $true 'Stale custom path does not hide the active built-in theme'

'PASS: production theme-selection logic distinguishes classic, day/tinted/night accent, system and custom path states using isolated in-memory settings only; no network, file, account, theme, build or device action was run.'
