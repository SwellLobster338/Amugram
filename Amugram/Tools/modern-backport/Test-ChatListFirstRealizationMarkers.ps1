$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/ChatsListView.cs'))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

Require ($source.Contains('chatlist.phase0.first.begin')) 'The first phase-0 entry must be traced.'
Require ($source.Contains('chatlist.phase0.first.end')) 'Completion of the first phase-0 update must be traced.'
Require ($source.Contains('chatlist.firstRow.rendering')) 'The first row presentation must be distinguished from data readiness.'
Require ($source.Contains('chatlist.phase2.first.begin')) 'The first accepted phase-2 entry must be traced.'
Require ($source.Contains('if (!_startupFirstPhase0Logged)') -and $source.Contains('_startupFirstPhase0Logged = true;')) 'Phase-0 start tracing must be one-shot.'
Require ($source.Contains('if (!_startupFirstPhase0CompletedLogged)') -and $source.Contains('_startupFirstPhase0CompletedLogged = true;')) 'Phase-0 completion tracing must be one-shot.'
Require ($source.Contains('if (!_startupFirstPhase2Logged)') -and $source.Contains('_startupFirstPhase2Logged = true;')) 'Phase-2 tracing must be one-shot.'

$phase0 = $source.IndexOf('if (args.Phase == 0)')
$phase2 = $source.IndexOf('if (args.Phase == 2 && ReferenceEquals(args.ItemContainer.Tag, chat))')
$phase0Start = $source.IndexOf('StartupDiagnostics.Trace("chatlist.phase0.first.begin")')
$phase0End = $source.IndexOf('StartupDiagnostics.Trace("chatlist.phase0.first.end")')
$phase2Start = $source.IndexOf('StartupDiagnostics.Trace("chatlist.phase2.first.begin")')
Require ($phase0 -lt $phase0Start -and $phase0Start -lt $phase0End -and $phase2 -lt $phase2Start) 'Markers must bracket first phase-0 content work and precede accepted phase-2 work.'
Require ($source.Contains('CompositionTarget.Rendering += firstRowRendered;') -and $source.Contains('CompositionTarget.Rendering -= firstRowRendered;')) 'The first rendered-row marker must use and remove a one-shot rendering subscription.'

'PASS: chat list traces first phase-0 begin/end, actual first row presentation, and first phase-2 begin; the render hook is one-shot.'
