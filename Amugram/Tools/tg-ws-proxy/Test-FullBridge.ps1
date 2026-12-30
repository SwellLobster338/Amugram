$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$core = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\TgWsProtocol.cs")
$service = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\TgWsProxyService.cs")
$stubs = [IO.File]::ReadAllText("$PSScriptRoot\FullBridgeStubs.cs.txt")
$ws = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\TgWsWebSocket.cs")
$tls = [IO.File]::ReadAllText("$PSScriptRoot\TlsHostAdapter.cs.txt")
$routes = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\TgWsRoutes.cs")
$combined = $core + $service + $ws + $routes + $tls + $stubs
$usings = [regex]::Matches($combined, '(?m)^using .+;') | ForEach-Object { $_.Value } | Select-Object -Unique
$combined = [regex]::Replace($combined, '(?m)^using .+;\r?\n', '')
Add-Type -TypeDefinition (($usings -join [Environment]::NewLine) + [Environment]::NewLine + $combined)
[FullBridgeTests]::Run()
