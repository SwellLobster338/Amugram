$ErrorActionPreference = 'Stop'
$project = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'Amugram'
$settings = Join-Path $project 'Views\Settings'
$helper = [IO.File]::ReadAllText((Join-Path $settings 'StickerSetThumbnailUpdates.cs'))
foreach ($token in @('image.Source = null', 'image.Tag = file.Id', 'WeakReference<Image>', 'ThumbnailFormatTgs', 'IsDownloadingCompleted', 'image.Tag is int id && id == file.Id', 'reference.Item2', '_pending.Remove(file.Id)', 'dispatcher.RunAsync')) {
    if (-not $helper.Contains($token)) { throw "Missing thumbnail update behavior: $token" }
}
foreach ($page in @('SettingsStickersPage', 'SettingsStickersFeaturedPage', 'SettingsStickersArchivedPage', 'SettingsMasksPage', 'SettingsMasksArchivedPage')) {
    $code = [IO.File]::ReadAllText((Join-Path $settings "$page.xaml.cs"))
    foreach ($token in @('_thumbnails.Bind(', '_thumbnails.Update(', 'Aggregator.Subscribe(this)', 'Aggregator.Unsubscribe(this)', '_thumbnails.Clear()')) {
        if (-not $code.Contains($token)) { throw "$page lacks $token" }
    }
}
$featured = [Xml.XmlDocument]::new()
$featured.Load((Join-Path $settings 'SettingsStickersFeaturedPage.xaml'))
$separator = $featured.SelectSingleNode("//*[local-name()='DataTemplate']/*[local-name()='Grid']/*[local-name()='Border']")
if (-not $separator -or $separator.GetAttribute('Grid.RowSpan') -ne '2' -or $separator.GetAttribute('Grid.Column') -ne '1' -or $separator.GetAttribute('VerticalAlignment') -ne 'Bottom') {
    throw 'Featured sticker separator must sit below both text rows and start at the text column.'
}
Write-Output 'Sticker set thumbnail update checks passed.'
