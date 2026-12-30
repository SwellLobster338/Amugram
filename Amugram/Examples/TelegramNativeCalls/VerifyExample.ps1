# Type check only. Does not execute ARM code, deploy an app, or place calls.
param(
    [string]$Csc = 'C:/Program Files/Microsoft Visual Studio/2022/Community/MSBuild/Current/Bin/Roslyn/csc.exe',
    [string]$WindowsWinMD = 'C:/Program Files (x86)/Windows Kits/10/UnionMetadata/10.0.18362.0/Windows.winmd',
    [string]$UwpReferences = "$env:USERPROFILE/.nuget/packages/microsoft.netcore.universalwindowsplatform/6.2.10/ref/uap10.0.15138",
    [string]$TdWinMD = "$env:USERPROFILE/AppData/Local/Microsoft SDKs/UAP/v0.8.0.0/ExtensionSDKs/Telegram.Td.UWP/1.0/References/CommonConfiguration/ARM/Telegram.Td.winmd"
)
$ErrorActionPreference = 'Stop'
foreach ($path in @($Csc, $WindowsWinMD, $UwpReferences, $TdWinMD)) {
    if (!(Test-Path -LiteralPath $path)) { throw "Missing compiler/reference: $path. Override the corresponding script parameter." }
}
$output = Join-Path $PSScriptRoot 'verification/CallsExample.dll'
New-Item -ItemType Directory -Path (Split-Path $output) -Force | Out-Null
$compilerArgs = @('/nologo', '/nostdlib+', '/target:library', '/langversion:7.3', '/nowarn:1701',
    "/out:$output", "/reference:$PSScriptRoot/native/Telegram.Native.Calls.winmd", "/reference:$WindowsWinMD", "/reference:$TdWinMD")
$compilerArgs += Get-ChildItem -LiteralPath $UwpReferences -Filter *.dll | ForEach-Object { '/reference:' + $_.FullName }
$compilerArgs += @("$PSScriptRoot/CallsExample.cs", "$PSScriptRoot/CallProtocolFactory.cs")
& $Csc $compilerArgs
if ($LASTEXITCODE -ne 0) { throw "C# type check failed: $LASTEXITCODE" }
Write-Output 'PASS: example and TDLib protocol/server bridge compile against actual ARM32 WinMD and UWP references.'
