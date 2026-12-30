$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$files = @("$repoRoot\Amugram\Amugram\Services\TgWsProtocol.cs", "$repoRoot\Amugram\Amugram\Services\TgWsWebSocket.cs", "$PSScriptRoot\TlsHostAdapter.cs.txt", "$PSScriptRoot\WebSocketTests.cs.txt")
$combined = ($files | ForEach-Object {[IO.File]::ReadAllText($_)}) -join [Environment]::NewLine
$combined += 'namespace Amugram.Common {public static class StartupDiagnostics {public static void Stage(string s){}}}'
$usings = [regex]::Matches($combined, '(?m)^using .+;') | ForEach-Object { $_.Value } | Select-Object -Unique
$combined = [regex]::Replace($combined, '(?m)^using .+;\r?\n', '')
Add-Type -TypeDefinition (($usings -join [Environment]::NewLine) + [Environment]::NewLine + $combined)
[WebSocketTests]::Run()
