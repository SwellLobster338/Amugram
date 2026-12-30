#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$LogPath,
    [string]$SymbolDirectory = 'E:/amugram/symbols/venetium-332',
    [string]$RuntimeDll = 'E:/amugram/venetium-runtime-332/venetium_engine.dll',
    [string]$DiaTool = 'E:/amugram/tools/DiaRva/DiaRva.exe',
    [string]$DiaLibrary = 'E:/amugram/VS2022Community/DIA SDK/bin/amd64/msdia140.dll'
)
$ErrorActionPreference = 'Stop'
$dll = Join-Path $SymbolDirectory 'venetium_engine.dll'
$pdb = Join-Path $SymbolDirectory 'venetium_engine.dll.pdb'
foreach ($file in @($dll, $pdb, $RuntimeDll, $LogPath, $DiaTool, $DiaLibrary)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "File not found: $file" }
}
if ((Get-FileHash -LiteralPath $dll -Algorithm SHA256).Hash -ne
    (Get-FileHash -LiteralPath $RuntimeDll -Algorithm SHA256).Hash) {
    throw 'Runtime DLL differs from the DLL associated with the selected PDB.'
}
$matchesFound = [regex]::Matches([IO.File]::ReadAllText((Resolve-Path -LiteralPath $LogPath).Path),
    '(?im)^\s*venetium_engine\.dll\+([0-9a-f]+)\s*$')
if (-not $matchesFound.Count) { throw 'No engine RVA frames in the log.' }
$addresses = @(foreach ($match in $matchesFound) {
    $rva = [Convert]::ToUInt32($match.Groups[1].Value, 16)
    # ARM Thumb return addresses carry the low bit. Look up the preceding instruction.
    $address = $rva - ($rva % 2)
    if ($address -gt 0) { $address-- }
    Write-Output ('venetium_engine.dll+0x{0:X8} -> lookup 0x{1:X8}' -f $rva, $address) | Out-Host
    '0x{0:X8}' -f $address
})
# DIA validates the PDB GUID and age against the DLL before resolving any address.
& $DiaTool $DiaLibrary $dll $pdb @addresses
if ($LASTEXITCODE) { throw "DIA symbolization failed: $LASTEXITCODE" }
