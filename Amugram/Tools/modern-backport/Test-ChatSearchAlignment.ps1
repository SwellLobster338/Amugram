#requires -Version 7.2
$ErrorActionPreference = 'Stop'
[xml]$doc = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatSearchBar.xaml') -Raw
function Get-NamedElement([string]$name) {
    $doc.SelectSingleNode("//*[@*[local-name()='Name']='$name']")
}
$panel = Get-NamedElement 'TopPanel'
$columns = @($panel.SelectNodes('./*[local-name()="Grid.ColumnDefinitions"]/*'))
if ($columns.Count -ne 5 -or $columns[0].GetAttribute('Width') -ne '*') { throw 'Search field must retain remaining width.' }
foreach ($column in $columns[1..4]) {
    if ($column.GetAttribute('Width') -ne 'Auto') { throw 'Hidden controls must not reserve space.' }
}
foreach ($name in 'SearchPrevious','SearchNext','CloseButton') {
    $button = Get-NamedElement $name
    if (!$button -or $button.GetAttribute('Width') -ne '40' -or
        $button.GetAttribute('Height') -ne '40' -or
        $button.GetAttribute('VerticalAlignment') -ne 'Center' -or
        $button.GetAttribute('HorizontalAlignment') -ne 'Center') { throw "Unaligned button: $name" }
}
$field = Get-NamedElement 'Field'
$query = Get-NamedElement 'QueryButton'
if ($field.GetAttribute('Grid.Column') -ne '1' -or $query.GetAttribute('Grid.Column') -ne '0' -or
    $query.GetAttribute('VerticalAlignment') -ne 'Center') { throw 'Search icon must precede the field.' }
$style = $doc.SelectSingleNode("//*[local-name()='Style' and @*[local-name()='Key']='MobileChatSearchTextBoxStyle']")
if (!$style.SelectSingleNode("./*[local-name()='Setter' and @Property='Padding' and @Value='2,6,4,6']") -or
    !$style.SelectSingleNode("./*[local-name()='Setter' and @Property='VerticalContentAlignment' and @Value='Center']")) {
    throw 'Search text padding or alignment missing.'
}
foreach ($name in 'ContentElement','PlaceholderTextContentPresenter') {
    $element = Get-NamedElement $name
    if (!$element -or $element.GetAttribute('Margin') -ne '{TemplateBinding BorderThickness}' -or
        $element.GetAttribute('Padding') -ne '{TemplateBinding Padding}' -or
        $element.HasAttribute('Height') -or $element.HasAttribute('VerticalAlignment')) {
        throw "Search text template does not center or pad $name."
    }
    foreach ($setter in $style.SelectNodes(".//*[local-name()='Setter' and @Target='$name.Padding']")) {
        if ($setter.GetAttribute('Value') -notmatch '^(0|2),6,4,6$') {
            throw "Search text vertical offset differs in a visual state: $name."
        }
    }
}
if ((Get-NamedElement 'RightPanel').GetAttribute('VerticalAlignment') -ne 'Center') { throw 'Filter button is not centered.' }
'PASS: search text and placeholder share a native template origin and symmetric padding.'
