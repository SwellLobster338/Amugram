$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs'))
$videoSource=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoStickerContent.xaml.cs'))
if ($videoSource -notmatch 'stickerPlayback: true,[\s\S]{0,100}releaseDecoder: ReleaseVideoDecoder' -or $videoSource -notmatch 'private bool ReleaseVideoDecoder\(\)[\s\S]{0,300}Player\.Source = null') { throw 'Video sticker decoder release was detached from inline playback or no longer clears its decoder source.' }
$stubs=@'
namespace Windows.Foundation {public struct Rect {public double X,Y,Width,Height;public Rect(double x,double y,double w,double h){X=x;Y=y;Width=w;Height=h;}}}
namespace Windows.UI.Xaml {
 public enum Visibility {Visible,Collapsed}
 public class DependencyObject {public DependencyObject Parent;}
 public class UIElement:DependencyObject {public Visibility Visibility=Visibility.Visible;public double Opacity=1;}
 public class Transform {public double X,Y;public Windows.Foundation.Rect TransformBounds(Windows.Foundation.Rect r)=>new Windows.Foundation.Rect(X,Y,r.Width,r.Height);}
 public class FrameworkElement:UIElement {public double ActualWidth=20,ActualHeight=20,X=10,Y=10;public event System.EventHandler<object> Loaded,Unloaded,LayoutUpdated;public void Load()=>Loaded?.Invoke(this,null);public void Unload()=>Unloaded?.Invoke(this,null);public void Layout()=>LayoutUpdated?.Invoke(this,null);public Transform TransformToVisual(UIElement root)=>new Transform{X=X,Y=Y};}
 public class VisibleArgs:System.EventArgs {public bool Visible;}
 public class Window {public static Window Current=new Window();public UIElement Content=new FrameworkElement();public bool Visible=true;public Windows.Foundation.Rect Bounds=new Windows.Foundation.Rect(0,0,200,100);public event System.EventHandler<VisibleArgs> VisibilityChanged;public void Show(bool visible){Visible=visible;VisibilityChanged?.Invoke(this,new VisibleArgs{Visible=visible});}}
 public class DispatcherTimer {public static DispatcherTimer Last;public DispatcherTimer(){Last=this;}public System.TimeSpan Interval;public bool Running;public bool IsEnabled=>Running;public int StartCount;public event System.EventHandler<object> Tick;public void Start(){Running=true;StartCount++;}public void Stop(){Running=false;}public void Pulse(){if(Running)Tick?.Invoke(this,null);}}
}
namespace Windows.UI.Xaml.Controls {public class ScrollViewerViewChangedEventArgs:System.EventArgs {public bool IsIntermediate;} public class ScrollViewer:Windows.UI.Xaml.FrameworkElement {public double ViewportWidth=200,ViewportHeight=100;public int HandlerCount;private System.EventHandler<ScrollViewerViewChangedEventArgs> _changed;public event System.EventHandler<ScrollViewerViewChangedEventArgs> ViewChanged {add{_changed+=value;HandlerCount++;}remove{_changed-=value;HandlerCount--;}}public ScrollViewer(){X=Y=0;ActualWidth=200;ActualHeight=100;}public void Scroll(bool intermediate=false)=>_changed?.Invoke(this,new ScrollViewerViewChangedEventArgs{IsIntermediate=intermediate});}}
namespace Windows.UI.Xaml.Media {public static class VisualTreeHelper {public static Windows.UI.Xaml.DependencyObject GetParent(Windows.UI.Xaml.DependencyObject p)=>p.Parent;}}
namespace Amugram.Common {public static class MediaTrace {public static readonly System.Collections.Generic.List<string> Messages=new System.Collections.Generic.List<string>();public static void Write(string s,string d){Messages.Add(s+"|"+d);}}}
namespace Amugram.Services {public static class DesktopPowerSavingPolicy {static bool _autoPlay=true;public static event System.EventHandler Changed;public static bool AutoPlayEmojiInChats {get=>_autoPlay;set{_autoPlay=value;Changed?.Invoke(null,System.EventArgs.Empty);}}}}
namespace Amugram.Controls {public static class PlaybackProbe {
 public static void Run(){
  if(InlineEmojiPlayback.ShouldReleaseDecoder(true,true,false,true,false,false))throw new System.Exception("Visible playable decoder was marked for release");
  if(!InlineEmojiPlayback.ShouldReleaseDecoder(true,true,false,true,true,false))throw new System.Exception("Mini App suspension did not request decoder release");
  if(!InlineEmojiPlayback.ShouldReleaseDecoder(true,true,false,true,false,true))throw new System.Exception("Sticker-player cap did not request decoder release");
  if(!InlineEmojiPlayback.ShouldReleaseDecoder(true,false,false,true,false,false))throw new System.Exception("Disabled autoplay did not request decoder release");
  if(!InlineEmojiPlayback.ShouldReleaseDecoder(false,true,false,true,false,false))throw new System.Exception("Off-viewport view did not request decoder release");
  if(InlineEmojiPlayback.ShouldReleaseDecoder(true,true,true,true,false,false)||!InlineEmojiPlayback.ShouldReleaseDecoder(true,true,true,false,false,false))throw new System.Exception("Chat-list scope was not respected for decoder release");
  var scroll=new Windows.UI.Xaml.Controls.ScrollViewer();var parent=new Windows.UI.Xaml.FrameworkElement{Parent=scroll};var view=new Windows.UI.Xaml.FrameworkElement{Parent=parent};int play=0,pause=0;
  InlineEmojiPlayback.Attach(view,()=>play++,()=>pause++);view.Load();
  if(play!=1||pause!=0||InlineEmojiPlayback.EntryCount!=1||InlineEmojiPlayback.PlayingCount!=1)throw new System.Exception("Visible loaded emoji/counts not started");
  var timer=Windows.UI.Xaml.DispatcherTimer.Last;
  for(int i=0;i<100;i++)parent.Layout();
  if(Windows.UI.Xaml.DispatcherTimer.Last!=timer)throw new System.Exception("Active playback queued redundant layout scans");
  var startsBeforeIdle=timer.StartCount;for(int i=0;i<100;i++)timer.Pulse();if(play!=1||pause!=0)throw new System.Exception("Visibility polls kept restarting the decoder");
  if(timer.StartCount!=startsBeforeIdle)throw new System.Exception("Idle visibility polls kept restarting the already running timer");
  if(timer.Interval!=System.TimeSpan.FromSeconds(2))throw new System.Exception("Idle fallback polls too frequently");
  view.Y=200;scroll.Scroll(true);if(pause!=0||!timer.Running)throw new System.Exception("Intermediate scroll should coalesce visibility scans");
  var pendingScroll=Windows.UI.Xaml.DispatcherTimer.Last;var scrollStarts=pendingScroll.StartCount;for(int i=0;i<100;i++)scroll.Scroll(true);if(pendingScroll.StartCount!=scrollStarts)throw new System.Exception("Scroll events restarted pending scan");
  scroll.Scroll();Windows.UI.Xaml.DispatcherTimer.Last.Pulse();if(pause!=1||timer.Running||InlineEmojiPlayback.EntryCount!=1||InlineEmojiPlayback.PlayingCount!=0)throw new System.Exception("Offscreen emoji did not pause/stop polling after gesture or update counts");
  for(int i=0;i<100;i++)timer.Pulse();if(play!=1||pause!=1)throw new System.Exception("Stopped offscreen timer still polled");
  view.Y=10;scroll.Scroll(true);if(play!=1)throw new System.Exception("Intermediate scroll triggered an unbounded visibility scan");Windows.UI.Xaml.DispatcherTimer.Last.Pulse();if(play!=2||!timer.Running||InlineEmojiPlayback.EntryCount!=1||InlineEmojiPlayback.PlayingCount!=1)throw new System.Exception("Coalesced intermediate scroll did not resume visible emoji/polling/counts");
  Windows.UI.Xaml.Window.Current.Show(false);if(pause!=2||timer.Running)throw new System.Exception("Hidden app retained decoding/polling");
  Windows.UI.Xaml.Window.Current.Show(true);if(play!=3||!timer.Running)throw new System.Exception("Foreground resume failed");
  parent.Visibility=Windows.UI.Xaml.Visibility.Collapsed;
  timer.Pulse();if(pause!=3)throw new System.Exception("Collapsed folder retained playback");
  if(timer.Running)throw new System.Exception("Collapsed ancestor retained polling");
  parent.Visibility=Windows.UI.Xaml.Visibility.Visible;parent.Layout();var startsBeforeLayoutBurst=timer.StartCount;for(int i=0;i<100;i++)parent.Layout();if(timer.StartCount!=startsBeforeLayoutBurst)throw new System.Exception("Layout burst restarted an already pending visibility scan");Windows.UI.Xaml.DispatcherTimer.Last.Pulse();if(play!=4||!timer.Running)throw new System.Exception("LayoutUpdated did not resume visible emoji after ancestor visibility change");
  Amugram.Services.DesktopPowerSavingPolicy.AutoPlayEmojiInChats=false;if(play!=4||timer.Running)throw new System.Exception("Autoplay setting ignored");
  Amugram.Services.DesktopPowerSavingPolicy.AutoPlayEmojiInChats=true;if(play!=5)throw new System.Exception("Enabled autoplay did not resume");
  view.Unload();if(pause!=5||timer.Running||InlineEmojiPlayback.EntryCount!=0||InlineEmojiPlayback.PlayingCount!=0)throw new System.Exception("Last unloaded emoji retained timer or counts");
  view.Load();if(play!=6||InlineEmojiPlayback.EntryCount!=1||InlineEmojiPlayback.PlayingCount!=1)throw new System.Exception("Reloaded holder failed to play or update counts");view.Unload();if(pause!=6||timer.Running||InlineEmojiPlayback.EntryCount!=0||InlineEmojiPlayback.PlayingCount!=0)throw new System.Exception("Unloaded view retained polling or counts");
  InlineEmojiPlayback.SetChatListActive(true);
  var chatListView=new Windows.UI.Xaml.FrameworkElement();var generalView=new Windows.UI.Xaml.FrameworkElement();int chatPlay=0,chatPause=0,generalPlay=0,generalPause=0;
  InlineEmojiPlayback.Attach(chatListView,()=>chatPlay++,()=>chatPause++,true);InlineEmojiPlayback.Attach(generalView,()=>generalPlay++,()=>generalPause++);
  chatListView.Load();generalView.Load();if(chatPlay!=1||generalPlay!=1||InlineEmojiPlayback.EntryCount!=2||InlineEmojiPlayback.PlayingCount!=2)throw new System.Exception("Scoped and general emoji playback did not start");
  Amugram.Common.MediaTrace.Messages.Clear();var idleTimer=Windows.UI.Xaml.DispatcherTimer.Last;for(int i=0;i<100;i++)idleTimer.Pulse();
  foreach(var message in Amugram.Common.MediaTrace.Messages)if(message.StartsWith("emoji.chatList.playback|"))throw new System.Exception("Unchanged idle playback repeatedly logged the same state");
  Amugram.Common.MediaTrace.Messages.Clear();InlineEmojiPlayback.SetChatListActive(false);Windows.UI.Xaml.DispatcherTimer.Last.Pulse();if(chatPause!=1||generalPause!=0||InlineEmojiPlayback.EntryCount!=2||InlineEmojiPlayback.PlayingCount!=1)throw new System.Exception("Inactive chat list did not pause only chat-row emoji");
  if(!System.String.Join("\n",Amugram.Common.MediaTrace.Messages).Contains("emoji.chatList.playback|active=False:playing=False:entries=2:playingCount=1"))throw new System.Exception("Chat-row pause transition was not observable in runtime diagnostics");
  Amugram.Common.MediaTrace.Messages.Clear();InlineEmojiPlayback.SetChatListActive(true);Windows.UI.Xaml.DispatcherTimer.Last.Pulse();if(chatPlay!=2||generalPlay!=1||InlineEmojiPlayback.PlayingCount!=2)throw new System.Exception("Returning to Chats did not resume chat-row emoji");
  if(!System.String.Join("\n",Amugram.Common.MediaTrace.Messages).Contains("emoji.chatList.playback|active=True:playing=True:entries=2:playingCount=2"))throw new System.Exception("Chat-row resume transition was not observable in runtime diagnostics");
  chatListView.Unload();generalView.Unload();if(InlineEmojiPlayback.EntryCount!=0||InlineEmojiPlayback.PlayingCount!=0)throw new System.Exception("Scoped playback entries leaked after unload");
  var releaseScroll=new Windows.UI.Xaml.Controls.ScrollViewer();
  var releaseView=new Windows.UI.Xaml.FrameworkElement{Parent=releaseScroll,Y=20};
  int released=0,releasedPlay=0,releasedPause=0;
  InlineEmojiPlayback.Attach(releaseView,()=>releasedPlay++,()=>releasedPause++,stickerPlayback:true,releaseDecoder:()=>{released++;return true;});
  releaseView.Load();releaseView.Y=120;releaseScroll.Scroll();Windows.UI.Xaml.DispatcherTimer.Last.Pulse();
  if(released!=1||releasedPause!=1)throw new System.Exception("Offscreen decoder was not released on the visibility pass");
  releaseView.Y=20;releaseScroll.Scroll();Windows.UI.Xaml.DispatcherTimer.Last.Pulse();
  if(releasedPlay!=2)throw new System.Exception("Released decoder did not resume when visible");
  releaseView.Unload();
  var outer=new Windows.UI.Xaml.Controls.ScrollViewer{ActualHeight=50,ViewportHeight=50};
  var inner=new Windows.UI.Xaml.Controls.ScrollViewer{Parent=outer,Y=10,ActualHeight=80,ViewportHeight=80};
  var nested=new Windows.UI.Xaml.FrameworkElement{Parent=inner,Y=65};var sibling=new Windows.UI.Xaml.FrameworkElement{Parent=inner,Y=65};int nestedPlay=0,nestedPause=0;
  InlineEmojiPlayback.Attach(nested,()=>nestedPlay++,()=>nestedPause++);InlineEmojiPlayback.Attach(sibling,()=>{},()=>{});nested.Load();sibling.Load();
  if(nestedPlay!=0||outer.HandlerCount!=1||inner.HandlerCount!=1)throw new System.Exception("Clipped rows played or duplicate scroll handlers were attached");
  nested.Y=20;outer.Scroll();Windows.UI.Xaml.DispatcherTimer.Last.Pulse();if(nestedPlay!=1)throw new System.Exception("Outer scroll did not restore nested visible playback");
  nested.Y=65;inner.Scroll();Windows.UI.Xaml.DispatcherTimer.Last.Pulse();if(nestedPause!=1)throw new System.Exception("Nested scroll did not pause a clipped row");
  nested.Unload();if(outer.HandlerCount!=1||inner.HandlerCount!=1)throw new System.Exception("Shared scroll watch detached too early");sibling.Unload();if(outer.HandlerCount!=0||inner.HandlerCount!=0)throw new System.Exception("Shared scroll watches leaked after unload");  if(InlineEmojiPlayback.IntersectsViewport(new Windows.Foundation.Rect(-30,10,20,20),200,100))throw new System.Exception("Hidden neighbouring page considered visible");
 }
}}
'@
Add-Type -TypeDefinition ($source+$stubs) -CompilerOptions '/define:AMUGRAM_DIAGNOSTICS'
[Amugram.Controls.PlaybackProbe]::Run()
'PASS: shared controller coalesces visibility scans, releases unusable sticker decoders, resumes visible playback, detaches on unload, and honours autoplay/window visibility.'
