$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$appRoot = Join-Path $repoRoot 'Amugram\Amugram'
$pagePath = Join-Path $appRoot 'Views\Users\UserCreatePage.xaml'
$codeBehindPath = Join-Path $appRoot 'Views\Users\UserCreatePage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels\Users\UserCreateViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appResourcesPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes\AmugramMobileTokens.xaml'
$headerTemplatePath = Join-Path $appRoot 'Themes\Generic.xaml'
$buttonStylesPath = Join-Path $appRoot 'Common\CommonStyles.xaml'
$navigationPath = Join-Path $appRoot 'Views\MainPage.xaml.cs'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Read-XmlDocument([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.Load($path)
    return $document
}

function Get-Name([System.Xml.XmlNode]$node) {
    if ($null -eq $node -or $node.NodeType -ne [System.Xml.XmlNodeType]::Element) { return '' }
    return $node.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml')
}

function Find-NamedAncestor([System.Xml.XmlNode]$node, [string]$name) {
    while ($null -ne $node) {
        if ((Get-Name $node) -eq $name) { return $node }
        $node = $node.ParentNode
    }
    return $null
}

function Require-TouchHeight([System.Xml.XmlNode]$node, [string]$name, [double]$minimum) {
    $height = 0.0
    $parsed = [double]::TryParse($node.GetAttribute('MinHeight'), [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$height)
    Require ($parsed -and $height -ge $minimum) "$name must declare a touch height of at least $minimum px."
}

$pageText = [IO.File]::ReadAllText($pagePath)
$codeBehind = [IO.File]::ReadAllText($codeBehindPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$project = [IO.File]::ReadAllText($projectPath)
$appResources = [IO.File]::ReadAllText($appResourcesPath)
$tokens = [IO.File]::ReadAllText($tokensPath)
$headerTemplate = [IO.File]::ReadAllText($headerTemplatePath)
$buttonStyles = [IO.File]::ReadAllText($buttonStylesPath)
$navigation = [IO.File]::ReadAllText($navigationPath)
$page = Read-XmlDocument $pagePath

Require ($page.DocumentElement.LocalName -eq 'HostedPage') 'UserCreatePage must remain a HostedPage so its header and back route are retained.'
Require ($page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Users.UserCreatePage') 'UserCreatePage class changed.'
Require ($codeBehind -match 'class UserCreatePage\s*:\s*HostedPage') 'UserCreatePage code-behind is no longer hosted in the existing navigation shell.'
Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The app target no longer includes Windows 10 Mobile 15063.'
Require ($pageText -notmatch 'Microsoft\.UI\.Xaml|muxc:|NavigationView|TeachingTip|MicaBackdrop') 'The page references an API outside the UWP 15063-compatible surface.'

$header = $page.SelectSingleNode('/*[local-name()="HostedPage"]/*[local-name()="HostedPage.Header"]/*[local-name()="ButtonPageHeader"]')
Require ($null -ne $header) 'HostedPage header with its existing submit and back controls was removed.'
Require ($header.GetAttribute('Command') -match 'ViewModel\.SendCommand') 'Header submit action no longer invokes the existing SendCommand.'
Require ($header.GetAttribute('Text') -match 'AddContactTitle') 'Header title must remain localized.'
Require ($header.GetAttribute('Glyph') -eq '&#xE10B;' -or $header.GetAttribute('Glyph') -eq [char]0xE10B) 'Header submit glyph changed.'
Require ($header.GetAttribute('CommandToolTip') -match 'AddContactTitle') 'Header submit action needs a localized accessible name.'
Require ($headerTemplate -match '<local:BackButton[\s\S]*?Visibility="\{TemplateBinding BackVisibility\}"') 'The hosted page header no longer renders its normal Back route.'
Require ($navigation -match 'Navigate\(typeof\(UserCreatePage\)\)') 'The existing navigation entry to contact creation is missing.'

$namespaceManager = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$namespaceManager.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$namedElements = $page.SelectNodes('//*[@x:Name]', $namespaceManager)
$named = @{}
foreach ($element in $namedElements) {
    $name = Get-Name $element
    Require (-not $named.ContainsKey($name)) "Duplicate x:Name '$name'."
    $named[$name] = $element
}
foreach ($name in @('ContactFormScrollViewer', 'ContentPanel', 'NameCard', 'Photo', 'FirstName', 'LastName', 'PhoneCard', 'CountryPicker', 'PrimaryInput')) {
    Require ($named.ContainsKey($name)) "Required contact-form control '$name' is missing."
}

Require ($named['FirstName'].LocalName -eq 'TextBox') 'First name input control changed.'
Require ($named['FirstName'].GetAttribute('Text') -match 'ViewModel\.FirstName, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged') 'First-name binding or update behavior changed.'
Require ($named['LastName'].GetAttribute('Text') -match 'ViewModel\.LastName, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged') 'Last-name binding or update behavior changed.'
Require ($named['PrimaryInput'].LocalName -eq 'PhoneTextBox') 'Phone number must continue using the project PhoneTextBox.'
Require ($named['PrimaryInput'].GetAttribute('Text') -match 'ViewModel\.PhoneNumber, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged') 'Phone binding or update behavior changed.'
Require ($named['PrimaryInput'].GetAttribute('Country') -match 'ViewModel\.SelectedCountry, Mode=TwoWay') 'PhoneTextBox country synchronization changed.'
Require ($named['CountryPicker'].GetAttribute('ItemsSource') -match 'ViewModel\.Countries') 'Country list binding changed.'
Require ($named['CountryPicker'].GetAttribute('SelectedItem') -match 'ViewModel\.SelectedCountry, Mode=TwoWay') 'Country picker selection binding changed.'
Require ($named['FirstName'].GetAttribute('MaxLength') -match 'UserFirstNameMaxLength') 'First-name length limit was removed.'
Require ($named['LastName'].GetAttribute('MaxLength') -match 'UserLastNameMaxLength') 'Last-name length limit was removed.'
Require ($named['FirstName'].GetAttribute('Loaded') -eq 'FirstName_Loaded') 'Initial focus handler moved or was removed.'
Require ($codeBehind -match 'FirstName_Loaded[\s\S]*?FirstName\.Focus\(FocusState\.Keyboard\)') 'Initial focus / soft-keyboard behavior changed.'
Require ($pageText -match 'ConvertPhoto\(ViewModel\.FirstName, ViewModel\.LastName\), Mode=OneWay') 'Live contact avatar preview binding changed.'
Require ($codeBehind -match 'ConvertPhoto\(string firstName, string lastName\)') 'Avatar preview converter is missing.'
Require ($named['CountryPicker'].GetAttribute('PlaceholderText') -match 'ChooseCountry') 'Localized country picker label changed.'
Require ($named['PrimaryInput'].GetAttribute('InputScope') -eq 'TelephoneNumber') 'Phone-number keyboard input scope changed.'
Require ($named['PrimaryInput'].GetAttribute('IsTextPredictionEnabled') -eq 'False') 'Phone-number prediction privacy behavior changed.'
Require ($named['PrimaryInput'].GetAttribute('PlaceholderText') -match 'Phone') 'Localized phone label changed.'
Require ($named['PrimaryInput'].GetAttribute('AutomationProperties.Name') -match 'Phone') 'Phone input accessibility label changed.'
Require ($named['FirstName'].GetAttribute('AutomationProperties.Name') -match 'FirstName') 'First-name accessibility label changed.'
Require ($named['LastName'].GetAttribute('AutomationProperties.Name') -match 'LastName') 'Last-name accessibility label changed.'
Require ($named['CountryPicker'].GetAttribute('AutomationProperties.Name') -match 'ChooseCountry') 'Country picker accessibility label changed.'

Require ((Find-NamedAncestor $named['FirstName'] 'NameCard') -ne $null) 'First name must stay grouped with the contact identity preview.'
Require ((Find-NamedAncestor $named['LastName'] 'NameCard') -ne $null) 'Last name must stay grouped with the contact identity preview.'
Require ((Find-NamedAncestor $named['Photo'] 'NameCard') -ne $null) 'Avatar preview must stay grouped with the contact identity fields.'
Require ((Find-NamedAncestor $named['CountryPicker'] 'PhoneCard') -ne $null) 'Country selection must stay grouped with the phone field.'
Require ((Find-NamedAncestor $named['PrimaryInput'] 'PhoneCard') -ne $null) 'Phone field must stay grouped with the selected country.'
Require ((Find-NamedAncestor $named['FirstName'] 'ContactFormScrollViewer') -ne $null) 'Name fields must scroll with the form while the keyboard is open.'
Require ((Find-NamedAncestor $named['PrimaryInput'] 'ContactFormScrollViewer') -ne $null) 'Phone field must remain in the scrollable portrait layout.'
Require ($named['ContactFormScrollViewer'].GetAttribute('VerticalScrollMode') -eq 'Auto') 'Form must scroll vertically on a compact device.'
Require ($named['ContactFormScrollViewer'].GetAttribute('HorizontalScrollMode') -eq 'Disabled') 'Form must not scroll horizontally on a compact device.'
Require ($named['ContactFormScrollViewer'].GetAttribute('BringIntoViewOnFocusChange') -eq 'True') 'Focused fields must be brought into view after the soft keyboard appears.'
foreach ($control in @('FirstName', 'LastName', 'CountryPicker', 'PrimaryInput')) {
    Require-TouchHeight $named[$control] $control 44
}

foreach ($key in @('AddContactTitle', 'FirstName', 'LastName', 'ChooseCountry', 'Phone')) {
    foreach ($language in @('en', 'ru')) {
        $resourceFile = Join-Path $appRoot "Strings\$language\Resources.resw"
        $resources = Read-XmlDocument $resourceFile
        $keys = @($resources.SelectNodes('//*[local-name()="data"]') | ForEach-Object { $_.GetAttribute('name') })
        Require ($keys -contains $key) "Missing $language localization for $key."
    }
}

foreach ($key in @('UserFirstNameMaxLength', 'UserLastNameMaxLength')) {
    Require ($appResources -match "x:Key=`"$key`"") "Existing validation limit resource '$key' is missing."
}
$tokenNames = @([regex]::Matches($tokens, 'x:Key="(AmugramMobile[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value })
$usedTokens = @([regex]::Matches($pageText, '\{StaticResource\s+(AmugramMobile[A-Za-z0-9_]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
foreach ($token in $usedTokens) {
    Require ($tokenNames -contains $token) "Undefined shared mobile token '$token'."
}

Require ($viewModel -match 'SendCommand = new RelayCommand\(SendExecute, \(\) => !string\.IsNullOrEmpty\(_firstName\) && !string\.IsNullOrEmpty\(_phoneNumber\)\)') 'Existing required-name/phone validation changed.'
Require ($viewModel -match 'new ImportContacts\(new\[\] \{ new Telegram\.Td\.Api\.ImportedContact') 'The original contact submission route changed.'
Require ($viewModel -match 'new CreatePrivateChat\(imported\.UserIds\[0\], false\)') 'The post-import chat route changed.'
Require ($viewModel -match 'NavigationService\.NavigateToChat\(chat\)') 'The successful contact route no longer opens the existing private chat.'
Require ($viewModel -match 'MessagePopup\.ShowAsync\(Strings\.Resources\.ContactNotRegistered') 'The existing unregistered-contact error and invite flow changed.'
Require ($viewModel -match 'IsLoading = false;') 'Existing page-entry loading state reset was removed.'

Write-Output 'PASS: UserCreatePage UWP XML, API 15063 target, localized form labels, required/optional validation, name/avatar/phone/country bindings, focus/SIP, header submit and Back route, scroll-safe touch targets, and existing contact success/error routes passed source checks.'
Write-Output 'SOURCE-ONLY: This test reads source and resources only; it did not invoke SendCommand, import a contact, open a chat, or perform any TDLib/network action.'
