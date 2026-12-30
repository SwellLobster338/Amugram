$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = [IO.File]::ReadAllText((Join-Path $root 'ViewModels/ChatsViewModel.cs'))
function Method([string]$text, [string]$signature) {
 $start=$text.IndexOf($signature); if($start -lt 0){throw "Missing $signature"}
 $open=$text.IndexOf('{',$start); $depth=1; $end=$open+1
 while($depth -gt 0){if($text[$end] -eq '{'){$depth++};if($text[$end] -eq '}'){$depth--};$end++}
 $text.Substring($start,$end-$start)
}
$core=Method $source 'private async Task<LoadMoreItemsResult> LoadMoreItemsCoreAsync(CancellationToken cancellationToken = default(CancellationToken))'
$ui=Method $source 'private async Task<LoadMoreItemsResult> LoadMoreItemsOnUIThreadAsync(CancellationToken cancellationToken = default(CancellationToken))'
$loadMore=Method $source 'public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)'
$mutex=[IO.File]::ReadAllText((Join-Path $root 'Common/DisposableMutex.cs'))
$stubs=@'
#pragma warning disable 0414
using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Common;
namespace Amugram.Common {
 public static class StartupDiagnostics { public static int Failures; public static void Failure(Exception ex,string boundary){Interlocked.Increment(ref Failures);} }
}
namespace Amugram.Navigation {
 public class WindowContext { public Dispatcher Dispatcher; public static WindowContext Default(){return null;} }
}
namespace Telegram.Td.Api { public class Chats {public List<long> ChatIds=new List<long>{1,2};public int TotalCount=-1;} }
public struct LoadMoreItemsResult {public uint Count;}
public interface IAsyncOperation<T> {}
public class AsyncOperation<T> : IAsyncOperation<T> {
 public readonly CancellationTokenSource Cancellation;public readonly Task<T> Task;
 public AsyncOperation(Func<CancellationToken,Task<T>> start){Cancellation=new CancellationTokenSource();Task=start(Cancellation.Token);}
 public void Cancel(){Cancellation.Cancel();}
}
public static class AsyncInfo {public static IAsyncOperation<T> Run<T>(Func<CancellationToken,Task<T>> start){return new AsyncOperation<T>(start);}}
public class Chat {public long Id;public long GetOrder(object list){return 100-Id;}}
public class Pump : SynchronizationContext {
 public readonly BlockingCollection<Action> Queue=new BlockingCollection<Action>();
 public override void Post(SendOrPostCallback callback,object state){Queue.Add(()=>callback(state));}
}
public class Dispatcher : IDisposable {
 private readonly Pump pump=new Pump(); private readonly Thread thread; public int ThreadId;
 public Dispatcher(){var ready=new ManualResetEventSlim();thread=new Thread(()=>{ThreadId=Thread.CurrentThread.ManagedThreadId;SynchronizationContext.SetSynchronizationContext(pump);ready.Set();foreach(var action in pump.Queue.GetConsumingEnumerable())action();});thread.IsBackground=true;thread.Start();ready.Wait();}
 public Task DispatchAsync(Func<Task> func){var tcs=new TaskCompletionSource<bool>();pump.Post(async _=>{try{await func();tcs.SetResult(true);}catch(Exception ex){tcs.SetException(ex);}},null);return tcs.Task;}
 public void Check(){if(Thread.CurrentThread.ManagedThreadId!=ThreadId)throw new Exception("Wrong UI thread");}
 public void Dispose(){pump.Queue.CompleteAdding();thread.Join();}
}
public class Proto {
 public readonly Dispatcher Dispatcher;public bool FailNext;public volatile int Calls;public int Active;public int MaxActive;public TaskCompletionSource<Telegram.Td.Api.Chats> Pending;
 public Proto(Dispatcher dispatcher){Dispatcher=dispatcher;}
 public async Task<Telegram.Td.Api.Chats> GetChatListAsync(object list,int offset,int limit){Dispatcher.Check();Calls++;Active++;MaxActive=Math.Max(MaxActive,Active);try{if(Pending!=null)return await Pending.Task;await Task.Run(()=>Thread.Sleep(5));Dispatcher.Check();if(FailNext){FailNext=false;throw new Exception("Offline");}return new Telegram.Td.Api.Chats();}finally{Dispatcher.Check();Active--;}}
 public Chat GetChat(long id){Dispatcher.Check();return new Chat{Id=id};}
}
public class Delegate {
 public Dispatcher Dispatcher;public int Calls;public bool FailNext;
 public void SetSelectedItems(IList<Chat> chats){Dispatcher.Check();Calls++;if(FailNext){FailNext=false;throw new Exception("Selection failure");}}
}
public class ViewModel {public Dispatcher Dispatcher;public Delegate Delegate;public IList<Chat> SelectedItems=new List<Chat>();}
public class Collection : ObservableCollection<Chat> {
 private readonly ViewModel _viewModel;private readonly Proto _protoService;private readonly DisposableMutex _loadMoreLock=new DisposableMutex();
 private object _chatList=new object();private bool _didInitialSnapshot;private bool _hasMoreItems=true,_loadRequested;private long _internalChatId,_internalOrder,_lastChatId,_lastOrder;
 public Collection(ViewModel vm,Proto proto){_viewModel=vm;_protoService=proto;}
 public bool Snapshot{get{return _didInitialSnapshot;}}public bool HasMore{get{return _hasMoreItems;}}
 public Task<LoadMoreItemsResult> Load(CancellationToken token=default(CancellationToken)){return LoadMoreItemsCoreAsync(token);}
$loadMore
 private int NextIndexOf(Chat chat,long order){_protoService.Dispatcher.Check();return Count;}
 protected override void OnCollectionChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs e){_protoService.Dispatcher.Check();base.OnCollectionChanged(e);}
'@
$tests=@'
}
public static class Regression {
 private static void Check(bool condition,string reason){if(!condition)throw new Exception(reason);}
 public static void Run(){
  using(var dispatcher=new Dispatcher()){
   var selection=new Delegate{Dispatcher=dispatcher};var vm=new ViewModel{Dispatcher=dispatcher,Delegate=selection};var proto=new Proto(dispatcher);var collection=new Collection(vm,proto);
   var requests=Enumerable.Range(0,20).Select(_=>Task.Run(async ()=>await collection.Load())).ToArray();
   Check(Task.WaitAll(requests,15000),"Concurrent loads timed out");
   Check(collection.Count==2,"Duplicate/lost chats");Check(collection.Snapshot && !collection.HasMore,"Paging state");
   Check(selection.Calls==20 && proto.MaxActive==1,"Selection/serialization");
   var retryProto=new Proto(dispatcher){FailNext=true};var retry=new Collection(vm,retryProto);
   var first=Task.Run(async ()=>await retry.Load()).GetAwaiter().GetResult();Check(first.Count==0 && !retry.Snapshot,"Failure must leave snapshot pending");
   var second=Task.Run(async ()=>await retry.Load()).GetAwaiter().GetResult();Check(second.Count==2 && retry.Snapshot,"Retry failed");
   selection.FailNext=true;var failed=Task.Run(async ()=>await collection.Load()).GetAwaiter().GetResult();Check(failed.Count==0 && StartupDiagnostics.Failures==1,"Detached load failure not observed");
   var background=new Collection(new ViewModel(),proto);var calls=proto.Calls;
   Check(background.Load().GetAwaiter().GetResult().Count==0 && !background.Snapshot && proto.Calls==calls,"Background load without UI");
   var pending=new Proto(dispatcher);pending.Pending=new TaskCompletionSource<Telegram.Td.Api.Chats>();var cancelledDelegate=new Delegate{Dispatcher=dispatcher};var cancelledVm=new ViewModel{Dispatcher=dispatcher,Delegate=cancelledDelegate};var cancelledCollection=new Collection(cancelledVm,pending);
   var operation=(AsyncOperation<LoadMoreItemsResult>)cancelledCollection.LoadMoreItemsAsync(20);
   Check(SpinWait.SpinUntil(()=>pending.Calls==1,15000),"Incremental request did not start");
   operation.Cancel();pending.Pending.SetResult(new Telegram.Td.Api.Chats());
   try{operation.Task.GetAwaiter().GetResult();throw new Exception("Cancelled incremental load completed successfully");}catch(OperationCanceledException){}
   Check(cancelledCollection.Count==0 && !cancelledCollection.Snapshot && cancelledDelegate.Calls==0,"Cancelled response mutated the collection or notified selection");
   var resumed=cancelledCollection.Load().GetAwaiter().GetResult();Check(resumed.Count==2 && cancelledCollection.Count==2 && cancelledCollection.Snapshot,"Cancellation poisoned the load lock or retry state");
  }
 }
}
'@
Add-Type -TypeDefinition ($stubs.Replace('$loadMore', $loadMore) + $core + $ui + $tests + $mutex.Substring($mutex.IndexOf("namespace Amugram.Common"))) -Language CSharp
[Regression]::Run()
Write-Output 'PASS: actual chat-load methods stay on UI across worker completion, serialize 20 concurrent loads, preserve retries, observe failures, and honor incremental-load cancellation without applying a stale response.'

