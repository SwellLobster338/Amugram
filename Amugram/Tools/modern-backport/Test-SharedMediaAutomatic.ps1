$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$x = Get-Content (Join-Path $root 'Views/Chats/ChatSharedMediaView.xaml') -Raw
$c = Get-Content (Join-Path $root 'Views/Chats/ChatSharedMediaView.xaml.cs') -Raw
$v = Get-Content (Join-Path $root 'ViewModels/Chats/ChatSharedMediaViewModel.cs') -Raw
if ($x -match 'x:Name="LoadMedia"') { throw 'Manual load action remains' }
if ($c -match 'ShouldShowLoadMediaAction') { throw 'Manual load visibility remains' }
if (-not $c.Contains('private void View_Loaded(') -or -not $c.Contains('EnsureSelectedLegacyCollection();') -or -not $c.Contains('case 0: if (viewModel.Media == null) viewModel.Find(new SearchMessagesFilterPhotoAndVideo(), null);')) { throw 'The initial visible tab must automatically create its media collection when the view loads.' }
foreach ($filter in @('Document','Url','Audio','VoiceNote')) {
 if ($c -notmatch "new SearchMessagesFilter${filter}\(\)") { throw "Missing lazy filter $filter" }
}
$doc = [xml]$x
Write-Output 'PASS: automatic shared media source contract and XAML'
