$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Drawers/EmojiDrawer.xaml.cs'))
function Read-Method($signature) {
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$prepare = Read-Method 'private void CustomEmojiList_ContainerContentChanging('
$click = Read-Method 'private void CustomEmojiList_ItemClick('
$stub = @'
using System;
using System.Collections.Generic;
class ContentControl {public object Content,Tag;public bool IsHitTestVisible=true;}
class Sticker {public object FullType;public string Emoji;}
class StickerFullTypeCustomEmoji {public long CustomEmojiId;}
class ListViewBase {}
class Container {public object ContentTemplateRoot,Content;}
class ContainerContentChangingEventArgs {
 public Container ItemContainer;public bool InRecycleQueue;public object Item;public int Phase;
 public Action<ListViewBase,ContainerContentChangingEventArgs> Callback;
 public void RegisterUpdateCallback(Action<ListViewBase,ContainerContentChangingEventArgs> callback){Callback=callback;}
}
class ItemClickEventArgs {public object ClickedItem;}
class ViewModelStub {public object ProtoService;}
static class CustomEmojiInlineHelper {
 public static void LoadAsync(object service,Dictionary<long,List<ContentControl>> targets,int size,bool animate){
  if(animate)throw new Exception("Picker started live animations");
  foreach(var target in targets)foreach(var holder in target.Value){holder.Tag=target.Key;holder.Content="thumbnail";}
 }
}
public class PickerGridProbe {
 ViewModelStub ViewModel=new ViewModelStub();
 Action<long,string> CustomEmojiClick;
 private void QueueCustomEmojiLoad(long id,ContentControl holder,double size,bool animate){
  if(id==0||holder==null)return;
  holder.Tag=id;
 }
'@
$checks = @'
 public static void Run(){
  var probe=new PickerGridProbe();int clicks=0;
  probe.CustomEmojiClick=(id,text)=>{if(id!=42 || text!="y")throw new Exception("Wrong emoji identity");clicks++;};
  var sticker=new Sticker {Emoji="y",FullType=new StickerFullTypeCustomEmoji {CustomEmojiId=42}};
  var args=new ContainerContentChangingEventArgs {Item=sticker,ItemContainer=new Container {Content=sticker}};
  probe.CustomEmojiList_ContainerContentChanging(null,args);
  if(!Object.ReferenceEquals(args.ItemContainer.Content,sticker) || args.Callback==null)throw new Exception("Phase zero replaced clicked Sticker");
  var holder=new ContentControl();args.Phase=1;args.ItemContainer.ContentTemplateRoot=holder;args.Callback(null,args);
  if(!Object.Equals(holder.Tag,42L)||holder.Content!=null)throw new Exception("Custom emoji preview was not queued against the recycled holder");
  probe.CustomEmojiList_ItemClick(null,new ItemClickEventArgs {ClickedItem=args.ItemContainer.Content});
  if(clicks!=1 || holder.IsHitTestVisible)throw new Exception("First click lost to preview");
  args.InRecycleQueue=true;probe.CustomEmojiList_ContainerContentChanging(null,args);
  if(holder.Tag!=null || holder.Content!=null)throw new Exception("Recycled holder accepts stale results");
 }
}
'@
Add-Type -TypeDefinition ($stub + $prepare + $click + $checks) -CompilerOptions '/nowarn:0649'
[PickerGridProbe]::Run()
'PASS: actual picker phase-zero/phase-one handlers preserve Sticker identity; first click forwards ID; preview does not intercept taps; recycling invalidates stale results.'
