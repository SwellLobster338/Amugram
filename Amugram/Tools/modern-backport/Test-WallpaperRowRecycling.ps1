$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsBackgroundsPage.xaml.cs') -Raw
if ($source -notmatch 'recycled\.Tag = null;[\s\S]*?image\.Source = null;') { throw 'Recycled wallpaper retains image.' }
if ($source -notmatch 'root\.Tag = wallpaper;[\s\S]*?await bitmap\.SetSourceAsync\(stream\);[\s\S]*?ReferenceEquals\(root\.Tag, wallpaper\)') { throw 'Async wallpaper binding lacks recycle guard.' }
'Wallpaper recycling contracts passed.'