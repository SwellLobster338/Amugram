$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../Amugram'))
$source = [IO.File]::ReadAllText((Join-Path $root 'Controls/DesktopPencilCanvas.cs'))
function Member($signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$recognizer = Member 'public static class ShapeRecognizer'
$shape = Member 'public sealed partial class RecognizedShape'
$probe = @'
using System;using System.IO;using System.Collections.Generic;using System.Numerics;
namespace Windows.ApplicationModel {public class Package{public static Package Current=new Package();public Folder InstalledLocation=new Folder();}public class Folder{public string Path;}}
public struct Color{}
public enum PaintShapeKind{Circle,Rectangle,Star,Bubble,Arrow}public enum PaintEntityType{Shape}
public class PaintEntity {public PaintEntityType Type;public PaintShapeKind Shape;public Color Color;public float ShapeWeight,Rotation,ArrowHead;public Vector2 ShapeSize,ArrowStart,ArrowBend,ArrowTip;}
public static class PaintEntityRenderer{public static float GetShapeThickness(PaintEntity entity)=>(8+90*entity.ShapeWeight)/2048*1000;}
public static class DesktopImageOrientation{public static T Clamp<T>(T value,T min,T max) where T:IComparable<T> =>value.CompareTo(min)<0?min:value.CompareTo(max)>0?max:value;}
SHAPE
RECOGNIZER
public static class Probe {
 public static void Run(string path){
  Windows.ApplicationModel.Package.Current.InstalledLocation.Path=path;
  var circle=new List<Vector2>();for(int i=0;i<=96;i++){double angle=i*2*Math.PI/96;circle.Add(new Vector2(160+(float)Math.Cos(angle)*80,200+(float)Math.Sin(angle)*80));}
  var shape=ShapeRecognizer.Recognize(circle);if(shape==null||shape.Kind!=PaintShapeKind.Circle)throw new Exception("Reference circle not recognized with original templates");
  if(Math.Abs(shape.Center.X-160)>4||Math.Abs(shape.Center.Y-200)>4||Math.Abs(shape.Size.X-80)>4)throw new Exception("Circle placement changed");
  var entity=shape.ToEntity(.288f,new Color(),4);if(entity.Shape!=PaintShapeKind.Circle||Math.Abs(entity.ShapeWeight-1)>.0001||entity.ShapeSize.X<=200)throw new Exception("Recognized shape conversion or weight clamp incorrect");
  if(ShapeRecognizer.Recognize(new[]{Vector2.Zero,Vector2.One})!=null)throw new Exception("Short stroke becomes an object");
  var points=new List<Vector2>();for(int i=0;i<64;i++)points.Add(new Vector2(5));if(ShapeRecognizer.Recognize(points)!=null)throw new Exception("Degenerate stroke becomes an object");
 }
}
'@
if (!(Test-Path -LiteralPath (Join-Path $root 'Assets/DesktopShapes.dat'))) { throw 'Missing original recognition templates' }
Add-Type -TypeDefinition $probe.Replace('SHAPE', $shape).Replace('RECOGNIZER', $recognizer)
[Probe]::Run($root)
'PASS: actual source recognizer reads original templates, recognizes/positions a circle, converts its model and rejects short/degenerate strokes.'
