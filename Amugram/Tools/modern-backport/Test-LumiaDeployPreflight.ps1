#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$dir = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
New-Item -ItemType Directory -Path $dir | Out-Null
try {
    $bundle = Join-Path $dir 'Amugram_26.12.6229.74_arm.appxbundle'
    $zip = [IO.Compression.ZipFile]::Open($bundle, [IO.Compression.ZipArchiveMode]::Create)
    try {
        $entry = $zip.CreateEntry('AppxMetadata/AppxBundleManifest.xml')
        $writer = [IO.StreamWriter]::new($entry.Open())
        try {
            $writer.Write('<Bundle><Identity Name="SwellLobster338.Amugram" Publisher="CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02" Version="26.12.6229.74"/><Packages><Package Type="application" Architecture="arm"/></Packages></Bundle>')
        } finally { $writer.Dispose() }
    } finally { $zip.Dispose() }
    $script = Join-Path $PSScriptRoot 'Get-LumiaDeployPreflight.ps1'
    $old = [pscustomobject]@{Name='SwellLobster338.Amugram'; PackageFullName='SwellLobster338.Amugram_26.12.6229.71_arm__5y8gw2zkhyjkg'}
    $new = [pscustomobject]@{Name='SwellLobster338.Amugram'; PackageFullName='SwellLobster338.Amugram_26.12.6229.74_arm__j88w4c9sded1j'}
    $reportPath = Join-Path $dir 'report.json'
    $result = & $script -BundlePath $bundle -InstalledPackages @($old) -ReportPath $reportPath
    if ($result.Action -ne 'install' -or $result.TargetPFN -ne 'SwellLobster338.Amugram_j88w4c9sded1j' -or $result.Difference.Count -ne 1) { throw 'Different PFN must select install.' }
    if ((Get-Content $reportPath -Raw | ConvertFrom-Json).Difference.Count -ne 1) { throw 'Difference was not saved.' }
    $result = & $script -BundlePath $bundle -InstalledPackages @($new)
    if ($result.Action -ne 'update') { throw 'Matching PFN must select update.' }
    'PASS: different PFN install; matching PFN update; difference recorded.'
} finally { Remove-Item -LiteralPath $dir -Recurse -Force }
