param(
    [Parameter(Mandatory = $true)]
    [string]$path
)

$ErrorActionPreference = "Stop"

# MSBuild's $(ProjectDir) ends with a backslash. When it is passed as the last
# character inside quotes, cmd.exe can leave a literal quote in the argument
# (for example: C:\...\Amugram"). Normalize that form before Resolve-Path.
$normalizedPath = $path.Trim().Trim('"').TrimEnd('\')
if ([string]::IsNullOrWhiteSpace($normalizedPath)) {
    throw "Project path is empty"
}
$projectPath = (Resolve-Path -LiteralPath $normalizedPath).Path.TrimEnd('\')
$manifestPath = Join-Path $projectPath "Package.appxmanifest"

if (-not (Test-Path $manifestPath)) {
    throw "Package.appxmanifest not found: $manifestPath"
}

[xml]$document = Get-Content $manifestPath -Raw
$identity = $document.GetElementsByTagName("Identity")[0]

if ($null -eq $identity -or $null -eq $identity.Attributes["Version"]) {
    throw "Identity Version not found in Package.appxmanifest"
}

$currentText = $identity.Attributes["Version"].Value
$current = New-Object System.Version($currentText)
$baseVersion = "{0}.{1}.{2}" -f $current.Major, $current.Minor, $current.Build
$currentRevision = [Math]::Max(0, $current.Revision)

# UpdateManifest resets the revision before this target runs. A redirected
# LocalAppData can also give a build a new counter. Never go below a package
# already produced in this project, even when the external counter is absent.
$packageRoot = Join-Path $projectPath "AppPackages"
if (Test-Path -LiteralPath $packageRoot) {
    $packagePattern = '^Amugram_' + [regex]::Escape($baseVersion) + '\.([0-9]+)_'
    foreach ($package in Get-ChildItem -LiteralPath $packageRoot -Directory) {
        if ($package.Name -match $packagePattern) {
            $currentRevision = [Math]::Max($currentRevision, [int]$Matches[1])
        }
    }
}

# Keep the local build counter outside the repository, so git status stays clean
# and Clean/Rebuild doesn't reset the package version.
$stateDir = Join-Path $env:LOCALAPPDATA "UnigramMobileBuild"
$statePath = Join-Path $stateDir "package-version.txt"
New-Item -ItemType Directory -Path $stateDir -Force | Out-Null

$lastBase = ""
$lastRevision = -1
if (Test-Path $statePath) {
    $state = (Get-Content $statePath -Raw).Trim()
    if ($state -match '^([0-9]+\.[0-9]+\.[0-9]+)\|([0-9]+)$') {
        $lastBase = $Matches[1]
        $lastRevision = [int]$Matches[2]
    }
}

if ($lastBase -eq $baseVersion) {
    $revision = [Math]::Max($currentRevision, $lastRevision) + 1
}
else {
    $revision = $currentRevision + 1
}

if ($revision -gt 65535) {
    throw "Package revision exceeded 65535. Increase the third version component."
}

$newVersion = "{0}.{1}" -f $baseVersion, $revision
$identity.Attributes["Version"].Value = $newVersion
$document.Save($manifestPath)
Set-Content -Path $statePath -Value ("{0}|{1}" -f $baseVersion, $revision) -Encoding ASCII

Write-Host "Package version: $currentText -> $newVersion"
