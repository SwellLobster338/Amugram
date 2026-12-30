$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ProfileMediaGrid.cs'))
$start=$source.IndexOf('private void QueueViewportFill()');$body=$source.IndexOf('{',$start);$depth=0
for($i=$body;$i -lt $source.Length;$i++){
 if($source[$i] -eq '{'){$depth++}
 if($source[$i] -eq '}' -and --$depth -eq 0){$method=$source.Substring($start,$i-$start+1);break}
}
$stubs=@'
using System;using System.Collections.Generic;using System.Threading.Tasks;
namespace Windows.UI.Core {public enum CoreDispatcherPriority {Low}}
public class Viewer {public double ScrollableHeight;}
public class DispatcherStub {
 public Queue<Func<Task>> Pending=new Queue<Func<Task>>();
 public Task RunAsync(Windows.UI.Core.CoreDispatcherPriority priority,Func<Task> run){Pending.Enqueue(run);return Task.CompletedTask;}
}
public class FillProbe {
 bool _fillQueued=false,_gridVisible=true,Loading=false,End=false,IsClosed=false,_paginationError=false;
 Viewer _viewer=new Viewer();DispatcherStub Dispatcher=new DispatcherStub();int Requests;
 Task LoadMoreSafelyAsync(){Requests++;End=Requests>=3;QueueViewportFill();return Task.CompletedTask;}
'@
$checks=@'
 public static void Run(){
  var p=new FillProbe();p.QueueViewportFill();p.QueueViewportFill();if(p.Dispatcher.Pending.Count!=1)throw new Exception("Duplicate fill scheduled");
  while(p.Dispatcher.Pending.Count>0)p.Dispatcher.Pending.Dequeue()().GetAwaiter().GetResult();
  if(p.Requests!=3)throw new Exception("Short pages not automatically filled");
  var error=new FillProbe{_paginationError=true};error.QueueViewportFill();if(error.Dispatcher.Pending.Count!=0)throw new Exception("Automatic error retry loop");
  var close=new FillProbe();close.QueueViewportFill();close.IsClosed=true;close.Dispatcher.Pending.Dequeue()().GetAwaiter().GetResult();if(close.Requests!=0)throw new Exception("Closed grid fetched page");
  var deep=new FillProbe();deep._viewer.ScrollableHeight=500;deep.QueueViewportFill();deep.Dispatcher.Pending.Dequeue()().GetAwaiter().GetResult();if(deep.Requests!=0)throw new Exception("Offscreen pages eagerly fetched");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$method+$checks)
[FillProbe]::Run()
'PASS: short pages fill automatically; duplicate/error/closed requests prevented; deep grids stay lazy.'
