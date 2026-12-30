$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $app 'Views/SignIn/SignUpPage.xaml'
$codePath = Join-Path $app 'Views/SignIn/SignUpPage.xaml.cs'
$viewModelPath = Join-Path $app 'ViewModels/SignIn/SignUpViewModel.cs'
$rootPath = Join-Path $app 'Views/Host/RootPage.xaml.cs'
$projectPath = Join-Path $app 'Amugram.csproj'

$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$root = [IO.File]::ReadAllText((Resolve-Path $rootPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$page = [xml]$pageText

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$text, [string]$value, [string]$message) {
    Require $text.Contains($value) $message
}

Require ($page.DocumentElement.LocalName -eq 'Page') 'Registration must remain a Page so the existing authorization navigation route still works.'
Contains $pageText 'x:Class="Amugram.Views.SignIn.SignUpPage"' 'The generated SignUpPage class must remain registered.'
Contains $root 'case AuthorizationStateWaitRegistration waitRegistration:' 'The authorization state must continue routing to the registration page.'
Contains $root 'service.Navigate(typeof(SignUpPage));' 'Registration navigation must continue to use SignUpPage.'
Contains $pageText 'common:TitleBar.IsAttached="True"' 'The page must remain integrated with the host title bar.'
Contains $pageText '<controls:BackButton' 'The native registration back control must remain in the page.'
Contains $pageText 'TabIndex="0"' 'Back navigation must remain first in the keyboard focus order.'

# Keep the native scroll host so the on-load focus and software keyboard can
# bring the current field into view on a short portrait viewport.
foreach ($property in @(
    'x:Name="SignUpScrollViewer"',
    'VerticalScrollMode="Auto"',
    'VerticalScrollBarVisibility="Hidden"',
    'HorizontalScrollMode="Disabled"',
    'HorizontalScrollBarVisibility="Disabled"',
    'BringIntoViewOnFocusChange="True"',
    'ZoomMode="Disabled"',
    'IsTabStop="False"')) {
    Contains $pageText $property "Missing portrait/keyboard scroll behavior: $property"
}
Contains $code 'PrimaryInput.Focus(FocusState.Keyboard);' 'The first-name field must retain the existing keyboard focus on load.'
Contains $code 'case "FIRSTNAME_INVALID":' 'Invalid first-name feedback must continue to target the first field.'
Contains $code 'VisualUtilities.ShakeView(PrimaryInput);' 'Invalid first-name feedback must retain its visual target.'

# Bindings and localized field names remain the same through the layout change.
foreach ($binding in @(
    'x:Name="PrimaryInput"',
    'Text="{x:Bind ViewModel.FirstName, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"',
    'Text="{x:Bind ViewModel.LastName, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"',
    'PlaceholderText="{CustomResource FirstName}"',
    'AutomationProperties.Name="{CustomResource FirstName}"',
    'PlaceholderText="{CustomResource LastName}"',
    'AutomationProperties.Name="{CustomResource LastName}"',
    'IsIndeterminate="{x:Bind ViewModel.IsLoading, Mode=OneWay}"',
    'Content="{CustomResource OK}"',
    'Command="{x:Bind ViewModel.SendCommand}"')) {
    Contains $pageText $binding "Existing registration binding or accessible field label changed: $binding"
}
Contains $pageText 'Style="{StaticResource AmugramMobileSurfaceCardStyle}"' 'The form fields must use the existing theme-aware mobile surface.'
Contains $pageText 'Style="{StaticResource AmugramMobileTitleTextStyle}"' 'The page title must use the shared mobile type scale.'
Contains $pageText 'Style="{StaticResource AmugramMobileSecondaryTextStyle}"' 'The form description must use the shared secondary type scale.'
Contains $pageText 'Style="{StaticResource AccentButtonStyle}"' 'The registration action must retain the app accent button style.'

# Terms and acceptance remain owned by the established, tested ViewModel flow.
Contains $viewModel 'waitRegistration.TermsOfService != null && waitRegistration.TermsOfService.ShowPopup' 'Registration must still honor TDLib TermsOfService.ShowPopup.'
Contains $viewModel 'await ConfirmTermsAsync(waitRegistration, operationVersion)' 'Terms confirmation must still precede RegisterUser.'
Contains $viewModel 'MessagePopup.ShowAsync(terms.Text, Strings.Resources.TermsOfService, Strings.Resources.SignUp, Strings.Resources.Decline)' 'The terms text and accept/decline route must remain unchanged.'
Contains $viewModel 'terms.MinUserAge <= 0' 'Age confirmation must remain conditional on TDLib minimum age.'
Contains $viewModel 'ContentDialogResult.Primary' 'Only the existing primary consent action may accept terms/age.'
Contains $viewModel 'ProtoService.SendAsync(new RegisterUser(_firstName, _lastName ?? string.Empty, false))' 'The unchanged submit action must keep registering the bound name values.'
Contains $viewModel 'ProtoService.Send(new LogOut())' 'Confirmed terms refusal must keep the existing account deactivation route.'
Contains $viewModel 'finally' 'Registration must continue restoring its loading state after errors.'
Contains $viewModel 'IsLoading = false;' 'The loading indicator must recover after registration ends.'

$resourceKeys = @('YourName', 'RegisterText', 'FirstName', 'LastName', 'OK', 'TermsOfService', 'SignUp', 'Decline', 'TosAgeText', 'TosAgeTitle', 'Agree', 'Cancel')
foreach ($language in @('en', 'ru')) {
    $resourcePath = Join-Path $app "Strings/$language/Resources.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    foreach ($key in $resourceKeys) {
        $matches = @($resources.root.data | Where-Object { $_.name -eq $key -and -not [string]::IsNullOrWhiteSpace($_.value) })
        Require ($matches.Count -eq 1) "$language resource $key must exist exactly once and contain text."
    }
}

# The visual changes use existing XAML controls/resources and remain inside the
# Windows 10 Mobile 15063 API floor.
Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The application minimum target must remain Windows 10 Mobile 15063.'
foreach ($unsupported in @('Microsoft.UI.Xaml', '<SwipeControl', '<RefreshContainer', '<NavigationView', '<ItemsRepeater', '<TeachingTip', '<ItemsView')) {
    Require (-not $pageText.Contains($unsupported)) "SignUpPage cannot introduce post-15063 or unsupported API $unsupported."
}

'PASS: SignUpPage XAML, registration bindings, focus/keyboard scroll, authorization route, ToS rules, RU/EN resources and 15063 target.'
