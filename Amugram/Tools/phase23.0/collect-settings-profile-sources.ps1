$ErrorActionPreference = 'Stop'

$root = 'C:\Projects\UnigramMobile\Amugram'
if (-not (Test-Path $root)) { throw "Project root not found: $root" }

$outDir = Join-Path $root '_chat_archives'
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
$stage = Join-Path $env:TEMP ('unigram-phase23-settings-profile-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $stage | Out-Null

$protectedParts = @('\\bin\\','\\obj\\','\\.vs\\')
$protectedNames = @('Constants.Secret.cs')

function Add-File([string]$file) {
    if (-not (Test-Path $file -PathType Leaf)) { return }
    $full = [IO.Path]::GetFullPath($file)
    foreach ($p in $protectedParts) { if ($full -match [regex]::Escape($p)) { return } }
    if ($protectedNames -contains [IO.Path]::GetFileName($full)) { return }
    if ($full -match '\.pfx$') { return }
    if (-not $full.StartsWith([IO.Path]::GetFullPath($root), [StringComparison]::OrdinalIgnoreCase)) { return }
    $rel = $full.Substring([IO.Path]::GetFullPath($root).Length).TrimStart('\\')
    $dest = Join-Path $stage $rel
    New-Item -ItemType Directory -Force -Path ([IO.Path]::GetDirectoryName($dest)) | Out-Null
    Copy-Item -LiteralPath $full -Destination $dest -Force
}

# Project metadata is useful to understand which pages are actually compiled.
Add-File (Join-Path $root 'Amugram\Amugram.csproj')

$unigram = Join-Path $root 'Amugram'
$patterns = @(
    '*Settings*.xaml','*Settings*.xaml.cs','*Settings*.cs',
    '*Profile*.xaml','*Profile*.xaml.cs','*Profile*.cs',
    '*UserInfo*.xaml','*UserInfo*.xaml.cs','*UserInfo*.cs',
    '*EditProfile*.xaml','*EditProfile*.xaml.cs','*EditProfile*.cs',
    '*Privacy*.xaml','*Privacy*.xaml.cs','*Privacy*.cs',
    '*Notifications*.xaml','*Notifications*.xaml.cs','*Notifications*.cs',
    '*DataAndStorage*.xaml','*DataAndStorage*.xaml.cs','*DataAndStorage*.cs',
    '*Appearance*.xaml','*Appearance*.xaml.cs','*Appearance*.cs'
)

foreach ($pattern in $patterns) {
    Get-ChildItem -Path $unigram -Recurse -File -Filter $pattern -ErrorAction SilentlyContinue | ForEach-Object { Add-File $_.FullName }
}

# Include complete Settings folders, because many pages have generic names inside them.
$dirs = @(
    (Join-Path $unigram 'Views\Settings'),
    (Join-Path $unigram 'ViewModels\Settings'),
    (Join-Path $unigram 'Controls\Settings')
)
foreach ($dir in $dirs) {
    if (Test-Path $dir) {
        Get-ChildItem -Path $dir -Recurse -File | ForEach-Object { Add-File $_.FullName }
    }
}

# Include the current 1:1 call page so the pending centered-hangup fix can be folded into the next cumulative overlay.
Add-File (Join-Path $unigram 'Views\VoIPPage.xaml')
Add-File (Join-Path $unigram 'Views\VoIPPage.xaml.cs')

$files = Get-ChildItem -Path $stage -Recurse -File
if ($files.Count -eq 0) { throw 'No matching Settings/Profile sources were found.' }

$zip = Join-Path $outDir 'phase23.0-settings-profile-sources.zip'
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

Write-Host ''
Write-Host "Collected $($files.Count) files." -ForegroundColor Green
Write-Host "ZIP: $zip" -ForegroundColor Cyan
