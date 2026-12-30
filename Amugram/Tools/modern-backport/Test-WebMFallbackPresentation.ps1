$ErrorActionPreference = 'Stop'
$s = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs') -Raw
if ($s -notmatch 'Interlocked.Exchange\(ref _managedPresentationPending, 1\) == 0') { throw 'Presentation must be coalesced' }
if ($s -notmatch '(?s)Dispatcher.RunAsync\(Windows.UI.Core.CoreDispatcherPriority.Normal, \(\) =>\s*\{.*?ReferenceEquals\(managed, _managedDecoder\).*?ReferenceEquals\(bitmap, _bitmap\).*?bitmap.SetPixelBytes\(pixels\).*?_canvas.Invalidate\(\)') { throw 'Fallback presentation must validate and invalidate on UI' }
if ($s -notmatch '_managedDrawnVersion != _managedPresentedVersion' -or $s -notmatch 'WEBM:UI_DRAW_ADVANCED') { throw 'UI draw diagnostics missing' }
'PASS: fallback UI presentation and lifecycle contract.'
