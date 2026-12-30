$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'))
$start=$source.IndexOf('private static double MeasurePreviewWidth(');$open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$stubs=@'
using System;
using System.Collections.Generic;
namespace Windows.Foundation {public struct Size {public double Width,Height;public Size(double w,double h){Width=w;Height=h;}}}
public enum TextWrapping {NoWrap}
public class Run {public string Text;public double FontSize=14;public int CharacterSpacing;public object FontFamily,FontWeight,FontStyle;}
public class Paragraph {public List<Run> Inlines=new List<Run>();}
public class RichTextBlock {
 public double FontSize=14;public object FontFamily;public TextWrapping TextWrapping;
 public List<Paragraph> Blocks=new List<Paragraph>();public Windows.Foundation.Size DesiredSize;
 public void Measure(Windows.Foundation.Size available){
  double width=0;
  foreach(var p in Blocks)foreach(var run in p.Inlines)foreach(char c in run.Text)
   width+=(c=='\u2003'?1:c==' '||c=='.'?.25:.5)*run.FontSize+run.CharacterSpacing*run.FontSize/1000;
  // Emulate layout excluding trailing white space from its desired bounds.
  var last=Blocks[0].Inlines[Blocks[0].Inlines.Count-1];
  for(int i=last.Text.Length-1;i>=0&&(last.Text[i]==' '||last.Text[i]=='\u2003');i--)
   width-=(last.Text[i]=='\u2003'?1:.25)*last.FontSize;
  DesiredSize=new Windows.Foundation.Size(width,20);
 }
}
public class TextBlock {public string Text;public double FontSize;public object FontFamily;public Windows.Foundation.Size DesiredSize;
 public void Measure(Windows.Foundation.Size s){DesiredSize=new Windows.Foundation.Size(FontSize*.25,20);}}
public class AdvanceProbe {
'@
$checks=@'
 public static void Run(){
  var reference=new RichTextBlock();
  var runs=new List<Run>();
  if(MeasurePreviewWidth(reference,runs)!=0)throw new Exception("Empty prefix got an offset");
  runs.Add(new Run{Text="ABC "});
  if(MeasurePreviewWidth(reference,runs)!=24.5)throw new Exception("Trailing prefix space was excluded");
  runs.Add(new Run{Text="\u2003",FontSize=20});
  if(MeasurePreviewWidth(reference,runs)!=44.5)throw new Exception("Trailing emoji slot was excluded");
  runs.Add(new Run{Text="AB",FontSize=18,CharacterSpacing=100});
  if(Math.Abs(MeasurePreviewWidth(reference,runs)-66.1)>.0001)throw new Exception("Per-run font/advance lost");
  runs.Add(new Run{Text="\u2003",FontSize=20});
  if(Math.Abs(MeasurePreviewWidth(reference,runs)-86.1)>.0001)throw new Exception("Second emoji did not reserve its own advance");
 }
}
'@
# C# literals in the here-string must contain real escaped Unicode, not a double escape.
$stubs=$stubs.Replace("'\\u2003'","'\u2003'")
$checks=$checks.Replace('"\\u2003"','"\u2003"')
Add-Type -TypeDefinition ($stubs+$method+$checks)
[AdvanceProbe]::Run()
'PASS: actual prefix measurement preserves trailing spaces/emoji slots, sender advance, per-run fonts/spacing and multiple emoji positions (layout adapter).'
