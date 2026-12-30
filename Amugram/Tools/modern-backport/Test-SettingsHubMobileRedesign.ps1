$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/SettingsPage.xaml'
$codePath = Join-Path $appRoot 'Views/SettingsPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/SettingsViewModel.cs'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$script:checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

function Test-ResourceExists([string]$culture, [string]$key) {
    $resourceFile = 'Resources.resw'
    $resourceKey = $key
    if ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
        $resourceKey = $key.Substring(8)
        $resourceFile = 'Resources.resw'
    }
    elseif ($key.StartsWith('Additional.', [StringComparison]::Ordinal)) {
        $resourceKey = $key.Substring(11)
        $resourceFile = 'Additional.resw'
    }

    $resourcePath = Join-Path $appRoot "Strings/$culture/$resourceFile"
    $document = Read-Xml $resourcePath
    if ($null -ne $document.SelectSingleNode("/root/data[@name='$resourceKey']")) { return $true }

    if ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
        $additionalPath = Join-Path $appRoot "Strings/$culture/Additional.resw"
        $additionalDoc = Read-Xml $additionalPath
        return $null -ne $additionalDoc.SelectSingleNode("/root/data[@name='Desktop$resourceKey']")
    }

    return $false
}

$xamlText = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$project = [IO.File]::ReadAllText($projectPath)
$xaml = Read-Xml $xamlPath
$tokens = Read-Xml $tokensPath
$commonStyles = Read-Xml (Join-Path $appRoot 'Common/CommonStyles.xaml')

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.SettingsPage') 'Settings hub XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'

$xNs = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$names = @($xaml.SelectNodes('//*[@x:Name]', $xNs) | ForEach-Object { $_.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$duplicates = @($names | Group-Object | Where-Object { $_.Count -gt 1 })
Assert-That ($duplicates.Count -eq 0) ('Duplicate x:Name values: ' + (($duplicates | ForEach-Object Name) -join ', '))

$styleNs = New-Object System.Xml.XmlNamespaceManager($commonStyles.NameTable)
$styleNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($key in @('EmptyHyperlinkButtonStyle', 'EmptyButtonStyle')) {
    $style = $commonStyles.SelectSingleNode("//*[@x:Key='$key']", $styleNs)
    Assert-That ($null -ne $style) "The Settings control style '$key' is missing."
    $controls = @($xaml.SelectNodes("//*[@Style='{StaticResource $key}']"))
    foreach ($control in $controls) {
        Assert-That ($control.LocalName -eq $style.GetAttribute('TargetType')) `
            "Settings $($control.LocalName) uses '$key', which targets $($style.GetAttribute('TargetType'))."
    }
}
$photoStyle = $commonStyles.SelectSingleNode('//*[@x:Key="EmptyHyperlinkButtonStyle"]', $styleNs)
Assert-That ($photoStyle.OuterXml -notmatch '\{TemplateBinding\s+CornerRadius\s*\}') `
    'The Settings photo template references Control.CornerRadius, which requires Universal API contract 7.'

foreach ($requiredName in @('ScrollingHost', 'Photo', 'Title', 'Subtitle', 'Verified', 'EmojiStatusButton',
                            'EmojiStatusPlaceholder', 'EmojiStatusIcon', 'ProfileAccentColorButton',
                            'PhotoFlyout', 'Profile', 'Appearance', 'Privacy', 'Notifications', 'Data',
                            'PowerSaving', 'Folders', 'Sessions', 'Language', 'Advanced', 'Diagnostics')) {
    Assert-That ($names -contains $requiredName) "The existing SettingsPage x:Name '$requiredName' was removed."
}

$requiredHandlers = @(
    'EditCamera_Click', 'EditPhoto_Click', 'EmojiStatus_Click', 'ProfileAccentColor_Click',
    'ModernProfile_Click', 'ModernBusiness_Click', 'Appearance_Click', 'Privacy_Click', 'Notifications_Click',
    'Data_Click', 'PowerSaving_Click', 'Folders_Click', 'Devices_Click', 'Language_Click', 'Advanced_Click',
    'Questions_Click', 'Features_Click', 'PrivacyPolicy_Click', 'Diagnostics_Click'
)
$wiredHandlers = @([regex]::Matches($xamlText, '\bClick="([A-Za-z_][A-Za-z0-9_]*)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($handler in $requiredHandlers) {
    Assert-That ($wiredHandlers -contains $handler) "The existing click action '$handler' is no longer wired from the hub."
    Assert-That ($code -match ('(?m)\b' + [regex]::Escape($handler) + '\s*\(')) "The SettingsPage code-behind handler '$handler' is missing."
}
foreach ($handler in $wiredHandlers) {
    Assert-That ($code -match ('(?m)\b' + [regex]::Escape($handler) + '\s*\(')) "The XAML click action '$handler' has no SettingsPage code-behind handler."
}

Assert-That ($xamlText.Contains('Command="{x:Bind ViewModel.AskCommand}"')) 'The Ask a Question command binding changed.'
Assert-That ($viewModel -match 'AskCommand\s*\{\s*get;\s*\}') 'SettingsViewModel no longer exposes the bound AskCommand.'
Assert-That ($xamlText.Contains('x:Name="Photo"') -and $xamlText.Contains('Grid.RowSpan="3"') -and $xamlText.Contains('IsHitTestVisible="False"')) 'The account picture must leave the entire header surface available for account switching.'
Assert-That ($xamlText.Contains('x:Name="Title"') -and $xamlText.Contains('x:Name="Verified"') -and $xamlText.Contains('x:Name="Subtitle"')) 'Profile name, verification or status presentation is missing.'
Assert-That ($xamlText.Contains('Click="EditCamera_Click"') -and $xamlText.Contains('Click="EditPhoto_Click"') -and $xamlText.Contains('x:Name="PhotoFlyout"')) 'The camera/gallery profile photo menu changed.'
Assert-That ($xamlText.Contains('AutomationProperties.Name="{CustomResource Desktop.AccDescrProfilePicture}"') -and
             $xamlText.Contains('AutomationProperties.Name="{CustomResource AccDescrEmojiButton}"') -and
             $xamlText.Contains('AutomationProperties.Name="{CustomResource AccDescrChangeProfilePicture}"')) 'Profile photo and status controls lost their accessible names.'
Assert-That ($xamlText.Contains('Click="Diagnostics_Click"') -and $code.Contains('if (_advanced >= 10)')) 'The existing diagnostics tap sequence was removed.'

Assert-That ($xamlText.Contains('VerticalScrollBarVisibility="Auto"') -and $xamlText.Contains('VerticalScrollMode="Auto"') -and
             $xamlText.Contains('HorizontalScrollBarVisibility="Disabled"') -and $xamlText.Contains('HorizontalScrollMode="Disabled"')) 'The original vertical scrolling and disabled horizontal scrolling behavior changed.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and
             $xamlText.Contains('AmugramMobileSectionTextStyle') -and $xamlText.Contains('AmugramMobileTitleTextStyle')) 'The phone-first page lost shared mobile surfaces or heading hierarchy.'
Assert-That ($xamlText.Contains('AmugramMobileRowMinimum') -and $xamlText.Contains('AmugramMobileTouchMinimum')) 'Settings rows or footer links lost their minimum touch sizing.'
Assert-That ($xamlText.Contains('Text="{CustomResource AccountSettings}"') -and $xamlText.Contains('Text="{CustomResource SettingsHelp}"')) 'The account/help sections lost localized hierarchy labels.'

$accountHeaderStart = $xamlText.IndexOf('x:Name="AccountHeader"')
$accountHeaderEnd = $xamlText.IndexOf('x:Name="AccountsListCard"', $accountHeaderStart)
$accountHeader = if ($accountHeaderStart -ge 0 -and $accountHeaderEnd -gt $accountHeaderStart) { $xamlText.Substring($accountHeaderStart, $accountHeaderEnd - $accountHeaderStart) } else { '' }
Assert-That ($accountHeader.Contains('IsTapEnabled="True"') -and $accountHeader.Contains('Background="Transparent"') -and
             $accountHeader.Contains('x:Name="EmojiStatusButton"') -and $accountHeader.Contains('Grid.Column="2"') -and
             $accountHeader.Contains('x:Name="AccountsExpandIcon"') -and $accountHeader.Contains('Grid.Column="4"')) 'The account expander must cover the full header, with emoji status next to the name and the chevron at the end.'
Assert-That ($code.Contains('if (source is ButtonBase) return true;') -and $code.Contains('source = VisualTreeHelper.GetParent(source);') -and
             $code.Contains('ToggleAccountsExpanded();') -and $code.Contains('UIElement.PointerPressedEvent') -and
             $code.Contains('UIElement.PointerReleasedEvent') -and $code.Contains('AddHandler(UIElement.PointerCaptureLostEvent') -and
             $code.Contains('AnimateAccountHeaderOpacity(0.78);') -and $code.Contains('QuadraticEase') -and
             $code.Contains('dx * dx + dy * dy <= 576')) 'The full account header must toggle from taps with pressed feedback while preserving nested action buttons and ignoring scroll gestures.'
Assert-That ($accountHeader.Contains('x:Name="AccountHeaderTitleGrid"') -and $accountHeader.Contains('SizeChanged="AccountHeaderTitleGrid_SizeChanged"') -and
             $accountHeader.Contains('<ColumnDefinition Width="Auto" />') -and $code.Contains('UpdateAccountHeaderTitleWidth();') -and
             $code.Contains('Title.MaxWidth = maxWidth;')) 'The emoji-status control must stay adjacent to a naturally sized name, with the title ellipsized against the remaining header width.'
Assert-That ($code.Contains('Glyph = "\uE710"') -and $code.Contains('new GridLength(48)') -and $code.Contains('HorizontalAlignment = HorizontalAlignment.Center') -and
             $code.Contains('AutomationProperties.SetName(addRow, Strings.Resources.AddAccount);') -and $code.Contains('addRow.Click += AddAccount_Click;')) 'The Add Account row must center its plus in the shared icon column, expose an accessible name and retain its action.'

$headerSeparator = $xamlText.IndexOf('Height="1" Margin="12,4,12,0"')
$accountList = $xamlText.IndexOf('x:Name="AccountsListCard"')
$profileRow = $xamlText.IndexOf('x:Name="Profile"')
Assert-That ($headerSeparator -ge 0 -and $accountList -gt $headerSeparator -and $profileRow -gt $accountList) 'The expanded account selector must stay directly below the account header and above profile settings.'
Assert-That ($xamlText.Contains('x:Name="AccountDetails"') -and $code.Contains('var username = user.GetActiveUsername();') -and
             $code.Contains('var hasUsername = !string.IsNullOrWhiteSpace(username);') -and
             $code.Contains('AccountDetails.Text = hasUsername ? "@" + username : string.Empty;') -and
             $code -notmatch 'AccountDetails\.Text\s*=\s*PhoneNumber') 'The account header must show the username, never the phone number.'
Assert-That ($xamlText -match 'x:Name="AccountDetails"[\s\S]{0,80}Grid.Row="1"' -and
             $xamlText -match 'x:Name="AccountDetails"[\s\S]{0,45}Grid.Column="1" Grid.Row="1"' -and
             $xamlText -notmatch 'x:Name="AccountDetails"[\s\S]{0,100}Grid.ColumnSpan="2"' -and
             $xamlText -match 'x:Name="Subtitle"[\s\S]{0,80}Grid.Row="2"' -and
             $code.Contains('Grid.SetRow(Subtitle, hasUsername ? 2 : 1);') -and
             $code.Contains('Subtitle.Margin = hasUsername ? new Thickness(0) : new Thickness(0, -12, 0, 0);')) 'Online status must move into the compact username line when no username exists, and appear below the username otherwise.'
$changePhoneButton = $xaml.SelectSingleNode("//*[local-name()='DesktopSettingsButton' and @x:Name='ChangePhoneNumberButton']", $xNs)
Assert-That ($null -ne $changePhoneButton -and
             $changePhoneButton.GetAttribute('Style') -eq '{StaticResource SettingsHubRowStyle}' -and
             $changePhoneButton.GetAttribute('Content') -eq '{CustomResource ChangePhoneNumber}' -and
             -not [string]::IsNullOrWhiteSpace($changePhoneButton.GetAttribute('Glyph'))) 'The Change Number row must use the shared settings row layout and icon/content columns.'

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile design token: $key"
}

$styleSources = @(
    [IO.File]::ReadAllText((Join-Path $appRoot 'Common/CommonStyles.xaml')),
    [IO.File]::ReadAllText((Join-Path $appRoot 'Themes/Generic.xaml')),
    $appXaml
) -join "`n"
foreach ($styleKey in @('DesktopRootSettingsButtonStyle', 'EmptyHyperlinkButtonStyle', 'EmptyButtonStyle', 'RoundGlyphButtonStyle')) {
    Assert-That ($styleSources -match ('x:Key="' + [regex]::Escape($styleKey) + '"')) "Referenced style '$styleKey' is not defined by the app resources."
}

$iconUris = @([regex]::Matches($xamlText, 'IconSource="ms-appx:///([^\"]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($uri in $iconUris) {
    Assert-That (Test-Path -LiteralPath (Join-Path $appRoot $uri)) "Settings icon resource is missing: $uri"
}

$resourceRefs = @([regex]::Matches($xamlText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($resource in $resourceRefs) {
    Assert-That (Test-ResourceExists 'en' $resource) "English resources do not resolve '$resource'."
    Assert-That ((Test-ResourceExists 'ru' $resource) -or (Test-ResourceExists 'en' $resource)) "Russian resources and English fallback do not resolve '$resource'."
}

$minimumVersion = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($minimumVersion -eq '10.0.15063.0') "Expected the Windows 10 Mobile 15063 minimum, found '$minimumVersion'."
Assert-That ($xamlText -notmatch 'Microsoft\.UI\.Xaml|muxc:|NavigationView|ItemsRepeater|AcrylicBrush|MicaBackdrop') 'The Settings hub introduced a WinUI or post-15063-only XAML dependency.'

'PASS: settings hub XML, stable names, handlers/routes, profile actions/accessibility, AskCommand binding, mobile tokens, assets, EN/RU resource fallback, scrolling and Windows 10 Mobile 15063 baseline verified statically ({0} assertions). No build, install or account action was run.' -f $script:checks
