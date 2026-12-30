$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$core = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\TgWsProtocol.cs")
$tests = [IO.File]::ReadAllText("$PSScriptRoot\ProtocolTests.cs.txt")
$tests = [regex]::Replace($tests, '(?m)^using .+;\r?\n', '')
Add-Type -TypeDefinition ('using System.Security.Cryptography; using Amugram.Services;' + $core + $tests)
[TgWsTests]::Run()

