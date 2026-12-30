$ErrorActionPreference = 'Stop'

$viewPath = Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs'
$decoderPath = Join-Path $PSScriptRoot '../../Amugram/Common/ManagedWebMDecoder.cs'
$view = [IO.File]::ReadAllText($viewPath)
$decoder = [IO.File]::ReadAllText($decoderPath)

function Get-MethodBody([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $signature" }
    $depth = 1
    $end = $open + 1
    while ($depth -gt 0 -and $end -lt $text.Length) {
        if ($text[$end] -eq '{') { $depth++ }
        elseif ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unbalanced method body: $signature" }
    return $text.Substring($open, $end - $open)
}

$cancelMethod = 'private void CancelPendingManagedFallback()' + (Get-MethodBody $view 'private void CancelPendingManagedFallback()')
$disposeMethod = Get-MethodBody $view 'public void Dispose()'
$sourceChangeMethod = Get-MethodBody $view 'private void OnSourceChanged(string newValue, string oldValue)'
if (-not $disposeMethod.Contains('CancelPendingManagedFallback();')) { throw 'Dispose does not cancel an in-flight managed fallback' }
if (-not $sourceChangeMethod.Contains('CancelPendingManagedFallback();')) { throw 'Source replacement does not cancel an in-flight managed fallback' }

$probe = @"
using System;
using System.Threading;
public sealed class FallbackCancellationProbe {
 private readonly object _fallbackCancellationSync = new object();
 private CancellationTokenSource _fallbackCancellation;
 $cancelMethod
 public static void Run() {
  var probe = new FallbackCancellationProbe();
  var cancellation = new CancellationTokenSource();
  probe._fallbackCancellation = cancellation;
  probe.CancelPendingManagedFallback();
  if (!cancellation.IsCancellationRequested) throw new Exception("pending decoder token was not canceled");
  if (probe._fallbackCancellation != null) throw new Exception("canceled operation remained current");
  cancellation.Dispose();
 }
}
"@
Add-Type -TypeDefinition $probe
[FallbackCancellationProbe]::Run()

$next = Get-MethodBody $decoder 'public byte[] Next(bool loop, CancellationToken cancellationToken = default(CancellationToken))'
$send = $next.IndexOf('avcodec_send_packet', [StringComparison]::Ordinal)
$receive = $next.IndexOf('avcodec_receive_frame', [StringComparison]::Ordinal)
if ($send -lt 0 -or $receive -lt 0) { throw 'Expected VP9 packet decode path was not found' }
if ($next.LastIndexOf('cancellationToken.IsCancellationRequested', $send) -lt 0) { throw 'No cancellation check before packet submission' }
if ($next.LastIndexOf('cancellationToken.IsCancellationRequested', $receive) -lt 0) { throw 'No cancellation check before frame decode' }
if (-not $next.Contains('if (_disposed) return null;')) { throw 'Disposed decoder behavior changed' }

'PASS: extracted cancellation routine cancels and clears the pending operation; disposal/source replacement route through it; VP9 work checks cancellation before packet submission and frame decode.'
