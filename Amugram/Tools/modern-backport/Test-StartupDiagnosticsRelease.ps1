$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$list = [IO.File]::ReadAllText((Join-Path $root 'Controls/ChatsListView.cs'))
$playback = [IO.File]::ReadAllText((Join-Path $root 'Services/PlaybackService.cs'))
$diagnosticBlock = '(?ms)^#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\r?\n.*?^#endif\r?\n?'
$listRelease = [regex]::Replace($list, $diagnosticBlock, '')
$playbackRelease = [regex]::Replace($playback, $diagnosticBlock, '')
if ($listRelease -match 'Stopwatch.GetTimestamp|_startupPhase[02]|_startupFirstRowRenderLogged') { throw 'List diagnostic work remains in Release' }
if ($playbackRelease -match 'startupTimer|Stopwatch.StartNew') { throw 'Playback startup timer remains in Release' }
if ($listRelease -notmatch 'content\.UpdateChatFast\(' -or $listRelease -notmatch 'content\.UpdateChat\(' -or $listRelease -notmatch 'content\.SetBinding\(') { throw 'Functional row updates missing from Release' }
if ($listRelease -notmatch 'StartupFirstChatRowPopulating\?\.Invoke' -or $listRelease -notmatch 'RegisterUpdateCallback\(2, OnContainerContentChanging\)') { throw 'Startup gate or row updates were removed' }
if ($playbackRelease -notmatch 'new MediaPlayer\(\)' -or $playbackRelease -notmatch '_watcher\.Start\(\)') { throw 'Playback initialization was removed' }
Write-Host 'PASS: Release startup instrumentation excluded; functional paths retained'
