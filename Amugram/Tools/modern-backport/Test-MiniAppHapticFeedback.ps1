$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw

foreach ($token in @(
    'web_app_trigger_haptic_feedback',
    'TriggerHapticFeedbackAsync(envelope)',
    'private async System.Threading.Tasks.Task TriggerHapticFeedbackAsync(JsonObject envelope)',
    '_hapticFeedbackActive',
    '(DateTimeOffset.UtcNow - _lastMiniAppInteraction).TotalSeconds > 10',
    'feedbackType != "impact"',
    'feedbackType != "notification"',
    'feedbackType != "selection_change"',
    'if (!SettingsService.Current.Notifications.InAppVibrate) return;',
    'TLContainer.Current.Resolve<Amugram.Services.IVibrationService>()',
    'await service.VibrateAsync()',
    'finally',
    '_hapticFeedbackActive = false;')) {
    if (!$page.Contains($token)) { throw "Missing Mini App haptic feedback contract: $token" }
}

$start = $page.IndexOf('private async System.Threading.Tasks.Task TriggerHapticFeedbackAsync(JsonObject envelope)')
$end = $page.IndexOf('private bool IsAllowedWebAppProtocol(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Mini App haptic handler boundary is missing.' }
$body = $page.Substring($start, $end - $start)
if ($body.IndexOf('TotalSeconds > 10') -gt $body.IndexOf('await service.VibrateAsync()')) {
    throw 'Mini App haptic feedback must be gated by recent user interaction before vibrating.'
}
if ($body.IndexOf('if (!SettingsService.Current.Notifications.InAppVibrate) return;') -gt $body.IndexOf('await service.VibrateAsync()')) {
    throw 'Mini App haptic feedback must respect the in-app vibration preference before vibrating.'
}
if (!$body.Contains('feedbackType != "impact" && feedbackType != "notification" && feedbackType != "selection_change"')) {
    throw 'Mini App haptic feedback must reject unsupported event types.'
}
Write-Output 'PASS: Mini App haptic feedback is limited to supported types, recent interaction, and one active request.'
