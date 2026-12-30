$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$projectRoot = Join-Path $repoRoot 'Amugram\Amugram'
$passwordPath = Join-Path $projectRoot 'Views\SignIn\SignInPasswordPage.xaml'
$recoveryPath = Join-Path $projectRoot 'Views\SignIn\SignInRecoveryPage.xaml'
$passwordCodePath = Join-Path $projectRoot 'Views\SignIn\SignInPasswordPage.xaml.cs'
$recoveryCodePath = Join-Path $projectRoot 'Views\SignIn\SignInRecoveryPage.xaml.cs'
$passwordVmPath = Join-Path $projectRoot 'ViewModels\SignIn\SignInPasswordViewModel.cs'
$recoveryVmPath = Join-Path $projectRoot 'ViewModels\SignIn\SignInRecoveryViewModel.cs'
$projectPath = Join-Path $projectRoot 'Amugram.csproj'
$tokensPath = Join-Path $projectRoot 'Themes\AmugramMobileTokens.xaml'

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

function Require-BottomPadding([System.Xml.XmlNode]$node, [string]$name) {
    $parts = @($node.GetAttribute('Padding') -split ',')
    Require ($parts.Count -eq 4) "$name must retain an explicit four-sided scroll inset."
    $bottom = 0.0
    $parsed = [double]::TryParse($parts[3].Trim(), [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$bottom)
    Require ($parsed -and $bottom -ge 80) "$name needs at least 80 px bottom space for keyboard-safe scrolling."
}

$passwordText = [IO.File]::ReadAllText($passwordPath)
$recoveryText = [IO.File]::ReadAllText($recoveryPath)
$passwordCode = [IO.File]::ReadAllText($passwordCodePath)
$recoveryCode = [IO.File]::ReadAllText($recoveryCodePath)
$passwordVm = [IO.File]::ReadAllText($passwordVmPath)
$recoveryVm = [IO.File]::ReadAllText($recoveryVmPath)
$project = [IO.File]::ReadAllText($projectPath)
$tokensText = [IO.File]::ReadAllText($tokensPath)

Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The app target no longer includes Windows 10 Mobile 15063.'
Require ($passwordText -notmatch 'Microsoft\.UI\.Xaml|muxc:|NavigationView|TeachingTip|MicaBackdrop') 'The password page references an API outside the UWP 15063-compatible surface.'
Require ($recoveryText -notmatch 'Microsoft\.UI\.Xaml|muxc:|NavigationView|TeachingTip|MicaBackdrop') 'The recovery page references an API outside the UWP 15063-compatible surface.'

$password = Read-XmlDocument $passwordPath
$recovery = Read-XmlDocument $recoveryPath
$xamlNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

function Get-NamedElements([System.Xml.XmlDocument]$document) {
    $namespaceManager = New-Object System.Xml.XmlNamespaceManager($document.NameTable)
    $namespaceManager.AddNamespace('x', $xamlNamespace)
    $elements = $document.SelectNodes('//*[@x:Name]', $namespaceManager)
    $result = @{}
    foreach ($element in $elements) {
        $name = Get-Name $element
        Require (-not $result.ContainsKey($name)) "Duplicate x:Name '$name' in $($document.DocumentElement.GetAttribute('Class', $xamlNamespace))."
        $result[$name] = $element
    }
    return $result
}

$passwordNames = Get-NamedElements $password
$recoveryNames = Get-NamedElements $recovery

function Require-Page([System.Xml.XmlDocument]$document, [hashtable]$named, [string]$className, [string]$scrollName, [string]$label) {
    Require ($document.DocumentElement.LocalName -eq 'Page') "$label must remain a UWP Page."
    Require ($document.DocumentElement.GetAttribute('Class', $xamlNamespace) -eq $className) "$label Page class changed."
    foreach ($name in @('ContentPanel', 'TitleLabel', 'PrimaryInput', 'NextButton', 'LoadingProgress', 'ForgotButton', 'ResetButton', 'ResetPanel', $scrollName)) {
        Require ($named.ContainsKey($name)) "$label is missing required control '$name'."
    }
    Require ($document.DocumentElement.GetAttribute('Loaded') -eq 'OnLoaded') "$label no longer autofocuses through OnLoaded."
    Require ($null -ne $document.SelectSingleNode('//*[local-name()="BackButton"]')) "$label lost the system back control."
    Require ($named[$scrollName].GetAttribute('VerticalScrollMode') -eq 'Auto') "$label must scroll vertically when the soft keyboard reduces the viewport."
    Require ($named[$scrollName].GetAttribute('HorizontalScrollMode') -eq 'Disabled') "$label must not overflow horizontally on a portrait screen."
    Require-BottomPadding $named['ContentPanel'] "$label content"
    Require ((Find-NamedAncestor $named['PrimaryInput'] $scrollName) -ne $null) "$label input must remain inside the keyboard-safe scroll area."
    Require ((Find-NamedAncestor $named['NextButton'] $scrollName) -ne $null) "$label primary action must remain reachable by scrolling with the keyboard open."
    Require ((Find-NamedAncestor $named['ResetButton'] $scrollName) -ne $null) "$label account-reset action must remain in the scrollable page."
    Require ($named['PrimaryInput'].GetAttribute('KeyDown') -eq 'PasswordBox_KeyDown') "$label lost its Enter-key submit handler."
    Require ($named['LoadingProgress'].GetAttribute('IsIndeterminate') -match 'ViewModel\.IsLoading') "$label loading state is no longer connected to the view-model."
    Require ($named['NextButton'].GetAttribute('Command') -match 'ViewModel\.SendCommand') "$label primary action no longer invokes SendCommand."
    Require ($named['ForgotButton'].GetAttribute('Command') -match 'ViewModel\.ForgotCommand') "$label recovery action no longer invokes ForgotCommand."
    Require ($named['ResetButton'].GetAttribute('Command') -match 'ViewModel\.ResetCommand') "$label reset action no longer invokes ResetCommand."
    Require ($named['ResetPanel'].GetAttribute('Visibility') -match 'ViewModel\.IsResettable') "$label reset warning must stay gated by the existing IsResettable state."
    Require ($named['ResetPanel'].GetAttribute('Visibility') -match 'Mode=OneWay') "$label reset visibility binding mode changed."
    foreach ($control in @('PrimaryInput', 'NextButton', 'ForgotButton', 'ResetButton')) {
        Require-TouchHeight $named[$control] "$label $control" 44
    }
    Require ($document.SelectSingleNode('//*[local-name()="CustomResource" and @Key="ResetMyAccountText"]') -ne $null -or $document.DocumentElement.OuterXml.Contains('{CustomResource ResetMyAccountText}')) "$label must retain the localized account-loss warning."
}

Require-Page $password $passwordNames 'Amugram.Views.SignIn.SignInPasswordPage' 'PasswordScrollViewer' 'Password step'
Require-Page $recovery $recoveryNames 'Amugram.Views.SignIn.SignInRecoveryPage' 'RecoveryScrollViewer' 'Recovery-code step'

Require ($passwordNames['PrimaryInput'].LocalName -eq 'PasswordBox') 'Password step must keep a masked PasswordBox.'
Require ($passwordNames['PrimaryInput'].GetAttribute('PasswordRevealMode') -eq 'Hidden') 'Password reveal must remain disabled.'
Require ($passwordNames['PrimaryInput'].GetAttribute('Password') -match 'ViewModel\.Password, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged') 'Password field binding changed.'
Require ($passwordNames['PrimaryInput'].GetAttribute('PlaceholderText') -match 'ViewModel\.PasswordHint') 'Password hint placeholder binding changed.'
Require ($passwordNames['PrimaryInput'].GetAttribute('AutomationProperties.Name') -match 'LoginPassword') 'Password accessibility label changed.'
Require ($passwordNames['TitleLabel'].GetAttribute('Text') -match 'LoginPassword') 'Password page localized title changed.'
Require ($passwordNames['ResetPanel'].GetAttribute('Visibility') -match 'ViewModel\.IsResettable') 'Password page reset state binding changed.'

Require ($recoveryNames['PrimaryInput'].LocalName -eq 'PasswordBox') 'Recovery code must remain in the established masked PasswordBox.'
Require ($recoveryNames['PrimaryInput'].GetAttribute('PasswordRevealMode') -eq 'Hidden') 'Recovery-code reveal must remain disabled.'
Require ($recoveryNames['PrimaryInput'].GetAttribute('Password') -match 'ViewModel\.RecoveryCode, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged') 'Recovery code binding changed.'
Require ($recoveryNames['PrimaryInput'].GetAttribute('PlaceholderText') -match 'PasswordCode') 'Recovery-code localized label changed.'
Require ($recoveryNames['PrimaryInput'].GetAttribute('AutomationProperties.Name') -match 'PasswordCode') 'Recovery-code accessibility label changed.'
Require ($recoveryNames['RecoveryEmailAddress'].GetAttribute('Text') -match 'ViewModel\.RecoveryEmailAddressPattern, Mode=OneWay') 'Masked recovery email pattern is no longer displayed.'
Require ($recoveryText -match 'Text="\{x:Bind ConvertForgot\(ViewModel\.RecoveryEmailAddressPattern\), Mode=OneWay\}"') 'Recovery trouble action lost the existing dynamic email label.'
Require ($recoveryCode -match 'ConvertForgot\(string pattern\)' -and $recoveryCode -match 'RestoreEmailTrouble') 'Recovery trouble label converter no longer uses the localized email string.'
Require ($recoveryNames['TitleLabel'].GetAttribute('Text') -match 'RecoveryEmail') 'Recovery step needs a localized recovery-email heading.'
Require ($recoveryText.Contains('{CustomResource RestoreEmailSentInfo}')) 'Recovery page lost the localized six-digit email-code instructions.'
Require ($recoveryText.Contains('{CustomResource RecoveryEmail}')) 'Recovery page lost the localized recovery-email label.'

foreach ($codeBehind in @(@{ Text = $passwordCode; Page = 'Password' }, @{ Text = $recoveryCode; Page = 'Recovery' })) {
    Require ($codeBehind.Text -match 'PrimaryInput\.Focus\(FocusState\.Keyboard\)') "$($codeBehind.Page) focus-to-keyboard behavior changed."
    Require ($codeBehind.Text -match 'VirtualKey\.Enter[\s\S]*?ViewModel\.SendCommand\.Execute\(sender\)') "$($codeBehind.Page) Enter key must submit through the existing command."
    Require ($codeBehind.Text -match 'ViewModel\.PropertyChanged \+= OnPropertyChanged' -and $codeBehind.Text -match 'ViewModel\.PropertyChanged -= OnPropertyChanged') "$($codeBehind.Page) validation state subscription lifecycle changed."
}
Require ($passwordCode -match 'PASSWORD_INVALID[\s\S]*?VisualUtilities\.ShakeView\(PrimaryInput\)') 'Password-invalid feedback no longer targets the focused password field.'
Require ($recoveryCode -match 'RECOVERY_CODE_INVALID[\s\S]*?VisualUtilities\.ShakeView\(PrimaryInput\)') 'Invalid recovery-code feedback no longer targets the focused code field.'

Require ($passwordVm -match 'ResetCommand = new RelayCommand\(ResetExecute, \(\) => CanStartOperation && IsResettable\)') 'Password-step reset command lost its IsResettable lifecycle guard.'
Require ($recoveryVm -match 'ResetCommand = new RelayCommand\(ResetExecute, \(\) => CanStartOperation && _parameters != null && !_parameters\.HasRecoveryEmailAddress && IsResettable\)') 'Recovery-step reset command lost its no-recovery-email and IsResettable guards.'
Require ($passwordVm -match 'confirm != ContentDialogResult\.Primary' -and $recoveryVm -match 'confirm != ContentDialogResult\.Primary') 'Account reset must continue to require explicit confirmation on both steps.'

$resourcePattern = '\{CustomResource\s+([^}\s]+)\s*\}'
foreach ($pageText in @($passwordText, $recoveryText)) {
    foreach ($match in [regex]::Matches($pageText, $resourcePattern)) {
        $resourceKey = $match.Groups[1].Value
        foreach ($language in @('en', 'ru')) {
            $resourceFile = Join-Path $projectRoot "Strings\$language\Resources.resw"
            $resources = Read-XmlDocument $resourceFile
            $keys = @($resources.SelectNodes('//*[local-name()="data"]') | ForEach-Object { $_.GetAttribute('name') })
            Require ($keys -contains $resourceKey) "Missing $language localization for $resourceKey."
        }
    }
}

$tokenNames = @([regex]::Matches($tokensText, 'x:Key="(AmugramMobile[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value })
foreach ($pageText in @($passwordText, $recoveryText)) {
    $usedTokens = @([regex]::Matches($pageText, '\{StaticResource\s+(AmugramMobile[A-Za-z0-9_]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique)
    foreach ($token in $usedTokens) {
        Require ($tokenNames -contains $token) "Undefined shared mobile token '$token'."
    }
}

Write-Output 'PASS: Both sign-in continuation pages parse as UWP XAML, target API 15063, preserve secure password/code bindings and localized email labels, lifecycle handlers, submit/recovery/reset commands, explicit reset confirmation, keyboard-safe portrait scrolling, shared tokens, and touch targets.'
Write-Output 'SOURCE-ONLY: No application build, installation, account, recovery, network authentication, or account-reset action was performed.'
