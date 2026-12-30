$ErrorActionPreference = 'Stop'

$pagePath = Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsStoragePage.xaml.cs'
$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsStoragePage.xaml'
$englishPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Additional.resw'
$russianPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Additional.resw'
$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$english = [IO.File]::ReadAllText((Resolve-Path $englishPath))
$russian = [IO.File]::ReadAllText((Resolve-Path $russianPath))
try { [xml]$xaml = $xamlText } catch { throw "Storage page XAML is invalid: $_" }

if ($page -notmatch 'ApplicationData\.Current\.LocalFolder\.Properties\.RetrievePropertiesAsync' -or
    $page -notmatch 'System\.FreeSpace' -or $page -notmatch 'System\.Capacity') {
    throw 'Device capacity must use the UWP folder property API already verified on Lumia 640.'
}
if ($page -notmatch 'TryGetUInt64\(properties, "System\.FreeSpace"' -or
    $page -notmatch 'TryGetUInt64\(properties, "System\.Capacity"' -or
    $page -notmatch 'free = Math\.Min\(free, capacity\)' -or
    $page -notmatch 'DeviceStorageUsage\.Value = .*used.*capacity') {
    throw 'Capacity values must be validated and bounded before display.'
}
if ($page -notmatch 'capacity == 0' -or
    $page -notmatch 'ShowDeviceStorageUnavailable\(\);' -or
    $page -notmatch 'catch\s*\{\s*ShowDeviceStorageUnavailable\(\);' -or
    $page -notmatch 'DeviceStorageDetails\.Visibility = Visibility\.Collapsed' -or
    $page -notmatch 'DeviceStorageUnavailable\.Visibility = Visibility\.Visible') {
    throw 'Missing or unavailable system properties must show the localized fallback safely.'
}
if ($page -notmatch 'FormatDeviceStorageSize\(free\)' -or
    $page -notmatch 'FormatDeviceStorageSize\(capacity\)' -or
    $page -notmatch 'DeviceStorageDetails\.Visibility = Visibility\.Visible' -or
    $page -notmatch 'DeviceStorageUnavailable\.Visibility = Visibility\.Collapsed') {
    throw 'Successful properties must show localized free/total values and the used-space bar.'
}

$unavailable = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml'] = 'DeviceStorageUnavailable']")
$details = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml'] = 'DeviceStorageDetails']")
if ($null -eq $unavailable -or $unavailable.GetAttribute('Visibility') -ne 'Visible' -or
    $unavailable.GetAttribute('Text') -ne '{CustomResource Unavailable}') {
    throw 'The initial fallback must be localized and visible while capacity is being read.'
}
if ($null -eq $details -or $details.GetAttribute('Visibility') -ne 'Collapsed' -or
    $null -eq $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml'] = 'DeviceStorageSummary']") -or
    $null -eq $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml'] = 'DeviceStorageUsage']")) {
    throw 'Successful system capacity requires the free/total summary and progress bar controls.'
}
if ($english -notmatch 'name="DeviceStorageFreeOfTotal"[^>]*>\s*<value>\{0\} free of \{1\}</value>' -or
    $russian -notmatch 'name="DeviceStorageFreeOfTotal"[^>]*>\s*<value>Свободно \{0\} из \{1\}</value>') {
    throw 'The free/total system summary must remain localized in English and Russian.'
}

[xml]$null = Get-Content -LiteralPath (Resolve-Path $englishPath)
[xml]$null = Get-Content -LiteralPath (Resolve-Path $russianPath)
Write-Output 'PASS: device capacity is shown when the system API succeeds; unavailable is only a guarded fallback.'
