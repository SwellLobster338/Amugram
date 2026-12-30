$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs'
$source = [IO.File]::ReadAllText($sourcePath)

function Extract-Method([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $Signature" }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $Signature" }
    $depth = 1
    for ($end = $open + 1; $depth -gt 0 -and $end -lt $Text.Length; $end++) {
        if ($Text[$end] -eq '{') { $depth++ }
        elseif ($Text[$end] -eq '}') { $depth-- }
    }
    if ($depth -ne 0) { throw "Unclosed method body: $Signature" }
    return $Text.Substring($start, $end - $start)
}

$update = Extract-Method $source 'private void UpdateBadge(int count)'
$worker = Extract-Method $source 'private void ProcessBadgeUpdates()'
$publish = Extract-Method $source 'private void PublishBadgeUpdate(int count)'
$publish = @'
private void PublishBadgeUpdate(int count) {
 lock(_testGate) _published.Add(count);
 if(System.Threading.Interlocked.Increment(ref _publishCalls)==1){
  _firstPublishStarted.Set();
  _releaseFirstPublish.Wait();
 }
}
'@
$wrapper = @'
using System;using System.Collections.Generic;using System.Threading;using System.Threading.Tasks;
public class BadgeQueueHarness {
 private readonly object _badgeGate=new object();
 private int _lastBadgeCount=-1;
 private int _pendingBadgeCount;
 private bool _badgeUpdateScheduled;
 private readonly object _testGate=new object();
 public readonly List<int> _published=new List<int>();
 public readonly ManualResetEventSlim _firstPublishStarted=new ManualResetEventSlim(false);
 public readonly ManualResetEventSlim _releaseFirstPublish=new ManualResetEventSlim(false);
 public int _publishCalls;
 public void Update(int count)=>UpdateBadge(count);
 public int[] Published(){lock(_testGate)return _published.ToArray();}
'@
$tail = @'
}
public static class BadgeQueueTest {
 public static void Run(){
  var h=new BadgeQueueHarness();
  var first=Task.Run(()=>h.Update(4));
  if(!h._firstPublishStarted.Wait(2000))throw new Exception("Badge worker did not start");
  first.GetAwaiter().GetResult();
  var began=DateTime.UtcNow;
  h.Update(6);h.Update(8);h.Update(8);
  if((DateTime.UtcNow-began).TotalMilliseconds>100)throw new Exception("Update handler waited for a blocked Windows badge publish");
  h._releaseFirstPublish.Set();
  var until=DateTime.UtcNow.AddSeconds(3);
  while(h.Published().Length<2&&DateTime.UtcNow<until)Thread.Sleep(10);
  var values=h.Published();
  if(string.Join(",",values)!="4,8")throw new Exception("Pending badge updates were not coalesced to the latest count: "+string.Join(",",values));
  h.Update(8);Thread.Sleep(50);
  if(h.Published().Length!=2)throw new Exception("Duplicate badge count was published");
 }
}
'@
Add-Type -TypeDefinition ($wrapper + $update + $worker + $publish + $tail)
[BadgeQueueTest]::Run()
'PASS: badge updates return without waiting on OS tile work, intermediate counts coalesce, and duplicate counts are suppressed.'
