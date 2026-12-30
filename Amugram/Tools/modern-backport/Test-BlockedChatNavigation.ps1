$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsBlockedChatsPage.xaml.cs')
foreach ($fragment in @('if (_openingProfile) return;', '_openingProfile = true;',
    'if (_pageActive && response is Chat chat)', 'Unloaded += (sender, args) => _pageActive = false;',
    'finally', '_openingProfile = false;')) {
    if (!$source.Contains($fragment)) { throw "Missing blocked chat navigation safeguard $fragment" }
}
Write-Output 'Blocked chat navigation checks passed'
