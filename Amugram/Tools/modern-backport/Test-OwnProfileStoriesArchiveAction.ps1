param()
$ErrorActionPreference = 'Stop'
$grid = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram\Views\Popups\ProfileStoriesGrid.cs')))
$shared = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '..\..\Amugram\Views\Chats\ChatSharedMediaView.xaml.cs')))
foreach ($token in @('bool showArchiveAction = true', 'if (own && !archive && showArchiveAction)', 'new ProfileStoriesGrid(service, chatId, true, true)')) {
    if (-not $grid.Contains($token)) { throw "Missing Profile Stories archive behavior: $token" }
}
if (-not $shared.Contains('new ProfileStoriesGrid(ViewModel.ProtoService, chat.Id, true, false, false)')) {
    throw 'Own-profile Stories tab must hide the duplicate archive action'
}
if (-not $shared.Contains('new ProfileStoriesGrid(ViewModel.ProtoService, chat.Id, true, true)')) {
    throw 'Dedicated Stories Archive tab must remain available'
}
if (-not $shared.Contains('GetString("Desktop.ProfileStoriesArchive")')) {
    throw 'Dedicated archive tab title is missing'
}
Write-Output 'PASS: own-profile Stories hides the archive action while the dedicated archive tab remains available.'
