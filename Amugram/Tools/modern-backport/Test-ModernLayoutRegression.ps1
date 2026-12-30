$ErrorActionPreference='Stop'
function Read-Method([string]$path,[string]$signature){
 $source=[IO.File]::ReadAllText($path);$start=$source.IndexOf($signature);if($start -lt 0){throw "Missing $signature"}
 $body=$source.IndexOf('{',$start);$depth=0
 for($i=$body;$i -lt $source.Length;$i++){
  if($source[$i] -eq '{'){$depth++}
  if($source[$i] -eq '}' -and --$depth -eq 0){return $source.Substring($start,$i-$start+1)}
 }
 throw 'Unbalanced method'
}
$root=Join-Path $PSScriptRoot '../../Amugram'
$emoji=Read-Method (Join-Path $root 'Controls/Cells/ChatCell.xaml.cs') 'private static bool IsPreviewEmojiVisible'
$scroll=Read-Method (Join-Path $root 'Views/ProfilePage.xaml.cs') 'private void SharedMedia_ViewChanged'
$stubs=@'
using System;
public class ScrollViewerViewChangedEventArgs {public bool IsIntermediate;}
public class ScrollViewer {public double VerticalOffset;public int Moves;public void ChangeView(object x,double y,object z,bool disable){Moves++;VerticalOffset=y;}}
public class Media {public bool Enabled=true;public void SetScrollMode(bool value){Enabled=value;}}
public class LayoutProbe {
 double _sharedMedia;bool _sharedMediaDisabled=false,_scrollingHostDisabled=true;Media SharedMedia=new Media();bool OuterEnabled;
 void SetScrollMode(bool enabled){OuterEnabled=enabled;}
'@
$checks=@'
 public static void Run(){
  if(IsPreviewEmojiVisible(500,19,280))throw new Exception("Emoji after ellipsis visible");
  if(IsPreviewEmojiVisible(270,19,280))throw new Exception("Partial emoji visible");
  if(!IsPreviewEmojiVisible(20,19,280))throw new Exception("Visible emoji hidden");
  if(IsPreviewEmojiVisible(double.NaN,19,280)||IsPreviewEmojiVisible(0,19,0))throw new Exception("Unknown layout visible");
  var zero=new LayoutProbe();zero._sharedMedia=0;zero.SharedMedia_ViewChanged(new ScrollViewer{VerticalOffset=0},new ScrollViewerViewChangedEventArgs());
  if(!zero.OuterEnabled||zero._scrollingHostDisabled||!zero._sharedMediaDisabled||zero.SharedMedia.Enabled)throw new Exception("Top of short grid trapped in inner scroll");
  var deep=new LayoutProbe();deep.SharedMedia_ViewChanged(new ScrollViewer{VerticalOffset=200},new ScrollViewerViewChangedEventArgs());
  if(deep.OuterEnabled||deep._sharedMediaDisabled)throw new Exception("Mid-grid scroll handed off early");
  var moving=new LayoutProbe();moving.SharedMedia_ViewChanged(new ScrollViewer{VerticalOffset=0},new ScrollViewerViewChangedEventArgs{IsIntermediate=true});
  if(moving.OuterEnabled)throw new Exception("Mid-gesture handoff");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$emoji+$scroll+$checks)
[LayoutProbe]::Run()
'PASS: offscreen/partial preview emoji hidden; top handoff without previous offset; deep/intermediate scroll retained.'
