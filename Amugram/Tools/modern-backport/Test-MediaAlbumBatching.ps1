$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Media.cs')
$match = [regex]::Match($source, '(?s)private static int GetMediaAlbumBatchSize\(int remaining\)\s*\{.*?\}')
if (!$match.Success) { throw 'Album batch helper missing' }
if ([regex]::Matches($source, 'int count = GetMediaAlbumBatchSize\(dialog\.Items\.Count - offset\)').Count -ne 2) { throw 'Both file and gallery send paths must use the batch planner' }
$method = $match.Value.Replace('private static', 'public static')
Add-Type -TypeDefinition "using System; public static class AlbumBatchTest { $method }"
foreach ($total in 2..100) {
    $remaining = $total
    while ($remaining -gt 0) {
        $size = [AlbumBatchTest]::GetMediaAlbumBatchSize($remaining)
        if ($size -lt 2 -or $size -gt 10 -or $size -gt $remaining) { throw "Invalid batch for $total" }
        $remaining -= $size
    }
}
Write-Output 'Album batching checks passed'
