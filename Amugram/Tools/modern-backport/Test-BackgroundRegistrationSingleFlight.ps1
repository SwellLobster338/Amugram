$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/Toast.cs'
$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($sourcePath))
$appSourcePath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$appSource = [IO.File]::ReadAllText([IO.Path]::GetFullPath($appSourcePath))
function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 1
    $end = $open + 1
    while ($depth -gt 0 -and $end -lt $text.Length) {
        if ($text[$end] -eq '{') { $depth++ }
        elseif ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    $text.Substring($start, $end - $start)
}

$coalesce = Extract-Method $source 'internal static Task CoalesceBackgroundRegistration(Func<Task> register)'
$runner = Extract-Method $source 'private static async Task RunBackgroundRegistrationAsync(Func<Task> register)'
$notify = Extract-Method $appSource 'internal void NotifyStartupContentReady()'
$resume = Extract-Method $appSource 'public override void OnResuming(object s, object e, AppExecutionState previousExecutionState)'
$register = Extract-Method $source 'private static async Task RegisterBackgroundTasksCore()'
$rootSourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Host/RootPage.xaml.cs'
$rootSource = [IO.File]::ReadAllText([IO.Path]::GetFullPath($rootSourcePath))
$hide = Extract-Method $rootSource 'private void HideStartupOverlay()'
if (!$notify.Contains('Toast.RegisterBackgroundTasks()')) { throw 'Push and toast-action task registration must run after startup content is shown.' }
if (!$resume.Contains('Toast.RegisterBackgroundTasks()')) { throw 'WNS background task registration must retry when the app resumes from background.' }
if (!$hide.Contains('StartupDiagnostics.Stage("Root.firstContent.ready");') -or !$hide.Contains('NotifyStartupContentReady();')) { throw 'Background setup must be released immediately after the first screen is shown.' }
if (!$register.Contains('PushNotificationTrigger()') -or !$register.Contains('ToastNotificationActionTrigger()')) { throw 'Required WNS and toast-action triggers are missing.' }
if (!$register.Contains('StartsWith("AmugramSync"') -or !$register.Contains('Unregister(false)')) { throw 'Upgrade registration must remove legacy AmugramSync tasks.' }
foreach ($obsolete in @('TimeTrigger(', 'SystemTrigger(', 'AmugramSyncTimer', 'AmugramSyncNetwork', 'AmugramSyncUser', 'KeepConnectionAliveInBackground', 'UpdateBackgroundConnectionSessionAsync', 'RefreshBackgroundNotificationsAsync', 'ExtendedExecutionReason.Unspecified')) {
    if ($source.Contains($obsolete) -or $appSource.Contains($obsolete)) { throw "Retired polling keepalive remains: $obsolete" }
}
$harness = @'
using System;
using System.Threading;
using System.Threading.Tasks;
public static class BackgroundRegistrationHarness {
 private static readonly object BackgroundRegistrationGate = new object();
 private static Task _backgroundRegistrationTask;
'@ + $coalesce + $runner + @'
 public static void Run() {
  int started = 0;
  var release = new TaskCompletionSource<bool>();
  Func<Task> work = () => { Interlocked.Increment(ref started); return release.Task; };
  var first = CoalesceBackgroundRegistration(work);
  var tasks = new Task[32];
  Parallel.For(0, tasks.Length, i => tasks[i] = CoalesceBackgroundRegistration(work));
  if (started != 0) Thread.Yield();
  if (!SpinWait.SpinUntil(() => Volatile.Read(ref started) == 1, 2000)) throw new Exception("Registration did not start once.");
  foreach (var task in tasks) if (!ReferenceEquals(first, task)) throw new Exception("Concurrent callers did not share the same task.");
  if (started != 1) throw new Exception("Concurrent calls duplicated registration.");
  release.SetResult(true);
  first.GetAwaiter().GetResult();
  var second = CoalesceBackgroundRegistration(() => { Interlocked.Increment(ref started); return Task.CompletedTask; });
  second.GetAwaiter().GetResult();
  if (started != 2) throw new Exception("A later call could not retry registration after the prior flight completed.");
 }
}
'@
Add-Type -TypeDefinition $harness
[BackgroundRegistrationHarness]::Run()
'PASS: 32 concurrent callers share one registration task; a later call can start a fresh registration after completion.'
