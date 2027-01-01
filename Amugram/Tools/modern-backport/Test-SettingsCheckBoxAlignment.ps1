$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$ns = [Xml.XmlNamespaceManager]::new([Xml.NameTable]::new())
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
[xml]$styles = Get-Content (Join-Path $root 'Common/CommonStyles.xaml') -Raw
$style = $styles.SelectSingleNode('//*[@x:Key="AmugramSettingsNativeCheckBoxStyle"]', $ns)
if (!$style) { throw 'Settings checkbox style missing.' }
$glyph = $style.SelectSingleNode('.//*[@x:Name="CheckBorder"]', $ns)
$content = $style.SelectSingleNode('.//*[local-name()="ContentPresenter"]', $ns)
if (!$glyph -or !$content -or $glyph.VerticalAlignment -ne 'Center' -or
    $content.VerticalAlignment -ne 'Center' -or $glyph.Height -ne '20') {
    throw 'The checkbox indicator and label must be centered in the same row.'
}
foreach ($state in @('UncheckedNormal','CheckedNormal','CheckedDisabled','IndeterminateNormal')) {
    if (!$style.SelectSingleNode(".//*[@x:Name='$state']", $ns)) { throw "Missing checkbox state $state." }
}
foreach ($file in Get-ChildItem (Join-Path $root 'Views/Settings') -Recurse -Filter '*.xaml') {
    [xml]$page = Get-Content $file.FullName -Raw
    foreach ($box in $page.SelectNodes('//*[local-name()="CheckBox"]')) {
        if ($box.Style -ne '{StaticResource AmugramSettingsNativeCheckBoxStyle}') {
            throw "$($file.Name) contains an unaligned checkbox."
        }
    }
}
$desktopStyle = $styles.SelectSingleNode('//*[@x:Key="AmugramSettingsCheckBoxStyle"]', $ns)
if (!$desktopStyle -or $desktopStyle.SelectNodes('.//*[@VerticalAlignment="Center"]').Count -lt 2) {
    throw 'Desktop settings checkbox content and indicator must both be centered.'
}
[xml]$storage = Get-Content (Join-Path $root 'Views/Settings/SettingsStorageOptimizationPage.xaml') -Raw
$storageStyle = $storage.SelectSingleNode('//*[@x:Key="DefaultCheckBoxStyle"]', $ns)
$storageGlyph = $storageStyle.SelectSingleNode('.//*[@x:Name="NormalRectangle"]/..', $ns)
$storageLabel = $storageStyle.SelectSingleNode('.//*[@x:Name="ContentPresenter"]', $ns)
if (!$storageGlyph -or !$storageLabel -or $storageGlyph.VerticalAlignment -ne 'Center' -or
    $storageLabel.VerticalAlignment -ne '{TemplateBinding VerticalContentAlignment}') {
    throw 'Storage category checkbox must center its indicator and content.'
}
'PASS: settings checkbox indicators and labels share a centered row.'
