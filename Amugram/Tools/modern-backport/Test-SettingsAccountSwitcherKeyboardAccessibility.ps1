$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $app 'Views/SettingsPage.xaml'
$codePath = Join-Path $app 'Views/SettingsPage.xaml.cs'
$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
try { [xml]$xaml = $xamlText } catch { throw "SettingsPage XAML is invalid: $_" }

$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$button = $xaml.SelectSingleNode("//*[@x:Name='AccountExpandButton']", $ns)
$glyph = $xaml.SelectSingleNode("//*[@x:Name='AccountsExpandIcon']", $ns)
if ($null -eq $button -or $button.LocalName -ne 'Button' -or
    $button.GetAttribute('Width') -ne '44' -or $button.GetAttribute('Height') -ne '44' -or
    $button.GetAttribute('MinWidth') -ne '44' -or $button.GetAttribute('MinHeight') -ne '44' -or
    $button.GetAttribute('Click') -ne 'AccountExpand_Click' -or
    $null -eq $glyph -or $glyph.ParentNode -ne $button) {
    throw 'Account switcher expansion must be a separate accessible 44x44 UWP Button around its decorative chevron.'
}

foreach ($key in @('AccDescrShowAccounts', 'AccDescrHideAccounts')) {
    foreach ($culture in @('en', 'ru')) {
        $resourcePath = Join-Path $app "Strings/$culture/Resources.resw"
        [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$key']/value")) {
            throw "Missing localized resource $key for $culture."
        }
    }
}

foreach ($pattern in @(
    'private void AccountExpand_Click\(',
    'AccountExpand_Click\s*\([^)]*\)\s*\{\s*ToggleAccountsExpanded\(\);',
    'Strings\.Resources\.AccDescrHideAccounts',
    'Strings\.Resources\.AccDescrShowAccounts',
    'AutomationProperties\.SetName\(AccountExpandButton',
    'AccountHeader\.AddHandler\(UIElement\.PointerPressedEvent',
    'AccountHeader\.AddHandler\(UIElement\.PointerReleasedEvent',
    'if \(source is ButtonBase\) return true;'
)) {
    if ($code -notmatch $pattern) { throw "Missing account switcher keyboard/accessibility contract: $pattern" }
}

Write-Output 'PASS: Settings account switcher uses a separate 44x44 accessible Button with a dynamic localized name; the header touch gesture and nested action guards remain intact.'
