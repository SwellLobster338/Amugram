$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
try { [xml]$document = $source } catch { throw "ChatSharedMediaView.xaml is invalid: $_" }

$mediaBody = $document.SelectSingleNode("//*[local-name()='Grid' and @*[local-name()='Name']='MediaBody']")
if ($null -eq $mediaBody -or $mediaBody.GetAttribute('Background') -ne '{StaticResource AmugramMobileCanvasBrush}') {
    throw 'Shared Media body must retain its mobile canvas surface.'
}

foreach ($name in @('ScrollingFiles', 'ScrollingLinks', 'ScrollingMusic', 'ScrollingVoice', 'ScrollingPolls')) {
    $list = $document.SelectSingleNode("//*[local-name()='SelectListView' and @*[local-name()='Name']='$name']")
    if ($null -eq $list) { throw "Missing Shared Media list $name." }
    if ($list.GetAttribute('Background') -ne '{StaticResource AmugramMobileCanvasBrush}') {
        throw "$name paints a default surface that can appear as an inconsistent white slab in empty tabs."
    }

    $itemPanel = $list.SelectSingleNode(".//*[local-name()='ItemsPanelTemplate']/*[local-name()='ItemsStackPanel']")
    if ($null -eq $itemPanel -or $itemPanel.GetAttribute('Background') -ne '{StaticResource AmugramMobileCanvasBrush}') {
        throw "$name's realized items panel must also retain the mobile canvas when the collection is empty."
    }
}

foreach ($name in @('FilesEmptyState', 'LinksEmptyState', 'MusicEmptyState', 'VoiceEmptyState')) {
    $emptyState = $document.SelectSingleNode("//*[local-name()='StackPanel' and @*[local-name()='Name']='$name']")
    if ($null -eq $emptyState) { throw "Missing Shared Media empty state $name." }
    $iconSurface = $emptyState.SelectSingleNode("./*[local-name()='Border']")
    if ($null -eq $iconSurface -or $iconSurface.GetAttribute('Background') -ne '{StaticResource AmugramMobilePressedBrush}') {
        throw "$name must use the visible shared accent circle used by the other empty Shared Media states."
    }
}

'PASS: all five Shared Media lists use the mobile canvas, and Files/Links/Music/Voice empty states use the shared visible accent circle.'
