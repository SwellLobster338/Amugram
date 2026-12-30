$ErrorActionPreference = 'Stop'

$root = Join-Path $PSScriptRoot '../../Amugram'
$drawerPath = Join-Path $root 'Controls/Drawers/AnimationDrawer.xaml.cs'
$handlerPath = Join-Path $root 'Common/AnimatedRepeaterHandler.cs'
$drawer = Get-Content -LiteralPath $drawerPath -Raw
$handler = Get-Content -LiteralPath $handlerPath -Raw

if ($drawer -notmatch '_handler\.IgnoreGifPreviewSetting\s*=\s*true\s*;') {
    throw 'The GIF composer drawer must opt into its own autoplay preview behavior.'
}

if ($handler -notmatch 'IgnoreGifPreviewSetting\s*\|\|\s*Services\.SettingsService\.Current\.Diagnostics\.PlayGifPreview') {
    throw 'The animation handler must preserve the diagnostics option for other surfaces.'
}

if ($handler -notmatch 'DesktopPowerSavingPolicy\.AutoPlayAnimations\s*&&') {
    throw 'GIF previews must still respect the global autoplay preference.'
}

Write-Host 'PASS: composer GIF previews follow global autoplay and no longer depend on the diagnostics-only preview switch.'
