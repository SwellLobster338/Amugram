#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][string]$OverlayRoot,
    [ValidatePattern('^10[.]0[.][0-9]+[.]0$')][string]$SdkVersion = '10.0.26100.0'
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $SourceRoot).Path
$overlay = (Resolve-Path -LiteralPath $OverlayRoot).Path
$patch = Join-Path $PSScriptRoot 'webrtc-x64-source.patch'
$revision = & git -c "safe.directory=$source" -C $source rev-parse HEAD
if ($LASTEXITCODE -or $revision -ne '801b01361857fd9afd40f0efd29034b0e48001c7') { throw 'Unexpected WebRTC upstream revision.' }
$temp = [IO.Path]::GetTempFileName()
try {
    & git -c "safe.directory=$source" -c core.autocrlf=false -C $source diff --binary --no-ext-diff "--output=$temp" HEAD
    if ($LASTEXITCODE) { throw 'Cannot inspect WebRTC patch.' }
    $actual = [IO.File]::ReadAllText($temp).Replace("`r`n","`n")
    $expected = [IO.File]::ReadAllText($patch).Replace("`r`n","`n")
    if ($actual -cne $expected) { throw 'WebRTC tracked changes differ from the pinned patch.' }
} finally { [IO.File]::Delete($temp) }
function Check-Link([string]$Path,[string]$Target) {
    $item = Get-Item -LiteralPath $Path -Force
    if (!$item.LinkType -or $item.ResolveLinkTarget($true).FullName.TrimEnd('\') -ine (Resolve-Path -LiteralPath $Target).Path.TrimEnd('\')) {
        throw "Unexpected overlay link: $Path"
    }
}
function Check-File([string]$Path,[string]$Original) {
    if ((Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $Original -Algorithm SHA256).Hash) { throw "Overlay file mismatch: $Path" }
}
foreach ($item in Get-ChildItem -LiteralPath $overlay -Force) {
    if ($item.Name -in @('out','build','modules')) { continue }
    $original = Join-Path $source $item.Name
    if (!(Test-Path -LiteralPath $original)) { throw "Unexpected overlay entry: $($item.Name)" }
    if ($item.PSIsContainer) { Check-Link $item.FullName $original } else { Check-File $item.FullName $original }
}
foreach ($item in Get-ChildItem -LiteralPath (Join-Path $overlay 'modules') -Force) {
    if ($item.Name -eq 'video_coding') { continue }
    $original = Join-Path (Join-Path $source 'modules') $item.Name
    if ($item.PSIsContainer) { Check-Link $item.FullName $original } else { Check-File $item.FullName $original }
}
foreach ($item in Get-ChildItem -LiteralPath (Join-Path $overlay 'modules/video_coding') -Force) {
    $original = Join-Path (Join-Path $source 'modules/video_coding') $item.Name
    if ($item.Name -eq 'BUILD.gn') {
        $text = [IO.File]::ReadAllText($original)
        $pattern = '(?s)(# UNIGRAM_ARM32_AUDIO_ONLY_LIBVPX_STUB\s*if \(is_win && current_cpu == ")arm(" && !rtc_build_libvpx\))'
        $text = [regex]::Replace($text,$pattern,'$1x64$2')
        if ([IO.File]::ReadAllText($item.FullName) -cne $text) { throw 'Unexpected video coding overlay.' }
    } elseif ($item.PSIsContainer) { Check-Link $item.FullName $original } else { Check-File $item.FullName $original }
}
foreach ($file in Get-ChildItem -LiteralPath (Join-Path $overlay 'build') -File -Recurse -Force) {
    $relative = [IO.Path]::GetRelativePath($overlay,$file.FullName).Replace('\','/')
    if ($relative -in @('build/toolchain/win/setup_toolchain.py','build/vs_toolchain.py')) { continue }
    Check-File $file.FullName (Join-Path $source $relative)
}
foreach ($relative in @('build/toolchain/win/setup_toolchain.py','build/vs_toolchain.py')) {
    $text = [IO.File]::ReadAllText((Join-Path $source $relative))
    $text = [regex]::Replace($text,"(?m)^SDK_VERSION\s*=\s*'[^']+'\s*$","SDK_VERSION = '$SdkVersion'",1)
    if ([IO.File]::ReadAllText((Join-Path $overlay $relative)) -cne $text) { throw "Unexpected SDK overlay: $relative" }
}
function Get-CanonicalTextHash([string]$File) {
    $text = [IO.File]::ReadAllText($File).Replace("`r`n","`n")
    [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($text)))
}
$parts = @($revision, (Get-CanonicalTextHash $patch),
    (Get-CanonicalTextHash (Join-Path $PSScriptRoot 'Build-IsolatedWebRtcX64.ps1')),
    (Get-CanonicalTextHash (Join-Path $PSScriptRoot 'Build-X64WebRtcVpx.ps1')),$SdkVersion)
$sha = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes(($parts -join "`n")))
[Convert]::ToHexString($sha)
