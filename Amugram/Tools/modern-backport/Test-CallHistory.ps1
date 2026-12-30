$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/CallsViewModel.cs'))
$start=$source.IndexOf('public override async Task<IList<TLCallGroup>> LoadDataAsync()');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$fetchStart=$source.IndexOf('private async Task<IList<TLCallGroup>> FetchPageAsync()');$fetchOpen=$source.IndexOf('{',$fetchStart);$fetchEnd=$fetchOpen+1;$fetchDepth=1
while($fetchDepth -gt 0){if($source[$fetchEnd] -eq '{'){$fetchDepth++};if($source[$fetchEnd] -eq '}'){$fetchDepth--};$fetchEnd++}
$fetch=$source.Substring($fetchStart,$fetchEnd-$fetchStart)
$deleteStart=$source.IndexOf('private async void CallDeleteExecute(TLCallGroup group)');$deleteOpen=$source.IndexOf('{',$deleteStart);$deleteEnd=$deleteOpen+1;$deleteDepth=1
while($deleteDepth -gt 0){if($source[$deleteEnd] -eq '{'){$deleteDepth++};if($source[$deleteEnd] -eq '}'){$deleteDepth--};$deleteEnd++}
$delete=$source.Substring($deleteStart,$deleteEnd-$deleteStart)
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
public class Message {public long Id,ChatId;public int Date;public bool IsOutgoing;public object Content;}
public class MessageCall {public object DiscardReason;}
public class CallDiscardReasonMissed{}public class CallDiscardReasonDeclined{}
public class ChatTypePrivate {public long UserId;}
public class Chat {public long Id;public object Type;}
public class User {public long Id;}
public class FoundMessages {public IList<Message> Messages;public string NextOffset;}
public static class Logs {public enum Target{API} public static Logger Logger=new Logger();}public class Logger {public void Warning(Logs.Target target,string message){}}
public class SearchCallMessages {public string Offset;public SearchCallMessages(string o,int n,bool missed){Offset=o;}}
public class GetChat {public long Id;public GetChat(long id){Id=id;}}
public class GetUser {public long Id;public GetUser(long id){Id=id;}}
public class DeleteMessages {public long ChatId;public long[] Ids;public DeleteMessages(long chatId,long[] ids,bool revoke){ChatId=chatId;Ids=ids;}}
public class Ok{} public class Error {public string Message;public Error(string m){Message=m;}}
public enum ContentDialogResult {None,Primary,Secondary}
public static class Strings {public static Resources Resources=new Resources();} public class Resources {public string ConfirmDeleteCallLog="confirm";public string AppName="app";public string OK="ok";public string Cancel="cancel";}
public static class MessagePopup {
 public static int ConfirmCount,ErrorCount;public static TaskCompletionSource<ContentDialogResult> PendingConfirm;public static ContentDialogResult NextConfirm=ContentDialogResult.Primary;
 public static Task<ContentDialogResult> ShowAsync(string m,string t,string p,string s){ConfirmCount++;return PendingConfirm!=null?PendingConfirm.Task:Task.FromResult(NextConfirm);}
 public static Task<ContentDialogResult> ShowAsync(string m,string t,string p){ErrorCount++;return Task.FromResult(ContentDialogResult.Primary);}
}
public class ItemsCollection:List<TLCallGroup>{public ItemsCollection(Proto p,bool missed){}public void RemoveGroup(TLCallGroup g){Remove(g);}}
public class Proto {
 public Queue<FoundMessages> Pages=new Queue<FoundMessages>();public List<string> Offsets=new List<string>();public int Hydrated,DeleteCount;public long LastDeleteChatId;public long[] LastDeleteIds;public object DeleteResult=new Ok();
 public Chat GetChat(long id){return null;}public User GetUser(Chat c){return null;}
 public Task<object> SendAsync(object f){
  if(f is SearchCallMessages s){Offsets.Add(s.Offset);return Task.FromResult<object>(Pages.Dequeue());}
  if(f is DeleteMessages d){DeleteCount++;LastDeleteChatId=d.ChatId;LastDeleteIds=d.Ids;return Task.FromResult<object>(DeleteResult);}
  Hydrated++;if(f is GetChat c)return Task.FromResult<object>(new Chat{Id=c.Id,Type=new ChatTypePrivate{UserId=77}});
  return Task.FromResult<object>(new User{Id=77});
 }
}
public class BindConvert {public static BindConvert Current=new BindConvert();public DateTime DateTime(int v){return DateTimeOffset.FromUnixTimeSeconds(v).DateTime;}}
public class TLCallGroup {public List<Message> Items;public long ChatId;public TLCallGroup(IEnumerable<Message> m,long c,User u,bool failed){Items=m.ToList();ChatId=c;}}
public abstract class Base {public bool IsLoading;public bool IsInitialLoading;public bool LoadFailed;public bool IsEmpty;public void RaisePropertyChanged(string name){} public abstract Task<IList<TLCallGroup>> LoadDataAsync();}
public class Probe:Base {public Proto _protoService=new Proto();public Proto ProtoService{get{return _protoService;}}public ItemsCollection _allCalls=new ItemsCollection(null,false),_missedCalls;public bool _showMissed;public HashSet<TLCallGroup> _deletingCallGroups=new HashSet<TLCallGroup>();private bool _missedOnly=false;private string _nextOffset=string.Empty;public bool _hasMoreItems=true;public bool _loadFailed;public bool _loaded;
 public void SetMissedOnly(bool missed){_showMissed=missed;}
'@
$checks=@'
 public static void Run(){
  var p=new Probe();p._protoService.Pages.Enqueue(new FoundMessages{NextOffset="opaque-next",Messages=new[]{
   new Message{Id=40,ChatId=1,Date=1000,Content=new MessageCall()},new Message{Id=30,ChatId=2,Date=950,Content=new MessageCall()},
   new Message{Id=25,ChatId=2,Date=900,Content=new MessageCall()},new Message{Id=20,ChatId=1,Date=850,Content=new MessageCall()}}});
  p._protoService.Pages.Enqueue(new FoundMessages{NextOffset="",Messages=new[]{new Message{Id=10,ChatId=2,Date=800,Content=new MessageCall()}}});
  var first=p.LoadDataAsync().GetAwaiter().GetResult();var second=p.LoadDataAsync().GetAwaiter().GetResult();
  if(first.Count!=3 || first[0].Items.Count!=1 || first[1].Items.Count!=2 || first[2].Items.Count!=1 || second.Count!=1)throw new Exception("FoundMessages calls omitted/grouped incorrectly");
  if(first[0].ChatId!=1 || first[1].ChatId!=2 || first[2].ChatId!=1)throw new Exception("Call rows from distinct chats were merged; a grouped delete could target the wrong chat");
  if(p._protoService.Offsets[0]!="" || p._protoService.Offsets[1]!="opaque-next" || p._hasMoreItems)throw new Exception("Opaque pagination ignored");
  if(p._protoService.Hydrated!=10)throw new Exception("Uncached chats/users omitted");
  VerifyDeleteLifecycle().GetAwaiter().GetResult();
 }
 public static async Task VerifyDeleteLifecycle(){
  var p=new Probe();var group=new TLCallGroup(new[]{new Message{Id=7,ChatId=4}},4,new User{Id=77},false);p._allCalls.Add(group);
  MessagePopup.ConfirmCount=0;MessagePopup.ErrorCount=0;MessagePopup.NextConfirm=ContentDialogResult.Primary;MessagePopup.PendingConfirm=new TaskCompletionSource<ContentDialogResult>();
  p.CallDeleteExecute(group);p.CallDeleteExecute(group);
  if(MessagePopup.ConfirmCount!=1)throw new Exception("Duplicate delete action opened multiple confirmations");
  MessagePopup.PendingConfirm.SetResult(ContentDialogResult.Primary);MessagePopup.PendingConfirm=null;
  for(int i=0;i<20 && p._protoService.DeleteCount==0;i++)await Task.Delay(5);
  if(p._protoService.DeleteCount!=1 || p._protoService.LastDeleteChatId!=4 || p._protoService.LastDeleteIds.Length!=1 || p._protoService.LastDeleteIds[0]!=7 || p._allCalls.Contains(group))throw new Exception("Confirmed current call group did not delete exactly once in its chat");

  var canceled=new TLCallGroup(new[]{new Message{Id=6,ChatId=4}},4,new User{Id=77},false);p._allCalls.Add(canceled);MessagePopup.NextConfirm=ContentDialogResult.Secondary;p.CallDeleteExecute(canceled);await Task.Delay(20);
  if(p._protoService.DeleteCount!=1 || !p._allCalls.Contains(canceled))throw new Exception("Cancel confirmation sent a request or removed the call group");

  var stale=new TLCallGroup(new[]{new Message{Id=8,ChatId=4}},4,new User{Id=77},false);p._allCalls.Add(stale);MessagePopup.PendingConfirm=new TaskCompletionSource<ContentDialogResult>();p.CallDeleteExecute(stale);p._allCalls.Remove(stale);MessagePopup.PendingConfirm.SetResult(ContentDialogResult.Primary);MessagePopup.PendingConfirm=null;
  await Task.Delay(20);if(p._protoService.DeleteCount!=1)throw new Exception("A stale call group sent a delete request after confirmation");

  var failed=new TLCallGroup(new[]{new Message{Id=9,ChatId=4}},4,new User{Id=77},false);p._allCalls.Add(failed);p._protoService.DeleteResult=new Error("delete failed");MessagePopup.NextConfirm=ContentDialogResult.Primary;p.CallDeleteExecute(failed);await Task.Delay(20);
  if(!p._allCalls.Contains(failed) || MessagePopup.ErrorCount!=1)throw new Exception("Delete error was hidden or removed the call group");
  p._protoService.DeleteResult=new Ok();p.CallDeleteExecute(failed);await Task.Delay(20);
  if(p._allCalls.Contains(failed) || p._protoService.DeleteCount!=3)throw new Exception("A failed delete could not be retried after error");
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$fetch+$delete+$checks)
[Probe]::Run()
'PASS: call history groups safely and delete confirmation handles duplicate, canceled, stale, failed, and successful actions.'
