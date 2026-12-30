$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$xaml = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/ChatView.xaml') -Raw
$code = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/ChatView.xaml.cs') -Raw

if ($xaml -notmatch '(?s)<Grid\s+x:Name="GroupCallPanel"\s+x:DeferLoadStrategy="Lazy"[\s\S]*?Visibility="Collapsed"') {
    throw 'The collapsed local group-call overlay must be deferred from the chat visual tree.'
}

function Get-MethodBody([string]$Source, [string]$Name) {
    $match = [regex]::Match($Source, '(?s)(?:private|public|internal) (?:async )?(?:void|Task(?:<[^>]+>)?)\s+' + [regex]::Escape($Name) + '\([^)]*\)(?<body>.*?)(?=\r?\n\s*(?:private|public|internal) |\r?\n\s*#region|\z)')
    if (-not $match.Success) { throw "Could not locate method '$Name'." }
    return $match.Groups['body'].Value
}

$open = Get-MethodBody $code 'OpenGroupCallPanel'
if ($open -notmatch 'if \(GroupCallPanel != null\)\s*\{\s*GroupCallPanel\.Visibility = Visibility\.Collapsed;\s*\}') {
    throw 'Opening a global group-call surface must remain safe while the local panel is unrealized.'
}
if ($open -notmatch 'MainPage\.Current\?\.OpenGlobalGroupCallPanel\(chat, _groupCallPanelState\)') {
    throw 'Group-call banner/header must keep opening the existing global call surface.'
}
if ($open -match 'FindName\(') { throw 'Do not realize the never-shown local panel from the global open path.' }

$close = Get-MethodBody $code 'CloseGroupCallPanel'
if ($close -notmatch 'if \(GroupCallPanel != null\)\s*\{\s*GroupCallPanel\.Visibility = Visibility\.Collapsed;\s*\}') {
    throw 'Closing an unrealized local group-call panel must be a no-op.'
}

$update = Get-MethodBody $code 'UpdateGroupCall'
if ($update -notmatch '(?s)if \(GroupCallPanel != null\)\s*\{\s*GroupCallPanelTitle\.Text =') {
    throw 'TDLib group-call updates must not dereference the deferred title before local UI exists.'
}
if ($update -notmatch 'if \(GroupCallPanel != null && GroupCallPanel\.Visibility == Visibility\.Visible\)') {
    throw 'The local controls refresh must tolerate an unrealized panel.'
}
if ($update -match 'GroupCallPanel\.Visibility = Visibility\.Visible') {
    throw 'The current local overlay has no visible-open path and should remain globally owned.'
}

$refresh = Get-MethodBody $code 'RefreshGroupCallParticipantsList'
if ($refresh -notmatch '(?s)if \(GroupCallParticipantsList == null\)\s*\{\s*return;\s*\}') {
    throw 'Participant updates must remain in model state without creating the local list.'
}
$controls = Get-MethodBody $code 'UpdateGroupCallPanelControls'
if ($controls -notmatch '(?s)if \(GroupCallPanel == null \|\|') {
    throw 'Panel child controls must only update after the parent has been realized.'
}

foreach ($stateField in @('_groupCallPanelState = groupCall;', '_groupCallPanelId = groupCall.Id;', '_groupCallParticipants[key] = participant;')) {
    if ($code -notmatch [regex]::Escape($stateField)) {
        throw "The model-side call state '$stateField' must remain independent of deferred XAML."
    }
}

Write-Output 'PASS: the collapsed group-call subtree is lazy; TDLib updates retain model state; local accesses are guarded; global call UX is unchanged.'
