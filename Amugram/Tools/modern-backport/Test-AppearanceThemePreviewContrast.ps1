$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/Settings/SettingsAppearancePage.xaml'
$servicePath = Join-Path $app 'Services/ThemeService.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$service = [IO.File]::ReadAllText((Resolve-Path $servicePath))
try { [xml]$xaml = $xamlText } catch { throw "Appearance page XAML is invalid: $_" }
$label = $xaml.SelectSingleNode("//*[local-name()='TextBlock' and @Text='{x:Bind Name}']")
if ($null -eq $label -or $label.GetAttribute('Foreground') -ne '{x:Bind PreviewForegroundBrush}') {
    throw 'Theme preview labels must choose foreground contrast from their own preview background.'
}
$colorProperty = 'public virtual Color PreviewForegroundColor'
$brushProperty = 'public virtual SolidColorBrush PreviewForegroundBrush => new SolidColorBrush(PreviewForegroundColor);'
if (-not $service.Contains($colorProperty) -or
    -not $service.Contains($brushProperty) -or
    -not $service.Contains('var background = ChatBackgroundColor;') -or
    -not $service.Contains('var luminance = (0.2126 * background.R) + (0.7152 * background.G) + (0.0722 * background.B);') -or
    -not $service.Contains('luminance >= 150')) {
    throw 'Theme preview foreground must be computed from the RGB luminance of the actual theme background.'
}
if (-not $service.Contains('Color.FromArgb(0xFF, 0x10, 0x14, 0x16)') -or
    -not $service.Contains('Color.FromArgb(0xFF, 0xFF, 0xFF, 0xFF)')) {
    throw 'Theme preview contrast outputs must be opaque near-black or white.'
}
'PASS: theme preview labels select a readable foreground from the actual light, dark, system or custom background color.'