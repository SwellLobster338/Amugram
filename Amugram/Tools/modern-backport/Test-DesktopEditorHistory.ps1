$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/DesktopEditorHistory.cs'))
$source = $source.Substring($source.IndexOf('namespace Amugram.Controls'))
$probe = @'
using System;using System.Collections.Generic;using System.Threading.Tasks;using Amugram.Controls.DesktopMedia;
namespace Amugram.Controls.DesktopMedia {public class PaintEntity{public int Id;}}
SOURCE
public class Probe {
 class Value {public int Current;}
 class Crop:Amugram.Controls.IDesktopMediaHistoryStep {
  readonly Value owner;readonly int target;public Crop(Value value,int to){owner=value;target=to;}
  public Task<Amugram.Controls.IDesktopMediaHistoryStep> ApplyAsync(){var inverse=new Crop(owner,owner.Current);owner.Current=target;return Task.FromResult<Amugram.Controls.IDesktopMediaHistoryStep>(inverse);}
 }
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static async Task Run(){
  int strokes=1,clears=0;var active=new HashSet<PaintEntity>();var entity=new PaintEntity{Id=1};var crop=new Value();
  bool fail=false;TaskCompletionSource<bool> pending=null;
  var history=new Amugram.Controls.DesktopEditorHistory(()=>strokes--,()=>strokes++,()=>clears++,e=>active.Remove(e),async e=>{if(fail)throw new InvalidOperationException("mock decoder failure");if(pending!=null)await pending.Task;active.Add(e);});
  history.StrokeAdded();active.Add(entity);history.EntityCreated(entity);history.CropChanged(new Crop(crop,0));crop.Current=3;
  await history.UndoAsync();Check(crop.Current==0&&active.Contains(entity)&&strokes==1,"Crop undo changed unrelated layers");
  await history.UndoAsync();Check(!active.Contains(entity)&&strokes==1,"Entity undo removed a stroke");
  await history.UndoAsync();Check(strokes==0&&!history.CanUndo,"Mixed history order changed");
  await history.RedoAsync();Check(strokes==1,"Stroke redo missing");
  fail=true;try{await history.RedoAsync();throw new Exception("Failed restoration swallowed");}catch(InvalidOperationException){}
  Check(history.CanRedo&&!active.Contains(entity),"Failed restore consumed redo");fail=false;
  pending=new TaskCompletionSource<bool>();var restoring=history.RedoAsync();Check(!history.CanUndo&&!history.CanRedo&&!restoring.IsCompleted,"Async restoration leaves history interactive");
  await history.RedoAsync();pending.SetResult(true);await restoring;pending=null;
  Check(active.Contains(entity),"Entity restoration missing");await history.RedoAsync();Check(crop.Current==3,"Crop redo lost current state");
  await history.UndoAsync();history.EntityCreated(new PaintEntity{Id=2});Check(!history.CanRedo&&clears>0,"New entity preserves stale redo branch");
  history.EntityDeleted(entity);history.Reset();Check(!history.CanUndo&&!history.CanRedo,"Reset retains old media edits");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('SOURCE', $source)
[void]([Probe]::Run().GetAwaiter().GetResult())
'PASS: actual unified Desktop history orders strokes/objects/crop, preserves unrelated layers, rolls back failed restores, serializes async restoration and discards stale redo.'
