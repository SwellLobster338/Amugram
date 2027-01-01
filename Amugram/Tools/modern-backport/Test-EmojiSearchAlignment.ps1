#requires -Version 7.2
$ErrorActionPreference = 'Stop'
[xml]$xaml = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Drawers/EmojiDrawer.xaml') -Raw
$style = $xaml.SelectSingleNode("//*[local-name()='Style' and @*[local-name()='Key']='EmojiSearchTextBoxStyle']")
$field = $xaml.SelectSingleNode("//*[local-name()='TextBox' and @*[local-name()='Name']='FieldEmoji']")
if (!$style -or !$field -or $field.GetAttribute('Style') -ne '{StaticResource EmojiSearchTextBoxStyle}' -or
    $field.GetAttribute('Height') -ne '44' -or $field.HasAttribute('Padding')) {
    throw 'Emoji search must use the centered template and retain its touch height.'
}
if (!$style.SelectSingleNode("./*[local-name()='Setter' and @Property='Padding' and @Value='0,12,0,12']")) {
    throw 'Emoji search needs symmetric vertical padding.'
}
foreach ($name in 'ContentElement','PlaceholderTextContentPresenter') {
    $part = $style.SelectSingleNode(".//*[@*[local-name()='Name']='$name']")
    if (!$part -or $part.GetAttribute('Margin') -ne '{TemplateBinding BorderThickness}' -or
        $part.GetAttribute('Padding') -ne '{TemplateBinding Padding}' -or
        $part.HasAttribute('Height') -or $part.HasAttribute('VerticalAlignment')) {
        throw "Emoji search part $name does not share the text origin."
    }
}
if (!$style.SelectSingleNode(".//*[local-name()='Button' and @*[local-name()='Name']='DeleteButton']")) {
    throw 'Emoji search clear button is missing.'
}
'PASS: emoji search text and placeholder share a centered native template.'
