param(
    [string]$DevicePortalBaseUri = 'http://127.0.0.1:10080',
    [Parameter(Mandatory = $true)]
    [string]$PackageFullName,
    [string]$AppId = 'SwellLobster338.Amugram_5y8gw2zkhyjkg!App',
    [string]$OutputPath,
    [switch]$Launch,
    [ValidateRange(1, 120)]
    [int]$LaunchWaitSeconds = 6
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $safeName = $PackageFullName -replace '[^A-Za-z0-9._-]', '_'
    $OutputPath = Join-Path $env:TEMP "$safeName-PortStartup.txt"
}

$base = $DevicePortalBaseUri.TrimEnd('/')
if ($Launch) {
    $encodedAppId = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($AppId))
    $launchUri = "$base/api/taskmanager/app?appid=$([Uri]::EscapeDataString($encodedAppId))"
    $response = Invoke-WebRequest -Uri $launchUri -Method Post -TimeoutSec 30 -UseBasicParsing
    if ($response.StatusCode -ne 200 -and $response.StatusCode -ne 202) {
        throw "Device Portal launch returned HTTP $($response.StatusCode)."
    }
    Start-Sleep -Seconds $LaunchWaitSeconds
}

$query = @{
    knownfolderid = 'LocalAppData'
    filename = 'PortStartup.txt'
    packagefullname = $PackageFullName
    path = '\LocalState'
}.GetEnumerator() | ForEach-Object {
    "$([Uri]::EscapeDataString($_.Key))=$([Uri]::EscapeDataString([string]$_.Value))"
}
$traceUri = "$base/api/filesystem/apps/file?$($query -join '&')"
$directory = Split-Path -Parent $OutputPath
if ($directory -and -not (Test-Path -LiteralPath $directory)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

$response = Invoke-WebRequest -Uri $traceUri -TimeoutSec 30 -UseBasicParsing
if ($response.StatusCode -ne 200) {
    throw "Device Portal trace download returned HTTP $($response.StatusCode)."
}
[IO.File]::WriteAllText($OutputPath, $response.Content, [Text.Encoding]::UTF8)
Write-Output $OutputPath
