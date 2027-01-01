$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views')).Path
$markup = [IO.File]::ReadAllText((Join-Path $root 'MainPage.xaml'))
$code = [IO.File]::ReadAllText((Join-Path $root 'MainPage.xaml.cs'))
if ($markup -notmatch 'x:Name="ManagePanel"\s+x:Load="False"') {
    throw 'Selection toolbar must not be constructed with the main page.'
}
if ($code -notmatch '(?s)void EnsureManagePanel\(\).*?FindName\(nameof\(ManagePanel\)\)') {
    throw 'Selection toolbar must be materialized before use.'
}
if ($code -notmatch '(?s)void ShowHideManagePanel\(bool show\).*?if \(show\) EnsureManagePanel\(\);\s*if \(ManagePanel == null\) return;\s*var manage') {
    throw 'Selection animation must handle an unmaterialized toolbar.'
}
if ($code -notmatch '(?s)void UpdateManage\(\).*?EnsureManagePanel\(\);\s*var muted') {
    throw 'Selection command updates must materialize the toolbar.'
}
Write-Output 'PASS: selection toolbar is deferred and loaded before animation and updates.'
