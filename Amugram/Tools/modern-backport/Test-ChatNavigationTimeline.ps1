$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$view = Get-Content (Join-Path $root 'Views/ChatView.xaml.cs') -Raw
$model = Get-Content (Join-Path $root 'ViewModels/DialogViewModel.cs') -Raw
$bubbles = Get-Content (Join-Path $root 'Views/ChatView.Bubbles.xaml.cs') -Raw

function Assert-DiagnosticBlock([string]$source, [string]$pattern) {
    $blocks = [regex]::Matches($source, '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\r?\n.*?#endif')
    if (-not ($blocks | Where-Object { $_.Value -match $pattern })) {
        throw "Missing diagnostic block: $pattern"
    }
}
Assert-DiagnosticBlock $model 'DiagnosticNavigationStarted = chatNavigationStarted'
Assert-DiagnosticBlock $model 'DiagnosticHistoryReady = ready'
Assert-DiagnosticBlock $model 'chat.timeline.historyCached'
Assert-DiagnosticBlock $model 'chat.historyRequest'
Assert-DiagnosticBlock $view 'CompositionTarget.Rendering \+= OnDiagnosticRendering'
Assert-DiagnosticBlock $view 'CompositionTarget.Rendering -= OnDiagnosticRendering'
Assert-DiagnosticBlock $view 'EndDiagnosticRenderObservation\(\);'
if ($view -match '_renderProbe|OnFirstVisibleRenderProbe' -or $bubbles -match 'ProbeFirstVisibleRender') {
    throw 'Duplicate render probe'
}
if ($view -notmatch 'if \(\+\+_diagnosticRenderPasses < 2\) return;' -or
    $view -notmatch 'historyReady < navigation' -or
    $view -notmatch '15L \* frequency') {
    throw 'Render observation must be bounded and wait for history and two frames'
}
Write-Host 'PASS: diagnostic navigation timeline, bounded rendering subscription and cached history.'
