$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/DesktopPencilWeightSlider.cs'))
function Member($signature) {
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = @('protected override void OnPointerPressed(', 'protected override void OnPointerMoved(',
    'protected override void OnPointerReleased(', 'protected override void OnPointerCanceled(',
    'protected override void OnPointerCaptureLost(', 'protected override void OnPointerWheelChanged(',
    'private void Complete(', 'private void ChangeValue(') | ForEach-Object { Member $_ }
$probe = @'
using System;
public class Pointer {public uint PointerId;}
public class Point {public double X;}
public class Properties {public int MouseWheelDelta;}
public class PointerPoint {public Point Position=new Point();public Properties Properties=new Properties();}
public class PointerRoutedEventArgs {public Pointer Pointer=new Pointer();public PointerPoint Point=new PointerPoint();public bool Handled;public PointerPoint GetCurrentPoint(object owner)=>Point;}
public class Control {
 protected virtual void OnPointerPressed(PointerRoutedEventArgs e){}protected virtual void OnPointerMoved(PointerRoutedEventArgs e){}
 protected virtual void OnPointerReleased(PointerRoutedEventArgs e){}protected virtual void OnPointerCanceled(PointerRoutedEventArgs e){}
 protected virtual void OnPointerCaptureLost(PointerRoutedEventArgs e){}protected virtual void OnPointerWheelChanged(PointerRoutedEventArgs e){}
 protected bool CapturePointer(Pointer p)=>true;protected void ReleasePointerCapture(Pointer p){}
}
public static class DesktopImageOrientation {public static double Clamp(double v,double min,double max)=>Math.Max(min,Math.Min(max,v));}
public class Probe:Control {
 uint? _pointerId;double _startValue,_startX,_value=4,_minimum=2,_maximum=16,_width=132;bool _hovered=false;
 event EventHandler DragStarted,DragCompleted,ValueChanged;void UpdateVisuals(){}void SetExpanded(bool expanded){}
METHODS
 static PointerRoutedEventArgs Point(uint id,double x,int wheel=0){var e=new PointerRoutedEventArgs();e.Pointer.PointerId=id;e.Point.Position.X=x;e.Point.Properties.MouseWheelDelta=wheel;return e;}
 static void Near(double a,double b){if(Math.Abs(a-b)>.0001)throw new Exception(a+" != "+b);}
 public static void Run(){
  var p=new Probe();int starts=0,ends=0,changes=0;p.DragStarted+=(s,e)=>starts++;p.DragCompleted+=(s,e)=>ends++;p.ValueChanged+=(s,e)=>changes++;
  p.OnPointerPressed(Point(1,1009));Near(p._value,4);if(starts!=1||changes!=0)throw new Exception("Press jumps the brush size");
  p.OnPointerMoved(Point(2,1075));Near(p._value,4);p.OnPointerMoved(Point(1,1075));Near(p._value,11);
  p.OnPointerMoved(Point(1,10000));Near(p._value,16);p.OnPointerMoved(Point(1,-10000));Near(p._value,2);
  p.OnPointerCanceled(Point(1,0));p.OnPointerCaptureLost(Point(1,0));if(ends!=1||p._pointerId!=null)throw new Exception("Cancel does not release exactly one drag");
  p.OnPointerPressed(Point(3,500));p._width=0;p.OnPointerMoved(Point(3,900));Near(p._value,2);p.OnPointerReleased(Point(3,900));
  if(starts!=2||ends!=2)throw new Exception("Released drag retained capture");
  p.OnPointerWheelChanged(Point(0,0,120));Near(p._value,2.7);
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHODS', ($methods -join "`n"))
[Probe]::Run()
'PASS: actual source brush slider has no press jump, relative drag, pointer isolation, clamping, zero-width guard and single completion after cancellation/capture loss.'
