$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$start = $page.IndexOf('private static async System.Threading.Tasks.Task SamplePostCloseMemoryAsync(')
$end = $page.IndexOf('protected override void OnNavigatedTo(', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Post-close sampler must be static and bounded.' }
$sampler = $page.Substring($start, $end - $start)
foreach ($token in @('Task.Delay(1000, cancellation.Token)', 'Task.Delay(9000, cancellation.Token)',
    'MemoryManager.AppMemoryUsage', 'MemoryManager.AppMemoryUsageLimit', 'GC.GetTotalMemory(false)',
    'cancellation.IsCancellationRequested', 'miniapp.post_close_memory target_ms=')) {
    if (!$sampler.Contains($token)) { throw "Missing post-close diagnostic contract: $token" }
}
if ($sampler.Contains('GC.Collect(') -or $sampler.Contains('_nativeView') -or $sampler.Contains('_layout')) {
    throw 'Post-close sampler must not collect or retain the closed page.'
}
$open = $page.IndexOf('private void InitializeMiniApp(')
$cancel = $page.IndexOf('CancelPostCloseMemorySamples();', $open)
$close = $page.IndexOf('protected override void OnNavigatedFrom(')
$schedule = $page.IndexOf('SchedulePostCloseMemorySamples();', $close)
if ($cancel -lt $open -or $cancel -gt $close -or $schedule -lt $close) {
    throw 'A new Mini App must cancel pending post-close samples.'
}
Write-Output 'PASS: post-close memory samples are bounded, canceled on reopen and do not force GC.'
