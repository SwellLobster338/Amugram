$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.ChatList.cs'))
$stubs = @'
namespace Telegram.Td.Api {
 public class BaseObject {} public class Ok:BaseObject {}
 public class Error:BaseObject { public int Code; public string Message; public Error(int c,string m){Code=c;Message=m;} }
 public class ChatList {public int Id;public ChatList(int id){Id=id;}}
 public class ChatListMain:ChatList {public ChatListMain():base(0){}}
 public class LoadChats:BaseObject {public ChatList List;public int Limit;public LoadChats(ChatList l,int count){List=l;Limit=count;}}
 public class Chats {public int TotalCount;public long[] ChatIds;public Chats(int count,long[] ids){TotalCount=count;ChatIds=ids;}}
 public class ChatPosition {public ChatList List;public long Order;}
 public class Chat {public long Id;public IList<ChatPosition> Positions=new List<ChatPosition>();}
}
namespace Amugram.Common {public static class StartupDiagnostics {public static void Stage(string s){}}public static class Ext {public static int ToId(this Telegram.Td.Api.ChatList list){return list.Id;}}}
namespace Amugram.Services {
 public class FakeClient {
  public int Calls,LastThreadId,LastLimit;public System.Threading.ManualResetEventSlim Started=new System.Threading.ManualResetEventSlim(false);public Dictionary<int,TaskCompletionSource<Telegram.Td.Api.BaseObject>> Requests=new Dictionary<int,TaskCompletionSource<Telegram.Td.Api.BaseObject>>();
  public Task<Telegram.Td.Api.BaseObject> SendAsync(Telegram.Td.Api.LoadChats request){Calls++;LastLimit=request.Limit;LastThreadId=Environment.CurrentManagedThreadId;var t=new TaskCompletionSource<Telegram.Td.Api.BaseObject>();Requests.Add(request.List.Id,t);Started.Set();return t.Task;}
  public void Finish(int id,Telegram.Td.Api.BaseObject result){var t=Requests[id];Requests.Remove(id);t.SetResult(result);}
 }
 public partial class ProtoService {
  internal readonly FakeClient _client=new FakeClient();private string _diagLoadChats,_diagLastError;
  private int GetIdFromChatList(Telegram.Td.Api.ChatList list){return list.Id;}
  private void Seed(Telegram.Td.Api.ChatList list,long id){SetChatPositions(new Telegram.Td.Api.Chat{Id=id},new[]{new Telegram.Td.Api.ChatPosition{List=list,Order=id}});}
  public static async Task Run(){
   var warm=new ProtoService();var warming=warm.WarmMainChatListAsync();
   if(warm._client.Calls!=1||warm._client.LastLimit!=1||warming.IsCompleted)throw new Exception("Warmup did not start with one chat");
   var joined=warm.GetChatListAsync(new Telegram.Td.Api.ChatListMain(),0,20);
   warm.Seed(new Telegram.Td.Api.ChatListMain(),50);warm._client.Started.Reset();
   warm._client.Finish(0,new Telegram.Td.Api.Ok());
   if(!warm._client.Started.Wait(2000)||warm._client.Calls!=2||warm._client.LastLimit!=19)throw new Exception("Warmup did not fill remaining page");
   warm._client.Finish(0,new Telegram.Td.Api.Ok());await Task.WhenAll(warming,joined);
   var failedWarm=new ProtoService();var failedTask=failedWarm.WarmMainChatListAsync();
   failedWarm._client.Finish(0,new Telegram.Td.Api.Error(500,"Offline"));await failedTask;
   if(failedWarm._client.Calls!=1)throw new Exception("Warmup retried a failed load");
   var p=new ProtoService();var main=new Telegram.Td.Api.ChatList(0);var archive=new Telegram.Td.Api.ChatList(1);
   var peek=p.PeekChatList(main,6);if(p._client.Calls!=0||peek.ChatIds.Length!=0)throw new Exception("Archive preview initiated network load");
   var independent=new ProtoService();
   var changing=new Telegram.Td.Api.ChatPosition{List=main,Order=100};
   independent.SetChatPositions(new Telegram.Td.Api.Chat{Id=99},new[]{changing});
   changing.Order=5;
   independent.SetChatPositions(new Telegram.Td.Api.Chat{Id=99},new[]{new Telegram.Td.Api.ChatPosition{List=main,Order=80}});
   independent.Seed(main,90);
   var independentSlice=independent.PeekChatList(main,20);
   if(independentSlice.ChatIds.Length!=2||independentSlice.ChatIds[0]!=90||independentSlice.ChatIds[1]!=99)throw new Exception("Mutable/rehydrated position stranded duplicate or corrupted sort index");
   independent.SetChatPositions(new Telegram.Td.Api.Chat{Id=99},new[]{new Telegram.Td.Api.ChatPosition{List=archive,Order=80}});
   if(independent.PeekChatList(main,20).ChatIds.Contains(99)||independent.PeekChatList(archive,20).ChatIds.Length!=1)throw new Exception("Rehydrated move retained old list entry");
   var first=p.GetChatListAsync(main,0,20);var second=p.GetChatListAsync(main,0,20);
   if(p._client.Calls!=1||first.IsCompleted||second.IsCompleted)throw new Exception("Empty list requests were not shared");
   var other=p.GetChatListAsync(archive,0,20);if(p._client.Calls!=2)throw new Exception("Archive blocked behind main list");
   p.Seed(main,42);var cached=p.GetChatListAsync(main,0,20);
   if(!cached.IsCompleted||cached.Result.ChatIds.Length!=1||p._client.Calls!=2)throw new Exception("Cached rows waited for network or duplicated bootstrap");
   for(long id=1;id<20;id++)p.Seed(main,id);
   p._client.Finish(0,new Telegram.Td.Api.Ok());await Task.WhenAll(first,second,cached);
   var stable=p.GetChatListAsync(main,0,20);if(!stable.IsCompleted||stable.Result.ChatIds.Length!=20||p._client.Calls!=2)throw new Exception("Initialized cache blocked or duplicated load");
   if(first.Result.ChatIds[0]!=42||second.Result.ChatIds[0]!=42)throw new Exception("Waiters missed canonical updates");
   p._client.Finish(1,new Telegram.Td.Api.Error(404,"End"));await other;
   var exhausted=await p.GetChatListAsync(archive,0,20);if(exhausted.TotalCount!=-1||p._client.Calls!=2)throw new Exception("Exhausted list loaded again");
   var failure=p.GetChatListAsync(main,20,20);p._client.Requests[0].SetException(new Exception("Offline"));p._client.Requests.Remove(0);await failure;
   var retry=p.GetChatListAsync(main,20,20);if(p._client.Calls!=4)throw new Exception("Failed load prevented retry");
   p._client.Finish(0,new Telegram.Td.Api.Error(404,"End"));await retry;
   var partial=new ProtoService();var small=partial.GetChatListAsync(main,0,20);partial.Seed(main,99);partial._client.Finish(0,new Telegram.Td.Api.Ok());await small;
   var next=partial.GetChatListAsync(main,1,20);if(partial._client.Calls!=2||next.IsCompleted)throw new Exception("Partial native page treated requested count as loaded count");
   partial.Seed(main,98);partial._client.Finish(0,new Telegram.Td.Api.Ok());await next;if(next.Result.ChatIds.Length!=1)throw new Exception("Partial page lost actual update");

   var tailing=new ProtoService();var cachedPrefix=tailing.GetChatListAsync(main,0,20);tailing.Seed(main,7);tailing.Seed(main,6);tailing._client.Finish(0,new Telegram.Td.Api.Ok());await cachedPrefix;
   var repeatedPrefix=tailing.GetChatListAsync(main,0,20);
   if(!repeatedPrefix.IsCompleted||tailing._client.Calls!=1)throw new Exception("A successful LoadChats prefix was requested again before its chat-position updates arrived");
   tailing._client.Started.Reset();var callerThread=Environment.CurrentManagedThreadId;var cachedTail=tailing.GetChatListAsync(main,0,22);
   if(!cachedTail.IsCompleted)throw new Exception("Cached prefix waited for its tail page");
   await cachedTail;
   if(cachedTail.Result.ChatIds.Length!=2)throw new Exception("Cached prefix returned the wrong rows");
   if(!tailing._client.Started.Wait(1000)||tailing._client.Calls!=2||tailing._client.LastThreadId==callerThread)throw new Exception("Cached tail LoadChats was started on the caller/UI thread or never started");
   tailing._client.Finish(0,new Telegram.Td.Api.Error(404,"End"));

  }
 }
}
'@
Add-Type -TypeDefinition ($source + $stubs)
[Amugram.Services.ProtoService]::Run().GetAwaiter().GetResult()
Write-Output 'PASS: shared empty-list request, independent archive, authoritative first prefix and immediate initialized cache, canonical updates, exhaustion, retry after failure and partial native pages.'
