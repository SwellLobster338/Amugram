$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/CustomEmojiInlineHelper.cs'))
$start=$source.IndexOf('public static Run AddPreviewPlaceholder(');$open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$stub=@'
using System;
using System.Collections.Generic;
namespace Windows.UI {public static class Colors {public static object Transparent=new object();}}
public enum Visibility {Visible,Collapsed}
public enum LogicalDirection {Forward}
public class Rect {public double X,Y,Width,Height;public Rect(double x,double y,double w,double h){X=x;Y=y;Width=w;Height=h;}}
public class RectangleGeometry {public Rect Rect;}
public class FontFamily {public FontFamily(string value){}}
public class SolidColorBrush {public SolidColorBrush(object value){}}
public class Pointer {public Rect Rect=new Rect(40,0,0,24);public Rect GetCharacterRect(LogicalDirection direction){return Rect;}}
public class Run {public string Text;public double FontSize;public int CharacterSpacing;public FontFamily FontFamily;public SolidColorBrush Foreground;public Pointer ContentStart=new Pointer();}
public class ContentControl {
 public object Tag,Content;
 public double Opacity,Left,Top;public event EventHandler<object> Loaded,Unloaded;
 public void Load(){Loaded?.Invoke(this,null);}public void Unload(){Unloaded?.Invoke(this,null);}
}
public class Canvas {public List<ContentControl> Children=new List<ContentControl>();RectangleGeometry clip;public int ClipWrites;public RectangleGeometry Clip {get{return clip;}set{clip=value;ClipWrites++;}}public static void SetLeft(ContentControl h,double x){h.Left=x;}public static void SetTop(ContentControl h,double y){h.Top=y;}}
public class RichTextBlock {
 public double ActualWidth=100,ActualHeight=24,MinWidth,MinHeight,FontSize=14;public Visibility Visibility=Visibility.Visible;
 public event EventHandler<object> LayoutUpdated;
 public int Listeners {get{return LayoutUpdated?.GetInvocationList().Length ?? 0;}}
 public void Layout(){LayoutUpdated?.Invoke(this,null);}
}
public class OverlayProbe {
'@
$stub += @'
 class MediaTrace {public static void Write(string stage,string detail){}}
'@
$stub += @'
'@
$checks=@'
 public static void Run(){
  double left=20;var text=new RichTextBlock();var canvas=new Canvas();var holder=new ContentControl();
  var run=AddPreviewPlaceholder(text,canvas,holder,20,()=>left);text.Layout();
  if(holder.Opacity!=1 || holder.Left!=20 || holder.Top!=2 || canvas.Children.Count!=1)throw new Exception("Trailing caret was mistaken for the glyph start");
  var writes=canvas.ClipWrites;for(int i=0;i<100;i++)text.Layout();
  if(canvas.ClipWrites!=writes)throw new Exception("Unchanged layout kept reallocating clips");
  bool truncated=true; double edgeLeft=75;var edge=new ContentControl();var edgeRun=AddPreviewPlaceholder(text,canvas,edge,20,()=>edgeLeft,()=>truncated);
  if(edgeRun.FontSize!=20 || edgeRun.CharacterSpacing!=0)throw new Exception("Preview slot does not reserve a full em-sized emoji advance");
  edgeLeft=75;text.Layout();if(edge.Opacity!=0)throw new Exception("Custom emoji painted over ellipsis");
  truncated=false;text.Layout();if(edge.Opacity!=1)throw new Exception("Non-truncated final emoji hidden");
  text.ActualWidth=396;edgeLeft=360.4867;truncated=true;text.Layout();
  if(edge.Opacity!=0)throw new Exception("Recorded .254 geometry overlaps the ellipsis reserve");
  text.ActualWidth=100;
  edge.Unload();
  if(text.MinWidth!=20 || text.MinHeight!=20)throw new Exception("Single-slot text collapsed");
  text.ActualWidth=21.9733333587646;left=text.ActualWidth-20;text.Layout();
  if(holder.Opacity!=1 || holder.Left+20>text.ActualWidth+0.01)throw new Exception("Recorded Saved Messages geometry hid custom emoji");
  text.ActualWidth=47.2033348083496;left=text.ActualWidth-20;text.Layout();
  if(holder.Opacity!=1)throw new Exception("Recorded outgoing prefix geometry hid custom emoji");
  text.ActualWidth=100;left=91;text.Layout();if(holder.Opacity!=0)throw new Exception("Out-of-bounds emoji remained visible");
  left=20;holder.Unload();if(text.Listeners!=0)throw new Exception("Detached emoji retained layout callback");
  holder.Load();if(text.Listeners!=1 || holder.Opacity!=1)throw new Exception("Reload did not restore positioning");
  text.Visibility=Visibility.Collapsed;text.Layout();if(holder.Opacity!=0)throw new Exception("Hidden message retained emoji overlay");
  var preview=new RichTextBlock{ActualWidth=260};var layer=new Canvas();
  double firstOffset=0, secondOffset=190, thirdOffset=420;
  var first=new ContentControl();var second=new ContentControl();var third=new ContentControl();
  var firstRun=AddPreviewPlaceholder(preview,layer,first,20,()=>firstOffset,()=>true);
  var secondRun=AddPreviewPlaceholder(preview,layer,second,20,()=>secondOffset,()=>true);
  var thirdRun=AddPreviewPlaceholder(preview,layer,third,20,()=>thirdOffset,()=>true);
  // Mobile collapses all hidden text pointers onto the visible end caret.
  firstRun.ContentStart.Rect.X=secondRun.ContentStart.Rect.X=thirdRun.ContentStart.Rect.X=225;
  preview.Layout();
  if(first.Left!=0||second.Left!=190||first.Opacity!=1||second.Opacity!=1||third.Opacity!=0)throw new Exception("Collapsed caret corrupted untrimmed emoji positions");
  secondOffset=double.NaN;preview.Layout();if(second.Opacity!=0)throw new Exception("Unmeasured emoji appeared at a stale position");
  secondOffset=17;preview.Layout();if(second.Left!=17||second.Opacity!=1)throw new Exception("Measured prefix was offset again");
  preview.ActualWidth=470;preview.Layout();if(third.Left!=420||third.Opacity!=1)throw new Exception("Resize failed to reveal a newly fitting emoji");
  writes=layer.ClipWrites;for(int i=0;i<100;i++)preview.Layout();
  if(layer.ClipWrites!=writes)throw new Exception("Measured preview caused repeating layout allocations");
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$checks)
[OverlayProbe]::Run()
'PASS: actual overlay positions emoji using text coordinates, accepts valid zero-width positions, reserves single-slot dimensions, clips ellipsis, detaches/reloads callbacks, hides with message.'
