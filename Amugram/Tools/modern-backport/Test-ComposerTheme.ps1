$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Themes/Generic.xaml')
$style = $doc.SelectSingleNode('//*[local-name()="Style" and @TargetType="chats:ChatTextBox"]')
if (!$style) { throw 'Chat input style missing' }
foreach ($brush in @('PageHeaderForegroundBrush','TelegramSeparatorMediumBrush')) {
    if (!$style.OuterXml.Contains("{ThemeResource $brush}")) { throw "Missing $brush" }
}
$disabled = $style.SelectSingleNode('.//*[local-name()="VisualState" and @*[local-name()="Name"]="Disabled"]')
foreach ($property in @('Background','BorderBrush')) {
    $animation = $disabled.SelectSingleNode("./*[local-name()='Storyboard']/*[@*[name()='Storyboard.TargetName']='BorderElement' and @*[name()='Storyboard.TargetProperty']='$property']/*")
    if (!$animation -or $animation.GetAttribute("Value") -ne 'Transparent') { throw "Disabled input paints $property" }
}
Write-Output 'Composer theme checks passed'
