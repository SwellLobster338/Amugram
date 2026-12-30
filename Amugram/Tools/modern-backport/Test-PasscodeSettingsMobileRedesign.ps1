$ErrorActionPreference = 'Stop'

$appRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$settingsXamlPath = Join-Path $appRoot 'Views/Settings/SettingsPasscodePage.xaml'
$settingsCodePath = Join-Path $appRoot 'Views/Settings/SettingsPasscodePage.xaml.cs'
$inputXamlPath = Join-Path $appRoot 'Views/Popups/SettingsPasscodeInputPopup.xaml'
$inputCodePath = Join-Path $appRoot 'Views/Popups/SettingsPasscodeInputPopup.xaml.cs'
$lockXamlPath = Join-Path $appRoot 'Views/PasscodePage.xaml'
$lockCodePath = Join-Path $appRoot 'Views/PasscodePage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

$settingsXamlText = [IO.File]::ReadAllText($settingsXamlPath)
$settingsXaml = [xml]$settingsXamlText
$settingsCode = [IO.File]::ReadAllText($settingsCodePath)
$inputXamlText = [IO.File]::ReadAllText($inputXamlPath)
$inputXaml = [xml]$inputXamlText
$inputCode = [IO.File]::ReadAllText($inputCodePath)
$lockXaml = [xml][IO.File]::ReadAllText($lockXamlPath)
$lockCode = [IO.File]::ReadAllText($lockCodePath)

function Find-NamedElement([System.Xml.XmlDocument]$document, [string]$name) {
    $ns = [System.Xml.XmlNamespaceManager]::new($document.NameTable)
    $ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
    $node = $document.SelectSingleNode("//*[@x:Name='$name']", $ns)
    if ($null -eq $node) { throw "Missing XAML element: $name" }
    return $node
}

function Require([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
}

function Require-Contains([string]$source, [string]$text, [string]$message) {
    Require $source.Contains($text) $message
}

function Read-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 0
    for ($index = $open; $index -lt $source.Length; $index++) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $index - $start + 1) }
        }
    }
    throw "Unbalanced method: $signature"
}

# The current page already has a compact, vertically scrollable phone layout.
# Verify its existing touch rows and command/state wiring without replacing it.
Require ($settingsXaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsPasscodePage') 'Settings passcode page class changed.'
Require ((Find-NamedElement $settingsXaml 'ScrollingHost').GetAttribute('HorizontalScrollBarVisibility') -eq 'Disabled') 'Settings page must stay horizontally bounded on a phone.'
Require ((Find-NamedElement $settingsXaml 'ScrollingHost').GetAttribute('HorizontalScrollMode') -eq 'Disabled') 'Settings page must not pan sideways.'
Require ((Find-NamedElement $settingsXaml 'ScrollingHost').GetAttribute('VerticalScrollMode') -eq 'Auto') 'Settings page must keep vertical scrolling for small viewports and an open keyboard.'

$enabled = Find-NamedElement $settingsXaml 'IsEnabled'
Require ($enabled.LocalName -eq 'ToggleSwitch') 'Passcode enable control must remain a native ToggleSwitch.'
Require ($enabled.GetAttribute('Toggled') -eq 'ToggleSwitch_ToggledAsync') 'Passcode toggle event route changed.'
Require ($enabled.GetAttribute('MinHeight') -ge 44) 'Passcode switch must meet the 44px touch target.'
Require ($enabled.GetAttribute('AutomationProperties.Name') -eq '{CustomResource Passcode}') 'Passcode switch accessibility label changed.'

$passcodeAction = $settingsXaml.SelectSingleNode("//*[@Command='{x:Bind ViewModel.EditCommand}']")
Require ($null -ne $passcodeAction) 'Change passcode action must remain bound to EditCommand.'
Require ($passcodeAction.GetAttribute('IsEnabled') -eq '{x:Bind ViewModel.IsEnabled, Mode=OneWay}') 'Change passcode action must remain disabled while passcode protection is off.'
Require ($passcodeAction.GetAttribute('MinHeight') -ge 44) 'Change passcode action must meet the 44px touch target.'

$autoLockGroup = $settingsXaml.SelectSingleNode("//*[local-name()='HeaderedControl' and @Visibility='{x:Bind ViewModel.IsEnabled, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}}']")
Require ($null -ne $autoLockGroup) 'Auto-lock settings must remain hidden while passcode protection is disabled.'
$biometrics = Find-NamedElement $settingsXaml 'Biometrics'
Require ($biometrics.GetAttribute('Visibility') -eq 'Collapsed') 'Windows Hello must remain hidden until platform support is checked.'
Require ($biometrics.GetAttribute('IsOn') -eq '{x:Bind ViewModel.IsBiometricsEnabled, Mode=TwoWay}') 'Biometric setting must retain its two-way local preference binding.'
Require ($biometrics.GetAttribute('MinHeight') -ge 44) 'Biometric switch must meet the 44px touch target.'
$autoLockAction = $settingsXaml.SelectSingleNode("//*[@Command='{x:Bind ViewModel.AutolockCommand}']")
Require ($null -ne $autoLockAction) 'Auto-lock action must remain bound to AutolockCommand.'
Require ($autoLockAction.GetAttribute('Badge') -eq '{x:Bind ConvertAutolock(ViewModel.AutolockTimeout), Mode=OneWay}') 'Auto-lock action must continue displaying the localized current timeout.'
Require ($autoLockAction.GetAttribute('MinHeight') -ge 44) 'Auto-lock action must meet the 44px touch target.'

$pageLoaded = Read-Method $settingsCode 'private async void OnLoaded('
Require-Contains $pageLoaded 'KeyCredentialManager.IsSupportedAsync()' 'Windows Hello must be capability-gated on page load.'
Require-Contains $pageLoaded 'Biometrics.Visibility = await KeyCredentialManager.IsSupportedAsync() ? Visibility.Visible : Visibility.Collapsed' 'Unsupported Windows Hello must stay hidden.'
Require-Contains $pageLoaded 'IsEnabled.IsOn = ViewModel.IsEnabled' 'The visible passcode toggle must initialize from saved local state.'
Require (!$pageLoaded.Contains('RequestCreateAsync') -and !$pageLoaded.Contains('OpenAsync')) 'Settings must not provision or open a Windows Hello credential.'
$toggleHandler = Read-Method $settingsCode 'private async void ToggleSwitch_ToggledAsync('
Require-Contains $toggleHandler 'IsEnabled.IsOn != ViewModel.IsEnabled' 'The toggle must call into the view model only when UI and saved state differ.'
Require-Contains $toggleHandler 'IsEnabled.IsOn = ViewModel.IsEnabled' 'Cancel/error must restore the toggle from saved local state.'
Require-Contains $settingsCode 'Locale.FormatAutoLock(seconds)' 'Auto-lock labels must remain localized.'

# Navigation to settings must continue through the existing confirmation gate
# when a local passcode is already active.
$settingsSearch = [IO.File]::ReadAllText((Join-Path $appRoot 'Services/SettingsSearchService.cs'))
$settingsViewModel = [IO.File]::ReadAllText((Join-Path $appRoot 'ViewModels/SettingsViewModel.cs'))
$privacyViewModel = [IO.File]::ReadAllText((Join-Path $appRoot 'ViewModels/Settings/SettingsPrivacyAndSecurityViewModel.cs'))
$navigation = [IO.File]::ReadAllText((Join-Path $appRoot 'Common/TLNavigationService.cs'))
Require-Contains $settingsSearch 'new SettingsSearchPage(typeof(SettingsPasscodePage), Strings.Resources.Passcode)' 'Passcode must remain discoverable in settings search.'
Require-Contains $settingsViewModel 'NavigationService.NavigateToPasscode();' 'Settings search must use the guarded passcode route.'
Require-Contains $privacyViewModel 'NavigationService.NavigateToPasscode();' 'Privacy/security settings must use the guarded passcode route.'
$navigate = Read-Method $navigation 'public async void NavigateToPasscode()'
Require-Contains $navigate '_passcodeService.IsEnabled' 'Existing passcode must trigger route confirmation.'
Require-Contains $navigate 'new SettingsPasscodeConfirmPopup(passcode => Task.FromResult(!_passcodeService.Check(passcode))' 'Confirmation must verify the current local passcode.'
Require-Contains $navigate 'confirm == ContentDialogResult.Primary' 'Wrong/cancelled passcode confirmation must not navigate.'
Require-Contains $navigate 'Navigate(typeof(SettingsPasscodePage))' 'Confirmed or unprotected route must reach the settings page.'

# Input is still a local PIN/password flow: no credentials or account state are
# changed by this source-only test.
Require ($inputXaml.DocumentElement.LocalName -eq 'ContentPopup') 'Passcode entry must retain the existing native popup.'
foreach ($name in @('Type','First','Confirm')) { $null = Find-NamedElement $inputXaml $name }
foreach ($event in @('Type_SelectionChanged','First_Changed','Confirm_Changed','Password_KeyDown')) {
    Require-Contains $inputXamlText $event "Passcode input event was removed: $event"
}
$primaryValidation = Read-Method $inputCode 'private void ContentDialog_PrimaryButtonClick('
Require-Contains $primaryValidation 'First.Password.Length != 4' 'Simple PINs must remain exactly four digits.'
Require-Contains $primaryValidation "First.Password.All(x => x >= '0' && x <= '9')" 'Simple PINs must reject non-digit input.'
Require-Contains $primaryValidation 'First.Password.Equals(Confirm.Password)' 'New passcodes must be confirmed twice before local save.'
Require-Contains $primaryValidation 'args.Cancel = true' 'Invalid input must keep the entry popup open.'
Require-Contains $primaryValidation 'Passcode = First.Password.ToString()' 'Only validated passcode input may be returned to the view model.'
$typeChanged = Read-Method $inputCode 'private void Type_SelectionChanged('
Require-Contains $typeChanged 'InputScopeNameValue.NumericPin' 'PIN mode must request the phone numeric keyboard.'
Require-Contains $typeChanged 'InputScopeNameValue.Password' 'Password mode must request the password keyboard.'
Require-Contains $typeChanged 'First.MaxLength = Confirm.MaxLength = maxLength' 'Input length limits must track PIN/password mode.'

# The lock popup continues to accept only a checked passcode and falls back to
# keyboard entry when biometrics are disabled or unsupported.
$lockField = Find-NamedElement $lockXaml 'Field'
Require ($lockField.LocalName -eq 'PasswordBox') 'Lock-screen input must remain a PasswordBox.'
Require ($null -ne $lockField -and $lockField.GetAttribute('InputScope') -eq 'NumericPin') 'Lock screen must keep its numeric passcode field.'
foreach ($signature in @('private void Field_TextChanged(', 'private void Field_KeyDown(', 'private void Enter_Click(')) {
    $handler = Read-Method $lockCode $signature
    Require-Contains $handler '_passcodeService.Check(Field.Password)' "Unlock path must verify the entered passcode: $signature"
}
Require-Contains $lockCode 'if (!_passcodeService.IsBiometricsEnabled)' 'Lock screen must keep the local biometrics-off fallback.'
$lockLoaded = Read-Method $lockCode 'private async void OnLoaded('
Require-Contains $lockLoaded 'if (await KeyCredentialManager.IsSupportedAsync())' 'Lock screen must capability-check Windows Hello before opening a credential.'
Require ($lockLoaded -match 'else\s*\{\s*Field\.Focus\(FocusState\.Keyboard\);') 'Unsupported Windows Hello must focus the keyboard passcode field.'

# API compatibility floor: KeyCredentialManager.IsSupportedAsync is present
# from Windows 10 build 10240; this project targets Windows 10 Mobile 15063+.
$project = [xml][IO.File]::ReadAllText($projectPath)
$minVersionNode = $project.SelectSingleNode("//*[local-name()='TargetPlatformMinVersion']")
Require ($null -ne $minVersionNode) 'Project must declare its minimum Windows platform version.'
$minVersion = [version]$minVersionNode.InnerText
Require ($minVersion -ge [version]'10.0.15063.0') 'Project minimum must remain Windows 10 Mobile 15063 or later.'
$projectPage = @($project.Project.ItemGroup.Page | Where-Object Include -eq 'Views\Settings\SettingsPasscodePage.xaml')
Require ($projectPage.Count -eq 1) 'SettingsPasscodePage XAML must remain included exactly once.'

# Reuse the existing mocked lifecycle suite for cancel, create/edit/disable,
# local timeout choices, thrown storage errors, idle-state recovery and updates.
& (Join-Path $PSScriptRoot 'Test-PasscodeLifecycle.ps1')

Write-Output 'PASS: phone scroll/touch layout, passcode and timeout routes, confirmation gate, PIN/password input validation, lock-screen verification and Windows Hello capability state, API 15063 floor.'
Write-Output 'SOURCE-ONLY: layout and API checks inspect source; no account/passcode change, XAML compile, build, install or Lumia verification was performed.'
