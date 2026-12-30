$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/DesktopPencilCanvas.cs'))
function Member($signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = @('public void Undo()', 'public void Redo()', 'public void SaveState()', 'public void RestoreState()', 'public void ClearRedo()') | ForEach-Object { Member $_ }
$tools = Member 'public static class PencilTools'
$enum = Member 'public enum PencilTool'
$probe = @'
using System;using System.Linq;using System.Collections.Generic;using Windows.UI;
namespace Windows.UI {public struct Color {public byte A,R,G,B;public static Color FromArgb(byte a,byte r,byte g,byte b)=>new Color{A=a,R=r,G=g,B=b};}}
ENUM
TOOLS
public class SmoothPathBuilder {public int Id;public PencilTool Tool;}
public class CanvasStub {public int Invalidations;public void Invalidate(){Invalidations++;}}
public class Probe {
 List<SmoothPathBuilder> _strokes=new List<SmoothPathBuilder>(),_history=new List<SmoothPathBuilder>(),_drawing;
 bool _needToRedrawInkSurface;CanvasStub Canvas=new CanvasStub();
 int stops,redraws;void StopAnimations(){stops++;}void Redraw(){redraws++;}
METHODS
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static void Run(){
  var p=new Probe();p.Undo();p.Redo();Check(p.stops==0,"Empty undo/redo starts work");
  p._strokes.Add(new SmoothPathBuilder{Id=1,Tool=PencilTool.Pen});p._strokes.Add(new SmoothPathBuilder{Id=2,Tool=PencilTool.Eraser});
  p.SaveState();p.Undo();Check(p._strokes.Count==1&&p._history[0].Id==2,"Eraser cannot undo as its own stroke");
  p.Undo();Check(p._strokes.Count==0&&p._history.Select(s=>s.Id).SequenceEqual(new[]{1,2}),"Undo order changed");
  p.Redo();p.Redo();Check(p._strokes.Select(s=>s.Id).SequenceEqual(new[]{1,2})&&p._history.Count==0,"Redo stroke order changed");
  p.Undo();p.ClearRedo();p.Redo();Check(p._strokes.Count==1,"Discarded branch was replayed");
  p.RestoreState();Check(p._strokes.Select(s=>s.Id).SequenceEqual(new[]{1,2})&&p._history.Count==0,"Restoring committed drawing lost eraser or kept stale redo");
  Check(p._needToRedrawInkSurface&&p.Canvas.Invalidations>0,"Restoring drawing does not invalidate its surface");
  foreach(PencilTool tool in Enum.GetValues(typeof(PencilTool))){var weight=PencilTools.GetDefaultWeight(tool);Check(weight>=PencilTools.GetMinimumWeight(tool)&&weight<=PencilTools.GetMaximumWeight(tool),"Default brush weight outside range");var restored=PencilTools.GetWeight(tool,PencilTools.GetThickness(tool,weight));Check(Math.Abs(restored-weight)<.0001,"Brush width changes across preview/export");}
  Check(!PencilTools.HasColor(PencilTool.Eraser)&&!PencilTools.HasColor(PencilTool.Blur)&&PencilTools.HasColor(PencilTool.Neon),"Tool color capabilities wrong");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('ENUM', $enum).Replace('TOOLS', $tools).Replace('METHODS', ($methods -join "`n"))
[Probe]::Run()
'PASS: actual source PencilCanvas undo/redo includes erasing, preserves ordering and committed state, discards stale redo and round-trips all tool widths.'
