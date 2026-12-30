$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../../Amugram'
$orientation = [IO.File]::ReadAllText((Join-Path $project 'Controls/DesktopImageOrientation.cs'))
$orientation = $orientation.Substring($orientation.IndexOf('namespace Amugram.Controls'))
function Read-Method($file, $signature) {
    $source = [IO.File]::ReadAllText((Join-Path $project $file))
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$export = Read-Method 'Views/Desktop/DesktopStoryCropPopup.xaml.cs' 'internal static Matrix3x2 ExportMatrix('
$fit = Read-Method 'Views/Desktop/DesktopStoryCropPopup.xaml.cs' 'internal static Matrix3x2 FitPreviewMatrix('
$delta = Read-Method 'Views/Desktop/DesktopStoryCropPopup.xaml.cs' 'internal static Matrix3x2 PreviewChangeMatrix('
$proportions = Read-Method 'Controls/DesktopImageCropper.cs' 'public static BitmapProportions RotateProportions('
$probe = @'
using System; using System.Linq; using System.Numerics; using Amugram.Controls;
public struct Rect {public double X,Y,Width,Height;public Rect(double x,double y,double w,double h){X=x;Y=y;Width=w;Height=h;}}
public enum BitmapProportions {Custom,Original,Square,TwoOverThree,ThreeOverFive,ThreeOverFour,FourOverFive,FiveOverSeven,NineOverSixteen,ThreeOverTwo,FiveOverThree,FourOverThree,FiveOverFour,SevenOverFive,SixteenOverNine}
ORIENTATION
public class CropGeometryProbe {
METHODS
 static void Near(float value,float expected,string message){if(Math.Abs(value-expected)>0.003)throw new Exception(message+": "+value+" != "+expected);}
 public static void Run(){
  foreach(DesktopImageRotation rotation in Enum.GetValues(typeof(DesktopImageRotation)))
  foreach(DesktopImageFlip flip in Enum.GetValues(typeof(DesktopImageFlip))){
   const float width=300,height=500;
   bool quarter=rotation==DesktopImageRotation.Clockwise90Degrees||rotation==DesktopImageRotation.Clockwise270Degrees;
   float ow=quarter?height:width,oh=quarter?width:height;
   var orient=DesktopImageOrientation.GetMatrix(rotation,flip,width,height);
   var corners=new[]{new Vector2(0,0),new Vector2(width,0),new Vector2(width,height),new Vector2(0,height)}.Select(p=>Vector2.Transform(p,orient)).ToArray();
   Near(corners.Min(p=>p.X),0,"Orientation left");Near(corners.Min(p=>p.Y),0,"Orientation top");
   Near(corners.Max(p=>p.X),ow,"Orientation width");Near(corners.Max(p=>p.Y),oh,"Orientation height");
   Near(orient.GetDeterminant(),flip==DesktopImageFlip.None?1:-1,"Orientation stretched or flipped unexpectedly");
   if(!Matrix3x2.Invert(orient,out var inverse))throw new Exception("Orientation singular");
   var point=new Vector2(133.25f,244.75f);var restored=Vector2.Transform(Vector2.Transform(point,orient),inverse);
   Near(restored.X,point.X,"Inverse X");Near(restored.Y,point.Y,"Inverse Y");
   float cropWidth=oh*9/16;var rectangle=new Rect((ow-cropWidth)/2/ow,0,cropWidth/ow,1);
   var topLeft=Vector2.Transform(new Vector2((ow-cropWidth)/2,0),inverse);
   var bottomRight=Vector2.Transform(new Vector2((ow+cropWidth)/2,oh),inverse);
   var output=ExportMatrix(rectangle,rotation,flip,0,width,height);
   var a=Vector2.Transform(topLeft,output);var b=Vector2.Transform(bottomRight,output);
   Near(a.X,0,"Crop left differs from preview");Near(a.Y,0,"Crop top differs from preview");
   Near(b.X,720,"Crop output width");Near(b.Y,1280,"Crop output height");
   foreach(double angle in new[]{-45d,-12d,0d,23d,45d}){
    output=ExportMatrix(rectangle,rotation,flip,angle,width,height);
    var center=Vector2.Transform(Vector2.Transform(new Vector2(ow/2,oh/2),inverse),output);
    Near(center.X,360,"Free rotation moved crop center X");Near(center.Y,640,"Free rotation moved crop center Y");
   }
  }
  var fit=FitPreviewMatrix(1000,500);
  var fitted=Vector2.Transform(new Vector2(0,0),fit);Near(fitted.X,0,"Initial fit left");Near(fitted.Y,184,"Initial letterbox top");
  var previous=fit;
  for(int turn=0;turn<4;turn++){
   var next=ExportMatrix(new Rect(.1,.1,.5,.8),(DesktopImageRotation)turn,DesktopImageFlip.Horizontal,17,1000,500)*Matrix3x2.CreateScale(.4f);
   var delta=PreviewChangeMatrix(previous,next);
   foreach(var point in new[]{new Vector2(100,200),new Vector2(500,250),new Vector2(900,450)}){
    var throughPreview=Vector2.Transform(Vector2.Transform(point,previous),delta);var direct=Vector2.Transform(point,next);
    Near(throughPreview.X,direct.X,"Ink/text follow repeated crop X");Near(throughPreview.Y,direct.Y,"Ink/text follow repeated crop Y");
   }
   previous=next;
  }
  foreach(BitmapProportions value in Enum.GetValues(typeof(BitmapProportions)))
   if(RotateProportions(RotateProportions(value))!=value)throw new Exception("Aspect ratio lost after two quarter turns");
  if(RotateProportions(BitmapProportions.NineOverSixteen)!=BitmapProportions.SixteenOverNine)throw new Exception("Story aspect ratio swap incorrect");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('ORIENTATION', $orientation).Replace('METHODS', "$export`n$fit`n$delta`n$proportions")
[CropGeometryProbe]::Run()
'PASS: actual crop/export code preserves all 12 orientation/mirror bounds, inverse transforms, 720x1280 crop corners, free-rotation centers and aspect-ratio round trips; no device or file/network access.'
