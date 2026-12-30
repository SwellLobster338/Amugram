$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/AttachPickerFlyout.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/AttachPickerFlyout.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))

if ($xaml.Contains('MenuFlyoutMaxWidth')) {
    throw 'The attachment picker still has a fixed maximum-width cap.'
}
foreach ($required in @('Width = availableWidth;', 'ContentPanel.Width = availableWidth;', 'Library.Width = availableWidth;', 'Library.MinWidth = availableWidth;')) {
    if (-not $code.Contains($required)) {
        throw "The picker does not expand all layout layers to the viewport: $required"
    }
}

Write-Output 'Attachment picker viewport-width source contract passed.'
