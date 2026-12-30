#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$Tool = 'E:/amugram/tools/DiaRva/DiaRva.exe',
    [string]$Dia = 'E:/amugram/VS2022Community/DIA SDK/bin/amd64/msdia140.dll',
    [string]$Image = 'E:/amugram/symbols/venetium-332/venetium_engine.dll',
    [string]$Pdb = 'E:/amugram/symbols/venetium-332/venetium_engine.dll.pdb'
)
$ErrorActionPreference = 'Stop'
$output = & $Tool $Dia $Image $Pdb 0x04B3AA7A 2>&1 | Out-String
if ($LASTEXITCODE -ne 0 -or $output -notmatch 'exit_or_terminate_process' -or $output -notmatch 'exit.cpp:128') {
    throw "Known RVA failed: $output"
}
$null = & $Tool $Dia $Image $Pdb 0x100000000 2>&1
if ($LASTEXITCODE -eq 0) { throw 'Out-of-range RVA accepted.' }
$null = & $Tool $Dia $Image $Pdb '-1' 2>&1
if ($LASTEXITCODE -eq 0) { throw 'Negative RVA accepted.' }
Write-Output 'DIA self-test passed.'
