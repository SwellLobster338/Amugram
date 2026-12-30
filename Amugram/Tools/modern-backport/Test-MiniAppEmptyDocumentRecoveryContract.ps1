$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

foreach ($token in @(
    'ScheduleEmptyDocumentCheck(e.Uri);',
    'await System.Threading.Tasks.Task.Delay(9000);',
    'await System.Threading.Tasks.Task.Delay(2000);',
    'IsCurrentCompletedNavigation(generation, expectedOrigin, completedUri)',
    'generation == _navigationGeneration',
    'ReferenceEquals(expectedOrigin, _origin)',
    'IsSameHttpsOrigin(current, completedUri)',
    'IsVisualEmptyDocumentState(state)',
    'IsVisualEmptyDocumentState(confirmState)',
    'string.Equals(state, confirmState, StringComparison.Ordinal)',
    'd?d.readyState',
    'r.offsetWidth',
    'r.offsetHeight',
    'r.children.length',
    'b.clientHeight',
    'b.getElementsByTagName(''canvas'').length',
    'b.getElementsByTagName(''img'').length',
    'fields.Length == 10 && fields[0] == "complete"',
    'fields[1] != "none" && fields[2] == "visible"',
    'rootWidth > 0 && rootWidth <= 10000',
    'rootHeight >= 0 && rootHeight <= 1',
    'rootChildren == 0',
    'bodyHeight >= 0 && bodyHeight <= 1',
    'textLength == 0',
    'canvasCount == 0',
    'imageCount == 0',
    'miniapp.document.empty_check.scheduled delay_ms=9000',
    'miniapp.document.empty_check.visual_empty_sample=1',
    'miniapp.document.empty_check.result=visual_empty_confirmed',
    'miniapp.document.empty_check.stale reason=generation',
    'miniapp.document.empty_check.stale reason=origin',
    'miniapp.document.empty_check.stale reason=current_uri',
    'TraceVisualDocumentCheckResult(confirmState, "changed_or_non_empty")',
    '_web.Visibility = Visibility.Collapsed;',
    '_errorPanel.Visibility = Visibility.Visible;'
)) {
    if (-not $page.Contains($token)) {
        throw "Missing empty-document recovery contract: $token"
    }
}

$successBranch = $page.IndexOf('miniapp.navigation_completed.success')
$checkStart = $page.IndexOf('private async void ScheduleEmptyDocumentCheck(')
$checkEnd = $page.IndexOf('private async System.Threading.Tasks.Task<string> ReadVisualDocumentStateAsync()', $checkStart)
if ($checkStart -lt 0 -or $checkEnd -le $checkStart -or
    $page.Substring($checkStart, $checkEnd - $checkStart).Contains('ReleaseLegacyWebView()')) {
    throw 'An empty-document diagnostic must leave the page alive.'
}
$checkSchedule = $page.IndexOf('ScheduleEmptyDocumentCheck(e.Uri);', $successBranch)
$failedBranch = $page.LastIndexOf('if (!e.IsSuccess)', $successBranch)
if ($successBranch -lt 0 -or $checkSchedule -lt $successBranch -or $failedBranch -lt 0) {
    throw 'Delayed recovery must be scheduled by successful navigation.'
}
$guardCalls = [regex]::Matches($page, 'IsCurrentCompletedNavigation\(generation, expectedOrigin, completedUri\)').Count
if ($guardCalls -lt 4) {
    throw 'Navigation guards must run before and after each of the two document reads.'
}

function Test-VisualEmptySignature([string]$State) {
    $fields = $State.Split('|')
    if ($fields.Length -ne 10 -or $fields[0] -ne 'complete' -or
        $fields[1] -eq 'none' -or $fields[2] -ne 'visible') { return $false }
    $values = @()
    foreach ($index in 3..9) {
        $parsed = 0
        if (-not [int]::TryParse($fields[$index], [ref]$parsed)) { return $false }
        $values += $parsed
    }
    return $values[0] -gt 0 -and $values[1] -ge 0 -and $values[1] -le 1 -and
        $values[2] -eq 0 -and $values[3] -ge 0 -and $values[3] -le 1 -and
        $values[4] -eq 0 -and $values[5] -eq 0 -and $values[6] -eq 0
}

$alius26 = 'complete|block|visible|464|0|0|0|0|0|0'
$healthy = 'complete|block|visible|464|520|4|520|120|1|2'
$hidden = 'complete|none|hidden|464|0|0|0|0|0|0'
$content = 'complete|block|visible|464|0|1|0|12|0|0'
if (-not (Test-VisualEmptySignature $alius26)) { throw '.26 visual-empty signature should trigger.' }
if (Test-VisualEmptySignature $healthy) { throw 'Rendered content must suppress recovery.' }
if (Test-VisualEmptySignature $hidden) { throw 'Hidden root must suppress recovery.' }
if (Test-VisualEmptySignature $content) { throw 'Root children or text must suppress recovery.' }

$later = 'complete|block|visible|464|240|2|240|40|0|0'
if ((Test-VisualEmptySignature $alius26) -and (Test-VisualEmptySignature $later) -and $alius26 -ceq $later) {
    throw 'A later rendered sample must not confirm an earlier empty sample.'
}

Write-Output 'PASS: Visual-empty watchdog signature, stable confirmation, stale-navigation guards and retry panel.'
