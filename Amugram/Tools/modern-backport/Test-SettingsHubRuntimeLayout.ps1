$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $app 'Views/SettingsPage.xaml'
[xml]$page = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($pagePath + '.cs')
$profileCode = [IO.File]::ReadAllText((Join-Path $app 'Views/ProfilePage.xaml.cs'))
$profileViewModel = [IO.File]::ReadAllText((Join-Path $app 'ViewModels/ProfileViewModel.cs'))
$project = [IO.File]::ReadAllText((Join-Path $app 'Amugram.csproj'))
$ns = [Xml.XmlNamespaceManager]::new($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Find-Part([string]$name) {
    return $page.SelectSingleNode("//*[@x:Name='$name']", $ns)
}

$scroll = Find-Part 'ScrollingHost'
Require ($scroll.LocalName -eq 'ScrollViewer' -and $scroll.GetAttribute('HorizontalScrollMode') -eq 'Disabled' -and
    $scroll.GetAttribute('HorizontalContentAlignment') -eq 'Stretch') 'The Settings hub must use the available portrait width without horizontal panning.'

$sections = $scroll.SelectNodes("*[local-name()='StackPanel']/*[local-name()='TextBlock' and @Style='{StaticResource AmugramMobileSectionTextStyle}']")
$order = @($sections | ForEach-Object { $_.GetAttribute('Text') }) -join ','
Require ($order -ceq '{CustomResource AccountSettings},{CustomResource General},{CustomResource SecurityTitle},{CustomResource SettingsHelp}') `
    'The Settings hub must present account, general preferences, security and help in four distinct groups.'

$avatar = Find-Part 'Photo'
$title = Find-Part 'Title'
$subtitle = Find-Part 'Subtitle'
$accountDetails = Find-Part 'AccountDetails'
$accountHeader = Find-Part 'AccountHeader'
$accountExpandButton = Find-Part 'AccountExpandButton'
$accountExpandIcon = Find-Part 'AccountsExpandIcon'
$emoji = Find-Part 'EmojiStatusButton'
$accent = Find-Part 'ProfileAccentColorButton'
$camera = (Find-Part 'PhotoFlyout').ParentNode.ParentNode
$identityGrid = Find-Part 'AccountHeaderTitleGrid'
$identity = Find-Part 'AccountIdentity'
Require ($avatar.ParentNode -eq $accountHeader -and $avatar.GetAttribute('Grid.RowSpan') -eq '3' -and
    $avatar.GetAttribute('Width') -eq '48' -and $avatar.GetAttribute('Height') -eq '48' -and
    $avatar.GetAttribute('IsHitTestVisible') -eq 'False' -and
    $avatar.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Desktop.AccDescrProfilePicture}' -and
    !$avatar.HasAttribute('Click')) 'The profile picture must remain a named, non-interactive visual; account expansion belongs to the header and photo changes belong to the camera action.'
Require ($identityGrid.ParentNode -eq $accountHeader -and $identityGrid.GetAttribute('Grid.Column') -eq '1' -and
    $identityGrid.GetAttribute('Grid.Row') -eq '0') 'The identity and status controls must remain in the account header title grid.'
Require (!$accountHeader.HasAttribute('IsTabStop') -and !$accountHeader.HasAttribute('KeyDown') -and
    !$accountHeader.HasAttribute('KeyUp') -and !$accountHeader.HasAttribute('LostFocus') -and
    $code.Contains('AccountHeader.AddHandler(UIElement.PointerPressedEvent') -and
    $code.Contains('AccountHeader.AddHandler(UIElement.PointerReleasedEvent') -and
    $accountExpandButton.LocalName -eq 'Button' -and $accountExpandButton.ParentNode -eq $identityGrid -and
    $accountExpandButton.GetAttribute('Grid.Column') -eq '4' -and
    $accountExpandButton.GetAttribute('Width') -eq '44' -and $accountExpandButton.GetAttribute('Height') -eq '44' -and
    $accountExpandButton.GetAttribute('Click') -eq 'AccountExpand_Click' -and
    $accountExpandIcon.ParentNode -eq $accountExpandButton -and
    $code.Contains('AutomationProperties.SetName(AccountExpandButton') -and
    $code.Contains('ToggleAccountsExpanded();')) 'A separate accessible expand Button must own keyboard activation; the surrounding header must retain only its existing guarded touch expansion.'
Require ($identity.ParentNode -eq $identityGrid -and $identity.GetAttribute('Grid.Column') -eq '0' -and
    $title.ParentNode -eq $identity -and
    $title.GetAttribute('TextTrimming') -eq 'CharacterEllipsis') 'The account name must use the width above the action strip.'
Require ($subtitle.ParentNode -eq $identity -and $accountDetails.ParentNode -eq $identity -and
    $identity.LocalName -eq 'StackPanel') 'Account status and username must remain separate stacked rows beside the profile picture.'
foreach ($button in @($emoji, $accent)) {
    Require ($button.ParentNode -eq $identityGrid -and
        $button.GetAttribute('Width') -eq '44' -and $button.GetAttribute('Height') -eq '44' -and
        $button.HasAttribute('AutomationProperties.Name')) 'Profile actions must stay in the identity block with independent labeled 44×44 targets.'
}
Require ($emoji.GetAttribute('Grid.Column') -eq '2' -and $accent.GetAttribute('Grid.Column') -eq '3' -and
    $camera.ParentNode.ParentNode -eq $accountHeader -and $camera.GetAttribute('Width') -eq '44' -and
    $camera.GetAttribute('Height') -eq '44' -and $camera.HasAttribute('AutomationProperties.Name')) `
    'Emoji/accent controls and the independent camera photo action must retain their current owners and touch targets.'
Require ($accent.GetAttribute('Visibility') -eq 'Collapsed' -and $code.Contains('ProfileAccentColorButton.Visibility = ViewModel?.ProfileAccentColorButtonVisibility')) `
    'Profile accents must continue to be shown only when supported by the current account.'

$row = $page.SelectSingleNode("//*[@x:Key='SettingsHubRowStyle']", $ns)
Require ($row.GetAttribute('TargetType') -eq 'controls:DesktopSettingsButton' -and $row.GetAttribute('BasedOn') -eq '{StaticResource DesktopRootSettingsButtonStyle}') `
    'Rows must inherit the existing compatible root settings button behavior.'
Require ($null -ne $row.SelectSingleNode("*[local-name()='Setter' and @Property='MinHeight' and @Value='{StaticResource AmugramMobileRowMinimum}']")) `
    'Rows must use the existing shared touch minimum.'
Require ($null -ne $row.SelectSingleNode(".//*[local-name()='TextBlock' and @TextWrapping='Wrap']") -and
    $null -ne $row.SelectSingleNode(".//*[local-name()='FontIcon' and @MirroredWhenRightToLeft='True' and @AutomationProperties.AccessibilityView='Raw']")) `
    'Long labels must wrap independently of the mirrored decorative chevron.'

$destinations = [ordered]@{
    Profile = @('ModernProfile_Click', 'ProfilePage')
    ChangePhoneNumberButton = @('Phone_Click', 'SettingsPhoneIntroPage')
    Appearance = @('Appearance_Click', 'SettingsAppearancePage')
    Notifications = @('Notifications_Click', 'SettingsNotificationsPage')
    Data = @('Data_Click', 'SettingsDataAndStoragePage')
    PowerSaving = @('PowerSaving_Click', 'Desktop.DesktopPowerSavingPage')
    Folders = @('Folders_Click', 'FoldersPage')
    Language = @('Language_Click', 'SettingsLanguagePage')
    Advanced = @('Advanced_Click', 'SettingsAdvancedPage')
    Privacy = @('Privacy_Click', 'SettingsPrivacyAndSecurityPage')
    Sessions = @('Devices_Click', 'SettingsSessionsPage')
}
foreach ($entry in $destinations.GetEnumerator()) {
    $control = Find-Part $entry.Key
    $handler, $destination = $entry.Value
    $contract = '(?s)void\s+' + [regex]::Escape($handler) + '\([^)]*\)\s*\{[^}]*Navigate\(typeof\(' + [regex]::Escape($destination) + '\)'
    Require ($control.GetAttribute('Click') -eq $handler -and $code -match $contract) "Settings route '$($entry.Key)' must still reach '$destination'."
}
Require ($code.Contains('Navigate(typeof(ProfilePage), userId)') -and
    $profileViewModel.Contains('IsMyProfile = chatId == ProtoService.Options.MyId') -and
    $profileCode.Contains('var user = ViewModel.IsMyProfile') -and
    $profileCode.Contains('var title = ViewModel.IsMyProfile') -and $profileCode.Contains('user?.GetFullName()') -and
    $profileCode.Contains('EmojiFontFallback.ApplySelectedEmoji(Title, title)')) `
    'The Settings "My profile" route must render the account profile name instead of the Saved Messages title.'
Require (!$profileCode.Contains('ProfilePageNavigationArgs') -and
    $profileViewModel.Contains('parameter is string route && route.StartsWith("current-chat:"') -and
    $profileViewModel.Contains(': (long)parameter;')) `
    'Profile navigation must accept serializable chat IDs and current-chat routes so frame state survives suspension.'
Require ($code.Contains('PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 48)') -and
    $profileCode.Contains('PlaceholderHelper.GetUser(ViewModel.ProtoService, user, 64)')) `
    'The own-account avatar must use the user photo/placeholder, not the Saved Messages bookmark.'
foreach ($handler in @('ModernBusiness_Click', 'EditCamera_Click', 'EditPhoto_Click', 'Questions_Click', 'Features_Click', 'PrivacyPolicy_Click')) {
    Require ($null -ne $page.SelectSingleNode("//*[@Click='$handler']") -and $code -match ('\b' + $handler + '\(')) "Action '$handler' is no longer available."
}
Require ($null -ne $page.SelectSingleNode("//*[@Command='{x:Bind ViewModel.AskCommand}']")) 'The support command no longer reaches its view model.'

$version = (Find-Part 'Diagnostics').ParentNode
$privacy = $page.SelectSingleNode("//*[local-name()='HyperlinkButton' and @Click='PrivacyPolicy_Click']")
Require ($version.GetAttribute('Click') -eq 'Diagnostics_Click' -and $version.ParentNode.LocalName -eq 'StackPanel' -and
    $privacy.ParentNode -eq $version.ParentNode -and $code.Contains('if (_advanced >= 10)')) `
    'The version action and app privacy link must have separate footprints while keeping the diagnostic tap gesture.'

Require ($project.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>') -and
    $page.OuterXml -notmatch 'AcrylicBrush|MicaBackdrop|HorizontalTextAlignment|Grid\s+Spacing=|StackPanel\s+Spacing=|\{TemplateBinding\s+CornerRadius') `
    'The layout must remain on the existing Windows 10 Mobile 15063 XAML surface.'

'PASS: Settings hub groups, responsive account actions, native themed rows, existing navigation and separate footer targets verified from source.'
