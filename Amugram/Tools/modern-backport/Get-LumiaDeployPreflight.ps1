#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$BundlePath,
    [string]$Portal = 'http://127.0.0.1:10080',
    [string]$ReportPath,
    [object[]]$InstalledPackages
)
$ErrorActionPreference = 'Stop'
function Get-PublisherId([string]$Publisher) {
    $hash = [Security.Cryptography.SHA256]::HashData([Text.Encoding]::Unicode.GetBytes($Publisher))
    $bits = (($hash[0..7] | ForEach-Object { [Convert]::ToString($_,2).PadLeft(8,'0') }) -join '') + '0'
    $alphabet = '0123456789abcdefghjkmnpqrstvwxyz'
    -join $(for ($i=0; $i -lt 65; $i+=5) { $alphabet[[Convert]::ToInt32($bits.Substring($i,5),2)] })
}
$report = [ordered]@{ Utc=[DateTime]::UtcNow.ToString('o'); Bundle=$BundlePath; TargetPFN=$null; InstalledPFNs=@(); Difference=@(); Action=$null; Error=$null }
try {
    $resolved = (Resolve-Path -LiteralPath $BundlePath).Path
    $report.Bundle = $resolved
    $zip = [IO.Compression.ZipFile]::OpenRead($resolved)
    try {
        $entry = $zip.GetEntry('AppxMetadata/AppxBundleManifest.xml')
        if (-not $entry) { throw 'Bundle manifest missing.' }
        $reader = [IO.StreamReader]::new($entry.Open())
        try { $xml = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
        $identity = $xml.SelectSingleNode('/*[local-name()="Bundle"]/*[local-name()="Identity"]')
        if (-not $identity.Name -or -not $identity.Publisher -or $identity.Name -notmatch 'Amugram') { throw 'Amugram bundle identity missing.' }
        $arm = $xml.SelectNodes('//*[local-name()="Package"]') | Where-Object { $_.Architecture -eq 'arm' -and $_.Type -eq 'application' }
        if (-not $arm) { throw 'Bundle has no ARM application package.' }
        $report.TargetPFN = "$($identity.Name)_$(Get-PublisherId $identity.Publisher)"
    } finally { $zip.Dispose() }
    if (-not $PSBoundParameters.ContainsKey('InstalledPackages')) {
        $response = Invoke-RestMethod "$Portal/api/app/packagemanager/packages" -TimeoutSec 15
        if ($null -eq $response -or $response.PSObject.Properties.Name -notcontains 'InstalledPackages') { throw 'Device package list missing.' }
        $InstalledPackages = @($response.InstalledPackages)
    }
    foreach ($app in $InstalledPackages | Where-Object { $_.Name -match 'Amugram' }) {
        $full = [string]$app.PackageFullName
        if ($full -notmatch '^([^_]+)_[^_]+_[^_]+_[^_]*_([^_]+)$') { throw "Unrecognized installed package full name: $full" }
        $report.InstalledPFNs += "$($Matches[1])_$($Matches[2])"
    }
    $report.InstalledPFNs = @($report.InstalledPFNs | Sort-Object -Unique)
    $report.Difference = @($report.InstalledPFNs | Where-Object { $_ -ne $report.TargetPFN })
    if ($report.InstalledPFNs -contains $report.TargetPFN) { $report.Action = 'update' }
    else { $report.Action = 'install' }
} catch {
    $report.Action = $null
    $report.Error = $_.Exception.Message
} finally {
    if ($ReportPath) { $report | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $ReportPath -Encoding utf8 }
}
[pscustomobject]$report
if ($report.Error) { throw $report.Error }
