$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$settingsXamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/SettingsPage.xaml'
$settingsCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/SettingsPage.xaml.cs'
$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$settingsXaml = [IO.File]::ReadAllText((Resolve-Path $settingsXamlPath))
$settingsCode = [IO.File]::ReadAllText((Resolve-Path $settingsCodePath))
$customEmojiPath = Join-Path $PSScriptRoot '../../Amugram/Controls/CustomEmojiInlineHelper.cs'
$customEmojiCode = [IO.File]::ReadAllText((Resolve-Path $customEmojiPath))

if ($xaml -notmatch '<TextBlock x:Name="UserNameLabel"[\s\S]*?FontSize="13"[\s\S]*?Visibility="Collapsed"' -or
    $xaml -notmatch '<TextBlock x:Name="PhoneLabel"') {
    throw 'The mobile account header must reserve a compact, optional username line and retain its phone line.'
}

$initializeStart = $code.IndexOf('private async void InitializeUser(MainViewModel viewModel)', [StringComparison]::Ordinal)
$initializeEnd = $code.IndexOf('private void InitializeSessions(', $initializeStart, [StringComparison]::Ordinal)
$initialize = $code.Substring($initializeStart, $initializeEnd - $initializeStart)
if ($initialize -notmatch 'var session = _lifetime\?\.ActiveItem;[\s\S]*?ReferenceEquals\(session\.ProtoService, viewModel\.ProtoService\)' -or
    $initialize -notmatch 'ReferenceEquals\(_lifetime\?\.ActiveItem, session\)[\s\S]*?ReferenceEquals\(activePage\?\.ViewModel, viewModel\)' -or
    $initialize -notmatch 'var username = user\.GetActiveUsername\(\);[\s\S]*?UserNameLabel\.Text = string\.IsNullOrEmpty\(username\) \? string\.Empty : "@" \+ username;[\s\S]*?UserNameLabel\.Visibility = string\.IsNullOrEmpty\(username\) \? Visibility\.Collapsed : Visibility\.Visible;' -or
    $initialize -notmatch 'PhoneLabel\.Visibility = string\.IsNullOrWhiteSpace\(PhoneLabel\.Text\) \? Visibility\.Collapsed : Visibility\.Visible;') {
    throw 'Account identity must show the active @username and phone while ignoring stale asynchronous GetMe results.'
}

if ($code -notmatch 'RootPage : Page, IHandle<UpdateUser>' -or
    $code -notmatch '_accountIdentityViewModel\?\.Aggregator\.Unsubscribe\(this\);[\s\S]*?_accountIdentityViewModel\?\.Aggregator\.Subscribe\(this\);' -or
    $code -notmatch 'public void Handle\(UpdateUser update\)[\s\S]*?user\.Id != viewModel\.CacheService\.Options\.MyId[\s\S]*?UpdateAccountIdentity\(viewModel, user\);') {
    throw 'The account header must track self-user updates and unsubscribe from stale account aggregators after a switch.'
}

$accountSectionStart = $settingsXaml.IndexOf('<Border Style="{StaticResource AmugramMobileSurfaceCardStyle}"', [StringComparison]::Ordinal)
$accountSectionEnd = $settingsXaml.IndexOf('<TextBlock Text="{CustomResource General}"', $accountSectionStart, [StringComparison]::Ordinal)
$accountSection = $settingsXaml.Substring($accountSectionStart, $accountSectionEnd - $accountSectionStart)
if ($accountSection.IndexOf('x:Name="AccountsListCard"', [StringComparison]::Ordinal) -lt 0 -or
    $accountSection.IndexOf('x:Name="AccountsListCard"', [StringComparison]::Ordinal) -gt $accountSection.IndexOf('x:Name="Profile"', [StringComparison]::Ordinal) -or
    $accountSection -notmatch 'x:Name="AccountsListBottomSeparator"' -or
    $accountSection -notmatch 'x:Name="AccountDetails"[\s\S]*?TextWrapping="NoWrap"' -or
    $settingsCode -notmatch 'var hasUsername = !string\.IsNullOrWhiteSpace\(username\);[\s\S]*?AccountDetails\.Text = hasUsername \? "@" \+ username : string\.Empty;' -or
    $settingsCode -match 'Grid\.SetRow\(Subtitle' -or
    $settingsCode -notmatch 'Subtitle\.Margin = new Thickness\(0\);' -or
    $settingsXaml -notmatch '<Grid x:Name="AccountHeaderTitleGrid"[\s\S]*?Grid.RowSpan="3"' -or
    $settingsXaml -notmatch '<StackPanel x:Name="AccountIdentity"[\s\S]*?<RichTextBlock x:Name="Title"[\s\S]*?<TextBlock x:Name="AccountDetails"[\s\S]*?<TextBlock x:Name="Subtitle"' -or
    $settingsXaml -notmatch '<TextBlock x:Name="AccountDetails"[\s\S]*?TextTrimming="CharacterEllipsis"' -or
    $settingsCode -notmatch 'UpdateNameStatus\(ViewModel\.ProtoService, user, Title, _accountHeaderAccountName, 14, includeStatus: false\);' -or
    $customEmojiCode -notmatch 'public static void UpdateNameStatus\([\s\S]*?bool includeStatus = true\)[\s\S]*?if \(!includeStatus\)[\s\S]*?return;' -or
    $settingsCode -notmatch 'UpdateEmojiStatus\(ViewModel\.ProtoService, user, EmojiStatusIcon, 20\);' -or
    $settingsCode -notmatch 'EmojiStatusButton\.Visibility = user\.IsPremium \|\| statusEmojiId != 0' -or
    $settingsXaml -match 'x:Name="AccountDetails"[\s\S]{0,100}Grid.ColumnSpan="2"' -or
    $settingsCode -match 'Grid\.SetRow\(Subtitle' -or
    $settingsCode -match 'AccountDetails\.Text[\s\S]{0,180}PhoneNumber\.Format' -or
    $settingsCode -notmatch 'AccountsListBottomSeparator\.Visibility = _accountsExpanded \? Visibility\.Visible : Visibility\.Collapsed;' -or
    $settingsXaml -notmatch '<Grid x:Name="AccountHeader"[\s\S]*?IsTapEnabled="True"' -or
    $settingsXaml -notmatch '<Button x:Name="EmojiStatusButton"[\s\S]*?Grid.Column="2"' -or
    $settingsCode -notmatch 'if \(source is ButtonBase\) return true;[\s\S]*?source = VisualTreeHelper\.GetParent\(source\);' -or
    $settingsCode -notmatch 'UIElement\.PointerPressedEvent[\s\S]*?UIElement\.PointerReleasedEvent' -or
    $settingsCode -notmatch 'AnimateAccountHeaderOpacity\(0\.78\);[\s\S]*?ToggleAccountsExpanded\(\);' -or
    $settingsCode -notmatch 'Glyph = "\\uE710"' -or
    $settingsCode -notmatch 'AutomationProperties\.SetName\(addRow, Strings\.Resources\.AddAccount\);' -or
    $accountSection -notmatch '<controls:DesktopSettingsButton x:Name="ChangePhoneNumberButton"(?=[\s\S]*?Click="Phone_Click")[\s\S]*?Glyph="&#xF61B;"[\s\S]*?Content="\{CustomResource ChangePhoneNumber\}"' -or
    $accountSection -match 'Additional\.SettingsChangePhoneNumberInfo|AutomationProperties\.HelpText') {
    throw 'The account selector must expand directly below the profile header, show @username there instead of phone, and keep Change Number as a compact single-line row without a subtitle.'
}

[xml]$parsed = $xaml
[xml]$settingsParsed = $settingsXaml
Write-Output 'Root mobile account identity source contract passed.'
