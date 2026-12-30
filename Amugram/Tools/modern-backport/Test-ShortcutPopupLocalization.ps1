$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/Popups/EditShortcutPopup.xaml'
$codePath = Join-Path $app 'Views/Popups/EditShortcutPopup.xaml.cs'
$shortcutsPageCodePath = Join-Path $app 'Views/Settings/SettingsShortcutsPage.xaml.cs'
$shortcutsServicePath = Join-Path $app 'Services/ShortcutsService.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$shortcutsPageCode = [IO.File]::ReadAllText((Resolve-Path $shortcutsPageCodePath))
$shortcutsService = [IO.File]::ReadAllText((Resolve-Path $shortcutsServicePath))
try { [xml]$xaml = $xamlText } catch { throw "EditShortcutPopup XAML is invalid: $_" }

$header = $xaml.SelectSingleNode("//*[local-name()='HeaderedControl']")
if ($null -eq $header -or $header.GetAttribute('Header') -ne '{CustomResource ShortcutPressCombination}') {
    throw 'The edit-shortcut prompt must use a localized resource instead of hardcoded English.'
}
if ($xamlText -match 'Press desired key combination') {
    throw 'The hardcoded English edit-shortcut prompt is still present.'
}
foreach ($language in @('ru', 'en')) {
    $resourcesPath = Join-Path $app "Strings/$language/Resources.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcesPath))
    if ($null -eq $resources.SelectSingleNode("/root/data[@name='ShortcutPressCombination']/value")) {
        throw "$language shortcut prompt translation is missing."
    }
}
if ($code -notmatch 'PrimaryButtonText = Strings\.Resources\.OK;' -or
    $code -notmatch 'SecondaryButtonText = Strings\.Resources\.Cancel;') {
    throw 'Shortcut confirmation and cancel actions must remain localized.'
}
if ($code -notmatch 'Title = info\.DisplayName;') {
    throw 'The edit-shortcut dialog title must use the localized command display name.'
}

if ($shortcutsPageCode -notmatch 'button\.Content = info\.DisplayName;') {
    throw 'The shortcuts list must render the localized command display name.'
}
if ($shortcutsService -notmatch 'LocaleService\.Current\.GetString\("ShortcutCategoryApp"\)' -or
    $shortcutsService -notmatch 'LocaleService\.Current\.GetString\("ShortcutCategoryChats"\)' -or
    $shortcutsService -notmatch 'LocaleService\.Current\.GetString\("ShortcutCategoryFolders"\)' -or
    $shortcutsService -notmatch 'LocaleService\.Current\.GetString\(resourceKey\)') {
    throw 'Shortcut command labels and category headers must come from localized resources.'
}

$shortcutKeys = @(
    'ShortcutCategoryApp', 'ShortcutCategoryChats', 'ShortcutCategoryFolders',
    'ShortcutClose', 'ShortcutLock', 'ShortcutMinimize', 'ShortcutQuit', 'ShortcutSearch',
    'ShortcutPreviousChat', 'ShortcutNextChat', 'ShortcutFirstChat', 'ShortcutLastChat', 'ShortcutSelfChat',
    'ShortcutPreviousFolder', 'ShortcutNextFolder', 'ShortcutAllChats', 'ShortcutFolder1', 'ShortcutFolder2',
    'ShortcutFolder3', 'ShortcutFolder4', 'ShortcutFolder5', 'ShortcutFolder6', 'ShortcutLastFolder', 'ShortcutArchive'
)
foreach ($language in @('ru', 'en')) {
    $resourcesPath = Join-Path $app "Strings/$language/Resources.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcesPath))
    foreach ($key in $shortcutKeys) {
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$key']/value")) {
            throw "$language shortcut localization is missing: $key."
        }
    }
}

'PASS: shortcut commands, categories and the edit dialog are localized for English and Russian.'
