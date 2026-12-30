$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$appRoot = Join-Path $repoRoot 'Amugram\Amugram'
$pagePath = Join-Path $appRoot 'Views\Settings\SettingsUsernamePage.xaml'
$pageCodePath = Join-Path $appRoot 'Views\Settings\SettingsUsernamePage.xaml.cs'
$settingsCodePath = Join-Path $appRoot 'Views\SettingsPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels\Settings\SettingsUsernameViewModel.cs'
$appPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes\AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

function Assert-Condition([bool]$Condition, [string]$Message) {
    if (-not $Condition) {
        throw "FAIL: $Message"
    }
    Write-Output "PASS: $Message"
}

function Read-RequiredFile([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "FAIL: Required source not found: $Path"
    }
    return [System.IO.File]::ReadAllText($Path)
}

$pageText = Read-RequiredFile $pagePath
$pageCode = Read-RequiredFile $pageCodePath
$settingsCode = Read-RequiredFile $settingsCodePath
$viewModel = Read-RequiredFile $viewModelPath
$appText = Read-RequiredFile $appPath
$tokensText = Read-RequiredFile $tokensPath

try {
    [xml]$pageXml = $pageText
} catch {
    throw "FAIL: Username settings XAML is not well-formed XML: $($_.Exception.Message)"
}

$ns = New-Object System.Xml.XmlNamespaceManager($pageXml.NameTable)
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('controls', 'using:Amugram.Controls')
$ns.AddNamespace('local', 'using:Amugram.Views')

Assert-Condition ($pageXml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsUsernamePage') 'XAML class matches the existing page'

$username = $pageXml.SelectSingleNode('//p:TextBox[@x:Name="Username"]', $ns)
Assert-Condition ($null -ne $username) 'Username input remains present'
Assert-Condition ($username.GetAttribute('Text') -match 'x:Bind ViewModel\.Username, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged') 'Username retains its immediate two-way ViewModel binding'
Assert-Condition ($username.GetAttribute('IsTextPredictionEnabled') -eq 'False') 'Mobile keyboard prediction is disabled for identifier entry'
Assert-Condition ($username.GetAttribute('IsSpellCheckEnabled') -eq 'False') 'Mobile spell checking is disabled for identifier entry'
Assert-Condition ($username.GetAttribute('AutomationProperties.Name') -match 'UsernamePlaceholder') 'Username input retains its localized accessible name'
Assert-Condition ($username.GetAttribute('PlaceholderText') -match 'UsernamePlaceholder') 'Username input retains its localized placeholder'
Assert-Condition ($username.GetAttribute('MinHeight') -match 'AmugramMobileTouchPreferred') 'Username input retains the preferred mobile touch target'

$scroll = $pageXml.SelectSingleNode('//p:ScrollViewer', $ns)
Assert-Condition ($null -ne $scroll -and $scroll.GetAttribute('VerticalScrollMode') -eq 'Auto' -and $scroll.GetAttribute('VerticalScrollBarVisibility') -eq 'Auto') 'Page content remains vertically scrollable on compact phones'
Assert-Condition ($scroll.GetAttribute('HorizontalScrollMode') -eq 'Disabled' -and $scroll.GetAttribute('HorizontalScrollBarVisibility') -eq 'Disabled') 'Page avoids horizontal scrolling on phone width'

$header = $pageXml.SelectSingleNode('//controls:ButtonPageHeader', $ns)
Assert-Condition ($null -ne $header -and $header.GetAttribute('Command') -match 'ViewModel\.SendCommand') 'Header Done action remains bound to SendCommand'
Assert-Condition ($header.GetAttribute('CommandToolTip') -match 'Done' -and $header.GetAttribute('Glyph') -eq [string][char]0xE10B) 'Header keeps the localized Done action and Back affordance'
Assert-Condition ($pageCode -match 'private void OnLoaded[\s\S]*?Username\.Focus\(FocusState\.Keyboard\)') 'Page continues to focus the username field when opened'
Assert-Condition ($settingsCode -match 'Username_Click[\s\S]*?Navigate\(typeof\(SettingsUsernamePage\)\)[\s\S]*?GoBackAt\(0, false\)') 'Settings route continues to open the username page and preserve its back stack behavior'

Assert-Condition ($pageXml.SelectSingleNode('//p:TextBlock[@Text="{CustomResource UsernameChecking}"]', $ns) -ne $null) 'Availability checking state remains localized in the view'
Assert-Condition ($pageXml.SelectSingleNode('//p:TextBlock[contains(@Visibility,"ViewModel.IsAvailable")]', $ns) -ne $null) 'Availability result remains bound to ViewModel state'
Assert-Condition ($pageXml.SelectSingleNode('//p:TextBlock[contains(@Visibility,"ViewModel.IsLoading")]', $ns) -ne $null) 'Loading state remains bound to ViewModel state'
Assert-Condition ($pageXml.SelectSingleNode('//p:TextBlock[contains(@Visibility,"ViewModel.ErrorMessage")]', $ns) -ne $null) 'Validation and server error state remains visible to the user'
Assert-Condition ($pageCode -match 'UpdateIsValid\(Username\.Text\)[\s\S]*?CheckAvailability\(Username\.Text\)') 'Debounced typing continues to validate and check availability'

$copyLink = $pageXml.SelectSingleNode('//p:HyperlinkButton', $ns)
Assert-Condition ($null -ne $copyLink -and $copyLink.GetAttribute('Command') -match 'ViewModel\.CopyCommand') 'Existing copy-link action remains command-bound'
Assert-Condition ($copyLink.GetAttribute('AutomationProperties.Name') -match 'ConvertUsername') 'Copy-link action retains an accessible localized destination name'
Assert-Condition ($copyLink.GetAttribute('MinHeight') -match 'AmugramMobileTouchPreferred') 'Copy-link action retains the preferred mobile touch target'

Assert-Condition ($viewModel -match 'public RelayCommand SendCommand') 'Save command remains exposed by the existing ViewModel'
Assert-Condition ($viewModel -match 'public RelayCommand CopyCommand') 'Copy command remains exposed by the existing ViewModel'
Assert-Condition ($viewModel -match 'new SetUsername\(username\)') 'Save continues to use the established TDLib username update path'
Assert-Condition ($viewModel -match 'NavigationService\.GoBack\(\)' -and $viewModel -match 'ErrorMessage = Strings\.Resources\.UsernameInUse' -and $viewModel -match 'ErrorMessage = Strings\.Resources\.FloodWait') 'Successful save navigation and username conflict/flood feedback remain implemented'

foreach ($key in @('AmugramMobileCanvasBrush', 'AmugramMobileRadiusCard', 'AmugramMobileRowMinimum', 'AmugramMobileTypeSection', 'AmugramMobileTouchPreferred', 'AmugramMobileTypeBody', 'AmugramMobileAccentBrush', 'AmugramMobileTextSecondaryBrush', 'AmugramMobileBodyTextStyle', 'AmugramMobileSurfaceCardStyle', 'AmugramMobileButtonPadding')) {
    Assert-Condition ($tokensText -match ('x:Key="' + [regex]::Escape($key) + '"')) "Mobile design token exists: $key"
}
Assert-Condition ($appText -match 'Themes/AmugramMobileTokens\.xaml') 'Application merges the mobile token dictionary used by this page'
Assert-Condition ($appText -match 'NullToVisibilityConverter') 'Application registers the visibility converter used for error and link states'

foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path $appRoot ("Strings\{0}\Resources.resw" -f $culture)
    $resourceText = Read-RequiredFile $resourcePath
    try {
        [xml]$resources = $resourceText
    } catch {
        throw "FAIL: $culture resource file is not well-formed XML: $($_.Exception.Message)"
    }
    foreach ($key in @('Username', 'Done', 'UsernamePlaceholder', 'UsernameChecking', 'UsernameAvailable', 'UsernameHelp', 'UsernameHelpLink', 'UsernameInUse', 'UsernameInvalid')) {
        $resource = $resources.SelectSingleNode("/root/data[@name='$key']/value")
        Assert-Condition ($null -ne $resource -and -not [string]::IsNullOrWhiteSpace($resource.InnerText)) "$culture resource exists: $key"
    }
}

try {
    [xml]$project = Read-RequiredFile $projectPath
} catch {
    throw "FAIL: Project file is not well-formed XML: $($_.Exception.Message)"
}
$projectNs = New-Object System.Xml.XmlNamespaceManager($project.NameTable)
$projectNs.AddNamespace('msb', 'http://schemas.microsoft.com/developer/msbuild/2003')
$minimumVersion = $project.SelectSingleNode('//msb:TargetPlatformMinVersion', $projectNs)
Assert-Condition ($null -ne $minimumVersion -and $minimumVersion.InnerText -eq '10.0.15063.0') 'Project minimum API remains Windows 10 version 15063 for Lumia 640'
Assert-Condition ($pageText -notmatch 'NavigationView|TabView|AppWindow|WindowChrome') 'Username page does not introduce desktop-only navigation or window APIs'

Write-Output 'PASS: Username mobile redesign source checks complete. Static only; no build, install, or account action was performed.'
