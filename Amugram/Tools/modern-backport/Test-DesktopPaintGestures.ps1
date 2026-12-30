$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/DesktopPaintEntityLayer.cs'))
$start = $source.IndexOf('internal static Matrix3x2 GestureTransform(')
if ($start -lt 0) { throw 'Missing actual gesture transform' }
$open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
$method = $source.Substring($start, $end - $start)
$probe = @'
using System;using System.Numerics;
public static class DesktopImageOrientation {public static T Clamp<T>(T v,T min,T max) where T : IComparable<T> =>v.CompareTo(min)<0?min:v.CompareTo(max)>0?max:v;}
public class Probe {
METHOD
 static void Near(float a,float b){if(float.IsNaN(a)||float.IsInfinity(a)||Math.Abs(a-b)>.002)throw new Exception(a+" != "+b);}
 public static void Run(){
  var center=new Vector2(10,20);var next=new Vector2(50,80);var from=new Vector2(100,0);var to=new Vector2(0,200);
  var transform=GestureTransform(from,to,center,next,1);var p=Vector2.Transform(center,transform);Near(p.X,50);Near(p.Y,80);
  p=Vector2.Transform(center+from,transform);Near(p.X,50);Near(p.Y,280);
  transform=GestureTransform(from,from,center,next,1);p=Vector2.Transform(center+from,transform);Near(p.X,150);Near(p.Y,80);
  foreach(float scale in new[]{.1f,1f,5f,30f}){
   transform=GestureTransform(from,from*10000,center,center,scale);Near((float)Math.Sqrt(Math.Abs(transform.GetDeterminant()))*scale,30);
   transform=GestureTransform(from,Vector2.Zero,center,center,scale);Near((float)Math.Sqrt(Math.Abs(transform.GetDeterminant()))*scale,.1f);
  }
  transform=GestureTransform(Vector2.Zero,Vector2.Zero,center,next,1);p=Vector2.Transform(center,transform);Near(p.X,50);Near(p.Y,80);
  var angle=2*Math.PI/180;to=new Vector2((float)Math.Cos(angle)*100,(float)Math.Sin(angle)*100);
  transform=GestureTransform(from,to,Vector2.Zero,Vector2.Zero,1);p=Vector2.Transform(from,transform);Near(p.X,100);Near(p.Y,0);
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHOD', $method)
[Probe]::Run()
'PASS: actual entity handle/pinch transforms preserve gesture center, translation and rotation, clamp total scale, handle zero vectors and snap near right angles.'

