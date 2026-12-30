$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
foreach ($file in @('Views/MainPage.xaml', 'Controls/Chats/ChatSearchBar.xaml', 'Views/ForumTopicsPage.xaml')) {
    $source = Get-Content -Raw (Join-Path $root $file)
    if ($source -notmatch 'PageBackgroundDarkBrush') { throw "Missing themed search surface in $file" }
    if ($source -notmatch 'PageHeaderForegroundBrush') { throw "Missing themed search text in $file" }
}
$chat = Get-Content -Raw (Join-Path $root 'Controls/Chats/ChatSearchBar.xaml')
if ($chat -match 'Storyboard.TargetProperty="RequestedTheme">\s*<DiscreteObjectKeyFrame KeyTime="0" Value="Light"') {
    throw 'Search input forces the light theme'
}
Write-Output 'PASS: search surfaces and text use the app theme palette'
