$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowP2PCallsPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowP2PCallsPage.xaml.cs'
$parentXamlPath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowCallsPage.xaml'
$parentPagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowCallsPage.xaml.cs'
$vmPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyAllowP2PCallsViewModel.cs'
$baseVmPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$parentXaml = [IO.File]::ReadAllText((Resolve-Path $parentXamlPath))
$parentPage = [IO.File]::ReadAllText((Resolve-Path $parentPagePath))
$vm = [IO.File]::ReadAllText((Resolve-Path $vmPath))
$baseVm = [IO.File]::ReadAllText((Resolve-Path $baseVmPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))

try { [xml]$xml = $page }
catch { throw "SettingsPrivacyAllowP2PCallsPage.xaml is not valid XML: $_" }

if ($xml.DocumentElement.LocalName -ne 'HostedPage' -or
    $xml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -ne 'Amugram.Views.Settings.Privacy.SettingsPrivacyAllowP2PCallsPage') {
    throw 'The P2P privacy page must keep its HostedPage root and class identity.'
}
if ($page -match 'Microsoft\.UI\.Xaml|muxc:') { throw 'The page introduced a WinUI-only dependency.' }
$minPlatform = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
if ($minPlatform -ne '10.0.15063.0') { throw "Expected Windows 10 Mobile API floor 10.0.15063.0, found '$minPlatform'." }
if ($appXaml -notmatch 'ms-appx:///Themes/AmugramMobileTokens\.xaml') { throw 'Shared mobile tokens are not loaded by App.xaml.' }

$tokenNames = [regex]::Matches($page, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $tokenNames) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Undefined shared mobile token '$token'." }
}

# Desktop.* keys resolve through Resources first, then Additional.Desktop<Key>.
$resourceKeys = [regex]::Matches($page, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($culture in @('ru', 'en')) {
    $resourcesPath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    $additionalPath = Join-Path $appRoot "Strings/$culture/Additional.resw"
    try {
        [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcesPath))
        [xml]$additional = [IO.File]::ReadAllText((Resolve-Path $additionalPath))
    }
    catch { throw "Could not parse $culture resource catalogs: $_" }
    foreach ($key in $resourceKeys) {
        if ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
            $localName = $key.Substring(8)
            $node = $resources.SelectSingleNode("/root/data[@name='$localName']/value")
            if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
                $node = $additional.SelectSingleNode("/root/data[@name='Desktop$localName']/value")
                if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
                    throw "$culture resources are missing '$key' and its Additional fallback."
                }
            }
        }
        else {
            $node = $resources.SelectSingleNode("/root/data[@name='$key']/value")
            if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
                throw "$culture resources are missing '$key'."
            }
        }
    }
}

foreach ($needle in @(
    'ButtonPageHeader',
    'Command="{x:Bind ViewModel.SendCommand}"',
    'AutomationProperties.Name="{CustomResource PrivacyP2P}"',
    'VerticalScrollMode="Auto"',
    'HorizontalScrollMode="Disabled"',
    'TextWrapping="Wrap"',
    'AmugramMobileSurfaceCardStyle',
    'AmugramMobileSectionTextStyle',
    'InfoCaptionTextBlockStyle',
    'AmugramMobileRowMinimum',
    'AmugramMobileListRowPadding',
    'Header="{CustomResource P2PEnabledWith}"',
    'Footer="{CustomResource PrivacyCallsP2PHelp}"',
    'Footer="{CustomResource CustomP2PInfo}"',
    'AutomationProperties.Name="{CustomResource P2PEnabledWith}"',
    'AutomationProperties.Name="{CustomResource AddExceptions}"',
    'AutomationProperties.Name="{CustomResource AlwaysAllow}"',
    'AutomationProperties.Name="{CustomResource NeverAllow}"')) {
    if (-not $page.Contains($needle)) { throw "P2P mobile layout is missing '$needle'." }
}

if ([regex]::Matches($page, 'Value="\{x:Bind ViewModel\.SelectedItem, Mode=TwoWay\}"').Count -ne 3) {
    throw 'All three P2P rule options must remain bound to SelectedItem.'
}
foreach ($rule in @('AllowAll', 'AllowContacts', 'DisallowAll')) {
    if ($page -notmatch "Type=`"$rule`"" -or $page -notmatch 'GroupName="PeerToPeerPrivacy"') {
        throw "P2P primary rule '$rule' lost its rule or exclusive group."
    }
}
if ($page -notmatch 'ViewModel\.AlwaysCommand' -or $page -notmatch 'ViewModel\.NeverCommand' -or
    $page -notmatch 'ViewModel\.AllowedBadge' -or $page -notmatch 'ViewModel\.RestrictedBadge' -or
    $page -notmatch 'ConvertAlways\(ViewModel\.SelectedItem\)' -or
    $page -notmatch 'ConvertNever\(ViewModel\.SelectedItem\)') {
    throw 'P2P exception commands, counts or rule-dependent visibility changed.'
}
if ($page -notmatch 'AutomationProperties\.Name="\{CustomResource LastSeenEverybody\}"' -or
    $page -notmatch 'AutomationProperties\.Name="\{CustomResource LastSeenContacts\}"' -or
    $page -notmatch 'AutomationProperties\.Name="\{CustomResource LastSeenNobody\}"') {
    throw 'P2P radio options must expose their localized labels to assistive technology.'
}

if ($parentPage -notmatch 'Frame\.Navigate\(typeof\(SettingsPrivacyAllowP2PCallsPage\)\)' -or
    $parentXaml -notmatch 'ViewModel\.AllowP2PCallsRules\.Badge') {
    throw 'The parent calls privacy page no longer routes to P2P rules or displays their current summary.'
}
if ($code -notmatch 'Resolve<SettingsPrivacyAllowP2PCallsViewModel>\(\)' -or
    $code -notmatch 'value == PrivacyValue\.AllowAll \|\| value == PrivacyValue\.AllowContacts' -or
    $code -notmatch 'value == PrivacyValue\.AllowContacts \|\| value == PrivacyValue\.DisallowAll') {
    throw 'P2P view model resolution or exception visibility adapters changed.'
}
if ($vm -notmatch 'new UserPrivacySettingAllowPeerToPeerCalls\(\)') {
    throw 'The P2P page is no longer bound to the peer-to-peer calls privacy setting.'
}
if ($baseVm -notmatch 'AlwaysCommand = new RelayCommand\(AlwaysExecute\)' -or
    $baseVm -notmatch 'NeverCommand = new RelayCommand\(NeverExecute\)' -or
    $baseVm -notmatch 'dialog\.PickAsync\(chats, SearchChatsType\.PrivateAndGroups\)' -or
    $baseVm -notmatch 'SendCommand = new RelayCommand\(SendExecute' -or
    $baseVm -notmatch 'if \(response is Ok\) NavigationService\.GoBack\(\)' -or
    $baseVm -notmatch 'new SetUserPrivacySettingRules\(_inputKey') {
    throw 'P2P exception picker, explicit save/back order or request payload changed.'
}
if ($baseVm -notmatch 'MergeUneditedRules\(_rules\.Rules, rules\)' -or
    $baseVm -notmatch 'Keep rule types absent from the legacy UI' -or
    $baseVm -notmatch 'Newly selected exceptions must precede the catch-all rule') {
    throw 'P2P unknown-rule or exception ordering changed.'
}

'PASS: P2P phone-first card layout, RU/EN resources, token closure, accessible rule/action names, parent/detail navigation, 15063 platform floor, exception/save order and request bindings verified statically; no privacy setting was changed.'
