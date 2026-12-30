$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Messages.cs')
$start = $source.IndexOf('public async void RevertMessage(')
$end = $source.IndexOf('#endregion', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Undo handler missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('!message.IsOutgoing', 'message.EphemeralContent == null',
    'if (!_pendingEphemeralUndo.Add(key)) return;', 'await ProtoService.SendAsync(new DeleteMessageEphemeralContent',
    'response is Error error', 'finally { _pendingEphemeralUndo.Remove(key); }')) {
    if (!$handler.Contains($fragment)) { throw "Missing undo safeguard $fragment" }
}
Write-Output 'Ephemeral undo lifetime checks passed'