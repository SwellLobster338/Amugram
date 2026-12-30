$ErrorActionPreference = 'Stop'
$view = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/LottieView.cs'))
$sticker = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/AnimatedStickerContent.xaml.cs'))
function Require([bool]$condition, [string]$message) { if (!$condition) { throw $message } }
Require ($view -match 'private void RetireAnimation\(\)[\s\S]{0,500}Interlocked\.Exchange\(ref _animation, null\)') 'Retirement must detach ownership before scheduling disposal.'
Require ($view -match 'lock \(_cacheLifetimeSync\)\s*lock \(_bitmapLifetimeSync\)\s*\(animation as IDisposable\)\?\.Dispose\(\)') 'Disposal must wait for cache and render operations.'
Require ($view -match 'lock \(_bitmapLifetimeSync\)[\s\S]{0,250}ReferenceEquals\(animation, _animation\)[\s\S]{0,100}animation\.RenderSync') 'Rendering must check ownership under the bitmap gate.'
Require ($view -match 'lock \(_cacheLifetimeSync\)[\s\S]{0,180}ReferenceEquals\(_animation, animation\)\) cached\.CreateCache') 'Queued cache operations must check ownership under the cache gate.'
Require ($view -match 'public void Dispose\(\)[\s\S]{0,100}RetireAnimation\(\)' -and $view -match 'RetireAnimation\(\);[\s\S]{0,250}LottieAnimation animation') 'Source clearing and replacement must retire the previous animation.'
Require ($sticker -match 'releaseDecoder: ReleaseAnimationDecoder' -and $sticker -match 'private bool ReleaseAnimationDecoder\(\)[\s\S]{0,300}Player\.Source = null' -and $sticker -match 'private void PlayDecoder\(\)[\s\S]{0,250}Player\.Source = _decoderSource') 'Animated stickers must release and restore their source through the playback controller.'
'PASS: TGS ownership is detached before gated background disposal, and animated stickers release and restore their source.'
