[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageFullName,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$Portal = 'http://127.0.0.1:10080'
)
$ErrorActionPreference = 'Stop'
if ($PackageFullName -notmatch '^SwellLobster338\.Amugram_[A-Za-z0-9._]+$') {
    throw 'Expected an Amugram package full name.'
}
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
foreach ($name in @('MiniAppTrace.txt', 'MiniAppBridgeTrace.txt', 'MiniAppCycles.txt', 'MiniAppMemory.txt', 'MiniAppLifecycle.txt', 'MiniAppUnhandled.txt', 'MiniAppAppLifecycle.txt', 'MiniAppFatal.txt', 'MiniAppNativeException.txt', 'MiniAppFirstChance.txt', 'MiniAppProcessExit.txt', 'MiniAppPresentation.txt')) {
    $query = @{
        knownfolderid = 'LocalAppData'
        filename = $name
        packagefullname = $PackageFullName
        path = '\LocalState'
    }.GetEnumerator() | ForEach-Object {
        '{0}={1}' -f [Uri]::EscapeDataString($_.Key), [Uri]::EscapeDataString([string]$_.Value)
    }
    try {
        $response = Invoke-WebRequest -Uri ($Portal.TrimEnd('/') + '/api/filesystem/apps/file?' + ($query -join '&')) -UseBasicParsing -TimeoutSec 30
        $destination = Join-Path $OutputDirectory $name
        [IO.File]::WriteAllText($destination, $response.Content, [Text.Encoding]::UTF8)
        Write-Output $destination
    } catch {
        if ($_.Exception.Response -and [int]$_.Exception.Response.StatusCode -eq 404) {
            Write-Warning "$name is not present on the device."
        } else { throw }
    }
}
