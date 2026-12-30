$ErrorActionPreference = 'Stop'

function Assert([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$projectRoot = Join-Path $PSScriptRoot '../../Amugram'
$protoPath = Join-Path $projectRoot 'Services/ProtoService.cs'
$viewModelPath = Join-Path $projectRoot 'ViewModels/SettingsViewModel.cs'
$pagePath = Join-Path $projectRoot 'Views/SettingsPage.xaml.cs'
$xamlPath = Join-Path $projectRoot 'Views/SettingsPage.xaml'
$proto = [IO.File]::ReadAllText($protoPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$page = [IO.File]::ReadAllText($pagePath)
$xaml = [IO.File]::ReadAllText($xamlPath)

# Inspect the shipped ARM32 TDLib WinMD directly. The palette arrives as an
# update; this version has a setter but no corresponding palette query.
$tdApi = @(& (Join-Path $PSScriptRoot 'Inspect-TdApi.ps1') -Pattern '^(UpdateProfileAccentColors|ProfileAccentColor|ProfileAccentColors|SetProfileAccentColor|GetProfileAccentColors)$') -join "`n"
Assert ($tdApi -match 'UpdateProfileAccentColors properties: AvailableAccentColorIds,Colors ctor: colors,availableAccentColorIds') 'ARM32 TDLib UpdateProfileAccentColors payload changed or is unavailable.'
Assert ($tdApi -match 'ProfileAccentColor properties: MinChannelChatBoostLevel,MinSupergroupChatBoostLevel,DarkThemeColors,LightThemeColors,Id') 'ARM32 TDLib profile accent color palette fields changed.'
Assert ($tdApi -match 'ProfileAccentColors properties: StoryColors,BackgroundColors,PaletteColors') 'ARM32 TDLib profile palette color fields changed.'
Assert ($tdApi -match 'SetProfileAccentColor properties: ProfileBackgroundCustomEmojiId,ProfileAccentColorId ctor: profileAccentColorId,profileBackgroundCustomEmojiId') 'ARM32 TDLib profile accent setter is unavailable or changed.'
Assert ($tdApi -notmatch 'GetProfileAccentColors') 'TDLib gained a palette query; revisit the update-driven cache design.'

$updateBranch = $proto.IndexOf('else if (update is UpdateProfileAccentColors updateProfileAccentColors)')
$publish = $proto.IndexOf('_aggregator.Publish(update)')
Assert ($updateBranch -ge 0 -and $publish -gt $updateBranch) 'ProtoService must cache the palette update before publishing it.'
Assert ($proto.Contains('updateProfileAccentColors.Colors?.ToArray()')) 'ProtoService must snapshot server-provided palette entries.'
Assert ($proto.Contains('updateProfileAccentColors.AvailableAccentColorIds?.ToArray()')) 'ProtoService must snapshot server-authorized color IDs.'
Assert ($proto.Contains('foreach (var id in _availableProfileAccentColorIds)')) 'ProtoService must preserve server-specified choice ordering.'
Assert ($proto.Contains('GetAvailableProfileAccentColors()')) 'The cached available palette accessor is missing.'

Assert ($viewModel.Contains('IHandle<UpdateProfileAccentColors>')) 'SettingsViewModel must react when the server palette changes.'
Assert ($viewModel.Contains('CanSetProfileAccentColors => _isPremium && _hasProfileAccentColors')) 'The UI must be gated on Premium and a real palette.'
Assert ($viewModel.Contains('new SetProfileAccentColor(profileAccentColorId, user.ProfileBackgroundCustomEmojiId)')) 'Changing color must preserve the current profile background emoji ID.'
Assert ($viewModel.Contains('GetAvailableProfileAccentColors().Any(color => color.Id == profileAccentColorId)')) 'The setter must reject IDs outside the current server palette.'

Assert ($xaml.Contains('x:Name="ProfileAccentColorButton"')) 'Profile accent color control is missing.'
Assert ($xaml.Contains('Click="ProfileAccentColor_Click"')) 'Profile accent color control is not connected.'
Assert ($xaml.Contains('Visibility="Collapsed"')) 'Profile accent button must start hidden until rights and palette are known.'
Assert ($page.Contains('GetAvailableProfileAccentColors()')) 'The picker must read palette colors from the TDLib cache.'
Assert ($page.Contains('themedColors?.PaletteColors')) 'The picker must render TDLib palette values, not invented colors.'
Assert ($page.Contains('if (response is Ok)')) 'The picker must close only after TDLib acknowledges the change.'
Assert ($page.Contains('response as Error')) 'The picker must surface TDLib setter errors.'
Assert ($page.Contains('WasApplied = true')) 'The settings page refresh flag must be set only on success.'

'PASS: ARM32 WinMD exposes an update-driven profile palette and SetProfileAccentColor, with no palette query; source checks confirm server-ordered caching, Premium gating, profile emoji preservation, live touch picker, and acknowledged error lifecycle.'
