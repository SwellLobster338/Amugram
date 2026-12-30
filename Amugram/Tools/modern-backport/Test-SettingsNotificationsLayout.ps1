$ErrorActionPreference = 'Stop'
Set-Location (Resolve-Path (Join-Path $PSScriptRoot '../..'))

$pagePath = 'Amugram/Views/Settings/SettingsNotificationsPage.xaml'
$codePath = 'Amugram/Views/Settings/SettingsNotificationsPage.xaml.cs'
$vmPath = 'Amugram/ViewModels/Settings/SettingsNotificationsViewModel.cs'
$projectPath = 'Amugram/Amugram.csproj'
$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$vmText = [IO.File]::ReadAllText((Resolve-Path $vmPath))
[xml]$page = $pageText

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

Require ($pageText.Contains('Background="{StaticResource AmugramMobileCanvasBrush}"')) 'The page must use the shared mobile canvas token.'
Require ($pageText.Contains('HorizontalScrollMode="Disabled"') -and $pageText.Contains('VerticalScrollMode="Auto"')) 'The page must stay portrait-friendly while allowing vertical scrolling.'
Require ($pageText.Contains('SystemControlErrorTextForegroundBrush')) 'Reset must use a theme-aware destructive color.'
Require (-not $pageText.Contains('Foreground="Red"')) 'Literal red breaks theme-aware contrast.'
Require (([regex]::Matches($pageText, 'MinHeight="\{StaticResource AmugramMobileRowMinimum\}"')).Count -ge 10) 'Interactive settings rows must keep the mobile touch-row height.'
$checkBoxes = @($page.SelectNodes("//*[local-name()='CheckBox']"))
Require ($checkBoxes.Count -eq 5) 'The remaining user-controlled checkbox settings should remain present.'
foreach ($checkBox in $checkBoxes) {
    Require ($checkBox.GetAttribute('HorizontalAlignment') -eq 'Stretch' -and
        $checkBox.GetAttribute('HorizontalContentAlignment') -eq 'Left') 'Checkbox rows must expose a full-width touch target and left-aligned text.'
}

$requiredBindings = @(
    'ViewModel.IsAllAccountsNotifications', 'ViewModel.Scopes',
    'x:Bind Alert, Mode=TwoWay', 'x:Bind Preview, Mode=TwoWay', 'x:Bind IsEditable, Mode=OneWay',
    'x:Bind SendExecute', 'x:Bind ExceptionsExecute', 'x:Bind ExceptionsCount, Mode=OneWay',
    'ViewModel.InAppSounds', 'ViewModel.InAppVibrate', 'ViewModel.InAppPreview',
    'ViewModel.IsContactEnabled', 'ViewModel.IsPinnedEnabled', 'ViewModel.IncludeMutedChats',
    'ViewModel.CountUnreadMessages', 'ViewModel.ResetCommand'
)
foreach ($binding in $requiredBindings) {
    Require ($pageText.Contains($binding)) "Missing existing notification setting binding: $binding"
}

Require ($codeText.Contains('DataContext = TLContainer.Current.Resolve<SettingsNotificationsViewModel>();')) 'The page must keep its existing view-model activation.'
Require ($vmText.Contains('SettingsNotificationsExceptionsPage')) 'Per-scope exception navigation must remain available.'

$tokenPath = 'Amugram/Themes/AmugramMobileTokens.xaml'
$appText = [IO.File]::ReadAllText((Resolve-Path 'Amugram/App.xaml'))
Require ($appText.Contains('Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary must be merged by App.xaml.'
[xml]$tokens = [IO.File]::ReadAllText((Resolve-Path $tokenPath))
$tokenKeys = @($tokens.ResourceDictionary.ChildNodes | ForEach-Object {
    if ($_.Attributes -and $_.Attributes['x:Key']) { $_.Attributes['x:Key'].Value }
})
$usedTokens = [regex]::Matches($pageText, 'StaticResource\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $usedTokens) { Require ($token -in $tokenKeys) "Undefined mobile token: $token" }

$reswKeys = @(
    'NotificationsAndSounds',
    'ShowNotificationsFor', 'ShowNotificationsForInfo', 'AllAccounts', 'Alert', 'MessagePreview', 'Sound',
    'SoundDefault', 'NotificationsExceptions', 'InAppNotifications', 'InAppSounds', 'InAppVibrate',
    'InAppPreview', 'Events', 'ContactJoined', 'PinnedMessages', 'BadgeNumber', 'BadgeNumberMutedChats',
    'BadgeNumberUnread', 'UndoAllCustom', 'ResetAllNotifications'
)
foreach ($language in @('en', 'ru')) {
    [xml]$resw = [IO.File]::ReadAllText((Resolve-Path "Amugram/Strings/$language/Resources.resw"))
    $keys = @($resw.root.data | ForEach-Object { $_.name })
    foreach ($key in $reswKeys) { Require ($key -in $keys) "Missing $key in $language resources." }
}

[xml]$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$minimum = $project.Project.PropertyGroup.TargetPlatformMinVersion | Select-Object -First 1
Require ($minimum -eq '10.0.15063.0') "Unexpected minimum Windows version: $minimum"

'PASS: notification page XML, mobile tokens, layout/touch contract, existing bindings/routes, RU/EN resources, and API 15063.'
