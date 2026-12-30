$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowChatInvitesPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowChatInvitesPage.xaml.cs'
$privacyPageCodePath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$searchPath = Join-Path $appRoot 'Services/SettingsSearchService.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyAllowChatInvitesViewModel.cs'
$privacyBasePath = Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'
$radioPath = Join-Path $appRoot 'Controls/DesktopPrivacyRadioButton.cs'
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
}

function Get-MethodSource([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "FAIL: missing method $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "FAIL: missing method body $signature" }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "FAIL: unterminated method body $signature"
}

$script:checks = 0
$xaml = Read-Xml $pagePath
$page = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$privacyPageCode = [IO.File]::ReadAllText($privacyPageCodePath)
$search = [IO.File]::ReadAllText($searchPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$privacyBase = [IO.File]::ReadAllText($privacyBasePath)
$radio = [IO.File]::ReadAllText($radioPath)
$project = [IO.File]::ReadAllText($projectPath)
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.LocalName -eq 'HostedPage') 'Chat-invite privacy must keep the mobile HostedPage root.'
Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.Privacy.SettingsPrivacyAllowChatInvitesPage') 'The existing chat-invite privacy page identity changed.'
Assert-That ($page -notmatch 'Microsoft\.UI\.Xaml|\bmuxc:|NavigationView|ItemsRepeater|TeachingTip|CommandBarFlyout|StackPanel\s+Spacing=') 'A control unavailable on Windows 10 Mobile 15063 was introduced.'
Assert-That ($page -match 'VerticalScrollMode="Auto"' -and $page -match 'HorizontalScrollBarVisibility="Disabled"' -and $page -match 'HorizontalScrollMode="Disabled"') 'The narrow-phone layout must scroll vertically without horizontal panning.'
Assert-That ($page -match '<SlideNavigationTransitionInfo\s*/>' -and $page -notmatch 'SlideNavigationTransitionInfo\s+Effect=') 'The 15063-compatible page transition/back affordance is missing or uses a newer contract.'
Assert-That ($page -match 'AmugramMobileCanvasBrush' -and $page -match 'AmugramMobileSurfaceCardStyle' -and $page -match 'AmugramMobileSectionTextStyle') 'Mobile canvas, card surfaces or heading hierarchy is missing.'

# The existing header action saves through the view model and then returns.
Assert-That ($page -match '<controls:ButtonPageHeader[\s\S]*?Text="\{CustomResource GroupsAndChannels\}"[\s\S]*?Command="\{x:Bind ViewModel\.SendCommand\}"') 'The localized save/back action must remain bound to SendCommand.'
Assert-That ($code -match 'Resolve<SettingsPrivacyAllowChatInvitesViewModel>\(\)') 'The page no longer resolves the existing invite-policy view model.'
Assert-That ($privacyPageCode -match 'Frame\.Navigate\(typeof\(SettingsPrivacyAllowChatInvitesPage\)\)') 'The Privacy & Security route no longer opens the mobile invite-policy page.'
Assert-That ($search -match 'new SettingsSearchPage\(typeof\(SettingsPrivacyAllowChatInvitesPage\), Strings\.Resources\.GroupsAndChannels\)' -and $search -match 'new SettingsSearchPage\(typeof\(SettingsPrivacyAllowChatInvitesPage\), Strings\.Resources\.WhoCanAddMe\)') 'Existing settings-search routes to chat invite controls changed.'

# The three base privacy rules remain mutually exclusive and bound to the same selection.
$radioRows = @($xaml.SelectNodes("//*[local-name()='DesktopPrivacyRadioButton']"))
Assert-That ($radioRows.Count -eq 3) "Expected Everybody/Contacts/Nobody radio choices; found $($radioRows.Count)."
Assert-That (@($radioRows | Where-Object { $_.GetAttribute('GroupName') -eq 'ChatInvitesPrivacyRule' }).Count -eq 3) 'All privacy rules must remain in one exclusive radio group.'
foreach ($type in @('AllowAll', 'AllowContacts', 'DisallowAll')) {
    $rows = @($radioRows | Where-Object { $_.GetAttribute('Type') -eq $type })
    Assert-That ($rows.Count -eq 1 -and $rows[0].GetAttribute('Value') -eq '{x:Bind ViewModel.SelectedItem, Mode=TwoWay}') "The '$type' rule is missing or no longer two-way bound."
}
Assert-That ($radio -match 'Click \+= \(sender, args\) => \{ if \(!IsFaux\) Value = Type; \}') 'Tapping a radio choice must continue to select its existing rule value.'

# Exception actions retain the allow/deny lists, counts, rule-based availability and picker commands.
$actions = @($xaml.SelectNodes("//*[local-name()='DesktopSettingsButton']"))
Assert-That ($actions.Count -eq 2) 'The allow and deny exception actions must both remain in the page.'
$always = @($actions | Where-Object { $_.GetAttribute('Command') -eq '{x:Bind ViewModel.AlwaysCommand}' })
$never = @($actions | Where-Object { $_.GetAttribute('Command') -eq '{x:Bind ViewModel.NeverCommand}' })
Assert-That ($always.Count -eq 1 -and $always[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.AllowedBadge, Mode=OneWay}') 'The allowed-users/groups action or count badge changed.'
Assert-That ($never.Count -eq 1 -and $never[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.RestrictedBadge, Mode=OneWay}') 'The restricted-users/groups action or count badge changed.'
Assert-That ($always[0].GetAttribute('Visibility') -match 'ConvertAlways\(ViewModel\.SelectedItem\)' -and $never[0].GetAttribute('Visibility') -match 'ConvertNever\(ViewModel\.SelectedItem\)') 'The exception actions must remain conditional on the selected rule.'
Assert-That ($code -match 'value == PrivacyValue\.AllowContacts \|\| value == PrivacyValue\.DisallowAll') 'Allow-list editing must remain available for Contacts and Nobody.'
Assert-That ($code -match 'value == PrivacyValue\.AllowAll \|\| value == PrivacyValue\.AllowContacts') 'Deny-list editing must remain available for Everybody and Contacts.'
Assert-That ($privacyBase -match 'AlwaysCommand = new RelayCommand\(AlwaysExecute\)' -and $privacyBase -match 'NeverCommand = new RelayCommand\(NeverExecute\)') 'Allow/deny exception commands no longer map to their existing picker actions.'
$alwaysMethod = Get-MethodSource $privacyBase 'public async void AlwaysExecute()'
$neverMethod = Get-MethodSource $privacyBase 'public async void NeverExecute()'
foreach ($method in @($alwaysMethod, $neverMethod)) {
    Assert-That ($method -match 'dialog\.ViewModel\.AllowEmptySelection = true' -and $method -match 'dialog\.PickAsync\(chats, SearchChatsType\.PrivateAndGroups\)') 'Each picker must continue to list existing exceptions and permit clearing its list.'
    Assert-That ($method -match 'if \(confirm != ContentDialogResult\.Primary\)[\s\S]*?return;[\s\S]*?dialog\.ViewModel\.SelectedItems') 'Cancelling either picker must leave that exception list unchanged.'
}
Assert-That ($alwaysMethod -match 'foreach \(var id in _allowedUsers\.UserIds\)' -and $alwaysMethod -match 'foreach \(var id in _allowedChatMembers\.ChatIds\)' -and $alwaysMethod -match '_allowedUsers = new UserPrivacySettingRuleAllowUsers\(users\)' -and $alwaysMethod -match '_allowedChatMembers = new UserPrivacySettingRuleAllowChatMembers\(chats\)' -and $alwaysMethod -match 'AllowedBadge = GetBadge') 'The allow picker must load existing users/groups and refresh its selected-list badge.'
Assert-That ($neverMethod -match 'foreach \(var id in _restrictedUsers\.UserIds\)' -and $neverMethod -match 'foreach \(var id in _restrictedChatMembers\.ChatIds\)' -and $neverMethod -match '_restrictedUsers = new UserPrivacySettingRuleRestrictUsers\(users\)' -and $neverMethod -match '_restrictedChatMembers = new UserPrivacySettingRuleRestrictChatMembers\(chats\)' -and $neverMethod -match 'RestrictedBadge = GetBadge') 'The deny picker must load existing users/groups and refresh its selected-list badge.'

# Save order remains: load existing rules, merge edited rules, send TDLib, return on success only.
Assert-That ($viewModel -match 'new UserPrivacySettingAllowChatInvites\(\)') 'The page must keep the existing Telegram privacy-setting key.'
Assert-That ($privacyBase -match 'SendCommand = new RelayCommand\(SendExecute' -and $privacyBase -match 'if \(_rules == null \|\| _saving\) return;') 'The guarded explicit-save command changed.'
Assert-That ($privacyBase -match 'GetUserPrivacySettingRules\(_inputKey\)' -and $privacyBase -match 'SetUserPrivacySettingRules\(_inputKey') 'The existing read/write Telegram privacy requests changed.'
Assert-That ($privacyBase -match 'MergeUneditedRules\(_rules\.Rules, rules\)' -and $privacyBase -match 'Keep rule types absent from the legacy UI' -and $privacyBase -match 'Newly selected exceptions must precede the catch-all rule') 'Unedited rule retention or exception precedence changed.'
Assert-That ($privacyBase -match 'var response = await SendAsync\(\);[\s\S]*?if \(response is Ok\) NavigationService\.GoBack\(\);[\s\S]*?else if \(response is Error error\)') 'The page must return only after a successful privacy save and remain open on error.'

# Mobile action styles, accessibility names and translated RU/EN resources are preserved.
$groups = @($xaml.SelectNodes("//*[local-name()='HeaderedControl']"))
Assert-That ($groups.Count -eq 2) "Expected one rule card and one exceptions card; found $($groups.Count)."
foreach ($group in $groups) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($group.GetAttribute('AutomationProperties.Name'))) 'A settings card has no accessible group name.'
}
foreach ($row in $radioRows) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($row.GetAttribute('AutomationProperties.Name'))) 'A privacy radio row has no accessible label.'
    Assert-That ($row.GetAttribute('Style') -eq '{StaticResource MobilePrivacyInviteRadioStyle}') 'A privacy radio row lost its mobile touch style.'
}
foreach ($row in $actions) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($row.GetAttribute('AutomationProperties.Name'))) 'An exception command has no accessible label.'
    Assert-That ($row.GetAttribute('Style') -eq '{StaticResource MobilePrivacyInviteExceptionStyle}') 'An exception action lost its mobile touch style.'
}
foreach ($contract in @(
    'AmugramMobileRowMinimum',
    'AmugramMobileTypeBody',
    'AmugramMobileTextPrimaryBrush',
    'AmugramMobileSeparatorBrush',
    'UseSystemFocusVisuals" Value="True"')) {
    Assert-That ($page.Contains($contract)) "Mobile row/accessibility style contract is missing: $contract"
}

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($token in [regex]::Matches($page, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
    Assert-That ($tokenKeys -contains $token) "Unresolved mobile design token '$token'."
}

$customKeys = @([regex]::Matches($page, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$desktopKeys = @($customKeys | Where-Object { $_.StartsWith('Desktop.', [StringComparison]::Ordinal) })
Assert-That ($desktopKeys.Count -eq 0) 'Use localized shared resource keys instead of untranslated Desktop fallbacks on this page.'
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path (Join-Path $stringsRoot $culture) 'Resources.resw'
    foreach ($key in $customKeys) {
        Read-ResourceValue $resourcePath $key
    }
}

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."
Assert-That ($project -match '<LangVersion>7\.3</LangVersion>') 'The application language version must remain C# 7.3.'
Assert-That ([regex]::Matches($project, '<Page Include="Views\\Settings\\Privacy\\SettingsPrivacyAllowChatInvitesPage\.xaml"').Count -eq 1) 'The mobile chat-invite page must remain included exactly once.'
Assert-That ([regex]::Matches($project, '<Compile Include="Views\\Settings\\Privacy\\SettingsPrivacyAllowChatInvitesPage\.xaml\.cs"').Count -eq 1) 'The mobile chat-invite code-behind must remain included exactly once.'

Write-Output "PASS: $script:checks chat invite privacy rules/exceptions, save/back order, localized resources, accessibility, mobile style tokens and Windows 10 Mobile 15063 source preflight. No privacy state, account, build or install operation was performed."
