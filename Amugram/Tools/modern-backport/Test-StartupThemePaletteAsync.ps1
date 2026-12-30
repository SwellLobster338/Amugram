$ErrorActionPreference = 'Stop'

$themePath = Join-Path $PSScriptRoot '../../Amugram/Common/Theme.cs'
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$theme = [IO.File]::ReadAllText((Resolve-Path $themePath))
$app = [IO.File]::ReadAllText((Resolve-Path $appPath))

$startupMethodStart = $theme.IndexOf('public async Task InitializeForStartupAsync()', [StringComparison]::Ordinal)
$startupMethodEnd = $theme.IndexOf('private void InitializeCustom(', $startupMethodStart, [StringComparison]::Ordinal)
if ($startupMethodStart -lt 0 -or $startupMethodEnd -lt $startupMethodStart) {
    throw 'The theme needs a distinct asynchronous startup initialization path.'
}
$startupMethod = $theme.Substring($startupMethodStart, $startupMethodEnd - $startupMethodStart)

if (-not $startupMethod.Contains('await ApplyPaletteForStartupAsync(overrides, system);') -or
    -not $theme.Contains('await Task.Run(() => ThemePalette.Resolve(dark, system, values));') -or
    -not $theme.Contains('ApplyResolvedPalette(dark, overrides, palette, startupTimer);')) {
    throw 'Only palette computation should move to a worker; live XAML resources must still be applied after it completes.'
}

$startup = $app.IndexOf('public override async Task OnInitializeAsync(', [StringComparison]::Ordinal)
$initialize = $app.IndexOf('await Theme.Current.InitializeForStartupAsync();', $startup, [StringComparison]::Ordinal)
if ($startup -lt 0 -or $initialize -lt $startup) {
    throw 'Cold startup must await the background-prepared theme palette before constructing the main page.'
}

'PASS: palette resolution runs off the UI path during startup and resource application completes before main navigation.'
