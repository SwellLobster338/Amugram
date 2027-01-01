param()
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/ScrollVisibilityCoalescer.cs'))
$test = @'
namespace Amugram.Common {
 public static class ScrollCoalescerTest {
  public static void Run() {
   var queue = new System.Collections.Generic.Queue<System.Action>();
   var updates = new System.Collections.Generic.List<bool>();
   var gate = new ScrollVisibilityCoalescer(a => queue.Enqueue(a), b => updates.Add(b));
   for (int i=0;i<100;i++) gate.Request(true);
   if(queue.Count!=1 || updates.Count!=0) throw new System.Exception("Intermediate updates not coalesced");
   gate.Request(false);
   if(updates.Count!=1 || updates[0]) throw new System.Exception("Final update must run immediately");
   queue.Dequeue()();
   if(updates.Count!=1) throw new System.Exception("Stale intermediate ran after final");
   gate.Request(true); gate.Cancel(); gate.Request(true);
   queue.Dequeue()();
   if(updates.Count!=1) throw new System.Exception("Cancelled callback ran after unload");
   queue.Dequeue()();
   if(updates.Count!=2 || !updates[1]) throw new System.Exception("New intermediate did not run");
   var fallback = new ScrollVisibilityCoalescer(a => {throw new System.Exception();}, b => updates.Add(b));
   fallback.Request(true);
   if(updates.Count!=3 || !updates[2]) throw new System.Exception("Dispatcher failure lost update");
  }
 }
}
'@
Add-Type -TypeDefinition ($source + "`n" + $test)
[Amugram.Common.ScrollCoalescerTest]::Run()
'PASS: intermediate scroll events coalesce, final and unload invalidate pending callbacks.'
