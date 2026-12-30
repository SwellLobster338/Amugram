$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $app 'Views/SignIn/SignInSentCodePage.xaml'
$codePath = Join-Path $app 'Views/SignIn/SignInSentCodePage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/SignIn/SignInSentCodeViewModel.cs'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'

$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$page = New-Object System.Xml.XmlDocument
$page.XmlResolver = $null
$page.LoadXml($pageText)
$ns = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$xamlTokens = New-Object System.Xml.XmlDocument
$xamlTokens.XmlResolver = $null
$xamlTokens.LoadXml($tokens)

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$text, [string]$value, [string]$message) {
    Require $text.Contains($value) $message
}

function Get-XamlName([System.Xml.XmlNode]$node) {
    if ($null -eq $node) { return '' }
    return $node.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml')
}

function Get-NamedNode([string]$name) {
    return $page.SelectSingleNode("//*[@x:Name='$name']", $ns)
}

function Find-NamedAncestor([System.Xml.XmlNode]$node, [string]$name) {
    while ($null -ne $node) {
        if ((Get-XamlName $node) -eq $name) { return $node }
        $node = $node.ParentNode
    }
    return $null
}

function Get-TokenNumber([string]$key) {
    $node = $xamlTokens.SelectSingleNode("//*[local-name()='Double' and @*[local-name()='Key']='$key']")
    if ($null -eq $node) { throw "Missing mobile double token $key." }
    return [double]::Parse($node.InnerText, [Globalization.CultureInfo]::InvariantCulture)
}

Require ($page.DocumentElement.LocalName -eq 'Page') 'Sent-code screen must remain a UWP Page.'
Require ($page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.SignIn.SignInSentCodePage') 'The generated sent-code page class changed.'
Require ($page.DocumentElement.GetAttribute('Loaded') -eq 'OnLoaded') 'Page load must continue to wire the code autofocus handler.'
Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The project no longer targets Windows 10 Mobile 15063.'
Require ($pageText -notmatch 'Microsoft\.UI\.Xaml|muxc:|NavigationView|TeachingTip|MicaBackdrop|<SwipeControl|<RefreshContainer|<ItemsRepeater') 'The page must remain within the Windows 10 Mobile UWP API baseline.'

$codeInput = Get-NamedNode 'PrimaryInput'
$next = Get-NamedNode 'NextButton'
$scroll = Get-NamedNode 'CodeScrollViewer'
$content = Get-NamedNode 'ContentPanel'
$title = Get-NamedNode 'TitleLabel'
$resend = $page.SelectSingleNode('//*[local-name()="HyperlinkButton"]')
$back = $page.SelectSingleNode('//*[local-name()="BackButton"]')
foreach ($named in @(@{Name='PrimaryInput';Node=$codeInput}, @{Name='NextButton';Node=$next}, @{Name='CodeScrollViewer';Node=$scroll}, @{Name='ContentPanel';Node=$content}, @{Name='TitleLabel';Node=$title})) {
    Require ($null -ne $named.Node) "Required control $($named.Name) was removed."
}
Require ($null -ne $resend) 'The code resend action was removed.'
Require ($null -ne $back) 'System back navigation control was removed.'
Require ((Find-NamedAncestor $codeInput 'CodeScrollViewer') -ne $null) 'The code input must remain in the keyboard-safe scroll area.'
Require ((Find-NamedAncestor $next 'CodeScrollViewer') -ne $null) 'The primary submit action must remain reachable through keyboard-safe scrolling.'
Require ((Find-NamedAncestor $resend 'CodeScrollViewer') -ne $null) 'The resend action must remain reachable through keyboard-safe scrolling.'
Require ($back.GetAttribute('Grid.Row') -eq '0' -and $back.GetAttribute('TabIndex') -eq '0') 'Back navigation must remain available first in the tab order.'
Contains $pageText '<RowDefinition Height="48"/>' 'Back navigation must retain a 48px portrait touch row.'

# Keep the exact live code/channel, resend timer, submission, loading, error,
# and localized UI contracts intact.
Require ($codeInput.GetAttribute('Text') -match 'ViewModel\.PhoneCode, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged') 'The entered code must remain two-way bound to PhoneCode.'
Require ($pageText -match 'TextBlockHelper\.Markdown="\{x:Bind ConvertType\(ViewModel\.CodeInfo\), Mode=OneWay, FallbackValue=\x27\x27\}"') 'The TDLib delivery details must remain bound through ConvertType(CodeInfo).'
Require ($next.GetAttribute('Command') -match 'ViewModel\.SendCommand') 'The primary action must still submit through SendCommand.'
Require ($resend.GetAttribute('Command') -match 'ViewModel\.ResendCommand') 'The resend action must still use ResendCommand.'
Require ($resend.GetAttribute('Visibility') -match 'ViewModel\.CodeInfo\.NextType') 'The resend action must remain controlled by the live NextType countdown state.'
Require ($pageText -match 'IsIndeterminate="\{x:Bind ViewModel\.IsLoading, Mode=OneWay\}"') 'The loading indicator must remain bound to the existing request state.'
Require ($code -match 'case "SENT_CODE_INVALID":\s*VisualUtilities\.ShakeView\(PrimaryInput\);') 'Invalid-code feedback must keep targeting the code field.'
Require ($code -match 'PrimaryInput\.Focus\(FocusState\.Keyboard\);') 'The code field must keep opening with keyboard focus.'
Require ($codeInput.GetAttribute('HorizontalContentAlignment') -eq 'Center' -and $codeInput.GetAttribute('TextAlignment') -eq 'Center') 'The verification code must remain visually centered.'
Require ($code -match 'case AuthenticationCodeTypeTelegramMessage') 'Telegram-delivered codes must keep their existing delivery description.'
Require ($code -match 'case AuthenticationCodeTypeSms') 'SMS-delivered codes must keep their existing delivery description.'
Contains $code 'PhoneNumber.Format(codeInfo.PhoneNumber)' 'The displayed delivery details must keep formatting the actual phone number.'
Contains $code 'Strings.Resources.SentAppCode' 'Telegram code instructions must remain localized.'
Contains $code 'Strings.Resources.SentSmsCode' 'SMS code instructions must remain localized.'

# The resend surface remains wired to the existing VM lifecycle, which owns
# countdown state, call/SMS fallback and safe retry/error handling.
Contains $viewModel '_codeInfo.NextType == null' 'Resend must remain unavailable when TDLib has no next code method.'
Contains $viewModel 'is AuthorizationStateWaitCode waitCode' 'The code delivery state must continue to be loaded from TDLib on navigation.'
Contains $viewModel 'new ResendAuthenticationCode(new ResendCodeReasonUserRequest())' 'The same TDLib resend request must be used.'
Contains $viewModel 'new CheckAuthenticationCode(_phoneCode)' 'The entered code must keep using the same TDLib check request.'
Contains $viewModel 'if (_phoneCode.Length == length)' 'The existing length-based automatic code submission must remain.'
Contains $viewModel 'NavigationService.GoBack();' 'Expired/invalid authorization codes must retain the existing back-navigation behavior.'
Contains $viewModel 'NavigationService.Frame.ForwardStack.Clear();' 'Invalid-code recovery must continue clearing the stale forward route.'
Contains $viewModel 'SendCommand = new RelayCommand(SendExecute, () => !IsLoading)' 'The send action must continue disabling while a request is active.'
Contains $viewModel 'ResendCommand = new RelayCommand(ResendExecute, () => !IsLoading)' 'The resend action must continue disabling while a request is active.'

# All interactive controls remain at least 44 effective pixels high using the
# shared size token; the code field and primary action exceed it directly.
$touchMinimum = Get-TokenNumber 'AmugramMobileTouchPreferred'
Require ($touchMinimum -ge 44) 'Shared preferred touch size must remain at least 44px.'
Require ([double]::Parse($codeInput.GetAttribute('Height'), [Globalization.CultureInfo]::InvariantCulture) -ge 44) 'The code entry target must remain at least 44px high.'
Require ([double]::Parse($next.GetAttribute('Height'), [Globalization.CultureInfo]::InvariantCulture) -ge 44) 'The submit target must remain at least 44px high.'
foreach ($node in @($next, $resend)) {
    Require ($node.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}') 'Primary/resend actions must use the shared touch-target token.'
}
$tokenKeys = @($xamlTokens.SelectNodes('//*[@*[local-name()="Key"]]') | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($key in @('AmugramMobileCanvasBrush', 'AmugramMobileSurfaceCardStyle', 'AmugramMobileTitleTextStyle', 'AmugramMobileSecondaryTextStyle', 'AmugramMobileTypeTitle', 'AmugramMobileButtonPadding')) {
    Require ($tokenKeys -contains $key) "The shared mobile resource $key must exist."
    Contains $pageText $key "The sent-code redesign must use shared resource $key."
}

# Verify every localized XAML resource in both shipped languages and the
# dynamic app/SMS code-description resources used by code-behind.
$keys = @()
foreach ($match in [regex]::Matches($pageText, '\{CustomResource\s+([^}\s]+)\s*\}')) {
    $keys += $match.Groups[1].Value
}
$keys += @('SentAppCode', 'SentSmsCode', 'InvalidPhoneNumber', 'InvalidCode', 'CodeExpired', 'FloodWait', 'FloodWaitTime', 'ErrorOccurred')
$keys = @($keys | Select-Object -Unique)
foreach ($language in @('en', 'ru')) {
    $resourcePath = Join-Path $app "Strings/$language/Resources.resw"
    $resources = New-Object System.Xml.XmlDocument
    $resources.XmlResolver = $null
    $resources.Load((Resolve-Path $resourcePath))
    foreach ($key in $keys) {
        $entries = $resources.SelectNodes("//*[local-name()='data' and @name='$key']")
        Require ($entries.Count -eq 1 -and -not [string]::IsNullOrWhiteSpace($entries[0].SelectSingleNode("*[local-name()='value']").InnerText)) "$language resource $key must exist exactly once with text."
    }
}

'PASS: SignInSentCodePage XAML, live code/delivery and resend bindings, focus/scroll, error/loading, touch targets, RU/EN resources and 15063 target.'
