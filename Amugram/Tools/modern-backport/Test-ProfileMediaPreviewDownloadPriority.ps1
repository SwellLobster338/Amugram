$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ProfileMediaGrid.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Missing ProfileMediaGrid source: $sourcePath" }
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

if (-not [regex]::IsMatch($source, 'public\s+int\s+DownloadPriority\s*\{\s*get;\s*set;\s*\}\s*=\s*16\s*;')) {
    throw 'Profile media previews must keep the existing priority 16 as the default.'
}
if (-not [regex]::IsMatch($source, 'new\s+DownloadFile\s*\(\s*file\.Id\s*,\s*tile\.DownloadPriority\s*,\s*0\s*,\s*0\s*,\s*true\s*\)')) {
    throw 'Visible preview downloads must use the tile-specific priority.'
}
if ($source -match 'new\s+DownloadFile\s*\(\s*file\.Id\s*,\s*16\s*,') {
    throw 'Preview downloads must not hard-code priority 16 after adding per-tile configuration.'
}

Write-Output 'PASS: profile media tiles default to priority 16 and preview downloads honor per-tile priority.'
