$ErrorActionPreference = 'Stop'
$page = Get-Content -Raw (Join-Path $PSScriptRoot '..\..\Amugram\Views\MiniAppPage.cs')
function Assert-Contract([string] $pattern, [string] $description) {
    if ($page -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Contract '(?s)ApplyMiniAppButtonColors\(Button button, JsonObject settings, ThemeParameters theme\).*?TryColor\(settings, "color".*?ToMiniAppColor\(theme\.ButtonColor\)' 'theme background fallback'
Assert-Contract '(?s)TryColor\(settings, "text_color".*?ToMiniAppColor\(theme\.ButtonTextColor\)' 'theme foreground fallback'
Assert-Contract '(?s)if \(secondary\) _secondaryButtonSettings = settings;\s*else _mainButtonSettings = settings;' 'retain each button configuration'
Assert-Contract '(?s)private void SendTheme\(\).*?ApplyMiniAppButtonColors\(_mainButton, _mainButtonSettings, colors\).*?ApplyMiniAppButtonColors\(_secondaryButton, _secondaryButtonSettings, colors\)' 'reapply colors when theme is sent'
Assert-Contract '(?s)protected override void OnNavigatedFrom\(.*?_mainButtonSettings = null;\s*_secondaryButtonSettings = null;' 'discard old button settings on exit'
Write-Output 'Mini App button theme source contract passed.'
