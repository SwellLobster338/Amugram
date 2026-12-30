$ErrorActionPreference = 'Stop'
$app = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'Amugram'
$source = [IO.File]::ReadAllText((Join-Path $app 'Controls\Cells\ChatCell.xaml.cs'))
$start = $source.IndexOf('using (var stream = new System.IO.MemoryStream(bytes, false))')
if ($start -lt 0) { throw 'Minithumbnail must dispose its read only input stream.' }
$block = $source.Substring($start, [Math]::Min(650, $source.Length - $start))
foreach ($token in @('using (var random = System.IO.WindowsRuntimeStreamExtensions.AsRandomAccessStream(stream))', 'await bitmap.SetSourceAsync(random);')) {
    if (-not $block.Contains($token)) { throw "Minithumbnail stream lifetime lacks $token" }
}
Write-Output 'Chat cell minithumbnail lifetime checks passed.'
