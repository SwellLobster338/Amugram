$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/MiniAppStarsCheckout.cs') -Raw
foreach ($token in @('Interlocked.CompareExchange(ref _active', 'PaymentFormTypeStars stars', 'cancellation.IsCancellationRequested', 'choice != ContentDialogResult.Primary', 'result?.Success == true ? "paid" : "failed"', 'Interlocked.Exchange(ref _active, 0)')) { if (-not $source.Contains($token)) { throw "Missing $token" } }
$confirm = $source.IndexOf('choice != ContentDialogResult.Primary')
$send = $source.IndexOf('new SendPaymentForm(')
if ($confirm -lt 0 -or $send -le $confirm) { throw 'Payment must follow explicit confirmation' }
'Stars checkout source contract passed'