$ErrorActionPreference = 'Stop'
$chatViewPath = Join-Path $PSScriptRoot '..\..\Amugram\Views\ChatView.xaml.cs'
$bubblesPath = Join-Path $PSScriptRoot '..\..\Amugram\Views\ChatView.Bubbles.xaml.cs'
$chatView = Get-Content -LiteralPath $chatViewPath -Raw
$bubbles = Get-Content -LiteralPath $bubblesPath -Raw

if ($chatView -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var chatViewCtorTimer = System\.Diagnostics\.Stopwatch\.StartNew\(\);\s+#endif\s+#if DEBUG\s+Amugram\.Common\.StartupDiagnostics\.ChatStage = "V0";\s+#endif\s+InitializeComponent\(\);\s+#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+Amugram\.Common\.StartupDiagnostics\.Stage\("chat\.view\.xaml\.ms=" \+ chatViewCtorTimer\.ElapsedMilliseconds\);') {
    throw 'ChatView must measure InitializeComponent in diagnostic/debug builds only.'
}
foreach ($stage in @('chat.view.preViewModel.ms=', 'chat.view.viewmodel.resolve.ms=', 'chat.view.postViewModelCtor.ms=')) {
    if (-not $chatView.Contains($stage)) {
        throw "Missing ChatView constructor timing stage $stage"
    }
}
if ($chatView -notmatch '(?s)chat\.view\.preViewModel\.ms=.*?DataContext = getViewModel\(this\);\s+#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+Amugram\.Common\.StartupDiagnostics\.Stage\("chat\.view\.viewmodel\.resolve\.ms=') {
    throw 'ChatView must isolate VM resolution from pre-VM setup.'
}
if ($chatView -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+Amugram\.Common\.StartupDiagnostics\.Stage\("chat\.view\.postViewModelCtor\.ms=') {
    throw 'ChatView must measure remaining constructor setup after VM resolution.'
}

if ($chatView -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var loadedTimer = System\.Diagnostics\.Stopwatch\.StartNew\(\);\s+Amugram\.Common\.StartupDiagnostics\.Stage\("ChatView\.loaded\.begin"\);\s+#endif') {
    throw 'ChatView load timing must only compile into diagnostic/debug builds.'
}
if ($chatView -notmatch 'ChatView\.loaded\.visibleMedia\.done ms=') {
    throw 'ChatView must report the visible-media pass duration after load.'
}
if ($bubbles -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var measureFirstVisiblePass = _firstVisibleChatPassId != chat\.Id;') {
    throw 'The first visible message pass must be measured only in diagnostic/debug builds.'
}
if ($bubbles -notmatch 'ChatView\.firstVisible\.complete chat=') {
    throw 'The completed first visible-media pass must report the chat and duration.'
}
if ($bubbles -notmatch '(?s)_firstVisibleChatPassId = chat\.Id;\s+Amugram\.Common\.StartupDiagnostics\.Stage') {
    throw 'First-visible timing must be emitted once per chat load.'
}
if ($chatView -notmatch '(?s)ChatView\.unloaded\.begin"\);\s+_firstVisibleChatPassId = 0;') {
    throw 'First-visible timing must re-arm when the view unloads.'
}

Write-Output 'PASS: diagnostics-only timing records loaded media reconciliation and one first-visible pass per chat load.'
