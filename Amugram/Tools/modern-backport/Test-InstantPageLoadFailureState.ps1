$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/InstantPage.xaml'
$codePath = Join-Path $app 'Views/InstantPage.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
try { [xml]$xaml = $xamlText } catch { throw "InstantPage XAML is invalid: $_" }

$failurePanel = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml'] = 'InstantViewUnavailable']")
if ($null -eq $failurePanel -or $failurePanel.GetAttribute('Visibility') -ne 'Collapsed') {
    throw 'The instant-view failure state must exist and stay hidden until the request fails.'
}
if ($xamlText -notmatch 'Text="\{CustomResource InstantViewUnavailable\}"' -or
    $xamlText -notmatch 'Command="\{x:Bind ViewModel\.BrowserCommand\}"' -or
    $xamlText -notmatch 'MinHeight="48"') {
    throw 'The failure state must explain the problem and provide an accessible-sized browser fallback.'
}
if ($code -notmatch 'try\s*\{[\s\S]*?GetWebPageInstantView\(url, true\)[\s\S]*?finally\s*\{\s*ViewModel\.IsLoading = false;\s*\}') {
    throw 'The instant-view request must always release the loading indicator.'
}
if ($code -notmatch 'else\s*\{\s*ShowInstantViewUnavailable\(\);\s*\}' -or
    $code -notmatch 'catch \(Exception ex\)[\s\S]*?ShowInstantViewUnavailable\(\);') {
    throw 'TDLib error responses and thrown request failures must expose the same recovery state.'
}

foreach ($language in @('ru', 'en')) {
    $resourcesPath = Join-Path $app "Strings/$language/Resources.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcesPath))
    if ($null -eq $resources.SelectSingleNode("/root/data[@name='InstantViewUnavailable']")) {
        throw "$language instant-view fallback text is missing."
    }
}

'PASS: InstantPage clears loading after success or failure and offers a localized browser fallback when the preview cannot load.'
