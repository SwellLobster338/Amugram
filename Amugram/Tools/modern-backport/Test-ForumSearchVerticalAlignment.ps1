#requires -Version 7.2
$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml'
[xml]$xaml = Get-Content -LiteralPath $xamlPath -Raw
$style = $xaml.SelectSingleNode("//*[local-name()='Style' and @*[local-name()='Key']='ForumSearchInputStyle']")
if ($null -eq $style) { throw 'Forum topic search TextBox style was not found.' }

$padding = $style.SelectSingleNode("./*[local-name()='Setter' and @*[local-name()='Property']='Padding']")
$verticalAlignment = $style.SelectSingleNode("./*[local-name()='Setter' and @*[local-name()='Property']='VerticalContentAlignment']")
if ($null -eq $padding -or $padding.GetAttribute('Value') -ne '0,6,12,6') {
    throw 'Forum search text must not have asymmetric top/bottom padding that shifts its visual baseline.'
}
if ($null -eq $verticalAlignment -or $verticalAlignment.GetAttribute('Value') -ne 'Center') {
    throw 'Forum search input must center typed text and placeholder vertically.'
}

$content = $style.SelectSingleNode(".//*[local-name()='ScrollViewer' and @*[local-name()='Name']='ContentElement']")
$placeholder = $style.SelectSingleNode(".//*[local-name()='TextBlock' and @*[local-name()='Name']='PlaceholderTextContentPresenter']")
$delete = $style.SelectSingleNode(".//*[local-name()='Button' and @*[local-name()='Name']='DeleteButton']")
$visible = $style.SelectSingleNode(".//*[local-name()='VisualState' and @*[local-name()='Name']='ButtonVisible']")
if ($null -eq $content -or $content.GetAttribute('VerticalContentAlignment') -ne '{TemplateBinding VerticalContentAlignment}' -or
    $content.HasAttribute('Height') -or $content.GetAttribute('Margin') -ne '{TemplateBinding BorderThickness}' -or
    $content.GetAttribute('Padding') -ne '{TemplateBinding Padding}' -or
    $content.GetAttribute('Foreground') -ne '{TemplateBinding Foreground}' -or
    $content.GetAttribute('FontSize') -ne '{TemplateBinding FontSize}' -or
    $content.GetAttribute('FontFamily') -ne '{TemplateBinding FontFamily}' -or
    $null -eq $placeholder -or $placeholder.GetAttribute('VerticalAlignment') -ne 'Center' -or
    $placeholder.GetAttribute('Margin') -ne '{TemplateBinding BorderThickness}' -or
    $placeholder.GetAttribute('Padding') -ne '{TemplateBinding Padding}' -or
    $placeholder.GetAttribute('Text') -ne '{TemplateBinding PlaceholderText}' -or
    $null -eq $delete -or $null -eq $visible) {
    throw 'The W10M TextBox template must explicitly center both text parts and preserve the clear button.'
}
$focused = $style.SelectSingleNode(".//*[local-name()='VisualState' and @*[local-name()='Name']='Focused']")
$selection = $style.SelectSingleNode("./*[local-name()='Setter' and @*[local-name()='Property']='SelectionHighlightColor']")
$searchBox = $xaml.SelectSingleNode("//*[local-name()='TextBox' and @*[local-name()='Name']='SearchBox']")
if ($null -eq $focused -or $null -eq $selection -or $null -eq $searchBox -or
    [string]::IsNullOrWhiteSpace($searchBox.GetAttribute('AutomationProperties.Name')) -or
    [string]::IsNullOrWhiteSpace($delete.GetAttribute('AutomationProperties.Name'))) {
    throw 'Search must retain focus, selection highlight and accessible names for input and clear.'
}
$icon = $xaml.SelectSingleNode("//*[local-name()='Grid' and @Width='18' and @Height='18' and @VerticalAlignment='Center' and ./*[local-name()='Ellipse'] and ./*[local-name()='Line']]")
if ($null -eq $icon) { throw 'Forum search must center its magnifier geometry without font baseline offsets.' }

Write-Output 'PASS: forum search text, placeholder and magnifier have explicit vertical centering; clear remains available.'
