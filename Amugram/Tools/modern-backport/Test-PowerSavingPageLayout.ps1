$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopPowerSavingPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopPowerSavingPage.xaml.cs'
$ruPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Additional.resw'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$ru = [IO.File]::ReadAllText((Resolve-Path $ruPath))
try { [xml]$xaml = $source } catch { throw "Power saving page XAML is invalid: $_" }
try { [xml]$resources = $ru } catch { throw "Russian resource XML is invalid: $_" }

if ($source -match '<controls:Desktop[A-Za-z]+' -or $source -match '<controls:HeaderedControl') {
    throw 'Power saving page must avoid custom Desktop controls and HeaderedControl on compact mobile layouts.'
}
if (-not $source.Contains('VerticalScrollBarVisibility="Auto"') -or -not $source.Contains('VerticalScrollMode="Auto"')) {
    throw 'Power saving sections must remain vertically scrollable on the phone viewport.'
}
if ($source -match '<StackPanel[^>]*\bIsEnabled=') {
    throw 'Keep policy-gated controls bound individually; this StackPanel member is rejected by the target XAML compiler.'
}
foreach ($binding in @('IsAutoEnabled', 'IsAutoDisabled', 'AutoPlayStickersAll', 'AutoPlayStickers,', 'AutoPlayStickersInChats', 'AutoPlayEmojiAll', 'AutoPlayEmoji,', 'AutoPlayEmojiInChats', 'AutoPlayVideos', 'AutoPlayAnimations', 'AreSmoothTransitionsEnabled', 'AreAnimationsEnabled')) {
    if (-not $source.Contains("ViewModel.$binding")) { throw "Power saving binding missing: $binding" }
}
if (-not $source.Contains('MinHeight="48"') -or -not $source.Contains('IsThreeState="True"')) {
    throw 'Power saving options must keep mobile touch rows and partial-state master checkboxes.'
}
if (-not $source.Contains('<HyperlinkButton Click="HeaderedControl_Click"') -or $code -notmatch 'HeaderedControl_Click\(object sender, RoutedEventArgs e\)') {
    throw 'The animation accessibility link must remain available after replacing the desktop headered controls.'
}
foreach ($key in @('DesktopLiteOptionsAnimationEffects', 'DesktopLiteOptionsAnimationEffectsDisabled', 'DesktopLiteOptionsAnimationEffectsInfo')) {
    if ($ru -notmatch "<data\s+name=`"$key`"") { throw "Russian power-saving resource is missing: $key" }
}

'PASS: Power saving page uses no custom Desktop/HeaderedControl, preserves every ViewModel toggle/link, and remains scrollable.'
