$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Handle.cs'))
function Extract([string]$signature){$start=$source.IndexOf($signature);if($start -lt 0){throw $signature};$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++};$source.Substring($start,$end-$start)}
$methods=(Extract 'public void Handle(UpdateMessageSendSucceeded update)')+(Extract 'private MessageViewModel FindConfirmedSentMessage(')+(Extract 'private MessageViewModel PrepareSentMessage(')
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Collections.ObjectModel;using System.Threading.Tasks;
public class Message {public long Id,ChatId=1,MediaAlbumId;public object Content=new object();}
public class UpdateMessageSendSucceeded {public Message Message;public long OldMessageId;}
public class MessageAlbum {public List<MessageViewModel> Messages=new List<MessageViewModel>();public void Invalidate(){}}
public class MessageViewModel {private Message value;public MessageViewModel(object p,object play,object d,Message m){value=m;ProtoService=p;PlaybackService=play;Delegate=d;}public long Id=>value.Id;public object Content=>value.Content;public object ProtoService,PlaybackService,Delegate,ReplyToMessage;public bool GeneratedContentUnread,IsInitial;public void UpdateWith(MessageViewModel first){var album=value.Content;value=new Message{Id=first.Id,Content=album};}}
public class Rows:Collection<MessageViewModel> {public HashSet<long> Keys=new HashSet<long>();protected override void InsertItem(int i,MessageViewModel m){Keys.Add(m.Id);base.InsertItem(i,m);}protected override void RemoveItem(int i){Keys.Remove(this[i].Id);base.RemoveItem(i);}}
public class Chat {public long Id=1;}
public class Scope:IDisposable {public void Dispose(){}}
public class Gate {public Task<IDisposable> WaitAsync(){return Task.FromResult<IDisposable>(new Scope());}}
public class Notify {public bool InAppSounds;}
public class Config {public Notify Notifications=new Notify();}
public class Push {public void PlaySound(){}}
public class Ui {public void ViewVisibleMessages(bool b){}}
public class GetMessage {public GetMessage(long c,long id){}}
public class Proto {public Message Confirmed;public Task<object> SendAsync(object f){return Task.FromResult<object>(Confirmed);}}
public class Factory {public MessageViewModel Create(object owner,Message m){return new MessageViewModel(null,null,null,m);}}
public static class StartupDiagnostics {public static int Failures;public static void Failure(Exception e,string s){Failures++;}}
public class Probe {public Chat _chat=new Chat();public Rows Items=new Rows();private Gate _loadMoreLock=new Gate();public Config Settings=new Config();private Push _pushService=new Push();public Ui Delegate=new Ui();public Proto ProtoService=new Proto();private Factory _messageFactory=new Factory();public bool? IsFirstSliceLoaded=true;public bool FailFiles,ProcessedWhileVisible;public Func<Task> PendingUi;
 private bool CheckSchedulingState(Message m){return true;}private void BeginOnUIThread(Func<Task> a){PendingUi=a;}
 private void ProcessFiles(Chat c,IList<MessageViewModel> rows,MessageViewModel parent=null){ProcessedWhileVisible=Items.Count>0;if(FailFiles)throw new Exception("Decoder failure");}
 private static void InsertMessageInOrder(IList<MessageViewModel> rows,MessageViewModel m){rows.Add(m);}
 private static MessageViewModel Row(long id,object content=null){return new MessageViewModel(null,null,null,new Message{Id=id,Content=content??new object()});}
 private void Complete(Message m,long old){Handle(new UpdateMessageSendSucceeded{Message=m,OldMessageId=old});PendingUi().GetAwaiter().GetResult();}
'@
$checks=@'
 public static void Run(){
  var sent=new Message{Id=100};
  var p=new Probe();p.Items.Add(Row(-10));p.Complete(sent,-10);if(p.Items.Count!=1||p.Items[0].Id!=100||!p.ProcessedWhileVisible||p.Items.Keys.Contains(-10))throw new Exception("Pending row removed before processing or old key retained");
  p=new Probe{FailFiles=true};p.Items.Add(Row(-10));p.Complete(sent,-10);if(p.Items.Count!=1||p.Items[0].Id!=100||StartupDiagnostics.Failures!=1)throw new Exception("File-processing failure lost photo");
  p=new Probe();p.Items.Add(Row(-10));var already=Row(100);p.Items.Add(already);p.Complete(sent,-10);if(p.Items.Count!=1||p.Items[0]!=already)throw new Exception("Final update before confirmation duplicated/replaced row");
  p=new Probe();var album=new MessageAlbum();album.Messages.Add(Row(-10));album.Messages.Add(Row(15));p.Items.Add(Row(-10,album));p.Complete(new Message{Id=100,MediaAlbumId=1},-10);if(p.Items.Count!=1||album.Messages.Count!=2||!album.Messages.Any(x=>x.Id==100)||p.Items.Keys.Contains(-10))throw new Exception("Album child/header disappeared");
  p=new Probe();p.Items.Add(Row(-10));p.Handle(new UpdateMessageSendSucceeded{Message=sent,OldMessageId=-10});p._chat=new Chat{Id=2};p.PendingUi().GetAwaiter().GetResult();if(p.Items.Count!=1||p.Items[0].Id!=-10)throw new Exception("Queued confirmation modified another chat");
  p=new Probe();p.ProtoService.Confirmed=sent;p.Complete(sent,-10);if(p.Items.Count!=1||p.Items[0].Id!=100)throw new Exception("Evicted temporary row not restored from confirmed message");
  p=new Probe();p.Complete(sent,-10);if(p.Items.Count!=0)throw new Exception("Deleted/unavailable message resurrected");
 }
}
'@
Add-Type -TypeDefinition ($stub+$methods+$checks)
[Probe]::Run()
'PASS: actual confirmation preserves photo on processing failure, handles duplicate/racing updates and albums, ignores another chat, restores confirmed evicted rows and never restores deleted messages.'
