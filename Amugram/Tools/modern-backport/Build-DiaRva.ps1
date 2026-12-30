#requires -Version 7.2
[CmdletBinding()]
param(
    [string]$VisualStudio = 'E:/amugram/VS2022Community',
    [string]$OutputDirectory = 'E:/amugram/tools/DiaRva'
)
$ErrorActionPreference = 'Stop'
$vcvars = Join-Path $VisualStudio 'VC/Auxiliary/Build/vcvars64.bat'
$dia = Join-Path $VisualStudio 'DIA SDK'
if (!(Test-Path -LiteralPath $vcvars) -or !(Test-Path -LiteralPath "$dia/include/dia2.h")) { throw 'Visual Studio C++ and DIA SDK required.' }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$envLines = & cmd.exe /d /s /c "`"`"$vcvars`" >nul && set`""
if ($LASTEXITCODE) { throw 'vcvars64 failed' }
foreach ($line in $envLines) {
    if ($line -match '^([^=]+)=(.*)$') { [Environment]::SetEnvironmentVariable($Matches[1], $Matches[2], 'Process') }
}
Push-Location $OutputDirectory
try {
    & cl.exe /nologo /EHsc /std:c++17 /W4 /O2 "/I$dia/include" (Join-Path $PSScriptRoot 'DiaRva.cpp') "/Fe:DiaRva.exe" /link ole32.lib oleaut32.lib
    if ($LASTEXITCODE) { throw "cl failed: $LASTEXITCODE" }
} finally { Pop-Location }
Write-Output "Executable: $OutputDirectory/DiaRva.exe"
Write-Output "DIA: $dia/bin/amd64/msdia140.dll"
