$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowPhonePage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyShowPhonePage.xaml.cs'
$privacyPagePath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$phoneVmPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyPhoneViewModel.cs'
$showPhoneVmPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyShowPhoneViewModel.cs'
$findingVmPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyAllowFindingByPhoneNumberViewModel.cs'
$privacyBasePath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$stringsRoot = Join-Path $appRoot 'Strings'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

function Read-ResourceValue([string]$path, [string]$key) {
    $document = Read-Xml $path
    $nodes = $document.SelectNodes("/root/data[@name='$key']")
    Assert-That ($nodes.Count -eq 1) "Expected one resource '$key' in '$path'; found $($nodes.Count)."
    $value = $nodes[0].SelectSingleNode('value')
    Assert-That ($null -ne $value -and -not [string]::IsNullOrWhiteSpace($value.InnerText)) "Resource '$key' in '$path' is empty."
    return $value.InnerText
}

$script:checks = 0
$xaml = Read-Xml $pagePath
$xamlText = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$privacyCode = [IO.File]::ReadAllText($privacyPagePath)
$phoneVm = [IO.File]::ReadAllText($phoneVmPath)
$showPhoneVm = [IO.File]::ReadAllText($showPhoneVmPath)
$findingVm = [IO.File]::ReadAllText($findingVmPath)
$privacyBase = [IO.File]::ReadAllText($privacyBasePath)
$project = [IO.File]::ReadAllText($projectPath)
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.LocalName -eq 'HostedPage') 'Phone privacy must keep the mobile HostedPage and native back behavior.'
Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.Privacy.SettingsPrivacyShowPhonePage') 'The existing phone privacy page identity changed.'
Assert-That ($xamlText -notmatch 'Microsoft\.UI\.Xaml|\bmuxc:|NavigationView|ItemsRepeater|TeachingTip|CommandBarFlyout|StackPanel\s+Spacing=') 'A control unavailable to Windows 10 Mobile 15063 was introduced.'
Assert-That ($xamlText -match 'VerticalScrollMode="Auto"' -and $xamlText -match 'HorizontalScrollBarVisibility="Disabled"' -and $xamlText -match 'HorizontalScrollMode="Disabled"') 'The phone layout must scroll vertically without horizontal panning.'
Assert-That ($xamlText -match '<SlideNavigationTransitionInfo\s*/>' -and $xamlText -notmatch 'SlideNavigationTransitionInfo\s+Effect=') 'The 15063-compatible page transition/back affordance is missing or uses a newer contract.'
Assert-That ($xamlText -match 'AmugramMobileCanvasBrush' -and $xamlText -match 'AmugramMobileSurfaceCardStyle' -and $xamlText -match 'AmugramMobileSectionTextStyle') 'The mobile canvas, card surfaces or heading hierarchy is missing.'

# The header action remains the existing save-and-return command.
Assert-That ($xamlText -match '<controls:ButtonPageHeader[\s\S]*?Text="\{CustomResource PrivacyPhone\}"[\s\S]*?Command="\{x:Bind ViewModel\.SendCommand\}"') 'The page header must preserve its localized Save/Back command.'
Assert-That ($code -match 'Resolve<SettingsPrivacyPhoneViewModel>\(\)') 'The page no longer resolves the existing aggregate privacy view model.'
Assert-That ($privacyCode -match 'Frame\.Navigate\(typeof\(SettingsPrivacyShowPhonePage\)\)') 'Settings & Privacy no longer routes the phone policy to this mobile page.'
$privacyGroups = @($xaml.SelectNodes("//*[local-name()='HeaderedControl']"))
Assert-That ($privacyGroups.Count -eq 3) "Expected visibility, discovery and exceptions cards; found $($privacyGroups.Count)."

# Both rule-mode groups stay separate and keep every original two-way selection binding.
$radioRows = @($xaml.SelectNodes("//*[local-name()='DesktopPrivacyRadioButton']"))
Assert-That ($radioRows.Count -eq 5) "Expected three visibility choices and two discovery choices; found $($radioRows.Count)."
$showRows = @($radioRows | Where-Object { $_.GetAttribute('GroupName') -eq 'Show' })
$allowRows = @($radioRows | Where-Object { $_.GetAttribute('GroupName') -eq 'Allow' })
Assert-That ($showRows.Count -eq 3 -and $allowRows.Count -eq 2) 'The visibility and discovery rule groups must retain their original sizes.'
foreach ($type in @('AllowAll', 'AllowContacts', 'DisallowAll')) {
    $row = @($showRows | Where-Object { $_.GetAttribute('Type') -eq $type })
    Assert-That ($row.Count -eq 1 -and $row[0].GetAttribute('Value') -eq '{x:Bind ViewModel.ShowPhone.SelectedItem, Mode=TwoWay}') "The phone visibility rule '$type' is missing or no longer two-way bound."
}
foreach ($type in @('AllowAll', 'AllowContacts')) {
    $row = @($allowRows | Where-Object { $_.GetAttribute('Type') -eq $type })
    Assert-That ($row.Count -eq 1 -and $row[0].GetAttribute('Value') -eq '{x:Bind ViewModel.AllowFindingByPhoneNumber.SelectedItem, Mode=TwoWay}') "The number discovery rule '$type' is missing or no longer two-way bound."
}
Assert-That ($xamlText -match 'Visibility="\{x:Bind ConvertFinding\(ViewModel\.ShowPhone\.SelectedItem\), Mode=OneWay\}"') 'The discovery policy must only appear for the existing Nobody visibility mode.'
Assert-That ($code -match 'value == PrivacyValue\.DisallowAll \? Visibility\.Visible : Visibility\.Collapsed') 'The discovery group rule-mode visibility changed.'
Assert-That ($code -match 'first != PrivacyValue\.DisallowAll \|\| second == PrivacyValue\.AllowAll') 'The phone-link visibility must continue to follow both privacy modes.'
Assert-That ($xamlText -match 'Footer="\{x:Bind ConvertFooter\(ViewModel\.AllowFindingByPhoneNumber\.SelectedItem\), Mode=OneWay\}"') 'The localized discovery-policy explanation must follow the selected rule.'

# Exceptions retain their commands, badges, and visibility conditions for each primary mode.
$actionRows = @($xaml.SelectNodes("//*[local-name()='DesktopSettingsButton']"))
Assert-That ($actionRows.Count -eq 2) 'Both allow and deny exception actions must remain visible in the exception card.'
$always = @($actionRows | Where-Object { $_.GetAttribute('Command') -eq '{x:Bind ViewModel.ShowPhone.AlwaysCommand}' })
$never = @($actionRows | Where-Object { $_.GetAttribute('Command') -eq '{x:Bind ViewModel.ShowPhone.NeverCommand}' })
Assert-That ($always.Count -eq 1 -and $always[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.ShowPhone.AllowedBadge, Mode=OneWay}') 'The allow-exceptions list action/count was changed.'
Assert-That ($never.Count -eq 1 -and $never[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.ShowPhone.RestrictedBadge, Mode=OneWay}') 'The deny-exceptions list action/count was changed.'
Assert-That ($always[0].GetAttribute('Visibility') -match 'ConvertAlways\(ViewModel\.ShowPhone\.SelectedItem\)' -and $never[0].GetAttribute('Visibility') -match 'ConvertNever\(ViewModel\.ShowPhone\.SelectedItem\)') 'Exception actions must remain gated by the selected rule mode.'
Assert-That ($code -match 'value == PrivacyValue\.AllowContacts \|\| value == PrivacyValue\.DisallowAll') 'Allow exceptions must remain available for Contacts and Nobody.'
Assert-That ($code -match 'value == PrivacyValue\.AllowAll \|\| value == PrivacyValue\.AllowContacts') 'Deny exceptions must remain available for Everybody and Contacts.'
Assert-That ($privacyBase -match 'AlwaysCommand = new RelayCommand\(AlwaysExecute\)' -and $privacyBase -match 'NeverCommand = new RelayCommand\(NeverExecute\)' -and $privacyBase -match 'dialog\.PickAsync\(chats, SearchChatsType\.PrivateAndGroups\)') 'The existing user/group exception picker actions changed.'

# Public phone link remains localized, conditionally shown, and exposed to assistive technology.
Assert-That ($xamlText -match 'Desktop\.PrivacyPhoneInfo4' -and $xamlText -match '\{x:Bind ViewModel\.PhoneNumber, Mode=OneWay\}' -and $xamlText -match '<Hyperlink>') 'The localized public phone link or its live number binding was removed.'
Assert-That ($xamlText -match 'AutomationProperties\.Name="\{x:Bind ViewModel\.PhoneNumber, Mode=OneWay\}"') 'The public phone link is missing an accessible number label.'
Assert-That ($xamlText -match 'ConvertPhoneLink\(ViewModel\.ShowPhone\.SelectedItem, ViewModel\.AllowFindingByPhoneNumber\.SelectedItem\)') 'The public link must retain its privacy-mode visibility binding.'

# Page-scoped mobile styles must keep comfortable touch rows, clear separators and focus visuals.
foreach ($styleContract in @(
    '<Style TargetType="controls:DesktopPrivacyRadioButton">',
    '<Style TargetType="controls:DesktopSettingsButton">',
    '<Setter Property="MinHeight" Value="{StaticResource AmugramMobileRowMinimum}" />',
    '<Setter Property="FontSize" Value="{StaticResource AmugramMobileTypeBody}" />',
    '<Setter Property="UseSystemFocusVisuals" Value="True" />',
    'AmugramMobileSeparatorBrush',
    'AmugramMobileTextPrimaryBrush')) {
    Assert-That ($xamlText.Contains($styleContract)) "Mobile phone privacy style contract is missing: $styleContract"
}
foreach ($group in @($xaml.SelectNodes("//*[local-name()='HeaderedControl']"))) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($group.GetAttribute('AutomationProperties.Name'))) 'A settings group has no accessible name.'
}
foreach ($row in $radioRows) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($row.GetAttribute('AutomationProperties.Name'))) 'A privacy radio row has no accessible label.'
}
foreach ($row in $actionRows) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($row.GetAttribute('AutomationProperties.Name'))) 'An exception action has no accessible label.'
}

# Save still applies both sensitive privacy settings, and returns only after both succeed.
Assert-That ($phoneVm -match 'SendCommand = new RelayCommand\(SendExecute\)' -and $phoneVm -match 'ShowPhone\.SendAsync\(\)' -and $phoneVm -match 'AllowFindingByPhoneNumber\.SendAsync\(\)') 'The existing aggregate save action must update both phone privacy rules.'
Assert-That ($phoneVm -match 'response1 is Ok && response2 is Ok[\s\S]*?NavigationService\.GoBack\(\)') 'Back navigation must wait until both phone privacy saves succeed.'
Assert-That ($showPhoneVm -match 'new UserPrivacySettingShowPhoneNumber\(\)' -and $findingVm -match 'new UserPrivacySettingAllowFindingByPhoneNumber\(\)') 'The two existing Telegram privacy-setting keys changed.'
Assert-That ($privacyBase -match 'if \(_rules == null \|\| _saving\) return;' -and $privacyBase -match 'new SetUserPrivacySettingRules\(_inputKey') 'The save guard or Telegram privacy-rule operation changed.'

# Mobile tokens resolve and localized labels use translated Resources.resw keys where available.
$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($token in [regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
    Assert-That ($tokenKeys -contains $token) "Unresolved mobile design token '$token'."
}
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path (Join-Path $stringsRoot $culture) 'Resources.resw'
    foreach ($key in @('PrivacyPhone', 'PrivacyPhoneTitle', 'PrivacyPhoneTitle2', 'PrivacyPhoneInfo', 'PrivacyPhoneInfo2', 'LastSeenEverybody', 'LastSeenContacts', 'LastSeenNobody', 'AddExceptions', 'AlwaysAllow', 'NeverAllow')) {
        [void](Read-ResourceValue $resourcePath $key)
    }
    $additionalPath = Join-Path (Join-Path $stringsRoot $culture) 'Additional.resw'
    $phoneInfo4 = Read-ResourceValue $additionalPath 'DesktopPrivacyPhoneInfo4'
    if ($culture -eq 'ru') {
        $englishPhoneInfo4 = Read-ResourceValue (Join-Path (Join-Path $stringsRoot 'en') 'Additional.resw') 'DesktopPrivacyPhoneInfo4'
        Assert-That ($phoneInfo4 -cne $englishPhoneInfo4) 'The Russian phone-link explanation must remain localized instead of using the English fallback.'
    }
}

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."
Assert-That ($project -match '<LangVersion>7\.3</LangVersion>') 'The application language version must remain C# 7.3.'
Assert-That ([regex]::Matches($project, '<Page Include="Views\\Settings\\Privacy\\SettingsPrivacyShowPhonePage\.xaml"').Count -eq 1) 'The mobile phone privacy page must remain included exactly once.'
Assert-That ([regex]::Matches($project, '<Compile Include="Views\\Settings\\Privacy\\SettingsPrivacyShowPhonePage\.xaml\.cs"').Count -eq 1) 'The mobile phone privacy code-behind must remain included exactly once.'

Write-Output "PASS: $script:checks phone privacy layout/bindings, allow/deny modes, exception commands, localized resources, accessibility, save/back flow, design tokens and Windows 10 Mobile 15063 source preflight. No privacy state, account, build or install operation was performed."
