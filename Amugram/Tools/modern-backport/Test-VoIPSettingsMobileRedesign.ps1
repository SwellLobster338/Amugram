$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsVoIPPage.xaml'
$codeBehindPath = Join-Path $appRoot 'Views/Settings/SettingsVoIPPage.xaml.cs'
$advancedXamlPath = Join-Path $appRoot 'Views/Settings/SettingsAdvancedPage.xaml'
$advancedCodePath = Join-Path $appRoot 'Views/Settings/SettingsAdvancedPage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

function Assert-True([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Assert-Equal([string]$actual, [string]$expected, [string]$message) {
    if ($actual -cne $expected) { throw "$message Expected '$expected'; got '$actual'." }
}

function Get-ReswValue([string]$path, [string]$key) {
    [xml]$resources = Get-Content -Raw -LiteralPath $path
    $nodes = @($resources.root.data | Where-Object { $_.name -ceq $key })
    Assert-True ($nodes.Count -eq 1) "Expected one localized resource '$key' in $path."
    $value = [string]$nodes[0].value
    Assert-True (-not [string]::IsNullOrWhiteSpace($value)) "Localized resource '$key' is empty in $path."
    return $value
}

$xaml = [IO.File]::ReadAllText($pagePath)
$codeBehind = [IO.File]::ReadAllText($codeBehindPath)
$advancedXaml = [IO.File]::ReadAllText($advancedXamlPath)
$advancedCode = [IO.File]::ReadAllText($advancedCodePath)
$project = [IO.File]::ReadAllText($projectPath)
$tokens = [IO.File]::ReadAllText($tokensPath)

# Parse the XAML as XML first; this catches malformed resource/template edits.
$document = [System.Xml.XmlDocument]::new()
$document.Load($pagePath)
$namespaces = [System.Xml.XmlNamespaceManager]::new($document.NameTable)
$namespaces.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$namespaces.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')

Assert-True ($xaml.Contains('x:Class="Amugram.Views.Settings.SettingsVoIPPage"')) 'VoIP page class identity changed.'
Assert-True ($project.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'Minimum supported Windows version is no longer 15063.'
Assert-True ([regex]::Matches($project, '<Page Include="Views\\Settings\\SettingsVoIPPage\.xaml"').Count -eq 1) 'VoIP page is not registered exactly once in the application project.'

# Verify the page is reachable from Advanced settings through the current route.
Assert-True ([regex]::IsMatch($advancedXaml, '<controls:DesktopSettingsButton(?:(?!</controls:DesktopSettingsButton>).)*Click="VoIP_Click"', [Text.RegularExpressions.RegexOptions]::Singleline)) 'Advanced settings no longer exposes the VoIP settings action.'
Assert-True ($advancedCode.Contains('private void VoIP_Click(') -and $advancedCode.Contains('Frame.Navigate(typeof(SettingsVoIPPage));')) 'Advanced settings VoIP route changed.'
Assert-True ($xaml.Contains('Text="{CustomResource Additional.CallSettingsTitle}"')) 'VoIP page title is not localized.'

$resourceKeys = @(
    'CallSettingsTitle',
    'CallSettingOutputTitle',
    'CallSettingOutput',
    'CallSettingInputTitle',
    'CallSettingInput',
    'OutputVolume',
    'InputVolume'
)
foreach ($language in @('ru', 'en')) {
    $resourcePath = Join-Path $appRoot "Strings/$language/Additional.resw"
    foreach ($key in $resourceKeys) {
        [void](Get-ReswValue $resourcePath $key)
    }
}

$comboBoxes = @($document.SelectNodes("//*[local-name()='ComboBox']"))
Assert-True ($comboBoxes.Count -eq 2) 'Expected exactly two audio device selectors.'
$expectedCombos = @(
    @{ Items = '{x:Bind ViewModel.Output}'; Selected = '{x:Bind ViewModel.SelectedOutput, Mode=TwoWay}'; Header = '{CustomResource Additional.CallSettingOutput}' },
    @{ Items = '{x:Bind ViewModel.Input}'; Selected = '{x:Bind ViewModel.SelectedInput, Mode=TwoWay}'; Header = '{CustomResource Additional.CallSettingInput}' }
)
for ($index = 0; $index -lt $comboBoxes.Count; $index++) {
    $combo = $comboBoxes[$index]
    Assert-Equal $combo.GetAttribute('ItemsSource') $expectedCombos[$index].Items "Audio selector $index ItemsSource binding changed."
    Assert-Equal $combo.GetAttribute('SelectedItem') $expectedCombos[$index].Selected "Audio selector $index selection binding changed."
    Assert-Equal $combo.GetAttribute('Header') $expectedCombos[$index].Header "Audio selector $index localized header changed."
    Assert-Equal $combo.GetAttribute('HeaderTemplate') '{StaticResource MobileVoIPTextHeaderTemplate}' "Audio selector $index wrapping header template changed."
    Assert-Equal $combo.GetAttribute('ItemTemplate') '{StaticResource MobileVoIPDeviceNameTemplate}' "Audio selector $index device-name template changed."
    Assert-Equal $combo.GetAttribute('MinHeight') '{StaticResource AmugramMobileRowMinimum}' "Audio selector $index touch target changed."
    Assert-Equal $combo.GetAttribute('AutomationProperties.Name') $expectedCombos[$index].Header "Audio selector $index accessible name changed."
    Assert-True ($combo.GetAttribute('HorizontalAlignment') -eq 'Stretch') "Audio selector $index no longer fills the narrow phone width."
    Assert-True ([string]::IsNullOrEmpty($combo.GetAttribute('DisplayMemberPath'))) "Audio selector $index sets both DisplayMemberPath and ItemTemplate, which conflict in UWP."
}

$sliders = @($document.SelectNodes("//*[local-name()='Slider']"))
Assert-True ($sliders.Count -eq 2) 'Expected exactly two audio volume sliders.'
$expectedSliders = @(
    @{ Header = '{x:Bind ConvertVolumeLabel(ViewModel.OutputVolume, x:True), Mode=OneWay}'; Value = '{x:Bind ConvertVolume(ViewModel.OutputVolume), BindBack=ConvertVolumeOutput, Mode=TwoWay}'; Name = '{x:Bind ConvertVolumeLabel(ViewModel.OutputVolume, x:True), Mode=OneWay}' },
    @{ Header = '{x:Bind ConvertVolumeLabel(ViewModel.InputVolume, x:False), Mode=OneWay}'; Value = '{x:Bind ConvertVolume(ViewModel.InputVolume), BindBack=ConvertVolumeInput, Mode=TwoWay}'; Name = '{x:Bind ConvertVolumeLabel(ViewModel.InputVolume, x:False), Mode=OneWay}' }
)
for ($index = 0; $index -lt $sliders.Count; $index++) {
    $slider = $sliders[$index]
    Assert-Equal $slider.GetAttribute('Header') $expectedSliders[$index].Header "Volume slider $index localized live header binding changed."
    Assert-Equal $slider.GetAttribute('Value') $expectedSliders[$index].Value "Volume slider $index value/back binding changed."
    Assert-Equal $slider.GetAttribute('AutomationProperties.Name') $expectedSliders[$index].Name "Volume slider $index accessible name no longer includes its value."
    Assert-Equal $slider.GetAttribute('Minimum') '0' "Volume slider $index lower range changed."
    Assert-Equal $slider.GetAttribute('Maximum') '100' "Volume slider $index percentage range changed."
    Assert-Equal $slider.GetAttribute('MinHeight') '{StaticResource AmugramMobileRowMinimum}' "Volume slider $index touch target changed."
    Assert-Equal $slider.GetAttribute('Style') '{StaticResource AmugramMobileSliderStyle}' "Volume slider $index shared style changed."
}

# Ensure long localized labels and hardware device names remain readable on a 360px viewport.
$templates = @($document.SelectNodes("//*[local-name()='DataTemplate']"))
$textTemplate = @($templates | Where-Object { $_.GetAttribute('x:Key') -eq 'MobileVoIPTextHeaderTemplate' })
$volumeTemplate = @($templates | Where-Object { $_.GetAttribute('x:Key') -eq 'MobileVoIPVolumeHeaderTemplate' })
$deviceTemplate = @($templates | Where-Object { $_.GetAttribute('x:Key') -eq 'MobileVoIPDeviceNameTemplate' })
Assert-True ($textTemplate.Count -eq 1 -and $textTemplate[0].InnerXml.Contains('TextWrapping="Wrap"') -and $textTemplate[0].InnerXml.Contains('TextTrimming="None"')) 'Audio selector labels must wrap without truncation.'
Assert-True ($volumeTemplate.Count -eq 1 -and $volumeTemplate[0].InnerXml.Contains('TextWrapping="Wrap"') -and $volumeTemplate[0].InnerXml.Contains('TextTrimming="None"') -and $volumeTemplate[0].InnerXml.Contains('FontWeight="SemiBold"')) 'Live volume labels must wrap, remain legible and avoid truncation.'
Assert-True ($deviceTemplate.Count -eq 1 -and $deviceTemplate[0].InnerXml.Contains('Text="{Binding Name}"') -and $deviceTemplate[0].InnerXml.Contains('MaxWidth="360"') -and $deviceTemplate[0].InnerXml.Contains('TextWrapping="Wrap"') -and $deviceTemplate[0].InnerXml.Contains('TextTrimming="None"')) 'Long hardware device names must wrap within the Lumia viewport without truncation.'
$cardHeading = @($document.SelectNodes("//*[local-name()='TextBlock']") | Where-Object { $_.GetAttribute('x:Name') -eq 'HeaderLabel' })
Assert-True ($cardHeading.Count -eq 1 -and $cardHeading[0].GetAttribute('TextWrapping') -eq 'Wrap' -and $cardHeading[0].GetAttribute('TextTrimming') -eq 'None') 'Card section headings must wrap without truncation.'
Assert-True ($xaml.Contains('MaxWidth="640"')) 'Settings cards no longer have a readable tablet-width cap.'

# Confirm the mobile layout remains scrollable and accessible with comfortable touch rows.
Assert-True ($xaml.Contains('VerticalScrollMode="Auto"') -and $xaml.Contains('IsVerticalRailEnabled="True"')) 'Vertical touch scrolling/rail support is missing.'
Assert-True ($xaml.Contains('HorizontalScrollMode="Disabled"') -and $xaml.Contains('HorizontalScrollBarVisibility="Disabled"')) 'Narrow-screen horizontal overflow is not constrained.'
Assert-True ($xaml.Contains('AutomationProperties.LandmarkType="Main"') -and $xaml.Contains('AutomationProperties.Name="{CustomResource Additional.CallSettingsTitle}"')) 'Settings page main landmark is missing its localized name.'
Assert-True ($xaml.Contains('TabIndex="0"') -and $xaml.Contains('TabIndex="1"') -and $xaml.Contains('TabIndex="2"') -and $xaml.Contains('TabIndex="3"')) 'Audio controls no longer have a predictable keyboard/focus order.'
Assert-True ($tokens.Contains('<x:Double x:Key="AmugramMobileRowMinimum">56</x:Double>')) 'Shared mobile row minimum is no longer 56 effective pixels.'
Assert-True ($tokens.Contains('<x:Double x:Key="AmugramMobileTouchPreferred">44</x:Double>')) 'Shared preferred touch target is no longer 44 effective pixels.'
Assert-True ($tokens.Contains('<x:Double x:Key="AmugramMobileTypeBody">16</x:Double>')) 'Shared body text size is no longer 16 effective pixels.'

# Keep page callbacks and percent conversion in lockstep with the live labels.
foreach ($method in @('ConvertVolumeLabel(float value, bool output)', 'ConvertVolume(float value)', 'ConvertVolumeOutput(double value)', 'ConvertVolumeInput(double value)')) {
    Assert-True ($codeBehind.Contains($method)) "VoIP page callback/conversion method missing: $method."
}
Assert-True ($codeBehind.Contains('(int)(value * 100)')) 'Accessible volume percentage no longer reflects the service fraction.'
Assert-True ($codeBehind.Contains('(float)value / 100f')) 'Slider BindBack no longer converts percent to the service float range.'
Assert-True ($codeBehind.Contains('Strings.Additional.OutputVolume') -and $codeBehind.Contains('Strings.Additional.InputVolume')) 'Volume labels are not localized in the live value callback.'

# Retain existing mock-only checks of device-id selection, volume conversion, and lifecycle guards.
& (Join-Path $PSScriptRoot 'Test-VoIPSettingsLifecycle.ps1')

'PASS: VoIP settings mobile XAML, audio bindings, 0-100 accessible volume controls, RU/EN resources, Advanced-settings route, 15063 target, wrapped content and touch sizing verified; existing mock-only VoIP lifecycle checks passed. No call, device enumeration, account access, application build or install was performed.'
