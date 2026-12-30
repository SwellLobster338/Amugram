#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatBackgroundPresenter.cs') -Raw
foreach ($required in @(
    'UpdateDefaultTiles(args.NewSize.Width, args.NewSize.Height)',
    'Math.Ceiling(width / DefaultTileWidth)',
    'Math.Ceiling(height / DefaultTileHeight)',
    'Canvas.SetLeft(tile, x * DefaultTileWidth)',
    'Canvas.SetTop(tile, y * DefaultTileHeight)',
    'SetDefaultTiles(null)',
    'IHandle<UpdateFile>',
    'background.UpdateFile(update.File)',
    'RequestBackgroundFile(document)',
    'LoadLocalWallpaper(background)',
    'StorageApplicationPermissions.FutureAccessList',
    'ShowWallpaper(bitmap, _oldDark ?? false)',
    '_motionVisual.Offset = Vector3.Zero',
    'background.Type is BackgroundTypePattern',
    'background.Type is BackgroundTypeWallpaper',
    'Stretch = Stretch.UniformToFill'
)) {
    if (!$source.Contains($required)) { throw "Missing chat background contract: $required" }
}
$wallpaper = $source.Substring($source.IndexOf('private void ShowWallpaper('), $source.IndexOf('private void RequestBackgroundFile(') - $source.IndexOf('private void ShowWallpaper('))
if (!$wallpaper.Contains('Stretch = Stretch.UniformToFill') -or $wallpaper.Contains('Stretch.Uniform,')) {
    throw 'Photo wallpaper must cover both portrait and landscape viewports.'
}
Write-Output 'PASS: default tiles and photo wallpapers cover resized viewports.'
