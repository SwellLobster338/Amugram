$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$xamlPath = Join-Path $repoRoot 'Amugram\Amugram\Views\MainPage.xaml'
$codeBehindPath = Join-Path $repoRoot 'Amugram\Amugram\Views\MainPage.xaml.cs'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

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

Require $named.ContainsKey('CallsEmptyState') 'Calls empty-state container is missing.'
Require $named.ContainsKey('CallsEmptyIcon') 'Calls empty-state icon is missing.'
Require $named.ContainsKey('CallsEmptyText') 'Calls empty-state text is missing.'

$state = $named['CallsEmptyState']
$icon = $named['CallsEmptyIcon']
$text = $named['CallsEmptyText']
$surface = $icon.ParentNode

Require ($state.GetAttribute('Visibility') -match 'ViewModel\.Calls\.Items\.IsEmpty') 'Calls empty state must continue to follow the call collection state.'
Require ($surface.LocalName -eq 'Border' -and $surface.GetAttribute('Width') -eq '56' -and $surface.GetAttribute('Height') -eq '56' -and $surface.GetAttribute('CornerRadius') -eq '28') 'The call glyph must sit in a round 56 px visual surface.'
Require ($surface.GetAttribute('Background') -match 'AmugramMobilePressedBrush') 'The call glyph surface must use the shared accent-tinted mobile token.'
Require ($icon.GetAttribute('Glyph') -eq [string][char]0xE717 -and $icon.GetAttribute('FontFamily') -match 'SymbolThemeFontFamily') 'The empty Calls state must use the semantic phone glyph, not a calendar symbol.'
Require ($icon.GetAttribute('HorizontalAlignment') -eq 'Center' -and $icon.GetAttribute('VerticalAlignment') -eq 'Center') 'The call glyph must be centered inside its surface.'
Require ($text.GetAttribute('Text') -eq '{CustomResource NoCallLog}' -and $text.GetAttribute('TextWrapping') -eq 'Wrap' -and $text.GetAttribute('TextAlignment') -eq 'Center') 'The localized empty-state message must remain centered and wrap on narrow screens.'

$codeBehind = [IO.File]::ReadAllText($codeBehindPath)
Require ($codeBehind -match 'CallsEmptyText\.Text\s*=\s*missedOnly[\s\S]*?Additional\.CallsEmptyMissed') 'The missed-calls filter must keep its dedicated localized empty message.'

foreach ($language in @('en', 'ru')) {
    $resources = New-Object System.Xml.XmlDocument
    $resources.XmlResolver = $null
    $resources.Load((Join-Path $repoRoot "Amugram\Amugram\Strings\$language\Resources.resw"))
    $entry = $resources.SelectSingleNode("//*[local-name()='data' and @name='NoCallLog']/*[local-name()='value']")
    Require ($null -ne $entry -and -not [string]::IsNullOrWhiteSpace($entry.InnerText)) "The $language no-call-history text is missing."
}

Write-Output 'PASS: Calls empty state uses a centered, theme-aware phone mark and localized wrapping text; missed-call wording remains connected.'
