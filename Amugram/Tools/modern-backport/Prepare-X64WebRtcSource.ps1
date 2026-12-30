#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SourceRoot,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $SourceRoot).Path
$dest = [IO.Path]::GetFullPath($Destination)
$revision = '801b01361857fd9afd40f0efd29034b0e48001c7'
if (Test-Path -LiteralPath $dest) { throw 'Destination must be new.' }
& git -c "safe.directory=$source" -C $source cat-file -e "$revision^{commit}"
if ($LASTEXITCODE) { throw 'Pinned upstream revision is unavailable.' }
& git clone --no-checkout --shared -- $source $dest
if ($LASTEXITCODE) { throw 'Clone failed.' }
& git -c "safe.directory=$dest" -C $dest checkout --detach $revision
if ($LASTEXITCODE) { throw 'Checkout failed.' }
& git -c "safe.directory=$dest" -C $dest apply --check (Join-Path $PSScriptRoot 'webrtc-x64-source.patch')
if ($LASTEXITCODE) { throw 'Pinned patch does not apply.' }
& git -c "safe.directory=$dest" -C $dest apply (Join-Path $PSScriptRoot 'webrtc-x64-source.patch')
if ($LASTEXITCODE) { throw 'Patch failed.' }
Write-Output 'Source prepared. Synchronize the dependencies pinned by WebRTC DEPS before building the isolated overlay.'
