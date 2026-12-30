$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/StickerSetViewModel.cs')
$start = $source.IndexOf('private async void SendExecute()')
if ($start -lt 0) { throw 'Missing asynchronous sticker set change handler' }
$handler = $source.Substring($start)
foreach ($fragment in @('set.Id == 0 || IsLoading', 'IsLoading = true',
    'await ProtoService.SendAsync(request)', 'result is Error error', 'catch (System.Exception ex)',
    'finally', 'IsLoading = false')) {
    if (!$handler.Contains($fragment)) { throw "Missing sticker set change safeguard $fragment" }
}
Write-Output 'Sticker set change lifetime checks passed'
