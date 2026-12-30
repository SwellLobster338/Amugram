$ErrorActionPreference = 'Stop'
$repo = Join-Path $env:TEMP ('amugram-version-policy-' + [Guid]::NewGuid().ToString('N'))
$project = Join-Path $repo 'Amugram'
$manifest = Join-Path $project 'Package.appxmanifest'
$updateManifest = Join-Path $PSScriptRoot '../../UpdateManifest.ps1'
try {
    New-Item -ItemType Directory -Path $project -Force | Out-Null
    $currentDate = Get-Date -Format 'yy.M'
    $expectedBase = 6229
    @"
<Package xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10">
  <Identity Name="SwellLobster338.Amugram" Publisher="CN=SwellLobster338" Version="$currentDate.$expectedBase.21" />
  <Properties><DisplayName>Old</DisplayName></Properties>
  <Applications><Application><uap:VisualElements DisplayName="Old" /></Application></Applications>
</Package>
"@ | Set-Content -LiteralPath $manifest -Encoding UTF8

    $git = Get-Command git -ErrorAction Stop
    & $git.Source -C $repo init --quiet
    if ($LASTEXITCODE -ne 0) { throw 'git init failed in the isolated test repository.' }
    & $git.Source -c "safe.directory=$repo" -c 'user.name=Amugram Version Test' -c 'user.email=version-test@example.invalid' -C $repo add -- Amugram/Package.appxmanifest
    if ($LASTEXITCODE -ne 0) { throw 'git add failed in the isolated test repository.' }
    & $git.Source -c "safe.directory=$repo" -c 'user.name=Amugram Version Test' -c 'user.email=version-test@example.invalid' -C $repo commit --quiet -m initial
    if ($LASTEXITCODE -ne 0) { throw 'git commit failed in the isolated test repository.' }

    & $updateManifest -path $project -config RELEASE | Out-Null
    [xml]$release = Get-Content -LiteralPath $manifest -Raw
    $releaseVersion = [version]$release.GetElementsByTagName('Identity')[0].Attributes['Version'].Value
    $dateParts = $currentDate.Split('.')
    if ($releaseVersion.Major -ne [int]$dateParts[0] -or $releaseVersion.Minor -ne [int]$dateParts[1] -or
        $releaseVersion.Build -ne $expectedBase -or $releaseVersion.Revision -ne 0) {
        throw "Release manifest did not preserve the current version base: $releaseVersion"
    }

    & $updateManifest -path $project -config DEBUG | Out-Null
    [xml]$debug = Get-Content -LiteralPath $manifest -Raw
    $debugVersion = [version]$debug.GetElementsByTagName('Identity')[0].Attributes['Version'].Value
    if ($debugVersion.Build -ne 1) { throw "Debug manifest no longer follows the repository commit count: $debugVersion" }
    Write-Output 'PASS: Release preserves its current yy.M build base; Debug still follows the Git commit count.'
}
finally {
    if (Test-Path -LiteralPath $repo) {
        $resolvedRepo = (Resolve-Path -LiteralPath $repo).Path
        $resolvedTemp = (Resolve-Path -LiteralPath $env:TEMP).Path.TrimEnd('\') + '\'
        if ($resolvedRepo.StartsWith($resolvedTemp, [StringComparison]::OrdinalIgnoreCase)) {
            Remove-Item -LiteralPath $resolvedRepo -Recurse -Force
        } else {
            throw "Refusing to remove test directory outside TEMP: $resolvedRepo"
        }
    }
}
