$ErrorActionPreference='Stop'
$app=(Resolve-Path "$PSScriptRoot/../../Amugram").Path
$source=[IO.File]::ReadAllText("$app/Controls/ProfilePicture.cs")
$stub=@'
using System;using System.Collections.Generic;using System.Linq;
namespace Windows.UI.Xaml.Media{public class ImageSource{public string Name;public ImageSource(string n){Name=n;}}}
namespace Windows.UI.Xaml{
 public class RoutedEventArgs:EventArgs{}public delegate void RoutedEventHandler(object s,RoutedEventArgs e);
 public class DependencyProperty{public object Default;public static DependencyProperty Register(string s,Type t,Type o,PropertyMetadata m)=>new DependencyProperty{Default=m.Value};}
 public class PropertyMetadata{public object Value;public PropertyMetadata(object v){Value=v;}}
}
namespace Windows.UI.Xaml.Controls{public class HyperlinkButton{
 public object DefaultStyleKey;private Dictionary<Windows.UI.Xaml.DependencyProperty,object> values=new Dictionary<Windows.UI.Xaml.DependencyProperty,object>();
 public event Windows.UI.Xaml.RoutedEventHandler Loaded,Unloaded;
 public void Load()=>Loaded?.Invoke(this,new Windows.UI.Xaml.RoutedEventArgs());public void Unload()=>Unloaded?.Invoke(this,new Windows.UI.Xaml.RoutedEventArgs());
 public object GetValue(Windows.UI.Xaml.DependencyProperty p)=>values.TryGetValue(p,out var value)?value:p.Default;public void SetValue(Windows.UI.Xaml.DependencyProperty p,object value){values[p]=value;}
}}
namespace Telegram.Td.Api{
 public class File{public int Id;public Local Local=new Local();}public class Local{public bool IsDownloadingCompleted,CanBeDownloaded=true;public string Path;}
 public class Photo{public File Small;}public class Chat{public long Id;public Photo Photo;}public class User{public Photo ProfilePhoto;}
 public class UpdateFile{public File File;public UpdateFile(File file){File=file;}}
}
namespace Amugram.Services{
 public abstract class ProtoService:IProtoService{public abstract int SessionId{get;}public abstract bool IsSavedMessages(Telegram.Td.Api.Chat c);public abstract bool IsRepliesChat(Telegram.Td.Api.Chat c);public abstract bool TryGetUser(Telegram.Td.Api.Chat c,out Telegram.Td.Api.User u);public abstract void DownloadFile(int id,int priority);internal Telegram.Td.Api.File GetAvatarFile(Telegram.Td.Api.File f)=>f;}
 public interface IHandle<T>{void Handle(T update);}public interface IEventAggregator{void Subscribe(object o);void Unsubscribe(object o);}
 public interface IProtoService{int SessionId{get;}bool IsSavedMessages(Telegram.Td.Api.Chat c);bool IsRepliesChat(Telegram.Td.Api.Chat c);bool TryGetUser(Telegram.Td.Api.Chat c,out Telegram.Td.Api.User u);void DownloadFile(int id,int priority);}
 public class Updates:IEventAggregator{public List<object> Subscribers=new List<object>();public void Subscribe(object o){Subscribers.Add(o);}public void Unsubscribe(object o){Subscribers.Remove(o);}public void Emit(Telegram.Td.Api.File f){foreach(var s in Subscribers.ToArray())((IHandle<Telegram.Td.Api.UpdateFile>)s).Handle(new Telegram.Td.Api.UpdateFile(f));}}
 public class Proto:IProtoService{public int SessionId{get;set;}public Updates Events=new Updates();public Telegram.Td.Api.User User;public Telegram.Td.Api.File Reply;public int Requests;public bool IsSavedMessages(Telegram.Td.Api.Chat c)=>c.Id==-1;public bool IsRepliesChat(Telegram.Td.Api.Chat c)=>false;public bool TryGetUser(Telegram.Td.Api.Chat c,out Telegram.Td.Api.User u){u=User;return u!=null;}public void DownloadFile(int id,int priority){Requests++;if(Reply!=null)Events.Emit(Reply);}}
}
namespace Amugram.Views{public class TLContainer{public static TLContainer Current=new TLContainer();public Dictionary<int,Amugram.Services.Updates> Events=new Dictionary<int,Amugram.Services.Updates>();public T Resolve<T>(int session)=>(T)(object)Events[session];}}
namespace Amugram.Common{
 public static class MediaTrace{public static void Write(string s,string d){}}
 public static class StartupDiagnostics{public static void Trace(string s){}public static void Failure(Exception e,string s){throw new Exception(s,e);}}
 public static class Dispatch{public static Queue<Action> Queue=new Queue<Action>();public static void BeginOnUIThread(this object o,Action a){Queue.Enqueue(a);}public static void Flush(){while(Queue.Count>0)Queue.Dequeue()();}}
 public static class PlaceholderHelper{
  public static Windows.UI.Xaml.Media.ImageSource GetChat(Telegram.Td.Api.Chat c,int size)=>new Windows.UI.Xaml.Media.ImageSource("initials:"+c.Id);
  public static Windows.UI.Xaml.Media.ImageSource GetChat(Amugram.Services.IProtoService p,Telegram.Td.Api.Chat c,int size)=>new Windows.UI.Xaml.Media.ImageSource("saved");
  public static Windows.UI.Xaml.Media.ImageSource GetAvatarFile(Telegram.Td.Api.File f,int size)=>new Windows.UI.Xaml.Media.ImageSource("file:"+f.Local.Path);
 }
}
'@
$test=@'
public static class AvatarControlTests{
 static Telegram.Td.Api.File F(int id,string path=null)=>new Telegram.Td.Api.File{Id=id,Local=new Telegram.Td.Api.Local{CanBeDownloaded=true,IsDownloadingCompleted=path!=null,Path=path}};
 static Telegram.Td.Api.Chat C(int id,Telegram.Td.Api.File f)=>new Telegram.Td.Api.Chat{Id=id,Photo=new Telegram.Td.Api.Photo{Small=f}};
 static void Assert(bool b,string message){if(!b)throw new Exception(message);}
 public static void Run(){
  var a=new Amugram.Services.Proto{SessionId=1,Reply=F(7,"ready.jpg")};var b=new Amugram.Services.Proto{SessionId=2,Reply=F(7,"second.jpg")};
  Amugram.Views.TLContainer.Current.Events[1]=a.Events;Amugram.Views.TLContainer.Current.Events[2]=b.Events;
  var view=new Amugram.Controls.ProfilePicture();view.SetChat(a,C(10,F(7)),48);Assert(a.Requests==0,"Hidden row downloads");view.Load();Amugram.Common.Dispatch.Flush();
  Assert(view.Source.Name=="file:ready.jpg"&&a.Requests==1,"Synchronous cached file overwritten by placeholder");
  var stale=(Amugram.Services.IHandle<Telegram.Td.Api.UpdateFile>)a.Events.Subscribers[0];
  view.SetChat(b,C(20,F(7)),48);stale.Handle(new Telegram.Td.Api.UpdateFile(F(7,"wrong-account.jpg")));Amugram.Common.Dispatch.Flush();Assert(view.Source.Name=="file:second.jpg","Old account response painted new row");
  b.Events.Emit(F(7,"queued-old.jpg"));view.SetChat(b,C(21,F(8,"next.jpg")),48);Amugram.Common.Dispatch.Flush();Assert(view.Source.Name=="file:next.jpg","Recycled row got old file");
  view.Unload();Assert(b.Events.Subscribers.Count==0,"Unloaded row retained subscription");view.Load();Assert(b.Events.Subscribers.Count==1,"Reload lost subscription");
  view.Source=new Windows.UI.Xaml.Media.ImageSource("archive");Assert(b.Events.Subscribers.Count==0,"Direct source retained old chat");view.Unload();view.Load();Assert(view.Source.Name=="archive","Archive rebound old avatar");
  a.User=new Telegram.Td.Api.User{ProfilePhoto=new Telegram.Td.Api.Photo{Small=F(9,"user.jpg")}};var privateView=new Amugram.Controls.ProfilePicture();privateView.SetChat(a,C(30,null),48);privateView.Load();Assert(privateView.Source.Name=="file:user.jpg","Private user photo fallback missing");
  var retryProto=new Amugram.Services.Proto{SessionId=3};Amugram.Views.TLContainer.Current.Events[3]=retryProto.Events;
  var retryView=new Amugram.Controls.ProfilePicture();retryView.SetChat(retryProto,C(40,F(11)),48);retryView.Load();Assert(retryProto.Requests==1,"Initial download missing");
  retryProto.Reply=F(11,"retry.jpg");System.Threading.Thread.Sleep(1700);Amugram.Common.Dispatch.Flush();Assert(retryView.Source.Name=="file:retry.jpg"&&retryProto.Requests==2,"Attached unresolved row did not retry");
  var stopped=new Amugram.Controls.ProfilePicture();retryProto.Reply=null;stopped.SetChat(retryProto,C(41,F(12)),48);stopped.Load();int requests=retryProto.Requests;stopped.Unload();System.Threading.Thread.Sleep(1400);Amugram.Common.Dispatch.Flush();Assert(retryProto.Requests==requests,"Detached row continued downloading");
 }
}
'@
$all=$source+$stub+$test
$all=$all.Replace(';using ',";`nusing ")
$imports=[regex]::Matches($all,'(?m)^using [^\r\n]+;') | ForEach-Object Value | Select-Object -Unique
$body=[regex]::Replace($all,'(?m)^using [^\r\n]+;','')
Add-Type -TypeDefinition (($imports -join "`n")+"`n"+$body)
[AvatarControlTests]::Run()
'PASS: actual avatar control handles cached completion, stale/cross-account updates, unload/reload, private-user fallback, bounded retry and cancellation on unload.'
