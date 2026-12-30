$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs') -Raw
if ($source -notmatch 'var below = Math\.Max\(0, root\.ActualHeight - verticalMargin') { throw 'Menu does not reserve bottom safe margin.' }
if ($source -notmatch 'var openBelow = below >= height \|\| below >= above;') { throw 'Menu does not select side with enough space.' }
if ($source -notmatch 'surface\.MaxHeight = available;[\s\S]*?new ScrollViewer') { throw 'Constrained layouts can clip the filter menu.' }
if ($source -notmatch 'AddSearchMessagesTypeMenuItem\(options, SearchMessagesChatType\.Channel\);') { throw 'Channel option missing.' }
'Search filter popup fit contracts passed.'