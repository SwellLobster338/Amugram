$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$start=$source.IndexOf('        [Flags]'+"`n"+'        private enum ChatRowUpdate')
if($start -lt 0){$start=$source.IndexOf('        [Flags]'+"`r`n"+'        private enum ChatRowUpdate')}
$end=$source.IndexOf('        public void Handle(UpdateChatActiveStories',$start)
$batch=$source.Substring($start,$end-$start)
function Extract([string]$signature){
 $start=$source.IndexOf($signature);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$files=Extract 'public void Handle(UpdateFile update)'
$prefix=@'
using System;using System.Collections.Generic;using System.Linq;using System.Threading.Tasks;
public class File {public int Id;public LocalFile Local=new LocalFile();}public class LocalFile {public bool IsDownloadingCompleted;}
public class UpdateFile {public File File;}
public class ChatTypePrivate {public long UserId;}
public class Photo {public File Small;}
public class Chat {public long Id;public object Type;public Photo Photo;public bool UpdateFile(File file){return true;}}
public class User {public object Status;public bool UpdateFile(File file){return true;}}
public class ListViewItem {public object Content;public object ContentTemplateRoot;}
public class Grid {public List<object> Children=new List<object>();}
public class ProfilePicture {public object Source;}
public static class PlaceholderHelper {public static object GetUser(object ignored,User user,int size){return user;}}
public class ChatCell {
 public Dictionary<string,int> Calls=new Dictionary<string,int>();public Action DuringTitle;
 public void Add(string name){Calls[name]=Calls.TryGetValue(name,out var count)?count+1:1;}
 public void UpdateChatReadInbox(Chat c){Add("inbox");} public void UpdateChatReadOutbox(Chat c){Add("outbox");}
 public void UpdateChatUnreadMentionCount(Chat c){Add("mention");} public void UpdateChatTitle(Chat c){Add("title");DuringTitle?.Invoke();}
 public void UpdateChatPhoto(Chat c){Add("photo");} public void UpdateChatActions(Chat c,object actions){Add("actions");}
 public object Status;public void UpdateUserStatus(Chat c,object status){Add("status");Status=status;}
 public void UpdateChatLastMessage(Chat c){Add("message");} public void UpdateNotificationSettings(Chat c){Add("notify");}
 public void UpdateFile(Chat c,File f){Add("file");}
}
public class ListView {public Dictionary<object,ListViewItem> Items=new Dictionary<object,ListViewItem>();public object ContainerFromItem(object c){return Items.TryGetValue(c,out var item)?item:null;}}
public class ProtoService {
 public Chat Owner;public User UserOwner;public object GetChatActions(long id){return null;}
 public bool TryGetChatForFileId(int id,out Chat c){c=Owner;return c!=null;}public bool TryGetUserForFileId(int id,out User u){u=UserOwner;return u!=null;}
}
public class VM {public ProtoService ProtoService=new ProtoService();public object Chats;}
public class Cache {
 public Dictionary<long,Chat> Chats=new Dictionary<long,Chat>();public User User=new User();
 public Chat GetChat(long id){return Chats.TryGetValue(id,out var c)?c:null;}public User GetUser(long id){return User;}
}
public class Archive {public int Calls;public void UpdateChatList(object a,object b,object c){Calls++;}}
public class Settings {public int Calls;public void UpdateFile(File f){Calls++;}}
public class ChatListArchive {}
public class Probe {
 private Cache _cacheService=new Cache();private VM _viewModel=new VM();private bool _nativeThread;
 private bool _folderListLoaded;
 public VM ViewModel {get{if(_nativeThread)throw new Exception("XAML DataContext accessed from TDLib thread");return _viewModel;}}
 public Archive ArchivedChats=new Archive();
 public ListView ChatsList=new ListView(),FolderList=new ListView(),UsersListView=new ListView();public Settings SettingsView=new Settings();
 public bool UseFolder;
 private readonly ProtoService _fileProtoService;
 public Probe(){_fileProtoService=ViewModel.ProtoService;}
 private static void RefreshVisibleAvatarRows(ListView list,File file){foreach(var pair in list.Items){var chat=pair.Key as Chat;if(chat?.Photo?.Small?.Id==file.Id){chat.UpdateFile(file);(pair.Value.ContentTemplateRoot as ChatCell)?.UpdateFile(chat,file);}}}
 public List<Action> Queue=new List<Action>();public void BeginOnUIThread(Action action){lock(Queue)Queue.Add(action);}
 private ListView GetChatListForChat(Chat c){if(_nativeThread)throw new Exception("XAML list accessed from TDLib thread");return UseFolder?FolderList:ChatsList;}
 public void Pump(){Action[] jobs;lock(Queue){jobs=Queue.ToArray();Queue.Clear();}var previous=_nativeThread;_nativeThread=false;try{foreach(var job in jobs)job();}finally{_nativeThread=previous;}}
'@
$suffix=@'
 public static void Run(){
  var p=new Probe();var chat=new Chat{Id=42,Type=new ChatTypePrivate{UserId=7},Photo=new Photo{Small=new File{Id=5}}};var cell=new ChatCell();
  p._cacheService.Chats[42]=chat;p.ChatsList.Items[chat]=new ListViewItem{Content=chat,ContentTemplateRoot=cell};
  Parallel.For(0,10000,i=>{p.Handle(42,ChatRowUpdate.ReadInbox|ChatRowUpdate.Title);p.Handle(long.MinValue,ChatRowUpdate.Archive);});
  p.Handle(42,ChatRowUpdate.LastMessage|ChatRowUpdate.UserStatus);p.Handle(404,ChatRowUpdate.Photo);
  p._cacheService.User.Status="new";
  if(p.Queue.Count!=1)throw new Exception("Native update burst flooded UI queue");p.Pump();
  if(cell.Calls["inbox"]!=1||cell.Calls["title"]!=1||cell.Calls["message"]!=1||cell.Status.ToString()!="new"||p.ArchivedChats.Calls!=1)throw new Exception("Batch lost flags or latest cache state");
  cell.DuringTitle=()=>p.Handle(42,ChatRowUpdate.Photo);p.Handle(42,ChatRowUpdate.Title);p.Pump();
  if(p.Queue.Count!=1)throw new Exception("Update during draining was lost");p.Pump();if(cell.Calls["photo"]!=1)throw new Exception("Reentrant batch not applied");
  var proto=(ProtoService)p.ViewModel.ProtoService;proto.Owner=chat;p._nativeThread=true;
  p.Handle(new UpdateFile{File=new File{Id=5}});if(p.Queue.Count!=0)throw new Exception("Avatar progress queued UI work");
  p.Handle(new UpdateFile{File=new File{Id=5,Local=new LocalFile{IsDownloadingCompleted=true}}});
  proto.Owner=null;p.Pump();if(cell.Calls["file"]!=1)throw new Exception("Owner lost after mapping cleanup");
  proto.UserOwner=new User();var picture=new ProfilePicture();p.UsersListView.Items[proto.UserOwner]=new ListViewItem{ContentTemplateRoot=new Grid{Children={picture}}};
  p.Handle(new UpdateFile{File=new File{Local=new LocalFile{IsDownloadingCompleted=true}}});p.Pump();
  if(picture.Source!=proto.UserOwner)throw new Exception("Contact photo was not updated");
  p.UseFolder=true;p._folderListLoaded=true;var folderCell=new ChatCell();p.FolderList.Items[chat]=new ListViewItem{Content=chat,ContentTemplateRoot=folderCell};proto.Owner=chat;
  p.Handle(new UpdateFile{File=new File{Id=5,Local=new LocalFile{IsDownloadingCompleted=true}}});p.Pump();
  if(folderCell.Calls["file"]!=1||cell.Calls["file"]!=2)throw new Exception("Avatar update did not follow the active folder");
 }
}
'@
Add-Type -TypeDefinition ($prefix+$batch+$files+$suffix)
[Probe]::Run()
'PASS: 10000 parallel row/archive updates make one UI job; all flags preserved; latest status read; invisible rows skipped; updates during draining retained; avatar progress skipped; owner survives cleanup; no background DataContext access; folder avatar updated.'

$chatListItem = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatListViewItem.cs'))
function ExtractItemMethod([string]$text, [string]$signature) {
 $start=$text.IndexOf($signature);if($start -lt 0){throw "Missing ChatListViewItem method: $signature"}
 $open=$text.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($text[$end] -eq '{'){$depth++};if($text[$end] -eq '}'){$depth--};$end++}
 $text.Substring($start,$end-$start)
}
$loadedRow=ExtractItemMethod $chatListItem 'private void OnLoaded('
$pointerRow=ExtractItemMethod $chatListItem 'private void OnPointerPressed(object sender'
$ensureTracker=ExtractItemMethod $chatListItem 'private void EnsureInteractionTracker('
function Require([bool]$condition,[string]$message){if(-not $condition){throw $message}}
Require (-not $loadedRow.Contains('ConfigureInteractionTracker(')) 'Loading a realized message row must not allocate an unused interaction tracker.'
Require ($pointerRow.Contains('EnsureInteractionTracker();')) 'Touch/pen swipe entry must initialize the interaction tracker on demand.'
$trackerFixture=@'
using System;
public class ChatListItemTrackerFixture {
 private object _tracker;public int ConfigureCalls;
 private void ConfigureInteractionTracker(){ConfigureCalls++;_tracker=new object();}
'@+$ensureTracker+@'
 public static void Verify(){
  var row=new ChatListItemTrackerFixture();
  if(row._tracker!=null||row.ConfigureCalls!=0)throw new Exception("A fresh row eagerly allocated its tracker");
  row.EnsureInteractionTracker();row.EnsureInteractionTracker();
  if(row._tracker==null||row.ConfigureCalls!=1)throw new Exception("Tracker was not initialized exactly once on demand");
 }
}
'@
Add-Type -TypeDefinition $trackerFixture -Language CSharp
[ChatListItemTrackerFixture]::Verify()
Write-Output 'PASS: realized message rows defer InteractionTracker allocation until touch/pen input, then reuse one tracker.'
