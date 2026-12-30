$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw
$signature = 'private async Task UpdateToast('
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'UpdateToast method was not found.' }
$open = $source.IndexOf('{', $start)
$depth = 0
$body = $null
for ($i = $open; $i -lt $source.Length; $i++) {
    if ($source[$i] -eq '{') { $depth++ }
    elseif ($source[$i] -eq '}') {
        $depth--
        if ($depth -eq 0) { $body = $source.Substring($open, $i - $open + 1); break }
    }
}
if (-not $body) { throw 'UpdateToast method body was not found.' }

$stages = @(
    'Get collection notifier',
    'Load toast XML',
    'Create toast',
    'Set toast tag',
    'Set toast group',
    'Show toast'
)
$previous = -1
foreach ($stage in $stages) {
    $position = $body.IndexOf($stage, [StringComparison]::Ordinal)
    if ($position -le $previous) { throw "Toast failure stage is missing or out of order: $stage" }
    $previous = $position
}

if (-not $body.Contains('error.HResult.ToString("X8", CultureInfo.InvariantCulture)')) {
    throw 'Toast failures must report the Windows HRESULT so generic device ArgumentExceptions can be diagnosed.'
}
if (-not $body.Contains('StartupDiagnostics.Failure(error, "Show message notification: " + failureStage + " HRESULT=0x"') -or
    $body.Contains('error.Message')) {
    throw 'Toast failures must report stage and HRESULT without logging exception messages.'
}
if (-not $body.Contains('toast.preflight.setting=') -or
    $body -notmatch 'toastActionCount[\s\S]*?picture[\s\S]*?tagLength[\s\S]*?groupLength[\s\S]*?toastRemoteIdLength[\s\S]*?xmlLength') {
    throw 'The preflight trace must include notification setting and safe structural metadata without logging payload text or identifiers.'
}
if ($body.Contains('Notification check') -or $body.Contains('_minimalToastProbeAttempted') -or
    $body.Contains('notifier.Show(probeNotification)') -or -not $body.Contains('notifier.Show(notification)')) {
    throw 'Notification failures must not show synthetic diagnostic toasts to the user.'
}
$ensureCall = $body.IndexOf('await EnsureToastCollectionAsync(user)', [StringComparison]::Ordinal)
$notifierCall = $body.IndexOf('GetToastNotifierForToastCollectionIdAsync(account)', [StringComparison]::Ordinal)
if ($ensureCall -lt 0 -or $notifierCall -le $ensureCall) {
    throw 'The account toast collection must be saved and awaited before obtaining its notifier.'
}
if ($source -notmatch 'private async Task EnsureToastCollectionAsync\(User user\)[\s\S]*?await _toastCollectionGate\.WaitAsync\(\)[\s\S]*?await ToastNotificationManager[\s\S]*?SaveToastCollectionAsync\(collection\)[\s\S]*?_toastCollectionUserId = user\.Id[\s\S]*?_toastCollectionGate\.Release\(\)') {
    throw 'Toast collection creation must be serialized, awaited, and cached only after a successful save.'
}
if ($source -notmatch 'ObserveNotificationWork\(EnsureToastCollectionAsync\(update\.User\)\)') {
    throw 'User updates must register toast collections through the tracked async work path.'
}
Write-Output 'PASS: account collection registration is awaited, and toast diagnostics report stage, HRESULT, non-private structure metadata only.'
