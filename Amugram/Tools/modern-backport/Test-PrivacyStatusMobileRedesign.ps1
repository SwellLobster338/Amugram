$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $app 'Views/Settings/Privacy/SettingsPrivacyShowStatusPage.xaml'
$codePath = Join-Path $app 'Views/Settings/Privacy/SettingsPrivacyShowStatusPage.xaml.cs'
$hubCodePath = Join-Path $app 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/Settings/Privacy/SettingsPrivacyShowStatusViewModel.cs'
$baseViewModelPath = Join-Path $app 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'

$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$hubCode = [IO.File]::ReadAllText((Resolve-Path $hubCodePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$baseViewModel = [IO.File]::ReadAllText((Resolve-Path $baseViewModelPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))

$page = New-Object System.Xml.XmlDocument
$page.XmlResolver = $null
$page.LoadXml($pageText)
$ns = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokens = New-Object System.Xml.XmlDocument
$tokens.XmlResolver = $null
$tokens.Load((Resolve-Path $tokensPath))
$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$text, [string]$value, [string]$message) {
    Require $text.Contains($value) $message
}

function Get-XamlName([System.Xml.XmlNode]$node) {
    if ($null -eq $node) { return '' }
    return $node.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml')
}

function Get-NamedNode([string]$name) {
    return $page.SelectSingleNode("//*[@x:Name='$name']", $ns)
}

function Get-MethodSource([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method not found: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method body not found: $signature" }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unterminated method body: $signature"
}

function Get-ResourceValue([string]$language, [string]$resourceKey) {
    $normalized = $resourceKey -replace '^Desktop\.', 'Desktop'
    foreach ($file in @('Resources.resw', 'Additional.resw')) {
        $resourcePath = Join-Path $app "Strings/$language/$file"
        $resource = New-Object System.Xml.XmlDocument
        $resource.XmlResolver = $null
        $resource.Load((Resolve-Path $resourcePath))
        $node = $resource.SelectSingleNode("/root/data[@name='$normalized']/value")
        if ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.InnerText)) { return $node.InnerText }
    }
    return $null
}

Require ($page.DocumentElement.LocalName -eq 'HostedPage') 'Privacy status must remain a hosted UWP settings page.'
Require ($page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.Privacy.SettingsPrivacyShowStatusPage') 'The generated status page class changed.'
Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The app must remain compatible with Windows 10 Mobile 15063.'
Require ($pageText -notmatch 'Microsoft\.UI\.Xaml|muxc:|NavigationView|TeachingTip|MicaBackdrop|<SwipeControl|<RefreshContainer|<ItemsRepeater') 'The privacy page cannot introduce post-15063/unsupported controls.'
Contains $pageText '<SlideNavigationTransitionInfo />' 'The 15063-compatible mobile page navigation transition must remain.'
if ($pageText -match 'SlideNavigationTransitionInfo\s+Effect=') { throw 'The transition Effect property requires a newer UniversalApiContract than the 15063 target.' }

# Keep the actual Settings > Privacy and Security route and the existing hosted
# page/view model/save path. This test never invokes these account operations.
Contains $hubCode 'private void StatusTimestamp_Click(' 'The status privacy route handler disappeared.'
Contains $hubCode 'Frame.Navigate(typeof(SettingsPrivacyShowStatusPage));' 'Settings > Privacy and Security must route to the mobile status editor.'
Contains $pageText 'Command="{x:Bind ViewModel.SendCommand}"' 'The header save/back command binding changed.'
Contains $code 'TLContainer.Current.Resolve<SettingsPrivacyShowStatusViewModel>()' 'The page must keep its existing registered view model.'
Contains $viewModel 'SettingsPrivacyViewModelBase' 'Status privacy must continue using the shared rules implementation.'
Contains $viewModel 'new UserPrivacySettingShowStatus()' 'The primary privacy setting key changed.'
Contains $baseViewModel 'NavigationService.GoBack();' 'Successful save must keep its existing back navigation.'
Contains $baseViewModel 'new SetUserPrivacySettingRules(_inputKey' 'Primary and exception rules must continue saving through TDLib.'
Contains $baseViewModel 'MergeUneditedRules(_rules.Rules, rules)' 'Unedited/custom rules must remain in the saved rule set.'

# Preserve the three mutually exclusive defaults and both exception commands,
# conditional visibility, and live custom-rule count details.
$radioNodes = @($page.SelectNodes('//*[local-name()="DesktopPrivacyRadioButton"]'))
Require ($radioNodes.Count -eq 3) "Expected three default visibility choices, got $($radioNodes.Count)."
Require (@($radioNodes | Where-Object { $_.GetAttribute('Type') -eq 'AllowAll' }).Count -eq 1) 'Everybody rule was removed or duplicated.'
Require (@($radioNodes | Where-Object { $_.GetAttribute('Type') -eq 'AllowContacts' }).Count -eq 1) 'Contacts rule was removed or duplicated.'
Require (@($radioNodes | Where-Object { $_.GetAttribute('Type') -eq 'DisallowAll' }).Count -eq 1) 'Nobody rule was removed or duplicated.'
foreach ($radio in $radioNodes) {
    Require ($radio.GetAttribute('Value') -eq '{x:Bind ViewModel.SelectedItem, Mode=TwoWay}') 'Default privacy choices must remain two-way bound to SelectedItem.'
    Require ($radio.GetAttribute('GroupName') -eq 'Status') 'The three defaults must stay in one exclusive mobile radio group.'
    Require (-not [string]::IsNullOrWhiteSpace($radio.GetAttribute('AutomationProperties.Name'))) 'Every default choice needs an accessible localized name.'
    Require ($radio.GetAttribute('Style') -eq '{StaticResource MobilePrivacyStatusRadioStyle}') 'Default choices must keep the phone-sized radio style.'
}
$exceptionNodes = @($page.SelectNodes('//*[local-name()="DesktopSettingsButton"]'))
Require ($exceptionNodes.Count -eq 2) 'The allow/deny exception actions were removed or duplicated.'
Require ($exceptionNodes[0].GetAttribute('Command') -eq '{x:Bind ViewModel.AlwaysCommand}' -and $exceptionNodes[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.AllowedBadge, Mode=OneWay}') 'Allow exceptions must retain their command and custom-rule detail badge.'
Require ($exceptionNodes[0].GetAttribute('Visibility') -eq '{x:Bind ConvertAlways(ViewModel.SelectedItem), Mode=OneWay}') 'Allow exception visibility must continue following the selected default.'
Require ($exceptionNodes[1].GetAttribute('Command') -eq '{x:Bind ViewModel.NeverCommand}' -and $exceptionNodes[1].GetAttribute('Badge') -eq '{x:Bind ViewModel.RestrictedBadge, Mode=OneWay}') 'Deny exceptions must retain their command and custom-rule detail badge.'
Require ($exceptionNodes[1].GetAttribute('Visibility') -eq '{x:Bind ConvertNever(ViewModel.SelectedItem), Mode=OneWay}') 'Deny exception visibility must continue following the selected default.'
foreach ($button in $exceptionNodes) {
    Require (-not [string]::IsNullOrWhiteSpace($button.GetAttribute('AutomationProperties.Name'))) 'Every exception action needs an accessible localized name.'
    Require ($button.GetAttribute('Style') -eq '{StaticResource MobilePrivacyExceptionButtonStyle}') 'Exception actions must keep the phone-sized button style.'
}

# Hide-read-time is a separate setting fetched and saved alongside the main
# rule; it stays disabled until TDLib provides its current value.
$readTime = $page.SelectSingleNode('//*[local-name()="DesktopSettingsCheckBox"]')
Require ($null -ne $readTime) 'The read-time privacy option was removed.'
Require ($readTime.GetAttribute('IsChecked') -eq '{x:Bind ViewModel.HideReadDate, Mode=TwoWay}') 'Hide-read-time state must remain two-way bound.'
Require ($readTime.GetAttribute('IsEnabled') -eq '{x:Bind ViewModel.IsReadDateLoaded, Mode=OneWay}') 'Hide-read-time must remain disabled until its server state is loaded.'
Require ($readTime.GetAttribute('Style') -eq '{StaticResource MobilePrivacyReadTimeCheckBoxStyle}') 'Hide-read-time must keep its touch-friendly row style.'
Require (-not [string]::IsNullOrWhiteSpace($readTime.GetAttribute('AutomationProperties.Name'))) 'Hide-read-time requires an accessible localized name.'
Contains $viewModel 'GetReadDatePrivacySettings()' 'The current read-time setting must still load from TDLib.'
Contains $viewModel 'SetReadDatePrivacySettings(new ReadDatePrivacySettings(!HideReadDate))' 'The read-time setting must still save through the existing TDLib function.'
Contains $viewModel 'if (!(result is Ok) || !IsReadDateLoaded || _previousHideReadDate == HideReadDate)' 'Read time must only be saved when loaded and changed after the main rule succeeds.'

# Source-check the existing Allow/Never visibility mapping without constructing
# the page or changing an account setting.
$alwaysVisibility = Get-MethodSource $code 'private Visibility ConvertAlways('
$neverVisibility = Get-MethodSource $code 'private Visibility ConvertNever('
$visibilityFixture = @"
using Amugram.ViewModels.Settings;
using Windows.UI.Xaml;
namespace Windows.UI.Xaml { public enum Visibility { Visible, Collapsed } }
namespace Amugram.ViewModels.Settings { public enum PrivacyValue { AllowAll, AllowContacts, DisallowAll } }
public sealed class PrivacyStatusVisibilityProbe
{
$alwaysVisibility
$neverVisibility
    public static bool[] Check()
    {
        var probe = new PrivacyStatusVisibilityProbe();
        return new[] {
            probe.ConvertAlways(Amugram.ViewModels.Settings.PrivacyValue.AllowAll) == Windows.UI.Xaml.Visibility.Collapsed,
            probe.ConvertAlways(Amugram.ViewModels.Settings.PrivacyValue.AllowContacts) == Windows.UI.Xaml.Visibility.Visible,
            probe.ConvertAlways(Amugram.ViewModels.Settings.PrivacyValue.DisallowAll) == Windows.UI.Xaml.Visibility.Visible,
            probe.ConvertNever(Amugram.ViewModels.Settings.PrivacyValue.AllowAll) == Windows.UI.Xaml.Visibility.Visible,
            probe.ConvertNever(Amugram.ViewModels.Settings.PrivacyValue.AllowContacts) == Windows.UI.Xaml.Visibility.Visible,
            probe.ConvertNever(Amugram.ViewModels.Settings.PrivacyValue.DisallowAll) == Windows.UI.Xaml.Visibility.Collapsed
        };
    }
}
"@
Add-Type -TypeDefinition $visibilityFixture -CompilerOptions '/langversion:7.3' -ErrorAction Stop
$visibility = @([PrivacyStatusVisibilityProbe]::Check())
Require ($visibility.Count -eq 6 -and @($visibility | Where-Object { -not $_ }).Count -eq 0) 'Allow/Never exception visibility failed for a default setting.'

# Small-screen composition, semantic labels, touch row sizing, and scroll range.
$scroll = Get-NamedNode 'ScrollingHost'
Require ($null -ne $scroll) 'The native scroll viewer must remain available for the long privacy explanations.'
Require ($scroll.GetAttribute('AutomationProperties.LandmarkType') -eq 'Main') 'The content scroll area needs a main accessibility landmark.'
Require ($scroll.GetAttribute('HorizontalScrollMode') -eq 'Disabled' -and $scroll.GetAttribute('HorizontalScrollBarVisibility') -eq 'Disabled') 'The portrait settings page must not pan horizontally.'
Require ($pageText.Contains('TextWrapping="Wrap"')) 'Long translated descriptions must wrap within the portrait layout.'
foreach ($styleName in @('MobilePrivacyStatusRadioStyle', 'MobilePrivacyExceptionButtonStyle', 'MobilePrivacyReadTimeCheckBoxStyle')) {
    $style = $page.SelectSingleNode("//*[local-name()='Style' and @*[local-name()='Key']='$styleName']")
    Require ($null -ne $style) "Missing local phone-sized style $styleName."
    $minimum = $style.SelectSingleNode("*[local-name()='Setter' and @Property='MinHeight']")
    Require ($null -ne $minimum -and $minimum.GetAttribute('Value') -eq '{StaticResource AmugramMobileRowMinimum}') "$styleName must keep a full-height touch target."
}
Require ($tokens.SelectSingleNode('//*[@x:Key="AmugramMobileRowMinimum"]', $tokenNs).InnerText -eq '56') 'The shared mobile row target must remain at least 56px.'
Contains $pageText 'Style="{StaticResource AmugramMobileSurfaceCardStyle}"' 'The privacy options must stay grouped on a theme-aware card surface.'
Contains $pageText 'TextWrapping="Wrap"' 'Header/help copy must remain readable when localized on a narrow phone.'

# Verify current localized resources, including the Russian read-time help that
# was added after this source audit exposed the previous fallback gap.
$resourceKeys = @([regex]::Matches($pageText, '\{CustomResource\s+([^}\s]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($language in @('en', 'ru')) {
    foreach ($key in $resourceKeys) {
        $value = Get-ResourceValue $language $key
        if ([string]::IsNullOrWhiteSpace($value)) {
            throw "$language resource for SignUp/Privacy key '$key' is missing or empty."
        }
    }
}
Require ((Get-ResourceValue 'ru' 'Desktop.HideReadTime') -eq 'Скрывать время прочтения') 'Russian read-time title is missing or changed unexpectedly.'
Require ((Get-ResourceValue 'ru' 'Desktop.HideReadTimeInfo').Contains('На групповые чаты эта настройка не влияет.')) 'Russian read-time help must retain its group-chat limitation.'

# Confirm one generated page and code-behind entry, and close mobile token refs.
$pageCompileCount = ([regex]::Matches($project, '<Page Include="Views\\Settings\\Privacy\\SettingsPrivacyShowStatusPage\.xaml"')).Count
$codeCompileCount = ([regex]::Matches($project, '<Compile Include="Views\\Settings\\Privacy\\SettingsPrivacyShowStatusPage\.xaml\.cs"')).Count
Require ($pageCompileCount -eq 1 -and $codeCompileCount -eq 1) 'The status page project registration must remain unique.'
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($pageText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Require ($tokenKeys -contains $key) "Unresolved shared mobile resource $key."
}

'PASS: Privacy status page XML, route, rules/exceptions, save/read-time bindings, accessibility, complete RU/EN resources, touch sizing, shared tokens and Windows 10 Mobile 15063.'
