$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$start = $source.IndexOf('private async Task<StorageFile> PrepareAsync(bool mute)', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Story export method was not found.' }
$length = [Math]::Min(12000, $source.Length - $start)
$method = $source.Substring($start, $length)

$save = $method.IndexOf('await target.SaveAsync(stream, CanvasBitmapFileFormat.Jpeg);', [StringComparison]::Ordinal)
$releasePixels = $method.IndexOf('pixels = null;', [StringComparison]::Ordinal)
$releaseBitmap = $method.IndexOf('bitmap = null;', [StringComparison]::Ordinal)
$transcode = $method.IndexOf('composition.RenderToFileAsync', [StringComparison]::Ordinal)
if ($save -lt 0 -or $releasePixels -le $save -or $releaseBitmap -le $save -or $transcode -le $releasePixels -or $transcode -le $releaseBitmap) {
    throw 'Rendered photo pixels and bitmap must be released after JPEG save and before a photo+music transcode starts.'
}
if ($method -match 'GC\.Collect\s*\(') { throw 'Story export must release buffer references without forcing a global collection.' }

Write-Output 'PASS: full-frame photo export buffers are dropped after JPEG save and before optional media transcoding, without a forced GC.'
