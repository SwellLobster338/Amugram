param([string]$RepositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path)
$ErrorActionPreference = 'Stop'
$project = Join-Path $RepositoryRoot 'Amugram/Amugram.csproj'
$stage = Join-Path $RepositoryRoot 'Tools/modern-backport/Build-X64NativeCiInputs.ps1'
[xml]$xml = Get-Content -LiteralPath $project -Raw
$refs = @($xml.SelectNodes("//*[local-name()='Reference' and @Include='Telegram.Native.Calls']"))
if ($refs.Count -ne 1) { throw 'Expected one Telegram.Native.Calls reference.' }
$hints = @($refs[0].SelectNodes("*[local-name()='HintPath']"))
$q = [char]39
$x64 = @($hints | Where-Object { $_.GetAttribute('Condition') -eq ($q + '$(Platform)' + $q + ' == ' + $q + 'x64' + $q) })
$other = @($hints | Where-Object { $_.GetAttribute('Condition') -eq ($q + '$(Platform)' + $q + ' != ' + $q + 'x64' + $q) })
if ($x64.Count -ne 1 -or $other.Count -ne 1) { throw 'Expected separate x64 and legacy hint paths.' }
if ($x64[0].InnerText -ne '$(SolutionDir)\x64\$(Configuration)\Telegram.Native.Calls\Merged\Telegram.Native.Calls.winmd') { throw 'Invalid x64 calls WinMD hint.' }
if ($other[0].InnerText -ne '$(SolutionDir)\Telegram.Native.Calls\ARM\$(Configuration)\Telegram.Native.Calls\Merged\Telegram.Native.Calls.winmd') { throw 'Legacy calls WinMD hint changed.' }
$stageText = Get-Content -LiteralPath $stage -Raw
if (!$stageText.Contains('Amugram/x64/Release/Telegram.Native.Calls/Merged/Telegram.Native.Calls.winmd')) { throw 'x64 WinMD missing from staging.' }
Write-Output 'PASS: x64 calls WinMD reference matches staging; legacy hint retained.'