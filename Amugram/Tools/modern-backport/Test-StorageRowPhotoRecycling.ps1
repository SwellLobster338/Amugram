$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsStoragePage.xaml.cs') -Raw
if ($source -notmatch 'InRecycleQueue[\s\S]*?recycledPhoto\.Source = null;[\s\S]*?return;') { throw 'Recycled storage rows retain photo sources.' }
if ($source -notmatch 'args\.Phase == 2[\s\S]*?photo\.Source = chat == null') { throw 'Storage photo binding missing.' }
'Storage row recycling contracts passed.'