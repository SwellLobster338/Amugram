$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowCallsPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowCallsPage.xaml.cs'
$vmPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyAllowCallsViewModel.cs'
$baseVmPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$vm = [IO.File]::ReadAllText((Resolve-Path $vmPath))
$baseVm = [IO.File]::ReadAllText((Resolve-Path $baseVmPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))

try { [xml]$xml = $page }
catch { throw "SettingsPrivacyAllowCallsPage.xaml is not valid XML: $_" }

if ($xml.DocumentElement.LocalName -ne 'HostedPage' -or
    $xml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -ne 'Amugram.Views.Settings.Privacy.SettingsPrivacyAllowCallsPage') {
    throw 'The calls privacy page must keep its HostedPage root and existing XAML class route.'
}
if ($page -match 'Microsoft\.UI\.Xaml|muxc:') {
    throw 'The page introduced a WinUI dependency incompatible with Windows 10 Mobile.'
}
$minPlatform = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
if ($minPlatform -ne '10.0.15063.0') { throw "Expected API 15063 minimum, found '$minPlatform'." }
if ($appXaml -notmatch 'ms-appx:///Themes/AmugramMobileTokens\.xaml') {
    throw 'The shared mobile token dictionary is not loaded by App.xaml.'
}

$tokenNames = [regex]::Matches($page, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $tokenNames) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Undefined shared mobile token '$token'." }
}

# Desktop.* keys resolve through Resources first, then Additional.Desktop<Key>.
$resourceKeys = [regex]::Matches($page, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    $additionalPath = Join-Path $appRoot "Strings/$culture/Additional.resw"
    try {
        [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
        [xml]$additional = [IO.File]::ReadAllText((Resolve-Path $additionalPath))
    }
    catch { throw "Could not parse $culture resource catalogs: $_" }

    foreach ($key in $resourceKeys) {
        if ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
            $localName = $key.Substring(8)
            $resourceNode = $resources.SelectSingleNode("/root/data[@name='$localName']/value")
            if ($null -eq $resourceNode -or [string]::IsNullOrWhiteSpace($resourceNode.InnerText)) {
                $additionalNode = $additional.SelectSingleNode("/root/data[@name='Desktop$localName']/value")
                if ($null -eq $additionalNode -or [string]::IsNullOrWhiteSpace($additionalNode.InnerText)) {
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
    'ButtonPageHeader Text="{CustomResource Desktop.Calls}"',
    'Command="{x:Bind ViewModel.SendCommand}"',
    'AutomationProperties.Name="{CustomResource Desktop.Calls}"',
    'VerticalScrollMode="Auto"',
    'HorizontalScrollMode="Disabled"',
    'Header="{CustomResource Desktop.WhoCanCallMe}"',
    'Footer="{CustomResource Desktop.WhoCanCallMeInfo}"',
    'AutomationProperties.Name="{CustomResource Desktop.WhoCanCallMe}"',
    'Header="{CustomResource Desktop.AddExceptions}"',
    'Footer="{CustomResource Desktop.CustomCallInfo}"',
    'Header="{CustomResource Desktop.PrivacyP2PHeader}"',
    'ViewModel.AllowP2PCallsRules.Badge',
    'AmugramMobileCanvasBrush',
    'AmugramMobileSurfaceCardStyle',
    'AmugramMobileRowMinimum',
    'AutomationProperties.Name="{CustomResource Desktop.AlwaysAllow}"',
    'AutomationProperties.Name="{CustomResource Desktop.NeverAllow}"')) {
    if (-not $page.Contains($needle)) { throw "The calls privacy mobile layout is missing '$needle'." }
}

if ([regex]::Matches($page, 'Value="\{x:Bind ViewModel\.SelectedItem, Mode=TwoWay\}"').Count -ne 3) {
    throw 'Everybody/Contacts/Nobody must all bind to the existing SelectedItem rule.'
}
foreach ($rule in @('AllowAll', 'AllowContacts', 'DisallowAll')) {
    if ($page -notmatch "Type=`"$rule`"" -or $page -notmatch 'GroupName="CallsPrivacyRule"') {
        throw "The primary calls privacy option '$rule' lost its rule or exclusive group."
    }
}
if ($page -notmatch 'ViewModel\.AlwaysCommand' -or $page -notmatch 'ViewModel\.NeverCommand' -or
    $page -notmatch 'ViewModel\.AllowedBadge' -or $page -notmatch 'ViewModel\.RestrictedBadge' -or
    $page -notmatch 'ConvertAlways\(ViewModel\.SelectedItem\)' -or
    $page -notmatch 'ConvertNever\(ViewModel\.SelectedItem\)') {
    throw 'Exception selection, count badges or rule-dependent visibility changed.'
}

if ($code -notmatch 'Resolve<SettingsPrivacyAllowCallsViewModel>\(\)' -or
    $code -notmatch 'Frame\.Navigate\(typeof\(SettingsPrivacyAllowP2PCallsPage\)\)' -or
    $code -notmatch 'value == PrivacyValue\.AllowAll \|\| value == PrivacyValue\.AllowContacts' -or
    $code -notmatch 'value == PrivacyValue\.AllowContacts \|\| value == PrivacyValue\.DisallowAll') {
    throw 'The existing view model resolution, P2P route or exception visibility adapters changed.'
}
if ($vm -notmatch 'base\(protoService, cacheService, settingsService, aggregator, new UserPrivacySettingAllowCalls\(\)\)' -or
    $vm -notmatch 'Children\.Add\(_allowP2PCallsRules\)' -or
    $vm -notmatch 'AllowP2PCallsRules => _allowP2PCallsRules') {
    throw 'The page no longer uses call privacy rules and its existing P2P child view model.'
}

if ($baseVm -notmatch 'AlwaysCommand = new RelayCommand\(AlwaysExecute\)' -or
    $baseVm -notmatch 'NeverCommand = new RelayCommand\(NeverExecute\)' -or
    $baseVm -notmatch 'dialog\.PickAsync\(chats, SearchChatsType\.PrivateAndGroups\)' -or
    $baseVm -notmatch 'SendCommand = new RelayCommand\(SendExecute' -or
    $baseVm -notmatch 'if \(response is Ok\) NavigationService\.GoBack\(\)' -or
    $baseVm -notmatch 'SetUserPrivacySettingRules\(_inputKey') {
    throw 'Exception editing or explicit save-and-back ordering changed.'
}
if ($baseVm -notmatch 'MergeUneditedRules\(_rules\.Rules, rules\)' -or
    $baseVm -notmatch 'Keep rule types absent from the legacy UI' -or
    $baseVm -notmatch 'Newly selected exceptions must precede the catch-all rule') {
    throw 'Privacy exception ordering/unknown-rule preservation changed.'
}

'PASS: calls privacy XML, RU/EN resources, mobile token/accessibility hierarchy, exclusive rule bindings, exception picker/badges, P2P navigation, ordered privacy save/back flow and Windows 10 Mobile 15063 platform floor verified statically; no account or privacy action was executed.'
