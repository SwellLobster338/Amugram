$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsNightModePage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsNightModePage.xaml.cs'
$appearancePath = Join-Path $appRoot 'Views/Settings/SettingsAppearancePage.xaml'
$appearanceCodePath = Join-Path $appRoot 'Views/Settings/SettingsAppearancePage.xaml.cs'
$searchPath = Join-Path $appRoot 'Services/SettingsSearchService.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsNightModeViewModel.cs'
$settingsPath = Join-Path $appRoot 'Services/Settings/AppearanceSettings.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$stringsRoot = Join-Path $appRoot 'Strings'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

function Read-ResourceValue([string]$path, [string]$key) {
    $document = Read-Xml $path
    $nodes = $document.SelectNodes("/root/data[@name='$key']")
    Assert-That ($nodes.Count -eq 1) "Expected one resource '$key' in '$path'; found $($nodes.Count)."
    $value = $nodes[0].SelectSingleNode('value')
    Assert-That ($null -ne $value -and -not [string]::IsNullOrWhiteSpace($value.InnerText)) "Resource '$key' in '$path' is empty."
    return $value.InnerText
}

$script:checks = 0
$xaml = Read-Xml $pagePath
$page = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$appearance = [IO.File]::ReadAllText($appearancePath)
$appearanceCode = [IO.File]::ReadAllText($appearanceCodePath)
$search = [IO.File]::ReadAllText($searchPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$settings = [IO.File]::ReadAllText($settingsPath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.LocalName -eq 'HostedPage') 'Night Mode must remain the existing native HostedPage with system Back navigation.'
Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsNightModePage') 'The existing Night Mode page identity changed.'
Assert-That ($page -notmatch 'Microsoft\.UI\.Xaml|\bmuxc:|NavigationView|ItemsRepeater|TeachingTip|CommandBarFlyout|StackPanel\s+Spacing=') 'A control unavailable to Windows 10 Mobile 15063 was introduced.'
Assert-That ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>' -and $project -match '<LangVersion>7\.3</LangVersion>') 'The Windows 10 Mobile 15063 / C# 7.3 target changed.'
Assert-That ($appXaml -match 'ms-appx:///Themes/AmugramMobileTokens\.xaml') 'The app does not load the shared mobile design tokens.'
Assert-That ([regex]::Matches($project, '<Page Include="Views\\Settings\\SettingsNightModePage\.xaml"').Count -eq 1) 'The Night Mode page XAML must remain included exactly once.'
Assert-That ([regex]::Matches($project, '<Compile Include="Views\\Settings\\SettingsNightModePage\.xaml\.cs"').Count -eq 1) 'The Night Mode page code-behind must remain included exactly once.'
Assert-That ($appearanceCode -match 'Frame\.Navigate\(typeof\(SettingsNightModePage\)\)' -and $appearance -match 'Click="NightMode_Click"') 'Appearance settings must keep the actual Night Mode route.'
Assert-That ($search -match 'new SettingsSearchPage\(typeof\(SettingsNightModePage\), Strings\.Resources\.AutoNightTheme\)') 'Settings search must keep its localized route to Night Mode.'

# Narrow portrait composition uses only existing theme-aware design tokens and wraps its help text.
Assert-That ($page -match 'AmugramMobileCanvasBrush' -and $page -match 'AmugramMobileSurfaceCardStyle' -and $page -match 'AmugramMobileSectionTextStyle' -and $page -match 'AmugramMobileSecondaryTextStyle') 'The mobile canvas, card surface, heading scale or wrapped helper text is missing.'
Assert-That ($page -match 'VerticalScrollMode="Auto"' -and $page -match 'HorizontalScrollBarVisibility="Disabled"' -and $page -match 'HorizontalScrollMode="Disabled"') 'The page must scroll vertically without horizontal panning.'
Assert-That ($page -match '<StackPanel Margin="0,8,0,32">') 'The phone content needs a touch-safe top and bottom inset.'
$groups = @($xaml.SelectNodes("//*[local-name()='HeaderedControl']"))
Assert-That ($groups.Count -eq 3) "Expected the mode, schedule and automatic-mode sections; found $($groups.Count)."
foreach ($group in $groups) {
    Assert-That (-not [string]::IsNullOrWhiteSpace($group.GetAttribute('AutomationProperties.Name'))) 'Every settings section needs an accessible localized name.'
}

# All three mode radio controls preserve their enum indices, two-way binding and immediate apply behavior.
$modeRows = @($xaml.SelectNodes("//*[local-name()='PivotRadioButton']"))
Assert-That ($modeRows.Count -eq 3) "Expected all three Night Mode choices; found $($modeRows.Count)."
$expectedModes = @(
    @{ Index = '0'; Name = 'AutoNightDisabled' },
    @{ Index = '1'; Name = 'AutoNightScheduled' },
    @{ Index = '2'; Name = 'AutoNightAutomatic' })
foreach ($expected in $expectedModes) {
    $row = @($modeRows | Where-Object { $_.GetAttribute('Index') -eq $expected.Index })
    Assert-That ($row.Count -eq 1 -and $row[0].GetAttribute('Content') -eq "{CustomResource $($expected.Name)}") "Night Mode enum choice $($expected.Index) is missing or mislocalized."
    Assert-That ($row[0].GetAttribute('SelectedValue') -eq '{x:Bind ConvertMode(ViewModel.Mode), BindBack=ConvertModeBack, Mode=TwoWay}') "Night Mode choice '$($expected.Name)' lost the two-way Mode binding."
    Assert-That ($row[0].GetAttribute('Click') -eq 'UpdateTheme_Click' -and $row[0].GetAttribute('AutomationProperties.Name') -eq "{CustomResource $($expected.Name)}") "Night Mode choice '$($expected.Name)' must apply immediately and remain accessible."
    Assert-That ($row[0].GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') "Night Mode choice '$($expected.Name)' lost its phone touch target."
}
Assert-That ($code -match 'private void ConvertModeBack\(int mode\)[\s\S]*?ViewModel\.Mode = \(NightMode\)mode;') 'The selected mode must still be written through the existing view model.'
Assert-That ($code -match 'private void UpdateTheme_Click\(object sender, RoutedEventArgs e\)[\s\S]*?ViewModel\.UpdateTheme\(\);') 'Changing a mode must keep the existing immediate theme-apply handler.'
Assert-That ($viewModel -match 'Settings\.Appearance\.UpdateTimer\(\)' -and $viewModel -match 'Aggregator\.Publish\(new UpdateDefaultBackground') 'The apply action must still update the schedule and existing theme/background state.'

# Manual and sunrise/sunset schedules retain their settings, location command, current values, and picker semantics.
$schedule = @($groups | Where-Object { $_.GetAttribute('Header') -eq '{CustomResource AutoNightSchedule}' })
Assert-That ($schedule.Count -eq 1 -and $schedule[0].GetAttribute('Visibility') -match 'NightMode\.Scheduled') 'The schedule card must stay limited to Scheduled mode.'
Assert-That ($schedule[0].GetAttribute('Footer') -eq '{x:Bind ConvertSunDate(ViewModel.IsLocationBased, ViewModel.Location), Mode=OneWay}') 'The live sunrise/sunset summary binding was removed.'
$location = $xaml.SelectSingleNode("//*[local-name()='CheckBox'][@*[local-name()='Name']='AutoNightLocation']")
Assert-That ($null -ne $location -and $location.GetAttribute('Content') -eq '{CustomResource AutoNightLocation}' -and $location.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AutoNightLocation}') 'The local sunrise/sunset choice must keep its localized label and accessible name.'
Assert-That ($location.GetAttribute('IsChecked') -eq '{x:Bind ViewModel.IsLocationBased, Mode=TwoWay}' -and $location.GetAttribute('Click') -eq 'UpdateTheme_Click') 'The local-time option must preserve its two-way settings binding and immediate apply behavior.'
$from = $xaml.SelectSingleNode("//*[local-name()='BadgeButton'][@Content='{CustomResource AutoNightFrom}']")
$to = $xaml.SelectSingleNode("//*[local-name()='BadgeButton'][@Content='{CustomResource AutoNightTo}']")
foreach ($entry in @(@{ Element = $from; Picker = 'FromPicker'; Property = 'From'; Label = 'AutoNightFrom' }, @{ Element = $to; Picker = 'ToPicker'; Property = 'To'; Label = 'AutoNightTo' })) {
    Assert-That ($null -ne $entry.Element -and $entry.Element.GetAttribute('Badge') -eq "{x:Bind ConvertTimeSpan(ViewModel.$($entry.Property)), Mode=OneWay}") "The '$($entry.Label)' time value is missing."
    Assert-That ($entry.Element.GetAttribute('AutomationProperties.Name') -eq "{CustomResource $($entry.Label)}" -and $entry.Element.GetAttribute('AutomationProperties.ItemStatus') -eq "{x:Bind ConvertTimeSpan(ViewModel.$($entry.Property)), Mode=OneWay}") "The '$($entry.Label)' picker must announce its current time."
    $flyout = $entry.Element.SelectSingleNode("./*[local-name()='Button.Flyout']/*[local-name()='TimePickerFlyout']")
    Assert-That ($null -ne $flyout -and $flyout.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq $entry.Picker) "The '$($entry.Label)' native time picker is missing."
    Assert-That ($flyout.GetAttribute('Time') -eq "{x:Bind ViewModel.$($entry.Property), Mode=TwoWay}" -and $flyout.GetAttribute('TimePicked') -eq 'UpdateTheme_Picked') "The '$($entry.Label)' picker must keep two-way save and apply-on-pick semantics."
}
$updateLocation = $xaml.SelectSingleNode("//*[local-name()='BadgeButton'][@Content='{CustomResource AutoNightUpdateLocation}']")
Assert-That ($null -ne $updateLocation -and $updateLocation.GetAttribute('Command') -eq '{x:Bind ViewModel.UpdateLocationCommand}' -and $updateLocation.GetAttribute('Badge') -eq '{x:Bind ViewModel.Town, Mode=OneWay}') 'The location-update action and town summary must keep their current bindings.'
Assert-That ($updateLocation.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AutoNightUpdateLocation}' -and $updateLocation.GetAttribute('AutomationProperties.ItemStatus') -eq '{x:Bind ViewModel.Town, Mode=OneWay}') 'The location button must expose its action and current town accessibly.'
Assert-That ($code -match 'FromPicker\.ClockIdentifier = GlobalizationPreferences\.Clocks\.FirstOrDefault\(\)' -and $code -match 'ToPicker\.ClockIdentifier = GlobalizationPreferences\.Clocks\.FirstOrDefault\(\)') 'Time pickers must continue using the device clock display preference.'
Assert-That ($code -match 'ApiInfo\.CanUseNewFlyoutPlacementMode') 'The optional flyout placement must remain API-gated for older builds.'
Assert-That ($code -match 'private void UpdateTheme_Picked\(TimePickerFlyout sender, TimePickedEventArgs args\)[\s\S]*?ViewModel\.UpdateTheme\(\);') 'Only a committed time selection must trigger immediate schedule recalculation.'
Assert-That ($viewModel -match 'From = new TimeSpan\(22, 0, 0\)' -and $viewModel -match 'To = new TimeSpan\(9, 0, 0\)' -and $viewModel -match 'Settings\.Appearance\.IsLocationBased = value') 'Existing defaults and location-based schedule persistence changed.'
Assert-That ($viewModel -match 'Settings\.Appearance\.From = value' -and $viewModel -match 'Settings\.Appearance\.To = value') 'Manual start/end times must remain persisted through the existing settings service.'

# Automatic mode is offered only when the device has a light sensor; its persisted threshold is adjustable and announced.
$automaticMode = @($modeRows | Where-Object { $_.GetAttribute('Index') -eq '2' })
Assert-That ($automaticMode.Count -eq 1 -and $automaticMode[0].GetAttribute('Visibility') -eq '{x:Bind ConvertAutomaticVisibility(ViewModel.IsAutomaticNightModeAvailable), Mode=OneWay}') 'Automatic mode must be hidden when the device has no ambient-light sensor.'
$automatic = @($groups | Where-Object { $_.GetAttribute('Header') -eq '{CustomResource AutoNightBrightness}' })
Assert-That ($automatic.Count -eq 1 -and $automatic[0].GetAttribute('Visibility') -match 'NightMode\.Automatic') 'The existing Automatic-mode section must remain conditional on its enum value.'
$slider = $xaml.SelectSingleNode("//*[local-name()='Slider']")
Assert-That ($null -ne $slider -and $slider.GetAttribute('Minimum') -eq '0' -and $slider.GetAttribute('Maximum') -eq '100' -and $slider.GetAttribute('StepFrequency') -eq '1') 'The ambient-light threshold must be a one-percent-step 0–100 control.'
Assert-That ($slider.GetAttribute('Value') -eq '{x:Bind ViewModel.ThresholdPercent, Mode=TwoWay}' -and $slider.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AutoNightBrightness}') 'The accessible threshold slider must persist through the settings view model.'
Assert-That ($automatic[0].GetAttribute('Footer') -eq '{x:Bind ConvertBrightness(ViewModel.ThresholdPercent), Mode=OneWay}') 'The explanatory threshold percentage must follow the slider value.'
Assert-That ($viewModel -match 'Threshold = normalized / 100\.0f' -and $settings -match 'LightSensor\.GetDefault\(\)' -and $settings -match 'ReadingChanged \+= LightSensor_ReadingChanged' -and $settings -match 'brightness < Threshold') 'Automatic mode must read the device sensor and apply its saved threshold.'
Assert-That ($settings -match 'Math\.Max\(30000u, _lightSensor\.MinimumReportInterval\)' -and $settings -match 'ReadingChanged -= LightSensor_ReadingChanged') 'The sensor must use a bounded report rate and unsubscribe when Automatic mode is left.'

# Existing RU and EN strings and mobile token references resolve; no new localization is needed.
$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($token in [regex]::Matches($page, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
    Assert-That ($tokenKeys -contains $token) "Unresolved mobile design token '$token'."
}
$resourceKeys = @([regex]::Matches($page, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$resourceKeys += @('GpsDisabledAlert', 'AppName', 'ConnectingToProxyEnable', 'Cancel', 'AutoNightUpdateLocationInfo', 'AutoNightBrightnessInfo')
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path (Join-Path $stringsRoot $culture) 'Resources.resw'
    foreach ($key in $resourceKeys | Sort-Object -Unique) {
        [void](Read-ResourceValue $resourcePath $key)
    }
    $sunSummary = Read-ResourceValue $resourcePath 'AutoNightUpdateLocationInfo'
    Assert-That ($sunSummary.Contains('{0}') -and $sunSummary.Contains('{1}')) "$culture sunrise/sunset text must retain both formatted times."
    $brightnessInfo = Read-ResourceValue $resourcePath 'AutoNightBrightnessInfo'
    Assert-That ($brightnessInfo.Contains('{0}')) "$culture ambient-light explanation must preserve its formatted value."
}

Write-Output "PASS: $script:checks Night Mode portrait composition, route, three enum modes, schedule/location/clock-format bindings, picker apply/cancel semantics, keyboard-safe native controls, RU/EN resources, accessibility, shared mobile tokens and Windows 10 Mobile 15063/C# 7.3 source checks. Static only; no theme/account state, build, install or device operation was performed."
