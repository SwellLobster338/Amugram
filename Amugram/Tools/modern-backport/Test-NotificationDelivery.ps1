$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs'))
function Member([string]$signature){
 $start=$source.IndexOf($signature);if($start -lt 0){throw "Missing $signature"};$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$methods=(Member 'private async void ObserveNotificationWork(')+(Member 'public async Task<bool> DrainNotificationWorkAsync(')+
 (Member 'public async Task SynchronizeNotificationsAsync(')+(Member 'private async Task ProcessNotificationGroupAsync(')+
 (Member 'private async Task ProcessNotificationAsync(')+(Member 'private void MarkNotificationDelivered(')
$methods+=[regex]::Match($source,'private string DeliveryKey\(int group\) =>[^;]+;').Value
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
namespace Windows.Storage {
 public class Values:Dictionary<string,object>{public new object this[string key]{get=>TryGetValue(key,out var x)?x:null;set=>base[key]=value;}}
 public class Settings{public Values Values=new Values();}public class ApplicationData{public static ApplicationData Current=new ApplicationData();public Settings LocalSettings=new Settings();}
}
namespace Telegram.Td.Api {
 public class Notification {public int Id;public object Type=new NotificationTypeNewMessage();}
 public class NotificationTypeNewCall{}public class NotificationTypeNewSecretChat{}
 public class NotificationTypeNewMessage{public Message Message=new Message();}public class NotificationTypeNewPushMessage{}
 public class Message{}public class BaseObject{}public class Chat:BaseObject{}public class GetChat{public GetChat(long id){}}
 public class Group{public int Id=4;public long ChatId=9;public Notification[] Notifications;}
 public class UpdateActiveNotifications{public Group[] Groups;}
 public class UpdateNotificationGroup{public int[] RemovedNotificationIds=new int[0];public Notification[] AddedNotifications;public int NotificationGroupId=4;public long ChatId=9;}
}
public class Session{public int Id;public long UserId=7;public bool IsActive=true;}
public class SettingsService{public static SettingsService Current=new SettingsService();public bool IsAllAccountsNotifications;}
public class Proto{public Telegram.Td.Api.Chat GetChat(long id)=>new Telegram.Td.Api.Chat();public Task<Telegram.Td.Api.BaseObject> SendAsync(object f)=>Task.FromResult<Telegram.Td.Api.BaseObject>(new Telegram.Td.Api.Chat());}
public class Record{public string Tag,Group;}
public class History{public List<Record> Items=new List<Record>();public IEnumerable<Record> GetHistory()=>Items;public void Remove(string tag,string group){Items.RemoveAll(x=>x.Tag==tag&&x.Group==group);}}
public static class StartupDiagnostics{public static int Failures;public static void Failure(Exception e,string s){Failures++;}}
public static class App{internal static Task<T> AwaitBackgroundAsync<T>(Task<T> task,System.Threading.CancellationToken token)=>task;}
'@
$wrapper=@'
public class NotificationProbe {
 private readonly HashSet<Task> _notificationWork=new HashSet<Task>();
 private readonly System.Threading.SemaphoreSlim _snapshotGate=new System.Threading.SemaphoreSlim(1),_deliveryGate=new System.Threading.SemaphoreSlim(1);
 private Session _sessionService=new Session();private Proto _protoService=new Proto();private bool _suppress=false;
 private History _history=new History();private List<int> Shown=new List<int>();private TaskCompletionSource<bool> Block;private bool Fail;
 private Task<History> GetCollectionHistoryAsync()=>Task.FromResult(_history);
 private async Task ProcessNewMessage(int group,int id,Telegram.Td.Api.Message message,int date,bool silent){if(Block!=null)await Block.Task;if(Fail)throw new Exception("simulated notification failure");Shown.Add(id);}
 private Task ProcessNewPushMessage(int group,int id,long chat,Telegram.Td.Api.NotificationTypeNewPushMessage message,int date,bool silent)=>ProcessNewMessage(group,id,null,date,silent);
'@
# Add members required by the actual ProcessNotificationAsync method.
$stub=$stub.Replace('public int Id;public object Type','public int Date;public bool IsSilent;public int Id;public object Type')
$tests=@'
 static Telegram.Td.Api.UpdateActiveNotifications Snapshot(params int[] ids)=>new Telegram.Td.Api.UpdateActiveNotifications{Groups=new[]{new Telegram.Td.Api.Group{Notifications=ids.Select(x=>new Telegram.Td.Api.Notification{Id=x}).ToArray()}}};
 static Telegram.Td.Api.UpdateNotificationGroup Live(int id)=>new Telegram.Td.Api.UpdateNotificationGroup{AddedNotifications=new[]{new Telegram.Td.Api.Notification{Id=id}}};
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 public static async Task Run(){
  Windows.Storage.ApplicationData.Current=new Windows.Storage.ApplicationData();var p=new NotificationProbe();
  await p.SynchronizeNotificationsAsync(Snapshot(2,1));Check(p.Shown.SequenceEqual(new[]{1,2}),"Cold snapshot discarded or notification order wrong");
  await p.SynchronizeNotificationsAsync(Snapshot(1,2));Check(p.Shown.Count==2,"Snapshot redelivered notifications");
  p._history.Items.Add(new Record{Tag="3",Group="4"});await p.SynchronizeNotificationsAsync(Snapshot(3));p._history.Items.Clear();await p.SynchronizeNotificationsAsync(Snapshot(3));Check(p.Shown.Count==2,"Dismissed history notification reappeared");
  p.Block=new TaskCompletionSource<bool>();var snapshot=p.SynchronizeNotificationsAsync(Snapshot(4));var live=p.ProcessNotificationGroupAsync(Live(4));p.Block.SetResult(true);await Task.WhenAll(snapshot,live);p.Block=null;Check(p.Shown.Count(x=>x==4)==1,"Push and timer duplicated delivery");
  p.Fail=true;try{await p.SynchronizeNotificationsAsync(Snapshot(5));throw new Exception("Failure swallowed");}catch(Exception e){if(e.Message!="simulated notification failure")throw;}
  p.Fail=false;await p.SynchronizeNotificationsAsync(Snapshot(5));Check(p.Shown.Count(x=>x==5)==1,"Failed delivery was marked delivered");
  var other=new NotificationProbe();other._sessionService.UserId=8;await other.SynchronizeNotificationsAsync(Snapshot(1));Check(other.Shown.Count==1,"Account watermark leaked across users");
  other._sessionService.IsActive=false;await other.SynchronizeNotificationsAsync(Snapshot(2));Check(other.Shown.Count==1,"Inactive account setting ignored");
  p.Block=new TaskCompletionSource<bool>();p.ObserveNotificationWork(p.ProcessNotificationGroupAsync(Live(6)));var drain=p.DrainNotificationWorkAsync();Check(!drain.IsCompleted,"Background deferral would finish before toast");p.Block.SetResult(true);await drain;Check(p.Shown.Contains(6),"Drain lost notification");
 }
}
'@
Add-Type -TypeDefinition ('using Telegram.Td.Api;'+$stub+$wrapper+$methods+$tests)
[NotificationProbe]::Run().GetAwaiter().GetResult() | Out-Null
'PASS: actual snapshot/delivery methods retain cold-start notifications, sort and deduplicate push/timer overlap, preserve dismissals, retry failures, separate accounts and wait for toast work.'
