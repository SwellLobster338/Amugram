param([string]$Clang = 'Q:/tools/rt2-23.1.1-rt2-arm32-win/bin/clang++.exe')
$ErrorActionPreference = 'Stop'
if (!(Test-Path -LiteralPath $Clang -PathType Leaf)) { throw "Clang not found: $Clang" }
& $Clang -std=c++14 -fsyntax-only (Join-Path $PSScriptRoot 'Test-StoryFrameTiming.cpp')
if ($LASTEXITCODE -ne 0) { throw "Story timing compile test failed: $LASTEXITCODE" }
Write-Output 'PASS: story frame timing decisions and loop durations.'
