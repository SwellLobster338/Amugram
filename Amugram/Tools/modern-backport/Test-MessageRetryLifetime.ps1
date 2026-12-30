$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Messages.cs')
$start = $source.IndexOf('private async void MessageRetryExecute(')
$end = $source.IndexOf('#endregion', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Retry handler missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('message == null', '_pendingMessageRetries.Add(key)', 'await ProtoService.SendAsync(new ResendMessages', 'result is Error error', 'finally', '_pendingMessageRetries.Remove(key)')) {
    if (!$handler.Contains($fragment)) { throw "Missing retry safeguard $fragment" }
}
Write-Output 'Message retry lifetime checks passed'
