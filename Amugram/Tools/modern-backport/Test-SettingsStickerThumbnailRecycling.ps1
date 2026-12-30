$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Settings'
$helper = Get-Content (Join-Path $root 'StickerSetThumbnailUpdates.cs') -Raw
if ($helper -notmatch 'images\.RemoveAll' -or $helper -notmatch 'image\.Source = null;') { throw 'Thumbnail unbinding missing.' }
foreach ($name in @('SettingsMasksPage','SettingsMasksArchivedPage','SettingsStickersFeaturedPage','SettingsStickersArchivedPage','SettingsStickersPage')) {
    $source = Get-Content (Join-Path $root "$name.xaml.cs") -Raw
    if ($source -notmatch 'InRecycleQueue[\s\S]*?_thumbnails\.Unbind\(') { throw "Recycle unbind missing: $name" }
}
'Sticker thumbnail recycling contracts passed.'