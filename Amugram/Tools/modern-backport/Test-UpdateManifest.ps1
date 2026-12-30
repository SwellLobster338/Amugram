[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$updateManifest = Join-Path (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)) 'UpdateManifest.ps1'
if (-not (Test-Path -LiteralPath $updateManifest -PathType Leaf)) {
    throw "UpdateManifest.ps1 not found: $updateManifest"
}

$tempRoot = [IO.Path]::GetFullPath((Join-Path ([IO.Path]::GetTempPath()) ('AmugramUpdateManifestTest-' + [guid]::NewGuid().ToString('N'))))
$gitRoot = Join-Path $tempRoot 'repository'
$nonGitRoot = Join-Path $tempRoot 'outside-git'
$manifestXml = @'
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:mp="http://schemas.microsoft.com/appx/2014/phone/manifest" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10">
  <Identity Name="SwellLobster338.Amugram" Publisher="CN=SwellLobster338" Version="99.1.2.3" />
  <mp:PhoneIdentity PhoneProductId="3285f344-8f33-43fa-bd20-3a093548f6d0" PhonePublisherId="00000000-0000-0000-0000-000000000000" />
  <Properties><DisplayName>Old name</DisplayName><PublisherDisplayName>SwellLobster338</PublisherDisplayName></Properties>
  <Applications><Application><uap:VisualElements DisplayName="Old name" /></Application></Applications>
</Package>
'@

New-Item -ItemType Directory -Path $gitRoot, $nonGitRoot -Force | Out-Null
try {
    $gitOutput = & git -C $gitRoot init 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git init failed: $($gitOutput -join ' ')" }
    $gitOutput = & git -C $gitRoot config user.name 'Amugram Test'
    if ($LASTEXITCODE -ne 0) { throw "git user.name setup failed: $($gitOutput -join ' ')" }
    $gitOutput = & git -C $gitRoot config user.email 'amugram-test@example.invalid'
    if ($LASTEXITCODE -ne 0) { throw "git user.email setup failed: $($gitOutput -join ' ')" }

    [IO.File]::WriteAllText((Join-Path $gitRoot 'first.txt'), 'first', [Text.UTF8Encoding]::new($false))
    & git -C $gitRoot add first.txt
    if ($LASTEXITCODE -ne 0) { throw 'git add first commit failed.' }
    & git -C $gitRoot commit -m 'first test commit' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'first test commit failed.' }

    [IO.File]::WriteAllText((Join-Path $gitRoot 'second.txt'), 'second', [Text.UTF8Encoding]::new($false))
    & git -C $gitRoot add second.txt
    if ($LASTEXITCODE -ne 0) { throw 'git add second commit failed.' }
    & git -C $gitRoot commit -m 'second test commit' | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'second test commit failed.' }

    $globalBefore = @(& git config --global --get-all safe.directory 2>$null)
    if ($LASTEXITCODE -ne 0) { $globalBefore = @() }

    foreach ($configuration in @('Debug', 'Release')) {
        $fixture = Join-Path $gitRoot $configuration.ToLowerInvariant()
        New-Item -ItemType Directory -Path $fixture -Force | Out-Null
        $fixtureManifest = Join-Path $fixture 'Package.appxmanifest'
        [IO.File]::WriteAllText($fixtureManifest, $manifestXml, [Text.UTF8Encoding]::new($false))

        & $updateManifest -path $fixture -config $configuration | Out-Null

        [xml]$manifest = Get-Content -LiteralPath $fixtureManifest -Raw
        $identity = $manifest.GetElementsByTagName('Identity')[0]
        $phoneIdentity = $manifest.GetElementsByTagName('mp:PhoneIdentity')[0]
        $properties = $manifest.GetElementsByTagName('Properties')[0]
        $visualElements = $manifest.GetElementsByTagName('uap:VisualElements')[0]
        $expectedVersion = '{0}.2.0' -f (Get-Date -Format 'yy.M')

        if ($identity.Name -ne 'SwellLobster338.Amugram') { throw "$configuration changed the Amugram main package identity." }
        if ($identity.Publisher -ne 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02') { throw "$configuration produced the wrong Store package publisher." }
        if ($identity.Version -ne $expectedVersion) { throw "$configuration produced version '$($identity.Version)'; expected '$expectedVersion'." }
        if ($phoneIdentity.PhoneProductId -ne '3285f344-8f33-43fa-bd20-3a093548f6d0') { throw "$configuration changed PhoneProductId." }
        if ($properties.GetElementsByTagName('DisplayName')[0].InnerText -ne 'Amugram') { throw "$configuration changed Properties/DisplayName behavior." }
        if ($visualElements.DisplayName -ne 'Amugram') { throw "$configuration changed VisualElements/DisplayName behavior." }
    }

    $defaultFixture = Join-Path $gitRoot 'default-config'
    New-Item -ItemType Directory -Path $defaultFixture -Force | Out-Null
    $defaultManifestPath = Join-Path $defaultFixture 'Package.appxmanifest'
    [IO.File]::WriteAllText($defaultManifestPath, $manifestXml, [Text.UTF8Encoding]::new($false))
    & $updateManifest -path $defaultFixture | Out-Null
    [xml]$defaultManifest = Get-Content -LiteralPath $defaultManifestPath -Raw
    if ($defaultManifest.GetElementsByTagName('Identity')[0].Version -ne ('{0}.2.0' -f (Get-Date -Format 'yy.M'))) {
        throw 'Omitting -config no longer preserves the default Debug version behavior.'
    }

    [IO.File]::WriteAllText((Join-Path $nonGitRoot 'Package.appxmanifest'), $manifestXml, [Text.UTF8Encoding]::new($false))
    $beforeFailure = [IO.File]::ReadAllText((Join-Path $nonGitRoot 'Package.appxmanifest'))
    $failedLoudly = $false
    try { & $updateManifest -path $nonGitRoot -config Debug | Out-Null }
    catch { $failedLoudly = $true }
    if (-not $failedLoudly) { throw 'UpdateManifest unexpectedly succeeded outside a Git repository.' }
    if ([IO.File]::ReadAllText((Join-Path $nonGitRoot 'Package.appxmanifest')) -cne $beforeFailure) {
        throw 'UpdateManifest modified a manifest after failing to find a Git repository.'
    }

    $globalAfter = @(& git config --global --get-all safe.directory 2>$null)
    if ($LASTEXITCODE -ne 0) { $globalAfter = @() }
    if (($globalBefore -join "`n") -cne ($globalAfter -join "`n")) {
        throw 'UpdateManifest changed global Git safe.directory configuration.'
    }

    Write-Output 'PASS: Debug/Release generate the expected commit-count version and preserve Amugram identity, display names and PhoneProductId; non-Git paths fail without editing the manifest; global Git config remains untouched.'
}
finally {
    $tempPrefix = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
    if ($tempRoot.StartsWith($tempPrefix, [StringComparison]::OrdinalIgnoreCase) -and
        (Test-Path -LiteralPath $tempRoot -PathType Container)) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force
    }
}
