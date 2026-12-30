$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/StartupDiagnostics.cs'))
function Member($name){$start=$source.IndexOf($name);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++};$source.Substring($start,$end-$start)}
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading;using System.Threading.Tasks;
class MemoryManager{public static long AppMemoryUsage=>1;public static long AppMemoryUsageLimit=>100;}
class FileInfo{public FileInfo(string p){}public long Length=>0;}
class File{
 public static ManualResetEventSlim Started=new ManualResetEventSlim(),Release=new ManualResetEventSlim();public static int Ui,UiWrites,Writes;public static string Text="";
 public static void AppendAllText(string path,string text){if(Environment.CurrentManagedThreadId==Ui)UiWrites++;Started.Set();Release.Wait(5000);Interlocked.Increment(ref Writes);lock(typeof(File))Text+=text;}
}
public class Probe{
 private static readonly object Gate=new object();private static string _path="log";private static bool _full;private const long MaxBytes=65536;
 private static readonly Queue<string> Pending=new Queue<string>();private static int _writerScheduled;
 private static void StopMetricsWindow(){}
'@
$test=@'
 public static void Run(){File.Ui=Environment.CurrentManagedThreadId;lock(Gate)Append("first");if(!File.Started.Wait(2000))throw new Exception("Writer not scheduled");lock(Gate){for(int i=0;i<1000;i++)Append("line"+i);if(Pending.Count>256)throw new Exception("Queue unbounded");}if(File.UiWrites!=0)throw new Exception("Disk I/O on UI caller");File.Release.Set();if(!SpinWait.SpinUntil(()=>Volatile.Read(ref _writerScheduled)==0,3000))throw new Exception("Writer not drained");if(File.Writes>3||!File.Text.Contains("first")||!File.Text.Contains("line0"))throw new Exception("Batching/order lost");lock(Gate)Append("after drain");if(!SpinWait.SpinUntil(()=>Volatile.Read(ref _writerScheduled)==0,3000)||!File.Text.Contains("after drain"))throw new Exception("Writer not restarted");}
}
'@
Add-Type -TypeDefinition ($stub+(Member 'private static void Append(')+(Member 'private static void FlushPending(')+$test)
[Probe]::Run()
'PASS: actual diagnostic queue batches disk writes off the caller thread, bounds pending work, preserves order and restarts after draining.'
