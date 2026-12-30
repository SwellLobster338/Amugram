$ErrorActionPreference = 'Stop'
$chatPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$bubblesPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.Bubbles.xaml.cs'
$chat = [IO.File]::ReadAllText((Resolve-Path $chatPath))
$bubbles = [IO.File]::ReadAllText((Resolve-Path $bubblesPath))

if ($chat -notmatch '_dateHeaderTimer\.Interval\s*=\s*TimeSpan\.FromMilliseconds\(2000\);[\s\S]*?_dateHeaderTimer\.Tick\s*\+=\s*\(s, args\)\s*=>\s*\{\s*_dateHeaderTimer\.Stop\(\);\s*ShowHideDateHeader\(false, true\);') {
    throw 'The date-header timer must remain a one-shot two-second hide timer.'
}
if ($bubbles -notmatch '_dateHeaderTimer\.Stop\(\);\s*_dateHeaderTimer\.Start\(\);') {
    throw 'Bubble scrolling must restart the one-shot date-header timer.'
}
if ($chat -notmatch '_stickersTimer\.Interval\s*=\s*TimeSpan\.FromMilliseconds\(300\);[\s\S]*?_stickersTimer\.Tick\s*\+=\s*\(s, args\)\s*=>\s*\{\s*_stickersTimer\.Stop\(\);') {
    throw 'The stickers hover-dismiss timer must remain a one-shot timer.'
}
if ($chat -notmatch 'private void OnUnloaded\([^)]*\)\s*\{(?<body>[\s\S]*?)\n\s*\}') {
    throw 'ChatView.OnUnloaded was not found.'
}
$unloadedBody = $Matches['body']
if ($unloadedBody -notmatch '_dateHeaderTimer\??\.Stop\(\);') {
    throw 'ChatView.OnUnloaded must stop the date-header timer before detaching.'
}
if ($unloadedBody -notmatch '_stickersTimer\??\.Stop\(\);') {
    throw 'ChatView.OnUnloaded must stop the stickers hover timer before detaching.'
}
Write-Output 'PASS: one-shot date-header and stickers timers stop when ChatView unloads.'
