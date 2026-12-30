$ErrorActionPreference='Stop'
function Read-Block([string]$file,[string]$signature){
 $source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot $file));$start=$source.IndexOf($signature)
 if($start -lt 0){throw "Missing $signature"}
 $open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 return $source.Substring($start,$end-$start)
}
$inline=Read-Block '../../Amugram/Controls/CustomEmojiInlineHelper.cs' 'public static ContentControl CreateInlinePlaceholder('
$branch=Read-Block '../../Amugram/Controls/Messages/MessageBubble.xaml.cs' 'if (entity.Type is TextEntityTypeCustomEmoji customEmoji)'
$stubs=@'
using System;
using System.Linq;
using System.Collections.Generic;
public enum Visibility {Visible,Collapsed}
public enum HorizontalAlignment {Center}
public enum TextStyle {Spoiler}
public class Thickness {public double Left,Right;public Thickness(double n){Left=Right=n;}public Thickness(double l,double t,double r,double b){Left=l;Right=r;}}
public struct Rect {public double Width,Height;public Rect(double x,double y,double w,double h){Width=w;Height=h;}}
public class RectangleGeometry {public Rect Rect;}
public class ContentControl {public double Width,Height,MinWidth,MaxWidth,Opacity=1;public Thickness Padding;public HorizontalAlignment HorizontalContentAlignment;public object Clip;public Visibility Visibility;}
public class InlineUIContainer {public object Child;}
public class Run {public string Text;} public class Span {public List<object> Inlines=new List<object>();}
public class Grid {public double Width,Height;public List<object> Children=new List<object>();}
public class Button {public object Content;public double Width,Height;public Thickness Padding;public event EventHandler Click;public void Tap(){Click?.Invoke(this,EventArgs.Empty);}}
public class TextEntityTypeCustomEmoji {public long CustomEmojiId;}
public class Entity {public object Type;public int Offset,Length;public bool Concealed;public bool HasFlag(TextStyle style){return Concealed;}}
public static class CustomEmojiInlineHelper {
 public static ContentControl CreatePlaceholder(string fallback,double size)=>new ContentControl{Width=size,Height=size};
'@
$wrapper=@'
}
public class FlowProbe {
 public static void Append(Span span,Entity entity,string text,Dictionary<long,List<ContentControl>> customEmojiTargets,Entity[] context=null){double emojiSize=20; var entities=context??new[]{entity};
'@
$checks=@'
 }
 public static void Run(){
  var span=new Span();var targets=new Dictionary<long,List<ContentControl>>();
  foreach(var entity in new[]{new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=42},Offset=0,Length=2},new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=99},Offset=3,Length=1},new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=42},Offset=0,Length=2}})
   Append(span,entity,"😀 x",targets);
  if(span.Inlines.Count!=3||targets.Count!=2||targets[42].Count!=2)throw new Exception("Custom ID/UTF16/repeated emoji lost");
  foreach(var entry in span.Inlines){
   var h=((InlineUIContainer)entry).Child as ContentControl;
   if(h==null||h.Width!=20||h.MinWidth!=20||h.MaxWidth!=20||h.Height!=20||h.Opacity!=1)throw new Exception("Text flow does not own fixed emoji bounds");
   if(((RectangleGeometry)h.Clip).Rect.Width!=20||h.Padding.Left!=0||h.Padding.Right!=0)throw new Exception("Image can bleed into neighbouring text");
  }
  var hidden=new Span();var concealed=new Dictionary<long,List<ContentControl>>();
  Append(hidden,new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=7},Offset=0,Length=1,Concealed=true},"x",concealed);
  var slot=(Grid)((InlineUIContainer)hidden.Inlines[0]).Child;var holder=concealed[7][0];
  if(slot.Width!=20||slot.Height!=20||holder.Visibility!=Visibility.Collapsed)throw new Exception("Spoiler lost fixed bounds/concealment");
  ((Button)slot.Children[1]).Tap();
  if(holder.Visibility!=Visibility.Visible||slot.Children.Count!=1)throw new Exception("Revealing spoiler lost its emoji");
  var trailing=new Span();
  Append(trailing,new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=10},Offset=8,Length=2},"телефона💎",new Dictionary<long,List<ContentControl>>());
  if(trailing.Inlines.Count!=2||!(trailing.Inlines[0] is Run join)||join.Text!="\u2060"||!(trailing.Inlines[1] is InlineUIContainer))throw new Exception("Attached trailing diamond can orphan from its word");
  var leading=new Span();
  Append(leading,new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=10},Offset=0,Length=2},"💎Подставка",new Dictionary<long,List<ContentControl>>());
  if(leading.Inlines.Count!=2||!(leading.Inlines[1] is Run after)||after.Text!="\u2060")throw new Exception("Attached leading diamond can orphan");
  var spaced=new Span();
  Append(spaced,new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=10},Offset=9,Length=2},"телефона 💎",new Dictionary<long,List<ContentControl>>());
  if(spaced.Inlines.Count!=1)throw new Exception("An explicit source space became nonbreaking");
  var chain=new Span();var pair=new[]{new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=11},Offset=0,Length=1},new Entity{Type=new TextEntityTypeCustomEmoji{CustomEmojiId=12},Offset=1,Length=1}};
  foreach(var e in pair)Append(chain,e,"xy",new Dictionary<long,List<ContentControl>>(),pair);
  if(chain.Inlines.Count!=2)throw new Exception("Adjacent custom emoji alternatives were mistaken for words");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$inline+$wrapper+$branch+$checks)
[FlowProbe]::Run()
$body=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.xaml.cs'))
if($body.Contains('MessageEmojiLayer') -or $body.Contains('AddPreviewPlaceholder(')){throw 'Message renderer still depends on preview coordinates'}
'PASS: actual message emoji branch uses fixed inline bounds; UTF16/IDs/repeated IDs/spoiler preserved; no message overlay or preview coordinates.'
