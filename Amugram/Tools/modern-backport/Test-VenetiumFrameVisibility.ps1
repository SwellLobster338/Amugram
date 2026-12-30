$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$cpp = Get-Content -LiteralPath (Join-Path $root 'Amugram.Native.Venetium\client\EngineView.cpp') -Raw
$header = Get-Content -LiteralPath (Join-Path $root 'Amugram.Native.Venetium\client\EngineView.h') -Raw
$checks = @(
    @{ Name = 'tracks window visibility'; Source = $header; Pattern = 'CoreWindow window_\{nullptr\}[\s\S]*visibilityAttached_[\s\S]*started_' },
    @{ Name = 'starts from current window visibility'; Source = $cpp; Pattern = 'CoreWindow::GetForCurrentThread\(\)[\s\S]*window_\.VisibilityChanged\([\s\S]*SetRendering\(args\.Visible\(\)\)[\s\S]*SetRendering\(window_\.Visible\(\)\)' },
    @{ Name = 'unsubscribes frame callback when hidden'; Source = $cpp; Pattern = 'void EngineView::SetRendering\(bool visible\)[\s\S]*if \(!visible\)[\s\S]*CompositionTarget::Rendering\(tick_\)[\s\S]*tick_ = \{\}' },
    @{ Name = 'resumes only a started view'; Source = $cpp; Pattern = 'if \(!started_ \|\| tick_\) return;[\s\S]*CompositionTarget::Rendering\(' },
    @{ Name = 'removes visibility subscription and frame callback on stop'; Source = $cpp; Pattern = 'void EngineView::Stop\(\)[\s\S]*started_ = false[\s\S]*lifetime_\.reset\(\)[\s\S]*window_\.VisibilityChanged\(visibilityToken_\)[\s\S]*SetRendering\(false\)' },
    @{ Name = 'avoids repeated frame-count calls after tracing'; Source = $cpp; Pattern = 'tracedPresentation_ != presenting && Api\(\)\.presented_frames &&\s*Api\(\)\.presented_frames\(\) > 0' }
)
foreach ($check in $checks) {
    if ($check.Source -notmatch $check.Pattern) { throw "FAIL: $($check.Name)" }
    Write-Output "PASS: $($check.Name)"
}
