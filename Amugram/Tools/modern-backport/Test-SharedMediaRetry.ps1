$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$c = Get-Content (Join-Path $root 'Collections/MediaCollection.cs') -Raw
$x = Get-Content (Join-Path $root 'Views/Chats/ChatSharedMediaView.xaml') -Raw
$ui = Get-Content (Join-Path $root 'Views/Chats/ChatSharedMediaView.xaml.cs') -Raw
foreach ($fragment in @('public bool HasLoadError', 'HasMoreItems = false;', 'HasLoadError = true;', 'if (!HasLoadError || IsLoading) return;', 'Merge(result);', '_lastMaxId = next;')) {
 if (!$c.Contains($fragment)) { throw "Missing $fragment" }
}
if (([regex]::Matches($x, 'Click="RetryMedia_Click"')).Count -ne 6) { throw 'Missing retry action' }
if (!$ui.Contains('await collection.RetryAsync()')) { throw 'Missing retry handler' }
$doc = [xml]$x
Write-Output 'PASS: shared media retry source contract and XAML'
