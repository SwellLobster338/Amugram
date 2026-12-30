$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$xamlPath = Join-Path $repoRoot 'Amugram\Amugram\Views\SignIn\SignInPage.xaml'
$codeBehindPath = Join-Path $repoRoot 'Amugram\Amugram\Views\SignIn\SignInPage.xaml.cs'
$projectPath = Join-Path $repoRoot 'Amugram\Amugram\Amugram.csproj'
$tokensPath = Join-Path $repoRoot 'Amugram\Amugram\Themes\AmugramMobileTokens.xaml'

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
    $value = $node.GetAttribute('MinHeight')
    $height = 0.0
    $parsed = [double]::TryParse($value, [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$height)
    Require ($parsed -and $height -ge $minimum) "$name must have a declared touch height of at least $minimum px (found '$value')."
}

$xamlText = [IO.File]::ReadAllText($xamlPath)
$codeBehind = [IO.File]::ReadAllText($codeBehindPath)
$project = [IO.File]::ReadAllText($projectPath)
$tokensText = [IO.File]::ReadAllText($tokensPath)
$xaml = Read-XmlDocument $xamlPath
$xamlNs = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$xamlNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

Require ($xaml.DocumentElement.LocalName -eq 'Page') 'SignInPage root must remain a UWP Page.'
Require ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.SignIn.SignInPage') 'Sign-in Page class changed.'
Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The project no longer targets Windows 10 Mobile 15063.'
Require ($xamlText -notmatch 'Microsoft\.UI\.Xaml|muxc:|NavigationView|TeachingTip|MicaBackdrop') 'SignInPage references a control or API outside the Windows 10 Mobile UWP baseline.'

$namedElements = $xaml.SelectNodes('//*[@x:Name]', $xamlNs)
$named = @{}
foreach ($element in $namedElements) {
    $name = Get-Name $element
    Require (-not $named.ContainsKey($name)) "Duplicate x:Name '$name'."
    $named[$name] = $element
}

$requiredNames = @(
    'Diagnostics', 'PrimaryInput', 'PhoneLoadingText', 'PhoneErrorText',
    'PhonePanel', 'TokenPanel', 'LoadingVisualization', 'Token', 'Switch2',
    'Logo2Panel', 'Logo2', 'PhonePanelScrollViewer', 'TokenPanelScrollViewer', 'ProxyButton',
    'PhoneInnerPanel', 'TokenInnerPanel', 'PhoneEntryCard', 'CountryPicker',
    'NextButton', 'PhoneProgress', 'QrCard', 'Logo1Panel', 'Logo1', 'TitleLabel'
)
foreach ($name in $requiredNames) {
    Require ($named.ContainsKey($name)) "Required control name '$name' was removed."
}

$requiredBindings = @(
    'ViewModel.Countries', 'ViewModel.SelectedCountry', 'ViewModel.PhoneNumber',
    'ViewModel.SendCommand', 'ViewModel.ProxyCommand',
    'ViewModel.IsLoading', 'ViewModel.Token'
)
foreach ($binding in $requiredBindings) {
    Require ($xamlText.Contains($binding)) "Required sign-in binding '$binding' is missing."
}
Require ($named['PrimaryInput'].GetAttribute('Text') -match 'ViewModel\.PhoneNumber, Mode=TwoWay') 'Phone number must continue to update the existing view-model property.'
Require ($named['PrimaryInput'].GetAttribute('Country') -match 'ViewModel\.SelectedCountry, Mode=TwoWay') 'PhoneTextBox country synchronization changed.'
Require ($named['PrimaryInput'].GetAttribute('Padding') -eq '4,0,4,0') 'Phone content must retain a small inset from the input border.'
Require ($named['PrimaryInput'].GetAttribute('TextAlignment') -eq 'Left' -and $named['PrimaryInput'].GetAttribute('VerticalContentAlignment') -eq 'Center') 'The phone code and number must start from the left edge and remain vertically centered inside the input field.'
Require ($named['CountryPicker'].GetAttribute('SelectedItem') -match 'ViewModel\.SelectedCountry, Mode=TwoWay') 'Country selection must remain two-way bound.'
Require ($named['NextButton'].GetAttribute('Command') -match 'ViewModel\.SendCommand') 'Primary action no longer invokes the existing SendCommand.'
Require ($null -eq $named['Switch2'].Attributes['Command'] -and $named['Switch2'].LocalName -eq 'Button') 'QR sign-in must remain a directly hit-testable button.'

$eventBindings = @(
    @{ Element = $xaml.DocumentElement; Attribute = 'Loaded'; Handler = 'OnLoaded' },
    @{ Element = $named['CountryPicker']; Attribute = 'SelectionChanged'; Handler = 'Countries_SelectionChanged' },
    @{ Element = $named['PrimaryInput']; Attribute = 'KeyDown'; Handler = 'PhoneNumber_KeyDown' },
    @{ Element = $named['PrimaryInput']; Attribute = 'TextChanged'; Handler = 'PhoneNumber_TextChanged' }
)
foreach ($binding in $eventBindings) {
    Require ($binding.Element.GetAttribute($binding.Attribute) -eq $binding.Handler) "Expected $($binding.Attribute)='$($binding.Handler)' on the sign-in control."
}
foreach ($handler in @('OnLoaded', 'OnPagePointerPressed', 'Countries_SelectionChanged', 'PhoneNumber_KeyDown', 'PhoneNumber_TextChanged', 'Diagnostics_Click', 'Switch1_Click')) {
    Require ($codeBehind -match "\b$([regex]::Escape($handler))\s*\(") "Code-behind handler '$handler' is missing."
}
Require ($codeBehind -match 'PrimaryInput\.Focus\(FocusState\.Keyboard\)') 'Phone input autofocus / keyboard focus behavior was removed.'
Require ($codeBehind -match 'VirtualKey\.Enter[\s\S]*?ViewModel\.SendCommand\.Execute\(null\)') 'Enter must continue to submit through the existing command.'
Require ($codeBehind -match 'ViewModel\.PreferPhone\s*=\s*true[\s\S]*?UpdateQrCodeMode\(QrCodeMode\.Secondary\)[\s\S]*?PrimaryInput\.Focus') 'Switching from QR login to phone must retain its existing route and focus behavior.'
Require ($codeBehind -match 'AddHandler\(UIElement\.PointerPressedEvent[\s\S]*?OnPagePointerPressed[\s\S]*?true\)[\s\S]*?private void OnPagePointerPressed[\s\S]*?bounds\.Contains\(point\)[\s\S]*?signin\.qr\.tap[\s\S]*?SwitchCommand\?\.Execute\(null\)') 'QR touch bounds must route pointer presses to the view-model command, even when child controls handle them.'
Require ($xaml.SelectSingleNode('//*[local-name()="BackButton"]') -ne $null) 'System back navigation control was removed.'
Require ($xamlText -match 'Click="Diagnostics_Click"') 'Diagnostics gesture handler was removed.'

Require ((Find-NamedAncestor $named['CountryPicker'] 'PhoneEntryCard') -ne $null) 'Country picker must remain grouped in the phone entry card.'
Require ((Find-NamedAncestor $named['PrimaryInput'] 'PhoneEntryCard') -ne $null) 'Phone input must remain grouped in the phone entry card.'
Require ((Find-NamedAncestor $named['CountryPicker'] 'PhonePanel') -ne $null) 'Country picker must remain in the phone sign-in panel.'
Require ((Find-NamedAncestor $named['PrimaryInput'] 'PhonePanelScrollViewer') -ne $null) 'Phone entry must be inside the scrollable, keyboard-safe layout.'
Require ((Find-NamedAncestor $named['NextButton'] 'PhonePanelScrollViewer') -ne $null) 'Primary action must remain reachable by scrolling while the keyboard is open.'
Require ((Find-NamedAncestor $named['NextButton'] 'PhonePanel') -ne $null) 'Primary action must remain in the phone sign-in panel.'

Require ($named['PhonePanelScrollViewer'].GetAttribute('HorizontalScrollMode') -eq 'Disabled') 'Phone panel must not allow horizontal scrolling.'
Require ($named['PhonePanelScrollViewer'].GetAttribute('VerticalScrollMode') -eq 'Auto') 'Phone panel must scroll vertically when the keyboard reduces the viewport.'
Require ($named['TokenPanelScrollViewer'].GetAttribute('HorizontalScrollMode') -eq 'Disabled') 'QR panel must not allow horizontal scrolling.'
Require ($named['PhonePanel'].GetAttribute('Padding') -match ',\s*(\d+(?:\.\d+)?)\s*$' -and [double]$Matches[1] -ge 80) 'Phone content needs bottom inset so the primary action can scroll clear of the keyboard and diagnostics.'
Require ($named['TokenPanel'].GetAttribute('Padding') -match ',\s*(\d+(?:\.\d+)?)\s*$' -and [double]$Matches[1] -ge 80) 'QR content needs a bottom inset above the system navigation area.'
Require ($named['PrimaryInput'].GetAttribute('InputScope') -eq 'TelephoneNumber') 'Phone keyboard input scope changed.'
Require ($named['PrimaryInput'].GetAttribute('IsTextPredictionEnabled') -eq 'False') 'Phone input prediction protection changed.'
$logoPath = $named['Logo2'].SelectSingleNode('./*[local-name()="Path"]')
$logoTransform = $logoPath.SelectSingleNode('./*[local-name()="Path.RenderTransform"]/*[local-name()="TranslateTransform"]')
Require ($null -ne $logoPath -and $logoPath.GetAttribute('Width') -eq '42' -and
    $logoPath.GetAttribute('Height') -eq '42' -and $logoPath.GetAttribute('Stretch') -eq 'Uniform' -and
    $logoPath.GetAttribute('HorizontalAlignment') -eq 'Center' -and $logoPath.GetAttribute('VerticalAlignment') -eq 'Center' -and
    $null -ne $logoTransform -and $logoTransform.GetAttribute('X') -eq '-4') 'The sign-in plane must compensate its measured right-heavy visual mass while staying in a centered logo layout.'
Require ($named['PhoneErrorText'].GetAttribute('Visibility') -eq 'Collapsed') 'Phone error message must remain hidden before a validation failure.'

Require-TouchHeight $named['CountryPicker'] 'Country picker' 44
Require-TouchHeight $named['PrimaryInput'] 'Phone input' 44
Require-TouchHeight $named['NextButton'] 'Primary action' 44
$qrSwitch = $xaml.SelectSingleNode('//*[local-name()="HyperlinkButton" and @Click="Switch1_Click"]')
Require ($null -ne $qrSwitch) 'The QR-to-phone fallback action is missing.'
Require-TouchHeight $qrSwitch 'QR-to-phone action' 44
$proxy = $xaml.SelectSingleNode('//*[local-name()="HyperlinkButton" and contains(@Command,"ViewModel.ProxyCommand")]')
Require ($null -ne $proxy) 'Proxy settings shortcut is missing.'
Require-TouchHeight $proxy 'Proxy settings shortcut' 44

Require ($named['Token'].GetAttribute('Text') -match 'ViewModel\.Token, Mode=OneWay') 'QR token must remain bound to the live view-model value.'
Require ($named['Token'].GetAttribute('Foreground') -eq 'Black' -and $named['Token'].GetAttribute('Background') -eq 'White') 'QR code contrast must remain readable across themes.'
Require ([double]$named['Token'].GetAttribute('Width') -ge 220 -and [double]$named['Token'].GetAttribute('Height') -ge 220) 'QR code is below its existing scan-friendly size.'
Require ($named['TokenPanel'].GetAttribute('Visibility') -eq 'Collapsed') 'QR panel must remain hidden until the existing authorization state selects it.'
Require ($named['TokenPanelScrollViewer'].GetAttribute('Visibility') -eq 'Collapsed') 'The QR overlay must not intercept taps while phone entry is active.'
Require ($named['PhoneLoadingText'].GetAttribute('Visibility') -match 'ViewModel\.IsLoading, Mode=OneWay, Converter=\{StaticResource BooleanToVisibilityConverter\}') 'Connection status visibility must follow the same observable state as the phone progress indicator.'
Require ($named['PhoneProgress'].GetAttribute('IsIndeterminate') -match 'ViewModel\.IsLoading, Mode=OneWay') 'Phone progress indicator must remain bound to the observable loading state.'
Require ($codeBehind -match 'QrCodeMode\.Secondary[\s\S]*?TokenPanelScrollViewer\.Visibility\s*=\s*Visibility\.Collapsed[\s\S]*?QrCodeMode\.Primary[\s\S]*?TokenPanelScrollViewer\.Visibility\s*=\s*Visibility\.Visible') 'The QR overlay must only be active in QR mode.'
Require ($codeBehind -match 'QrCodeMode\.Secondary[\s\S]*?ProxyButton\.Visibility\s*=\s*Visibility\.Visible[\s\S]*?QrCodeMode\.Primary[\s\S]*?ProxyButton\.Visibility\s*=\s*Visibility\.Collapsed') 'Proxy settings must not overlap the QR title.'
Require ($codeBehind -match 'QrCodeMode\.Disabled \|\| mode == QrCodeMode\.Secondary[\s\S]*?ViewModel\.IsLoading\s*=\s*false') 'Entering a usable phone-entry auth state must clear the stale initialization spinner.'
Require ($codeBehind -notmatch 'PhoneLoadingText\.Visibility\s*=') 'Connection status visibility must have one source of truth in its loading-state binding.'
$qrLogo = $xaml.SelectSingleNode('//*[local-name()="Border" and @*[local-name()="Name" and .="Logo1"]]/*[local-name()="Path"]')
Require ($null -ne $qrLogo -and $qrLogo.GetAttribute('Width') -eq '22' -and $qrLogo.GetAttribute('Height') -eq '22' -and $qrLogo.GetAttribute('HorizontalAlignment') -eq 'Center' -and $qrLogo.GetAttribute('VerticalAlignment') -eq 'Center') 'The QR mark must fit inside and align to the center of its circle.'

$resourceMatches = [regex]::Matches($xamlText, '\{CustomResource\s+([^}\s]+)\s*\}')
$resourceKeys = @($resourceMatches | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
foreach ($language in @('en', 'ru')) {
    $resourceRoot = Join-Path $repoRoot "Amugram\Amugram\Strings\$language"
    $mainResources = Read-XmlDocument (Join-Path $resourceRoot 'Resources.resw')
    $additionalResources = Read-XmlDocument (Join-Path $resourceRoot 'Additional.resw')
    $mainKeys = @($mainResources.SelectNodes('//*[local-name()="data"]') | ForEach-Object { $_.GetAttribute('name') })
    $additionalKeys = @($additionalResources.SelectNodes('//*[local-name()="data"]') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($resource in $resourceKeys) {
        if ($resource.StartsWith('Additional.')) {
            $key = $resource.Substring('Additional.'.Length)
            Require ($additionalKeys -contains $key) "Localization ${language}:Additional.$key is missing."
        }
        else {
            Require ($mainKeys -contains $resource) "Localization ${language}:$resource is missing."
        }
    }
}

$tokenNames = @([regex]::Matches($tokensText, 'x:Key="(AmugramMobile[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value })
$usedTokens = @([regex]::Matches($xamlText, '\{StaticResource\s+(AmugramMobile[A-Za-z0-9_]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
foreach ($token in $usedTokens) {
    Require ($tokenNames -contains $token) "Shared mobile token '$token' is not defined."
}

Write-Output 'PASS: SignInPage UWP XML, 15063 target, localized resources, shared tokens, bindings, handlers, phone/QR navigation hooks, keyboard-safe scrolling layout, accessibility labels, touch targets, and QR contrast passed source checks.'
Write-Output 'SOURCE-ONLY: No application build, installation, account, or network authentication was performed.'
