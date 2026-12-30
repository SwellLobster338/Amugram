$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path (Join-Path $PSScriptRoot '../..'))

$pagePath = 'Amugram/Views/Desktop/DesktopPrivacyNewChatPage.xaml'
$codePath = 'Amugram/Views/Desktop/DesktopPrivacyNewChatPage.xaml.cs'
$viewModelPath = 'Amugram/Views/Desktop/DesktopPrivacyNewChatViewModel.cs'
$settingsPath = 'Amugram/Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'
$projectPath = 'Amugram/Amugram.csproj'
$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModelText = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$settingsText = [IO.File]::ReadAllText((Resolve-Path $settingsPath))
[xml]$page = $pageText

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

# Phone layout: vertical scrolling, no horizontal overflow, shared theme tokens,
# and full-width touch rows instead of desktop-sized fixed geometry.
Require ($pageText.Contains('Background="{StaticResource AmugramMobileCanvasBrush}"')) 'The page must use the shared mobile canvas token.'
Require ($pageText.Contains('VerticalScrollMode="Auto"') -and $pageText.Contains('HorizontalScrollMode="Disabled"')) 'The page must scroll vertically without horizontal overflow.'
Require ($pageText.Contains('AmugramMobileSurfaceBrush') -and $pageText.Contains('AmugramMobileTextPrimaryBrush')) 'Surface and text colors must use shared theme tokens.'
Require ($pageText.Contains('AmugramMobileRowMinimum')) 'Choice rows must retain the mobile touch-row minimum.'
Require ($pageText.Contains('HorizontalAlignment="Stretch"') -and $pageText.Contains('HorizontalContentAlignment="Stretch"')) 'Choice rows must use a full-width touch target.'
Require (-not [regex]::IsMatch($pageText, '\s(?:Width|Height)="\d+(?:\.\d+)?"')) 'The phone content must not depend on fixed desktop dimensions.'
Require ($pageText.Contains('MaxWidth=') -or $pageText.Contains('MaxWidth "')) 'The content should remain readable on wider layouts without forcing a fixed width.'
Require ($pageText.Contains('TextWrapping="Wrap"')) 'Long localized labels and explanatory copy must wrap.'

$choices = @($page.SelectNodes("//*[local-name()='Button' and @*[local-name()='Tag']]"))
Require ($choices.Count -eq 3) 'All three New Chats privacy choices must remain available.'
foreach ($choice in $choices) {
    Require ($choice.GetAttribute('Click') -eq 'PrivacyChoice_Click') 'Each choice must use the single privacy selection handler.'
    Require ([string]::IsNullOrWhiteSpace($choice.GetAttribute('Style'))) 'Privacy choices must keep the native Button template instead of replacing it with a local style.'
    Require ($choice.GetAttribute('Background') -eq '{StaticResource AmugramMobileSurfaceBrush}' -and $choice.GetAttribute('Foreground') -eq '{StaticResource AmugramMobileTextPrimaryBrush}') 'Each privacy choice must use the shared mobile surface and text colors.'
    Require ($choice.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') 'Each privacy choice must retain the shared mobile touch-row height.'
}
Require (($choices | Where-Object { $_.GetAttribute('Tag') -eq 'AllowAll' }).Count -eq 1) 'Allow-all choice is missing.'
Require (($choices | Where-Object { $_.GetAttribute('Tag') -eq 'AllowContacts' }).Count -eq 1) 'Contacts choice is missing.'
Require (($choices | Where-Object { $_.GetAttribute('Tag') -eq 'DisallowAll' }).Count -eq 1) 'Paid-message choice is missing.'
$price = $page.SelectSingleNode("//*[local-name()='Slider' and @*[local-name()='Name']='Price']")
Require ($null -ne $price) 'The paid-message slider must retain the Price control name used by layout regressions.'
Require ($price.GetAttribute('Minimum') -eq '1' -and $price.GetAttribute('Maximum') -eq '10000') 'The Stars price slider must stay within the TDLib supported range.'
Require ($price.GetAttribute('StepFrequency') -eq '1' -and $price.GetAttribute('Value').Contains('IncomingPaidMessageStarCount')) 'The price slider must bind one-Star increments to the view model.'
Require ($price.GetAttribute('MinHeight') -eq '48') 'The slider touch target must remain at least 48 DIP high.'
Require ($pageText.Contains('ConvertPriceFee(ViewModel.IncomingPaidMessageStarCount)')) 'The slider must show the localized indicative fiat conversion.'
Require ($codeText.Contains('value == PrivacyValue.DisallowAll && ViewModel.CanSetNewChatPrivacySettings')) 'The price editor must stay hidden outside the supported paid-message mode.'

# The server owns the premium capability. Keep both the UI gate and the
# authoritative check before SetNewChatPrivacySettings.
Require ($pageText.Contains('ViewModel.CanSetNewChatPrivacySettings')) 'Premium-gated options must continue to use TDLib capability state.'
Require ($pageText.Contains('Click="PrivacyChoice_Click"')) 'Privacy choice buttons must use the shared selection handler.'
Require ($codeText.Contains('private void PrivacyChoice_Click') -and $codeText.Contains('ViewModel.Enable()')) 'The locked-choice interaction must call the view-model gate.'
Require ($viewModelText.Contains('GetNewChatPrivacySettings')) 'The page must load current server settings.'
Require ($viewModelText.Contains('CanSetNewChatPrivacySettings') -and $viewModelText.Contains('SetNewChatPrivacySettings')) 'Saving must keep the TDLib capability check and server update.'
Require ($viewModelText.Contains('AllowUnpaidRules.SendAsync()')) 'Paid-message settings must continue to save unpaid-message exceptions.'
Require ($viewModelText.Contains('NavigationService.GoBack()')) 'Successful save must return through the existing navigation stack.'
Require ($pageText.Contains('Command="{x:Bind ViewModel.SendCommand}"')) 'The mobile header action must preserve the existing save command.'
Require ($settingsText.Contains('Frame.Navigate(typeof(Desktop.DesktopPrivacyNewChatPage))')) 'Privacy settings must retain the New Chats route.'

$appText = [IO.File]::ReadAllText((Resolve-Path 'Amugram/App.xaml'))
Require ($appText.Contains('Themes/AmugramMobileTokens.xaml')) 'Shared mobile design tokens must be registered by App.xaml.'
[xml]$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$minimum = $project.Project.PropertyGroup.TargetPlatformMinVersion | Select-Object -First 1
Require ($minimum -eq '10.0.15063.0') "Unexpected minimum Windows version: $minimum"

'PASS: New Chats privacy mobile layout, three choices, server capability/Premium gates, TDLib save path, unpaid-message exceptions, route, and API 15063.'
