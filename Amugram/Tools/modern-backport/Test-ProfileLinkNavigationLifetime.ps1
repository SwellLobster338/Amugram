$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/ProfileViewModel.cs')
foreach ($method in @('OpenUsername', 'OpenUser')) {
    $start = $source.IndexOf("public async void $method(")
    if ($start -lt 0) { throw "Missing $method" }
    $body = $source.Substring($start, [Math]::Min(500, $source.Length - $start))
    if (!$body.Contains('var version = ++_profileLinkNavigationVersion;') -or
        !$body.Contains('if (version != _profileLinkNavigationVersion) return;')) {
        throw "Missing stale navigation guard in $method"
    }
}
Write-Output 'Profile link navigation lifetime checks passed'
