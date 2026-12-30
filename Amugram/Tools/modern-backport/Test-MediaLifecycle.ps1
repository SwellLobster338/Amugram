$ErrorActionPreference = 'Stop'
function Read-Method($path, $signature) {
    $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $path))
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$common = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
public class RoutedEventArgs : EventArgs {}
class Canvas {
 public event EventHandler<RoutedEventArgs> CreateResources,Draw,Unloaded;
 public bool Removed;
 public void RemoveFromVisualTree(){Removed=true;}
}
class Animation {public void Stop(){}}
class CanvasBitmap {public void Dispose(){}}
enum FocusState {Programmatic}
class TextEntityTypeCustomEmoji {public long CustomEmojiId;public TextEntityTypeCustomEmoji(long id){CustomEmojiId=id;}}
class TextEntity {public int Offset,Length;public object Type;public TextEntity(int offset,int length,object type){Offset=offset;Length=length;Type=type;}}
class TextFieldStub {public string Text;public List<TextEntity> Entities;public bool Focused;public void InsertText(string text,List<TextEntity> entities){Text=text;Entities=entities;}public void Focus(FocusState state){Focused=true;}}
class Drawer {public event Action<long,string> CustomEmojiClick;public void Select(long id,string emoji){CustomEmojiClick?.Invoke(id,emoji);}}
class LottieAnimation {public bool Fail;public void CreateCache(int width,int height){if(Fail)throw new Exception("Native cache unavailable");}}
class StartupDiagnostics {public static void Trace(string text){}}
class MediaTrace {public static void Write(string stage,string detail){}}
namespace Windows.System.Threading {class ThreadPool {public static void RunAsync(Action<object> action){action(null);}}}
'@
$types = ''
foreach ($kind in @('LottieView','AnimationView')) {
    $loaded = Read-Method "../../Amugram/Controls/$kind.cs" 'private void OnLoaded('
    $unloaded = Read-Method "../../Amugram/Controls/$kind.cs" 'private void OnUnloaded('
    $types += @"
public class ${kind}Probe {
 Canvas _canvas=new Canvas();
 Animation _animation=new Animation();
 Type _lastRenderErrorType; CanvasBitmap _bitmap; object _device; object _nativeLifetimeSync=new object(),_bitmapLifetimeSync=new object(); int _canvasGeneration;
 string _source="same-file.tgs";
 bool _hasRenderedFrame,_needsTemplateReload,_shouldPlay,_subscribed=true;
 bool IsUnloaded {get;set;}
 public object Template {get;set;}=new object();
 int Builds;
 void Subscribe(bool value){}
 void Dispose(){_source=null;} void DetachNativeAnimation(){} Task ReleaseRetiredBitmapAsync(CanvasBitmap bitmap){return Task.CompletedTask;}
 void OnCreateResources(object sender,RoutedEventArgs e){}
 void OnDraw(object sender,RoutedEventArgs e){}
 void ApplyTemplate(){Builds++;_canvas=new Canvas();_needsTemplateReload=false;IsUnloaded=false;}
 $loaded
 $unloaded
 public static void Run(){
  var p=new ${kind}Probe();
  p.OnLoaded(p,new RoutedEventArgs());
  if(p.Builds!=0)throw new Exception("Initial template unnecessarily rebuilt");
  for(var i=0;i<2;i++){
   var old=p._canvas;
   p.OnUnloaded(old,new RoutedEventArgs());
   if(!p._shouldPlay)throw new Exception("Unloaded player lost its playback request");
   if(!old.Removed || p._canvas!=null)throw new Exception("Old canvas retained");
   p.OnLoaded(p,new RoutedEventArgs());
   var current=p._canvas;
   if(current==null || current.Removed || ReferenceEquals(current,old))throw new Exception("Destroyed canvas reused");
   p.OnUnloaded(old,new RoutedEventArgs());
   if(!ReferenceEquals(p._canvas,current))throw new Exception("Stale Unloaded destroyed new canvas");
  }
  if(p.Builds!=2)throw new Exception("Repeated loading did not rebuild each destroyed template");
 }
}
"@
}
$composer = Read-Method '../../Amugram/Views/ChatView.xaml.cs' 'private async void CustomEmoji_ItemClick('
$cacheBlock = Read-Method '../../Amugram/Controls/LottieView.cs' 'if (scheduleCache)'
$cacheProbe = @"
public class CacheProbe {
 static System.Threading.SemaphoreSlim _cachingSemaphone=new System.Threading.SemaphoreSlim(1,1);
 bool _animationShouldCache=true,_animationIsCaching;
 string _lastDiagnostic;
 object _animation; object _cacheLifetimeSync=new object(),_bitmapLifetimeSync=new object();
 void Cache(object animation){bool scheduleCache=_animationShouldCache;if(scheduleCache){_animationShouldCache=false;_animationIsCaching=true;}$cacheBlock}
 public static void Run(){
  var p=new CacheProbe();var native=new LottieAnimation {Fail=true};p._animation=native;p.Cache(native);
  if(p._animationIsCaching || _cachingSemaphone.CurrentCount!=1 || p._lastDiagnostic==null)throw new Exception("Cache exception blocked following stickers");
  p._animationShouldCache=true;native.Fail=false;p.Cache(native);
  if(p._animationIsCaching || _cachingSemaphone.CurrentCount!=1)throw new Exception("Cache did not recover after failure");
  p._animationShouldCache=true;p._animation=new LottieAnimation();p.Cache(native);
  if(!p._animationIsCaching)throw new Exception("Old cache completion changed the new player's flag");
 }
}
"@
$panel = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/StickerPanel.xaml.cs'))
$wire = [regex]::Match($panel, 'EmojisRoot\.CustomEmojiClick\s*\+=.*?;').Value
if (!$wire) {throw 'Custom emoji selection is not forwarded by StickerPanel'}
$picker = @"
public class PickerProbe {
 Drawer EmojisRoot=new Drawer();
 Action<long,string> CustomEmojiClick;
 TextFieldStub TextField=new TextFieldStub();
 $composer
 public static void Run(){
  var p=new PickerProbe();
  p.CustomEmojiClick=p.CustomEmoji_ItemClick;
  p.Wire();p.EmojisRoot.Select(42,"🙂");System.Threading.Thread.Sleep(160);if(!p.TextField.Focused)throw new Exception("Picker did not restore editor focus");
  if(p.TextField.Text!="🙂" || p.TextField.Entities.Count!=1 || p.TextField.Entities[0].Length!=2 || ((TextEntityTypeCustomEmoji)p.TextField.Entities[0].Type).CustomEmojiId!=42)throw new Exception("Picker did not insert custom ID into the composer");
 }
 void Wire(){$wire}
}
"@
Add-Type -TypeDefinition ($common+$types+$picker+$cacheProbe) -CompilerOptions '/nowarn:0067,0169,0414,0649'
[LottieViewProbe]::Run()
[AnimationViewProbe]::Run()
[PickerProbe]::Run()
[CacheProbe]::Run()
[xml]$layout = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.xaml') -Raw
foreach ($name in @('LightState','LightStateOut')) {
    $state = $layout.SelectSingleNode("//*[local-name()='VisualState' and @*[local-name()='Name']='$name']")
    $media = $state.SelectSingleNode(".//*[local-name()='Setter' and @Target='Media.(Grid.Column)']").Value
    $footer = $state.SelectSingleNode(".//*[local-name()='Setter' and @Target='Footer.(Grid.Column)']").Value
    if ($media -eq $footer) {throw "Footer overlays emoji media: $name"}
}
'PASS: actual TGS/WebM recycling and stale callbacks; native cache failure releases semaphore and recovers; actual picker forwarding/composer preserves UTF16/custom ID; incoming/outgoing footer columns do not overlay emoji media.'
