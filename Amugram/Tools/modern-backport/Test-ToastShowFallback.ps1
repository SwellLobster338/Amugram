$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs')
$start = $source.IndexOf('private async Task UpdateToast(')
$end = $source.IndexOf('private string GetTag(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Toast implementation missing.' }
$toast = $source.Substring($start, $end - $start)
$full = $toast.IndexOf('notifier.Show(notification);')
$retry = $toast.IndexOf('notifier.Show(new ToastNotification(document));')
$minimal = $toast.IndexOf('CreateMinimalToastXml(caption, message, launch, audio)')
$last = $toast.IndexOf('notifier.Show(new ToastNotification(minimal));')
if ($full -lt 0 -or $retry -le $full -or $minimal -le $retry -or $last -le $minimal) {
    throw 'Expected full, identifier-free and minimal show order.'
}
if ([regex]::Matches($toast, 'when \(\w+\.HResult == unchecked\(\(int\)0x80070057\)\)').Count -ne 3) {
    throw 'Retries must be restricted to E_INVALIDARG.'
}
$appNotifier = $toast.IndexOf('ToastNotificationManager.CreateToastNotifier().Show(new ToastNotification(minimal));')
if ($appNotifier -le $last -or -not $toast.Contains('toast.show.accepted=appMinimal')) {
    throw 'Missing app-bound fallback after collection rejection.'
}
$helper = $toast.Substring($toast.IndexOf('private static string CreateMinimalToastXml'))
foreach ($required in @('launch', 'caption', 'message', 'audio', '.Replace("]]>"')) {
    if (-not $helper.Contains($required)) { throw "Missing minimal toast component." }
}
if ($helper -match '<actions|<image|displayTimestamp|RemoteId|\.Tag|\.Group') {
    throw 'Minimal toast contains optional fields.'
}
Write-Output 'Toast show fallback source checks passed.'
