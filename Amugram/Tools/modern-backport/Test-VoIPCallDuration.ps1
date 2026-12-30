$ErrorActionPreference = 'Stop'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/VoIPPage.xaml.cs'
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

if ($code -notmatch 'private readonly Stopwatch _callDuration = new Stopwatch\(\);' -or
    $code -notmatch '_callDuration\.Start\(\);\s*_durationTimer\.Start\(\);\s*UpdateCallDurationText\(\);') {
    throw 'The connected call timer must start an elapsed-time clock and render immediately.'
}
if ($code -notmatch 'var duration = _callDuration\.Elapsed;\s*DurationLabel\.Text = FormatCallDuration\(duration\);' -or
    $code -notmatch 'DurationTimer_Tick[\s\S]*?UpdateCallDurationText\(\);') {
    throw 'Timer ticks must update the visible duration from the running elapsed clock.'
}
if ($code -notmatch 'internal static string FormatCallDuration\(TimeSpan duration\)' -or
    $code -notmatch 'hours > 0[\s\S]*?"\{0:00\}:\{1:00\}:\{2:00\}"[\s\S]*?"\{0:00\}:\{1:00\}"') {
    throw 'Duration formatting must progress past 00:00 and switch cleanly to hh:mm:ss.'
}
if ($code -notmatch 'StopUpdatingCallDuration\(\)[\s\S]*?_durationTimer\.Stop\(\);\s*_callDuration\.Reset\(\);\s*DurationLabel\.Text = "00:00";' -or
    $code -notmatch 'case VoipReadyState\.WaitInit:[\s\S]*?StopUpdatingCallDuration\(\);' -or
    $code -notmatch 'case VoipReadyState\.Failed:[\s\S]*?StopUpdatingCallDuration\(\);') {
    throw 'The timer must reset and hide before connection and after failure.'
}
$establishedCase = [regex]::Match($code, 'case VoipReadyState\.Established:(?<body>[\s\S]*?)case VoipReadyState\.Failed:').Groups['body'].Value
if ($establishedCase -notmatch 'if \(_started == DateTime\.MinValue\)\s*\{\s*_started = DateTime\.Now;\s*\}') {
    throw 'Reconnect must resume elapsed time without resetting the original call-history start time.'
}
Write-Output 'VoIP call duration lifecycle source contract passed.'
