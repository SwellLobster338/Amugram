[CmdletBinding()]
param (
    [Parameter(Mandatory = $true)]
    [string]$path,

    [ValidateSet('DEBUG', 'RELEASE')]
    [string]$config = 'DEBUG'
)

$ErrorActionPreference = 'Stop'

$resolvedPath = (Resolve-Path -LiteralPath $path -ErrorAction Stop).Path
if (-not (Test-Path -LiteralPath $resolvedPath -PathType Container)) {
    throw "Amugram project path is not a directory: $resolvedPath"
}

$manifestPath = Join-Path $resolvedPath 'Package.appxmanifest'
if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
    throw "Package.appxmanifest was not found in the Amugram project path: $manifestPath"
}

# Resolve the Git worktree root from the project directory so safe.directory is
# scoped to this exact repository and passed only to this one Git process.
$repoRoot = $resolvedPath
while (-not [string]::IsNullOrWhiteSpace($repoRoot)) {
    $gitMarker = Join-Path $repoRoot '.git'
    if (Test-Path -LiteralPath $gitMarker) { break }

    $parent = Split-Path -Parent $repoRoot
    if ([string]::IsNullOrWhiteSpace($parent) -or
        [string]::Equals($parent, $repoRoot, [StringComparison]::OrdinalIgnoreCase)) {
        $repoRoot = $null
        break
    }
    $repoRoot = $parent
}
if ([string]::IsNullOrWhiteSpace($repoRoot)) {
    throw "No Git repository was found above the Amugram project path: $resolvedPath"
}
$repoRoot = (Resolve-Path -LiteralPath $repoRoot -ErrorAction Stop).Path

$git = Get-Command git -ErrorAction Stop
$gitArguments = @('-c', "safe.directory=$repoRoot", '-C', $repoRoot, 'rev-list', '--count', 'HEAD')
$gitOutput = & $git.Source @gitArguments 2>&1
$gitExitCode = $LASTEXITCODE
$revisionCountText = (@($gitOutput) -join [Environment]::NewLine).Trim()
if ($gitExitCode -ne 0) {
    throw "git rev-list failed for '$repoRoot' (exit $gitExitCode): $revisionCountText"
}

$revisionCount = 0
if (-not [int]::TryParse($revisionCountText, [Globalization.NumberStyles]::None, [Globalization.CultureInfo]::InvariantCulture, [ref]$revisionCount) -or $revisionCount -lt 1) {
    throw "git rev-list returned an invalid commit count for '$repoRoot': '$revisionCountText'"
}

[xml]$document = Get-Content -LiteralPath $manifestPath -Raw
$identity = $document.GetElementsByTagName('Identity')[0]
if ($null -eq $identity -or $null -eq $identity.Attributes['Name'] -or $null -eq $identity.Attributes['Version']) {
    throw "Package.appxmanifest has no complete Identity element: $manifestPath"
}

$originalVersion = $identity.Attributes['Version'].Value
if ($originalVersion -notmatch '^\d+\.\d+\.\d+\.\d+$') {
    throw "Package version must use four numeric components; got '$originalVersion'."
}

# Preserve the established Debug and Release package identity and display names.
$identity.Attributes['Name'].Value = 'SwellLobster338.Amugram'
$identity.Attributes['Publisher'].Value = 'CN=4F72C39A-75BB-430D-AFB6-5D3D3BCA4C02'
$date = Get-Date -Format 'yy.M'
$versionBuild = $revisionCount
if ($config -eq 'RELEASE') {
    $previousVersion = [version]$originalVersion
    $dateParts = $date.Split('.')
    if ($previousVersion.Major -eq [int]$dateParts[0] -and
        $previousVersion.Minor -eq [int]$dateParts[1] -and
        $previousVersion.Build -gt 0) {
        # Release package revisions are handled by AutoVersion.ps1. Keep the
        # established third component stable within the current yy.M series.
        $versionBuild = $previousVersion.Build
    }
}
$identity.Attributes['Version'].Value = '{0}.{1}.0' -f $date, $versionBuild

$properties = $document.GetElementsByTagName('Properties')[0]
$displayName = if ($properties) { $properties.GetElementsByTagName('DisplayName')[0] } else { $null }
if ($null -eq $displayName) { throw "Package.appxmanifest has no Properties/DisplayName element: $manifestPath" }
$displayName.InnerText = 'Amugram'

$visualElements = $document.GetElementsByTagName('uap:VisualElements')[0]
if ($null -eq $visualElements -or $null -eq $visualElements.Attributes['DisplayName']) {
    throw "Package.appxmanifest has no uap:VisualElements DisplayName attribute: $manifestPath"
}
$visualElements.Attributes['DisplayName'].Value = 'Amugram'

$document.Save($manifestPath)
Write-Output "Package.appxmanifest updated for $($config.ToUpperInvariant()): $($identity.Attributes['Name'].Value) $($identity.Attributes['Version'].Value) (git commits $revisionCount, version base $versionBuild)."
