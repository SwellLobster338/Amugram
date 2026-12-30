$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = [IO.File]::ReadAllText((Join-Path $root 'Controls/DesktopPaintRenderer.cs'))
$model = [IO.File]::ReadAllText((Join-Path $root 'Controls/DesktopPaintModels.cs'))
function Member($signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = @('public static void GetFont(', 'public static void GetColors(', 'public static Matrix3x2 GetTransform(', 'public static float GetShapeThickness(', 'public static Rect GetShapeBounds(') | ForEach-Object { Member $_ }
$model = $model.Substring($model.IndexOf('namespace Amugram.Controls.DesktopMedia'))
$probe = @'
using System;using System.Numerics;using Telegram.Td.Api;using Newtonsoft.Json;using Windows.UI;using Windows.UI.Text;using Windows.Foundation;using Amugram.Controls.DesktopMedia;
namespace Newtonsoft.Json {public class JsonIgnoreAttribute:Attribute{}}
namespace Telegram.Td.Api {public class File{}public class ReactionType{}public class ReactionTypeCustomEmoji:ReactionType{public long CustomEmojiId;public ReactionTypeCustomEmoji(long id){CustomEmojiId=id;}}public class ReactionTypeEmoji:ReactionType{public string Emoji;public ReactionTypeEmoji(string emoji){Emoji=emoji;}}}
namespace Windows.UI {public struct Color {public byte A,R,G,B;public static Color FromArgb(byte a,byte r,byte g,byte b)=>new Color{A=a,R=r,G=g,B=b};}public static class Colors {public static Color Black=>Color.FromArgb(255,0,0,0);public static Color White=>Color.FromArgb(255,255,255,255);}}
namespace Windows.UI.Text {public struct FontWeight{public int Weight;}public static class FontWeights{public static FontWeight SemiBold=>new FontWeight{Weight=600};public static FontWeight Bold=>new FontWeight{Weight=700};}public enum FontStyle{Normal,Italic}public enum FontStretch{Normal,Condensed}}
namespace Windows.Foundation {public struct Rect{public double X,Y,Width,Height;public double Left=>X;public double Right=>X+Width;public double Top=>Y;public double Bottom=>Y+Height;public Rect(double x,double y,double w,double h){X=x;Y=y;Width=w;Height=h;}}}
MODEL
public class Probe {
 const float Reference=1000;
METHODS
 static void Near(double a,double b){if(Math.Abs(a-b)>.002)throw new Exception(a+" != "+b);}
 public static void Run(){
  var entity=new PaintEntity{Type=PaintEntityType.Text,Position=new Vector2(.5f),Color=Colors.White,Frame=PaintTextFrame.Filled};
  GetColors(entity,out var fg,out var bg);if(fg.R!=0||!bg.HasValue||bg.Value.R!=255)throw new Exception("White frame has no contrasting text");
  entity.Color=Colors.Black;GetColors(entity,out fg,out bg);if(fg.R!=255||bg.Value.R!=0)throw new Exception("Black frame has no contrasting text");
  entity.Frame=PaintTextFrame.None;GetColors(entity,out fg,out bg);if(bg.HasValue)throw new Exception("Unframed text receives a background");
  foreach(PaintTextFont font in Enum.GetValues(typeof(PaintTextFont))){GetFont(font,out var family,out var weight,out var style,out var stretch);if(string.IsNullOrEmpty(family)||weight.Weight<600)throw new Exception("Typeface invalid");if((style==FontStyle.Italic)!=(font==PaintTextFont.Italic))throw new Exception("Wrong italic mapping");}
  var bounds=new Rect(-20,-10,240,80);var center=new Vector2(100,30);var size=new Vector2(720,1280);
  foreach(float rotation in new[]{-1f,0f,.7f,2f})foreach(bool mirror in new[]{false,true}){entity.Rotation=rotation;entity.Mirror=mirror;entity.Scale=1.4f;var matrix=GetTransform(entity,bounds,size,false);var p=Vector2.Transform(center,matrix);Near(p.X,360);Near(p.Y,640);Near(Math.Abs(matrix.GetDeterminant()),Math.Pow(1.4*.72,2));}
  var copy=entity.Clone();copy.Position=new Vector2(.1f,.2f);if(entity.Position==copy.Position)throw new Exception("Cloned pose changes source entity");
  entity.Type=PaintEntityType.Shape;entity.Shape=PaintShapeKind.Circle;entity.ShapeSize=new Vector2(100,200);entity.ShapeWeight=.3f;var shape=GetShapeBounds(entity);Near(shape.Width,shape.Height);
  entity.Shape=PaintShapeKind.Bubble;entity.ShapeTail=new Vector2(300,400);shape=GetShapeBounds(entity);if(shape.Right<300||shape.Bottom<400)throw new Exception("Bubble tail clipped by hit bounds");
  entity.Shape=PaintShapeKind.Arrow;entity.ArrowStart=new Vector2(-300,0);entity.ArrowBend=new Vector2(0,-500);entity.ArrowTip=new Vector2(200,0);entity.ArrowHead=30;shape=GetShapeBounds(entity);if(shape.Left>=-300||shape.Top>=-500||shape.Right<=200)throw new Exception("Arrow geometry clipped by bounds");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('MODEL', $model).Replace('METHODS', ($methods -join "`n"))
[Probe]::Run()
'PASS: actual Desktop renderer preserves text/frame contrast, all typeface mappings, centered rotated/mirrored poses, clone isolation and circle/bubble/arrow bounds; no GPU, account or paid requests.'

