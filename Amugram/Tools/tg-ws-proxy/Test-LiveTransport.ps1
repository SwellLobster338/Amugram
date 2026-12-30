$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$core = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\TgWsProtocol.cs")
$probe = [IO.File]::ReadAllText("$PSScriptRoot\LiveProbe.cs.txt")
Add-Type -TypeDefinition ($core + $probe)
[TgWsLiveProbe]::Run().GetAwaiter().GetResult()

