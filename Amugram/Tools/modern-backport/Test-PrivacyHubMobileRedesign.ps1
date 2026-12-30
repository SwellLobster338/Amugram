$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$passkeysPath = Join-Path $appRoot 'Views/Desktop/DesktopPasskeysPage.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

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

$script:checks = 0
$xamlText = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xaml = Read-Xml $pagePath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsPrivacyAndSecurityPage') 'Settings hub XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and $xamlText.Contains('AmugramMobileAccentBrush')) 'The new tokenized phone-first card hierarchy is missing.'
Assert-That ($xamlText.Contains('HorizontalScrollBarVisibility="Disabled"') -and $xamlText.Contains('HorizontalScrollMode="Disabled"')) 'The settings hub can pan horizontally on a narrow phone.'
Assert-That ($xamlText.Contains('<Setter Property="Margin" Value="0,0,0,12" />')) 'The category cards no longer have clear vertical separation.'
Assert-That ($xamlText.Contains('<ColumnDefinition Width="3" />') -and $xamlText.Contains('Height="20"') -and $xamlText.Contains('AmugramMobileAccentBrush')) 'Section headings lost their accent marker and type hierarchy.'
Assert-That (-not $xamlText.Contains('StackPanel Spacing=') -and -not $xamlText.Contains('ItemsRepeater')) 'A control unavailable to Windows 10 Mobile 15063 was introduced.'

$sections = @($xaml.SelectNodes("//*[local-name()='HeaderedControl']"))
Assert-That ($sections.Count -eq 7) "Expected seven settings categories, found $($sections.Count)."
function Get-Section([string]$resourceKey) {
    return @($sections | Where-Object { $_.GetAttribute('Header') -eq "{CustomResource $resourceKey}" })
}
function Get-RowEvents($section) {
    return @($section.ChildNodes | Where-Object { $_.NodeType -eq 'Element' -and ($_.LocalName -eq 'DesktopSettingsButton' -or $_.LocalName -eq 'DesktopSettingsCheckBox') } | ForEach-Object { $_.GetAttribute('Click') } | Where-Object { -not [string]::IsNullOrWhiteSpace($_) })
}

$profilePrivacy = @(Get-Section 'PrivacyTitle')
$advancedPrivacy = @(Get-Section 'PrivacyAdvanced')
Assert-That ($profilePrivacy.Count -eq 1 -and $advancedPrivacy.Count -eq 1) 'The visibility and advanced contact/privacy groups are not separate single cards.'
Assert-That (@($profilePrivacy[0].ChildNodes | Where-Object { $_.NodeType -eq 'Element' -and $_.LocalName -eq 'DesktopSettingsButton' }).Count -eq 7) 'Profile visibility settings should be grouped in one short, scannable card.'
Assert-That (@($advancedPrivacy[0].ChildNodes | Where-Object { $_.NodeType -eq 'Element' -and $_.LocalName -eq 'DesktopSettingsButton' }).Count -eq 7) 'Contact/privacy controls and their advanced actions are missing from the advanced card.'
Assert-That ($profilePrivacy[0].GetAttribute('Footer').Length -eq 0 -and $advancedPrivacy[0].GetAttribute('Footer') -eq '{CustomResource GroupsAndChannelsHelp}') 'The group invite explanation is not attached to the group-invite policy card.'

$expectedRows = @(
    'BlockedUsers', 'Passcode', 'Additional.LoginPasskeys', 'TwoStepVerification', 'Desktop.AutoDeleteMessages',
    'PrivacyPhone', 'PrivacyLastSeen', 'PrivacyProfilePhoto', 'UserBio', 'Desktop.PrivacyGifts', 'ContactBirthday', 'Desktop.PrivacyMusic',
    'PrivacyForwards', 'Calls', 'Desktop.PrivacyVoiceMessages', 'Desktop.PrivacyMessages', 'Desktop.PrivacyInvites', 'Desktop.ArchiveSettings', 'PrivacyDeleteCloudDrafts',
    'DeleteAccountIfAwayFor3', 'PrivacyPaymentsClear', 'WebSessionsTitle', 'SuggestContacts', 'SyncContacts', 'SyncContactsDelete', 'SecretWebPage'
)
$actualRows = @([regex]::Matches($xamlText, 'Content="\{CustomResource\s+([^}]+)\}"') | ForEach-Object { $_.Groups[1].Value.Trim() } | Sort-Object)
$expectedRowsSorted = @($expectedRows | Sort-Object)
Assert-That (($actualRows -join "`n") -ceq ($expectedRowsSorted -join "`n")) 'A settings row or localized label was removed, duplicated, or changed.'

$passkeysPage = Read-Xml $passkeysPath
$passkeysHeading = @($passkeysPage.SelectNodes("//*[@Text='{CustomResource Additional.LoginPasskeys}']"))
Assert-That ($passkeysHeading.Count -eq 2) 'The passkeys screen header and title must match the localized entry.'
Assert-That ($null -eq $passkeysPage.SelectSingleNode("//*[local-name()='SlideNavigationTransitionInfo' and @Effect]")) `
    'The passkeys destination uses SlideNavigationTransitionInfo.Effect, which requires Windows 10 build 17763.'

$expectedClicks = @(
    'BlockedUsers_Click', 'Passkeys_Click', 'AutoDelete_Click',
    'ShowPhone_Click', 'StatusTimestamp_Click', 'ProfilePhoto_Click', 'Bio_Click',
    'Gifts_Click', 'Birthdate_Click', 'ProfileAudio_Click', 'Forwards_Click',
    'PhoneCall_Click', 'Voice_Click', 'Messages_Click', 'ChatInvite_Click',
    'Archive_Click', 'WebSessions_Click'
)
$actualClicks = @([regex]::Matches($xamlText, 'Click="([A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object)
$expectedClicksSorted = @($expectedClicks | Sort-Object)
Assert-That (($actualClicks -join "`n") -ceq ($expectedClicksSorted -join "`n")) 'A click route was removed, duplicated, or added unexpectedly.'

$routeContracts = [ordered]@{
    'BlockedUsers_Click' = 'Frame.Navigate(typeof(SettingsBlockedChatsPage))'
    'Passkeys_Click' = 'Frame.Navigate(typeof(Amugram.Views.Desktop.DesktopPasskeysPage))'
    'AutoDelete_Click' = 'DesktopAutoDeleteView'
    'ShowPhone_Click' = 'Frame.Navigate(typeof(SettingsPrivacyShowPhonePage))'
    'StatusTimestamp_Click' = 'Frame.Navigate(typeof(SettingsPrivacyShowStatusPage))'
    'ProfilePhoto_Click' = 'Frame.Navigate(typeof(SettingsPrivacyShowPhotoPage))'
    'Bio_Click' = 'Frame.Navigate(typeof(SettingsPrivacyShowBioPage))'
    'Gifts_Click' = 'Frame.Navigate(typeof(Desktop.DesktopPrivacyGiftsPage))'
    'Birthdate_Click' = 'Frame.Navigate(typeof(Desktop.DesktopPrivacyShowBirthdatePage))'
    'ProfileAudio_Click' = 'Frame.Navigate(typeof(Desktop.DesktopPrivacyShowProfileAudioPage))'
    'Forwards_Click' = 'Frame.Navigate(typeof(SettingsPrivacyShowForwardedPage))'
    'PhoneCall_Click' = 'Frame.Navigate(typeof(SettingsPrivacyAllowCallsPage))'
    'Voice_Click' = 'Frame.Navigate(typeof(Desktop.DesktopPrivacyVoicePage))'
    'Messages_Click' = 'Frame.Navigate(typeof(Desktop.DesktopPrivacyNewChatPage))'
    'ChatInvite_Click' = 'Frame.Navigate(typeof(SettingsPrivacyAllowChatInvitesPage))'
    'Archive_Click' = 'DesktopArchivePopup'
    'WebSessions_Click' = 'Frame.Navigate(typeof(SettingsWebSessionsPage))'
}
foreach ($entry in $routeContracts.GetEnumerator()) {
    Assert-That ($code.Contains("$($entry.Key)(")) "Code-behind event handler $($entry.Key) is missing."
    Assert-That ($code.Contains($entry.Value)) "The existing route/action for $($entry.Key) changed."
}
Assert-That ($code.Contains('DesktopAutoDeleteView') -and $code.Contains('ShowQueuedAsync(ViewModel.NavigationService)')) 'Auto-delete confirmation/loading flow changed.'
Assert-That ($code.Contains('DesktopArchivePopup') -and $code.Contains('ShowQueuedAsync()')) 'Archive popup action flow changed.'

$expectedBindings = @(
    'ViewModel.BlockedUsers, Mode=OneWay',
    'ConvertOnOff(ViewModel.IsPasscodeEnabled), Mode=OneWay',
    'ViewModel.PasscodeCommand',
    'ConvertOnOff(ViewModel.HasPasskeys), Mode=OneWay',
    'ConvertOnOff(ViewModel.IsPasswordEnabled), Mode=OneWay',
    'ViewModel.PasswordCommand',
    'ConvertDefaultTtl(ViewModel.DefaultTtl), Mode=OneWay',
    'ViewModel.ShowPhoneRules.Badge, Mode=OneWay',
    'ViewModel.ShowStatusRules.Badge, Mode=OneWay',
    'ViewModel.ShowPhotoRules.Badge, Mode=OneWay',
    'ViewModel.ShowBioRules.Badge, Mode=OneWay',
    'ViewModel.AutosaveGiftsRules.Badge, Mode=OneWay',
    'ViewModel.ShowBirthdateRules.Badge, Mode=OneWay',
    'ViewModel.ShowProfileAudioRules.Badge, Mode=OneWay',
    'ViewModel.ShowForwardedRules.Badge, Mode=OneWay',
    'ViewModel.AllowCallsRules.Badge, Mode=OneWay',
    'ViewModel.VoiceRules.Badge, Mode=OneWay',
    'ViewModel.IsPremium, Mode=OneWay',
    'ViewModel.NewChatRules.Badge, Mode=OneWay',
    'ViewModel.IsPremium, Mode=OneWay',
    'ViewModel.AllowChatInvitesRules.Badge, Mode=OneWay',
    'ViewModel.ClearDraftsCommand',
    'ConvertTtl(ViewModel.AccountTTL), Mode=OneWay',
    'ViewModel.AccountTTLCommand',
    'ViewModel.ClearPaymentsCommand',
    'ViewModel.IsContactsSuggestEnabled, Mode=TwoWay',
    'ViewModel.IsContactsSyncEnabled, Mode=TwoWay',
    'ViewModel.ClearContactsCommand',
    'ViewModel.IsSecretPreviewsEnabled, Mode=TwoWay'
)
$actualBindings = @([regex]::Matches($xamlText, 'x:Bind\s+([^}"]+)') | ForEach-Object { $_.Groups[1].Value.Trim() } | Sort-Object)
$expectedBindingsSorted = @($expectedBindings | Sort-Object)
Assert-That (($actualBindings -join "`n") -ceq ($expectedBindingsSorted -join "`n")) 'A ViewModel binding, two-way setting, badge, command, or converter changed.'

$virtualizedControls = [regex]::Matches($xamlText, '<(?:controls:)?(?:TableListView|ListView|GridView|ItemsRepeater)(?:\s|>)')
Assert-That ($virtualizedControls.Count -eq 0) 'This settings hub originally has no virtualized list; do not introduce a non-virtualized replacement.'

$customResources = @([regex]::Matches($xamlText, '\{CustomResource\s+([^}\s]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    $knownNames = @{}
    foreach ($resourceFile in @('Resources.resw', 'Additional.resw')) {
        $names = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        $knownNames[$resourceFile] = $names
        $resourcePath = Join-Path (Join-Path $appRoot "Strings/$culture") $resourceFile
        if (-not (Test-Path -LiteralPath $resourcePath)) { continue }
        $resources = Read-Xml $resourcePath
        foreach ($node in $resources.SelectNodes('/root/data[value]')) {
            if (-not [string]::IsNullOrWhiteSpace($node.SelectSingleNode('value').InnerText)) {
                [void]$names.Add($node.GetAttribute('name'))
            }
        }
    }
    foreach ($key in $customResources) {
        if ($key.StartsWith('Additional.', [StringComparison]::Ordinal)) {
            Assert-That ($knownNames['Additional.resw'].Contains($key.Substring(11))) "Missing $culture Additional.resw string '$key'."
        }
        elseif ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
            if ($culture -eq 'en') {
                $original = $key.Substring(8)
                Assert-That ($knownNames['Resources.resw'].Contains($original) -or $knownNames['Additional.resw'].Contains('Desktop' + $original)) `
                    "Missing English base or desktop fallback for '$key'."
            }
        }
        else {
            Assert-That ($knownNames['Resources.resw'].Contains($key)) "Missing $culture Resources.resw string '$key'."
        }
    }
}

$tokenDictionary = [IO.File]::ReadAllText($tokensPath)
$tokenKeys = @([regex]::Matches($tokenDictionary, 'x:Key="(AmugramMobile[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile token '$key'."
}

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."

Write-Output "PASS: $script:checks Privacy & Security mobile hierarchy, routes, bindings, confirmations, RU/EN resources, token closure and Windows 10 Mobile 15063 preflight. Source/XML/resource checks only; no build or account action was performed."
