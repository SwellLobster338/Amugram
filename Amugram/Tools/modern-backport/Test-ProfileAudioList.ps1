$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.Modern.cs'))
$start=$source.IndexOf('    internal sealed class ProfileAudioList');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
$type=$source.Substring($start,$end-$start)
$stub=@'
using System;using System.Collections.Generic;using System.Linq;using System.Threading.Tasks;using Windows.ApplicationModel.DataTransfer;
namespace Windows.ApplicationModel.DataTransfer{public enum DataPackageOperation{None,Move}public class DataPackage{public Dictionary<string,object> Properties=new Dictionary<string,object>();public DataPackageOperation RequestedOperation;}public class DataPackageView{public Dictionary<string,object> Properties=new Dictionary<string,object>();}}
class UIElement{}
class DragStartingEventArgs:EventArgs{public bool Cancel;public DataPackage Data=new DataPackage();}
class TestPoint{public double Y;public TestPoint(double y){Y=y;}}
class DragEventArgs:EventArgs{public bool Handled=false;public DataPackageOperation AcceptedOperation=DataPackageOperation.None;public DataPackageView DataView=null;public double PositionY=0;public TestPoint GetPosition(UIElement element)=>new TestPoint(PositionY);}
delegate void DragStartingEventHandler(UIElement sender,DragStartingEventArgs args);
enum Visibility{Visible,Collapsed}enum Symbol{More,Play}
class Button:UIElement{public object ContextFlyout;public object Content;public object Tag;public Visibility Visibility;public Func<Task> Click;public bool CanDrag,AllowDrop;public double ActualHeight=48;public event DragStartingEventHandler DragStarting{add{}remove{}}public event EventHandler<DragEventArgs> DragOver{add{}remove{}}public event EventHandler<DragEventArgs> Drop{add{}remove{}}}
class Label{public Visibility Visibility;public string Text;}
class Panel{public List<object> Children=new List<object>();}
class MenuFlyout{public List<MenuFlyoutItem> Items=new List<MenuFlyoutItem>();}
class MenuFlyoutItem{public string Text;public event EventHandler Click;public void Invoke(){Click?.Invoke(this,EventArgs.Empty);}}
enum ContentDialogResult{None,Primary}class MessagePopup{public static ContentDialogResult Answer=ContentDialogResult.Primary;public static Task<ContentDialogResult> ShowAsync(string m,string t,string p,string s=null)=>Task.FromResult(Answer);}
class Options{public long MyId=42;}
class InputFileId{public int Id;public InputFileId(int id){Id=id;}}class InputAudio{public InputFileId File;public InputAudio(InputFileId f,object thumb,int d,string t,string p){File=f;}}
class AddProfileAudio{public InputAudio Audio;public AddProfileAudio(InputAudio a){Audio=a;}}
class SetProfileAudioPosition{public int Id,After;public SetProfileAudioPosition(int id,int after){Id=id;After=after;}}
class RemoveProfileAudio{public int Id;public RemoveProfileAudio(int id){Id=id;}}
class Ok{}
class Audio{public File AudioValue;public string Title,FileName="track.mp3",Performer;public int Duration;}class File{public int Id;}
class Message{public long Id,ChatId;public object Content;}class MessageAudio{public MessageAudio(Audio a,FormattedText f){}}class FormattedText{public FormattedText(string t,TextEntity[] e){}}class TextEntity{}
class GetUserProfileAudios{public long UserId;public int Offset,Limit;public GetUserProfileAudios(long u,int o,int l){UserId=u;Offset=o;Limit=l;}}
class Audios{public List<Audio> AudiosValue;public int TotalCount;}
namespace Amugram.Services{interface IProtoService{int SessionId{get;}Options Options{get;}}interface IPlaybackService{void Enqueue(Message m);void Enqueue(IList<Message> q,Message selected);Guid EnqueueProfileAudio(IList<Message> q,Message selected);bool TryAppendProfileAudioPage(Guid token,IList<Message> q);}}
class Service:Amugram.Services.IProtoService{public int SessionId=>1;public Options Options{get;}=new Options();public List<object> Operations=new List<object>();public Func<GetUserProfileAudios,Task<object>> Reply;}
class Player:Amugram.Services.IPlaybackService{public Message Last;public IList<Message> Queue;private Guid _token;public void Enqueue(Message m){Last=m;_token=Guid.Empty;}public void Enqueue(IList<Message> q,Message selected){Queue=q.ToList();Last=selected;_token=Guid.Empty;}public Guid EnqueueProfileAudio(IList<Message> q,Message selected){Queue=q.ToList();Last=selected;return _token=Guid.NewGuid();}public bool TryAppendProfileAudioPage(Guid token,IList<Message> q){if(token==Guid.Empty||token!=_token)return false;foreach(var m in q)if(!Queue.Any(x=>x.ChatId==m.ChatId&&x.Id==m.Id))Queue.Add(m);return true;}}
class TLContainer{public static TLContainer Current=new TLContainer();public Player Player=new Player();public T Resolve<T>(int id)=>(T)(object)Player;}
static class Strings{public static class Resources{public static string Delete=>"Delete";public static string Cancel=>"Cancel";public static string OK=>"OK";public static string SharedMusicTab=>"Music";public static string Loading=>"Loading";public static string Retry=>"Retry";}public static class Additional{public static Loader Resource=new Loader();}public class Loader{public string GetString(string key)=>key;}}
class ModernFeaturePopup{
 public string Title;protected Amugram.Services.IProtoService Service;public Panel Panel=new Panel();public Label Status=new Label();protected bool IsClosed;public event EventHandler Opened;
 public ModernFeaturePopup(Amugram.Services.IProtoService s,string title){Service=s;Title=title;}
 protected Button Action(Symbol symbol,string label,Func<Task> click){var b=new Button{Content=label,Click=click};Panel.Children.Add(b);return b;}
 protected Task<object> Request(object r){if(r is GetUserProfileAudios query)return ((Service)Service).Reply(query);((Service)Service).Operations.Add(r);return Task.FromResult<object>(new object());}
 public void Close(){IsClosed=true;}public void Open(){Opened?.Invoke(this,EventArgs.Empty);}
}
'@
$checks=@'
public class ProfileAudioProbe{
 static Task Load(ProfileAudioList p)=>(Task)typeof(ProfileAudioList).GetMethod("LoadAsync",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,Type.EmptyTypes,null).Invoke(p,null);
 static Audio A(int id)=>new Audio{AudioValue=new File{Id=id},Title="Track "+id,Performer="Artist",Duration=125};
 public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){
  var service=new Service();int calls=0;service.Reply=r=>{calls++;if(r.UserId!=42||r.Offset!=0||r.Limit!=20)throw new Exception("Wrong profile request");return Task.FromResult<object>(new Audios{TotalCount=3,AudiosValue=new List<Audio>{A(1),A(2)}});};
  var p=new ProfileAudioList(service,42,A(1));await Load(p);
  if(p.Panel.Children.Count!=3)throw new Exception("First track duplicated or more button missing");
  await ((Button)p.Panel.Children[1]).Click();if(TLContainer.Current.Player.Last.Id!=-2||TLContainer.Current.Player.Last.ChatId!=0)throw new Exception("Profile track routed to a chat");
  if(TLContainer.Current.Player.Queue.Count!=2)throw new Exception("Profile queue lost tracks");
  var menu=(MenuFlyout)((Button)p.Panel.Children[1]).ContextFlyout;
  menu.Items[0].Invoke();if(!(service.Operations.Last() is AddProfileAudio save)||save.Audio.File.Id!=2)throw new Exception("Save profile audio uses wrong file");
  MessagePopup.Answer=ContentDialogResult.None;var count=service.Operations.Count;menu.Items[4].Invoke();if(service.Operations.Count!=count)throw new Exception("Cancelled removal sent request");
  MessagePopup.Answer=ContentDialogResult.Primary;
  service.Reply=r=>{if(r.Offset!=2)throw new Exception("Pagination counted fallback track twice");return Task.FromResult<object>(new Audios{TotalCount=3,AudiosValue=new List<Audio>{A(3)}});};
  await Load(p);if(p.Panel.Children.Count!=4||((Button)p.Panel.Children.Last()).Visibility!=Visibility.Collapsed)throw new Exception("Pagination failed");
  if(TLContainer.Current.Player.Queue.Count!=3||TLContainer.Current.Player.Queue.Last().Id!=-3)throw new Exception("The next profile page was not appended to the active playback queue");
  var pending=new TaskCompletionSource<object>();service.Reply=r=>pending.Task;var q=new ProfileAudioList(service,42,A(1));var request=Load(q);q.Close();pending.SetResult(new Audios{TotalCount=1,AudiosValue=new List<Audio>{A(9)}});await request;
  if(q.Panel.Children.Count!=2)throw new Exception("Closed profile populated by a stale response");
 }
}
'@
Add-Type -TypeDefinition ($stub+$type+$checks)
[ProfileAudioProbe]::Run()
'PASS: actual profile audio list requests the correct user, paginates, deduplicates the initial track, plays the selected file and ignores late results after closing.'
