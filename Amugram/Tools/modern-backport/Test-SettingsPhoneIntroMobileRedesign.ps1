$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$settingsPath = Join-Path $appRoot 'Views/SettingsPage.xaml'
$settingsCodePath = Join-Path $appRoot 'Views/SettingsPage.xaml.cs'
$introPath = Join-Path $appRoot 'Views/Settings/Phone/SettingsPhoneIntroPage.xaml'
$introCodePath = Join-Path $appRoot 'Views/Settings/Phone/SettingsPhoneIntroPage.xaml.cs'
$phonePath = Join-Path $appRoot 'Views/Settings/Phone/SettingsPhonePage.xaml'
$phoneCodePath = Join-Path $appRoot 'Views/Settings/Phone/SettingsPhonePage.xaml.cs'
$genericPath = Join-Path $appRoot 'Themes/Generic.xaml'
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

function Read-Text([string]$path) {
    return [IO.File]::ReadAllText($path)
}

$settingsText = Read-Text $settingsPath
$settingsCode = Read-Text $settingsCodePath
$introText = Read-Text $introPath
$introCode = Read-Text $introCodePath
$phoneText = Read-Text $phonePath
$phoneCode = Read-Text $phoneCodePath
$genericText = Read-Text $genericPath
$projectText = Read-Text $projectPath
$settingsXml = Read-Xml $settingsPath
$introXml = Read-Xml $introPath
$settingsNs = New-Object System.Xml.XmlNamespaceManager($settingsXml.NameTable)
$settingsNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$introNs = New-Object System.Xml.XmlNamespaceManager($introXml.NameTable)
$introNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

Assert-That ($settingsXml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.SettingsPage') 'SettingsPage is no longer the XAML host for the account settings hub.'
Assert-That ($introXml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsPhoneIntroPage') 'Phone intro page class identity changed.'

$phoneEntry = $settingsXml.SelectSingleNode("//*[@x:Name='ChangePhoneNumberButton']", $settingsNs)
Assert-That ($null -ne $phoneEntry -and $phoneEntry.LocalName -eq 'DesktopSettingsButton') 'The account settings hub has no real change-phone action.'
Assert-That ($phoneEntry.GetAttribute('Click') -eq 'Phone_Click') 'The change-phone row is not wired to the existing hub handler.'
Assert-That ($phoneEntry.GetAttribute('Content') -eq '{CustomResource ChangePhoneNumber}') 'The phone row label is not localized.'
Assert-That ($null -ne $phoneEntry.SelectSingleNode("*[local-name()='DesktopSettingsButton.Description']/*[local-name()='TextBlock' and @Text='{CustomResource ChangePhoneNumberInfo}']") -and $phoneEntry.SelectSingleNode("*[local-name()='DesktopSettingsButton.Description']/*[local-name()='TextBlock']").GetAttribute('Style') -eq '{StaticResource AmugramMobileSecondaryTextStyle}') 'The phone row explanation is missing, unlocalized, or not using readable mobile secondary type.'
Assert-That ($phoneEntry.GetAttribute('AutomationProperties.Name') -eq '{CustomResource ChangePhoneNumber}') 'The phone row has no accessible name.'
Assert-That ($phoneEntry.GetAttribute('AutomationProperties.HelpText') -eq '{CustomResource ChangePhoneNumberInfo}') 'The phone row has no accessible explanation.'
Assert-That ($phoneEntry.GetAttribute('ToolTipService.ToolTip') -eq '{CustomResource ChangePhoneNumber}') 'The phone row tooltip is missing.'
Assert-That ($phoneEntry.GetAttribute('Glyph') -eq ([string][char]0xF61B) -and $phoneEntry.GetAttribute('IsChevronVisible') -eq 'True') 'The phone row lost its phone glyph or navigation affordance.'
Assert-That ($phoneEntry.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}' -and [string]::IsNullOrEmpty($phoneEntry.GetAttribute('Style'))) 'The phone entry must use the description-capable settings template and shared phone-sized target.'
$accountCard = $phoneEntry.SelectSingleNode("ancestor::*[local-name()='Border'][1]")
Assert-That ($null -ne $accountCard -and $null -ne $accountCard.SelectSingleNode(".//*[@x:Name='Profile']", $settingsNs) -and $null -ne $accountCard.SelectSingleNode(".//*[local-name()='DesktopSettingsButton' and @Click='ModernBusiness_Click']")) 'The change-phone row is not grouped in the existing account card with preserved Profile and Business actions.'
Assert-That ($genericText.Contains('x:Name="DescriptionPresenter"') -and $genericText.Contains('Content="{TemplateBinding Description}"') -and $genericText.Contains('x:Name="Chevron"')) 'The default settings button template no longer renders its description and chevron.'

Assert-That ($settingsCode -match '(?s)private\s+void\s+Phone_Click\s*\([^)]*\)\s*\{\s*MasterDetail\.NavigationService\.Navigate\(typeof\(SettingsPhoneIntroPage\)\);\s*MasterDetail\.NavigationService\.GoBackAt\(0,\s*false\);\s*\}') 'The hub route to phone intro or its return-stack behavior changed.'
foreach ($route in @('ModernProfile_Click', 'ModernBusiness_Click', 'Appearance_Click', 'Notifications_Click', 'Privacy_Click', 'Data_Click', 'Devices_Click', 'Language_Click')) {
    Assert-That ($settingsText.Contains(('Click="' + $route + '"')) -and $settingsCode.Contains((' ' + $route + '('))) "The existing Settings hub route $route was removed or unwired."
}

Assert-That ($introText.Contains('<controls:PageHeader Text="{x:Bind ConvertPhoneNumber(ViewModel.Self.PhoneNumber)}"') -and $genericText.Contains('<local:BackButton')) 'The intro header lost the current account number or native Back affordance.'
Assert-That ($introText.Contains('VerticalScrollMode="Auto"') -and $introText.Contains('HorizontalScrollMode="Disabled"') -and $introText.Contains('VerticalContentAlignment="Top"')) 'The intro information must remain top-aligned and vertically usable on a compact portrait screen.'
Assert-That ($introText.Contains('AmugramMobileCanvasBrush') -and $introText.Contains('AmugramMobileSurfaceCardStyle') -and $introText.Contains('AmugramMobileTitleTextStyle') -and $introText.Contains('AmugramMobileBodyTextStyle')) 'The intro page lost its shared mobile canvas, card, or type hierarchy.'
Assert-That ($introText.Contains('AutomationProperties.AccessibilityView="Raw"') -and $introText.Contains('Width="144"')) 'The illustration should be compact and skipped by screen readers.'
Assert-That ($introText.Contains('Click="Change_Click"') -and $introText.Contains('AutomationProperties.Name="{CustomResource PhoneNumberChange}"') -and $introText.Contains('ToolTipService.ToolTip="{CustomResource PhoneNumberChange}"') -and $introText.Contains('MinHeight="{StaticResource AmugramMobileRowMinimum}"')) 'The pinned change-phone action lost accessible naming or mobile touch size.'

$changeHandlerMatch = [regex]::Match($introCode, '(?s)private\s+async\s+void\s+Change_Click\s*\([^)]*\)\s*\{(?<body>.*?)\n\s*\}')
Assert-That ($changeHandlerMatch.Success) 'The phone-change confirmation handler is missing.'
$changeHandler = $changeHandlerMatch.Groups['body'].Value
$confirmationIndex = $changeHandler.IndexOf('MessagePopup.ShowAsync(Strings.Resources.PhoneNumberAlert', [StringComparison]::Ordinal)
$primaryIndex = $changeHandler.IndexOf('if (confirm == ContentDialogResult.Primary)', [StringComparison]::Ordinal)
$navigateIndex = $changeHandler.IndexOf('Frame.Navigate(typeof(SettingsPhonePage))', [StringComparison]::Ordinal)
$backStackIndex = $changeHandler.IndexOf('Frame.BackStack.Remove(Frame.BackStack.Last())', [StringComparison]::Ordinal)
Assert-That ($confirmationIndex -ge 0 -and $primaryIndex -gt $confirmationIndex -and $navigateIndex -gt $primaryIndex -and $backStackIndex -gt $navigateIndex) 'Phone-number confirmation must precede navigation and stack cleanup.'
Assert-That ([regex]::Matches($changeHandler, 'Frame\.Navigate\(typeof\(SettingsPhonePage\)\)').Count -eq 1 -and $changeHandler -match 'if\s*\(confirm\s*==\s*ContentDialogResult\.Primary\)\s*\{\s*Frame\.Navigate\(typeof\(SettingsPhonePage\)\);') 'Cancel/secondary confirmation must leave the user on the intro page.'
Assert-That ($changeHandler.Contains('Strings.Resources.OK') -and $changeHandler.Contains('Strings.Resources.Cancel')) 'The confirmation must retain explicit localized OK and Cancel choices.'

Assert-That ($phoneText.Contains('InputScope="TelephoneNumber"') -and $phoneText.Contains('BringIntoViewOnFocusChange="True"') -and $phoneText.Contains('Text="{x:Bind ViewModel.PhoneNumber, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"')) 'The routed phone form lost telephone input, keyboard-safe scrolling, or its existing binding.'
Assert-That ($phoneText.Contains('SelectionChanged="Countries_SelectionChanged"') -and $phoneText.Contains('Loaded="OnLoaded"') -and $phoneText.Contains('Command="{x:Bind ViewModel.SendCommand}"')) 'Country selection, focus initialization, or submit command changed.'
Assert-That ($phoneCode.Contains('PrimaryInput.Focus(FocusState.Keyboard)') -and $phoneCode.Contains('ViewModel.SendCommand.Execute(sender)')) 'Phone form keyboard focus or Enter submission behavior changed.'

foreach ($culture in @('ru', 'en')) {
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    foreach ($key in @('ChangePhoneNumber', 'ChangePhoneNumberInfo', 'PhoneNumberChangeTitle', 'PhoneNumberHelp', 'PhoneNumberChange', 'PhoneNumberAlert')) {
        Assert-That ($null -ne $resources.SelectSingleNode("/root/data[@name='$key']")) "Missing $culture localized resource '$key' for the phone-change flow."
    }
}

$platformMin = [regex]::Match($projectText, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected the Windows 10 Mobile 15063 minimum, found '$platformMin'."
Assert-That (-not $introText.Contains('NavigationView') -and -not $settingsText.Contains('NavigationView')) 'A UI control outside the supported Windows 10 Mobile 15063 baseline was introduced.'

'PASS: Settings phone entry, localized mobile intro, confirmation/cancel route, phone form input/focus, Back and API 15063 preflight ({0} assertions). Source-only; no route, TDLib request, account/phone change, build or install executed.' -f $script:checks
