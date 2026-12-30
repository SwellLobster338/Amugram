$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSharedMediaViewModel.cs')
$start = $source.IndexOf('private async void MessageSaveExecute(Message message)')
$end = $source.IndexOf('#endregion', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Save handler missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('if (message == null || _savingMedia) return;', '_savingMedia = true;',
    'await picker.PickSaveFileAsync()', 'await cached.CopyAndReplaceAsync(picked)',
    'catch (Exception)', 'finally { _savingMedia = false; }')) {
    if (!$handler.Contains($fragment)) { throw "Missing save safeguard $fragment" }
}
Write-Output 'Shared media save lifetime checks passed'