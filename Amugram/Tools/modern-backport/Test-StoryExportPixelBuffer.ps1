$ErrorActionPreference = 'Stop'

$popupPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/CreateStoryPopup.cs'
$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))
$win2dDocs = Join-Path $env:USERPROFILE '.nuget/packages/win2d.uwp/1.25.0/lib/uap10.0/Microsoft.Graphics.Canvas.xml'
if (-not (Test-Path -LiteralPath $win2dDocs)) { throw 'Win2D 1.25 metadata is unavailable for checking the IBuffer overload' }
$docs = [IO.File]::ReadAllText($win2dDocs)
$method = 'M:Microsoft.Graphics.Canvas.CanvasBitmap.CreateFromBytes(Microsoft.Graphics.Canvas.ICanvasResourceCreator,Windows.Storage.Streams.IBuffer,System.Int32,System.Int32,Windows.Graphics.DirectX.DirectXPixelFormat)'
if (-not $docs.Contains($method)) { throw 'Win2D IBuffer CreateFromBytes overload is not available in the pinned package' }

$start = $popup.IndexOf('private async Task<StorageFile> PrepareAsync(bool mute)', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'Story export method was not found' }
$length = [Math]::Min(10000, $popup.Length - $start)
$prepare = $popup.Substring($start, $length)
if (-not $prepare.Contains('var pixels = await bitmap.GetPixelsAsync();')) { throw 'Photo export no longer reads its rendered pixel buffer' }
if (-not $prepare.Contains('CanvasBitmap.CreateFromBytes(CanvasDevice.GetSharedDevice(), pixels, bitmap.PixelWidth, bitmap.PixelHeight')) { throw 'Story export does not pass the IBuffer directly to Win2D' }
if ($prepare.Contains('pixels.ToArray()')) { throw 'A redundant full-frame byte[] copy remains in Story export' }
if (-not $popup.Contains('private const int StoryPhotoWidth = 1080;') -or -not $popup.Contains('private const int StoryPhotoHeight = 1920;')) { throw 'Server photo story dimensions changed' }

$bytes = [long]1080 * 1920 * 4
$mib = [Math]::Round($bytes / 1MB, 2)
"PASS: pinned Win2D 1.25 exposes the IBuffer overload; photo export passes GetPixelsAsync buffer directly and avoids a $mib MiB managed copy per 1080x1920 frame."
