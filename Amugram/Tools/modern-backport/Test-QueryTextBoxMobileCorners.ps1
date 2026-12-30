$ErrorActionPreference = 'Stop'

$stylePath = Join-Path $PSScriptRoot '../../Amugram/Common/CommonStyles.xaml'
$sharedMediaPath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml'
$styleSource = [IO.File]::ReadAllText((Resolve-Path $stylePath))
$sharedMedia = [IO.File]::ReadAllText((Resolve-Path $sharedMediaPath))
try { [xml]$styleDocument = $styleSource } catch { throw "CommonStyles.xaml is invalid: $_" }
try { [xml]$sharedDocument = $sharedMedia } catch { throw "ChatSharedMediaView.xaml is invalid: $_" }

$namespaces = [System.Xml.XmlNamespaceManager]::new($styleDocument.NameTable)
$namespaces.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$namespaces.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$queryStyle = $styleDocument.SelectSingleNode("//p:Style[@x:Key='QueryTextBoxStyle']", $namespaces)
if ($null -eq $queryStyle) { throw 'QueryTextBoxStyle is missing.' }

$fieldBorder = $queryStyle.SelectSingleNode(".//p:Border[@x:Name='BorderElement']", $namespaces)
if ($null -eq $fieldBorder -or $fieldBorder.GetAttribute('CornerRadius') -ne '10') {
    throw 'Query text input border must use a consistent 10-DIP mobile card radius.'
}

$deleteGrid = $queryStyle.SelectSingleNode(".//p:Style[@x:Name='DeleteButtonStyle']//p:Grid[@x:Name='ButtonLayoutGrid']", $namespaces)
if ($null -eq $deleteGrid -or $deleteGrid.GetAttribute('CornerRadius') -ne '0,10,10,0') {
    throw 'The clear button must preserve the right rounded edge of the query field.'
}

$searchBoxes = @($sharedDocument.SelectNodes("//*[local-name()='SearchTextBox']"))
if ($searchBoxes.Count -lt 5) { throw 'Files, links, music, voice and polls must keep their searchable fields.' }
foreach ($box in $searchBoxes) {
    if ($box.GetAttribute('Style') -ne '{StaticResource QueryTextBoxStyle}') {
        throw 'A shared-media search field has drifted away from the rounded query style.'
    }
}

'PASS: shared media query fields use the rounded mobile surface and retain rounded clear-button and search-field coverage.'
