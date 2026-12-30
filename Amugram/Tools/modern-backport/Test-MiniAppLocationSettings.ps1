$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Common/MiniAppLocation.cs')
foreach ($text in @('OpenSettingsAsync(string botName)','ms-settings:privacy-location','Launcher.LaunchUriAsync','public void Reset()','Geolocator.RequestAccessAsync()','generation != _generation','_granted && !_osDenied')) { if (-not $s.Contains($text)) { throw "Missing $text" } }
$settings = $s.Substring($s.IndexOf('public async Task<bool> OpenSettingsAsync'))
if ($settings -match '_granted\s*=\s*true|_requested\s*=\s*true') { throw 'Opening settings must not grant access.' }
if ($settings.IndexOf('await Launcher.LaunchUriAsync') -gt $settings.IndexOf('Reset();')) { throw 'Reset only after launch.' }
$page = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs')
foreach ($text in @('web_app_open_location_settings', 'await _location.OpenSettingsAsync', '_location.Reset();', 'web_app_hide_keyboard', 'InputPane.GetForCurrentView().TryHide()')) {
    if (-not $page.Contains($text)) { throw "Missing page integration: $text" }
}
if ($page -notmatch 'web_app_open_location_settings[\s\S]*?age <= TimeSpan.FromSeconds\(10\)') { throw 'Location settings require a recent interaction.' }
if ($page -notmatch '_origin = uri;\s*_location.Reset\(\);\s*_lastMiniAppInteraction = DateTimeOffset.MinValue;' -or
    $page -notmatch '_origin = null;\s*_location.Reset\(\);\s*_lastMiniAppInteraction = DateTimeOffset.MinValue;') {
    throw 'Reset trusted interactions when changing or closing a Mini App.'
}
'Location settings contracts passed.'
