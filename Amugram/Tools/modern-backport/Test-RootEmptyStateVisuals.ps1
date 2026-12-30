$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$xamlPath = Join-Path $repoRoot 'Amugram\Amugram\Views\MainPage.xaml'
$xaml = New-Object System.Xml.XmlDocument
$xaml.XmlResolver = $null
$xaml.Load($xamlPath)
$ns = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$named = @{}
foreach ($node in $xaml.SelectNodes('//*[@x:Name]', $ns)) {
    $name = $node.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml')
    $named[$name] = $node
}

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

foreach ($stateName in @('Calls', 'Contacts')) {
    $state = $named["${stateName}EmptyState"]
    $icon = $named["${stateName}EmptyIcon"]
    $text = $named["${stateName}EmptyText"]
    Require ($null -ne $state -and $null -ne $icon -and $null -ne $text) "$stateName empty-state controls are incomplete."

    $surface = $icon.ParentNode
    Require ($surface.LocalName -eq 'Border' -and $surface.GetAttribute('Width') -eq '56' -and $surface.GetAttribute('Height') -eq '56' -and $surface.GetAttribute('CornerRadius') -eq '28') "$stateName glyph must sit in a round 56 px visual surface."
    Require ($surface.GetAttribute('Background') -match 'AmugramMobilePressedBrush') "$stateName glyph surface must use the shared accent-tinted mobile token."
    Require ($icon.GetAttribute('FontFamily') -match 'SymbolThemeFontFamily' -and $icon.GetAttribute('HorizontalAlignment') -eq 'Center' -and $icon.GetAttribute('VerticalAlignment') -eq 'Center') "$stateName glyph must use the platform symbol font and be centered."
    $resource = if ($stateName -eq 'Calls') { 'NoCallLog' } else { 'NoContacts' }
    Require ($text.GetAttribute('Text') -eq "{CustomResource $resource}" -and $text.GetAttribute('TextWrapping') -eq 'Wrap' -and $text.GetAttribute('TextAlignment') -eq 'Center') "$stateName localized empty message must wrap and remain centered."
}

Require ($named['CallsEmptyIcon'].GetAttribute('Glyph') -eq [string][char]0xE717) 'Calls must use the semantic phone icon.'
Require ($named['ContactsEmptyIcon'].GetAttribute('Glyph') -eq [string][char]0xE716) 'Contacts must use the semantic people icon.'

foreach ($language in @('en', 'ru')) {
    $resources = New-Object System.Xml.XmlDocument
    $resources.XmlResolver = $null
    $resources.Load((Join-Path $repoRoot "Amugram\Amugram\Strings\$language\Resources.resw"))
    foreach ($key in @('NoCallLog', 'NoContacts')) {
        $entry = $resources.SelectSingleNode("//*[local-name()='data' and @name='$key']/*[local-name()='value']")
        Require ($null -ne $entry -and -not [string]::IsNullOrWhiteSpace($entry.InnerText)) "$language localized empty message '$key' is missing."
    }
}

Write-Output 'PASS: Calls and Contacts use matching themed empty-state surfaces, semantic icons and wrapping localized text.'
