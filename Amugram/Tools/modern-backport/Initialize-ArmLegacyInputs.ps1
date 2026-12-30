#requires -Version 7.2
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)][string]$InputRoot,
    [string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
)
$ErrorActionPreference = 'Stop'
$manifest = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'ArmLegacyInputs.json') | ConvertFrom-Json -AsHashtable
$source = (Resolve-Path -LiteralPath $InputRoot).Path
$target = (Resolve-Path -LiteralPath $RepositoryRoot).Path
$verified = foreach ($entry in $manifest.GetEnumerator()) {
    if ($entry.Key -notmatch '^Libraries/(rlottie|libtgvoip)/ARM/[A-Za-z0-9.]+$') { throw 'Invalid input path.' }
    $src = Join-Path $source $entry.Key
    $dst = Join-Path (Join-Path $target 'Amugram') $entry.Key
    if (!(Test-Path -LiteralPath $src -PathType Leaf)) { throw "Missing $src" }
    if ((Get-FileHash -LiteralPath $src -Algorithm SHA256).Hash -ne $entry.Value) { throw "Hash mismatch: $src" }
    if ((Test-Path -LiteralPath $dst) -and (Get-FileHash -LiteralPath $dst -Algorithm SHA256).Hash -ne $entry.Value) {
        throw "Refusing to overwrite different input: $dst"
    }
    @{ Source=$src; Destination=$dst }
}
foreach ($file in $verified) {
    if (!(Test-Path -LiteralPath $file.Destination) -and $PSCmdlet.ShouldProcess($file.Destination, 'Stage verified ARM input')) {
        [IO.Directory]::CreateDirectory((Split-Path $file.Destination)) | Out-Null
        Copy-Item -LiteralPath $file.Source -Destination $file.Destination
    }
}
Write-Output "Verified $($manifest.Count) pinned ARM legacy inputs."
