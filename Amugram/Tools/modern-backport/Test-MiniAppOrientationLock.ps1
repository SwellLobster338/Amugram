$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$helperPath = Join-Path $root 'Amugram\Amugram\Common\MiniAppOrientationLock.cs'
$projectPath = Join-Path $root 'Amugram\Amugram\Amugram.csproj'
$helper = Get-Content -LiteralPath $helperPath -Raw
$project = Get-Content -LiteralPath $projectPath -Raw

$checks = @(
    @{ Name = 'uses current display orientation'; Pattern = 'display\.CurrentOrientation' },
    @{ Name = 'accepts only a single supported orientation'; Pattern = 'current != DisplayOrientations\.PortraitFlipped' },
    @{ Name = 'saves previous app preference'; Pattern = '_previousPreference = DisplayInformation\.AutoRotationPreferences' },
    @{ Name = 'locks to current orientation'; Pattern = 'AutoRotationPreferences = current' },
    @{ Name = 'restores preference when unlocked'; Pattern = 'AutoRotationPreferences = _previousPreference' },
    @{ Name = 'restores preference when disposed'; Pattern = 'public void Dispose\(\)[\s\S]*?RestorePreference\(\)' },
    @{ Name = 'project includes helper'; Pattern = '<Compile Include="Common\\MiniAppOrientationLock\.cs" />' }
)

foreach ($check in $checks) {
    $value = if ($check.Name -eq 'project includes helper') { $project } else { $helper }
    if ($value -notmatch $check.Pattern) {
        throw "FAIL: $($check.Name)"
    }
    Write-Output "PASS: $($check.Name)"
}
