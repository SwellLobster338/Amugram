$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
[xml]$view = Get-Content -Raw (Join-Path $root 'Views/Popups/StickerSetPopup.xaml')
$button = $view.SelectSingleNode('//*[@Click="Retry_Click"]')
if (!$button -or $button.GetAttribute('Content') -ne '{CustomResource Retry}') { throw 'Missing retry action' }
$source = Get-Content -Raw (Join-Path $root 'Views/Popups/StickerSetPopup.xaml.cs')
if ([regex]::Matches($source, '_requestParameter = parameter;').Count -ne 2) { throw 'Both request overloads must retain the parameter' }
if ($source -notmatch 'OnNavigatedToAsync\(_requestParameter, NavigationMode.New, null\)') { throw 'Retry must use the original request' }
Write-Output 'Sticker set retry checks passed'
