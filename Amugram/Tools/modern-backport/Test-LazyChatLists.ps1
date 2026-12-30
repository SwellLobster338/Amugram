$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/ChatsViewModel.cs'))
function Extract([string]$signature){$start=$source.IndexOf($signature);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++};$source.Substring($start,$end-$start)}
$methods=(Extract 'public ItemsCollection(IProtoService')+(Extract 'public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync(uint count)')+(Extract 'public void Handle(UpdateAuthorizationState update)')+(Extract 'public void Handle(UpdateConnectionState update)')
$prefix=@'
using System;using System.Threading;using System.Threading.Tasks;
public class ChatList{}public class ChatListMain:ChatList{}public class ChatListArchive:ChatList{}public class ChatListFolder:ChatList{}
public class AuthorizationStateReady{}public class ConnectionStateReady{}
public class UpdateAuthorizationState{public object AuthorizationState=new AuthorizationStateReady();}public class UpdateConnectionState{public object State=new ConnectionStateReady();}
public interface IProtoService{Chat GetChat(long id);object GetAuthorizationState();object GetConnectionState();}
public class Proto:IProtoService{public Chat GetChat(long id){return new Chat();}public bool Ready=true;public object GetAuthorizationState(){return Ready?new AuthorizationStateReady():null;}public object GetConnectionState(){return Ready?new ConnectionStateReady():null;}}
public interface IEventAggregator{void Subscribe(object o);}public class Events:IEventAggregator{public int Subscriptions;public void Subscribe(object o){Subscriptions++;}}
public class Chat {public long GetOrder(ChatList l){return 1;}}
public class Chats {public long[] ChatIds=new long[0];}
public class ProtoService:Proto {public Chats PeekChatList(ChatList l,int n){return new Chats {ChatIds=new long[]{1}};}}
public class ChatsViewModel{}public struct LoadMoreItemsResult{}public interface IAsyncOperation<T>{}public class AsyncResult<T>:IAsyncOperation<T>{}
public static class AsyncInfo{public static IAsyncOperation<T> Run<T>(Func<CancellationToken,Task<T>> run){run(CancellationToken.None).GetAwaiter().GetResult();return new AsyncResult<T>();}}
public class ItemsCollection{
 private System.Collections.Generic.List<Chat> Items=new System.Collections.Generic.List<Chat>();
 private IProtoService _protoService;private IEventAggregator _aggregator;private ChatsViewModel _viewModel;private ChatList _chatList;private bool _hasMoreItems=true,_loadRequested,_didInitialSnapshot=false;public int Calls;
 private Task<LoadMoreItemsResult> LoadMoreItemsCoreAsync(CancellationToken token=default(CancellationToken)){Calls++;return Task.FromResult(new LoadMoreItemsResult());}
'@
$suffix=@'
 public static void Run(){
  var proto=new Proto();var events=new Events();var vm=new ChatsViewModel();
  var warm=new ItemsCollection(new ProtoService(),events,vm,new ChatListFolder(),true);if(warm.Items.Count!=1 || warm.Calls!=0)throw new Exception("Cached folder did not populate before binding, or made a network request");
  var main=new ItemsCollection(proto,events,vm,new ChatListMain());var archive=new ItemsCollection(proto,events,vm,new ChatListArchive());var folder=new ItemsCollection(proto,events,vm,new ChatListFolder());
  if(main.Calls!=1||archive.Calls!=0||folder.Calls!=0||events.Subscriptions!=4)throw new Exception("Hidden lists loaded or lost subscriptions");
  archive.Handle(new UpdateAuthorizationState());archive.Handle(new UpdateConnectionState());if(archive.Calls!=0)throw new Exception("Ready loaded hidden archive");
  archive.LoadMoreItemsAsync(20);if(archive.Calls!=1)throw new Exception("Opening archive failed to request load");
  archive.Handle(new UpdateConnectionState());if(archive.Calls!=2)throw new Exception("Requested archive cannot retry");
  proto.Ready=false;var pending=new ItemsCollection(proto,events,vm,new ChatListMain());if(pending.Calls!=0)throw new Exception("Main requested before authorization");pending.Handle(new UpdateAuthorizationState());if(pending.Calls!=1)throw new Exception("Main missed authorization");
 }
}
'@
Add-Type -TypeDefinition ('#pragma warning disable 0414'+[Environment]::NewLine+$prefix+$methods+$suffix)
[ItemsCollection]::Run()
Write-Output 'PASS: main loads on authorization; hidden archive/folder only subscribe; explicit opening loads and enables reconnect retry.'

$chatListView = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatListView.cs'))
if (-not $chatListView.Contains('SetItemsStack(ItemsPanelRoot as ItemsStackPanel);')) {
    throw 'Loaded chat lists must route panel assignment through the idempotent subscription helper.'
}
if (-not $chatListView.Contains('SetScrollingHost(GetTemplateChild("ScrollViewer") as ScrollViewer);')) {
    throw 'Template application must route scroll-host assignment through the idempotent subscription helper.'
}
function ExtractListViewMethod([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature)
    if ($start -lt 0) { throw "Missing ChatListView method: $signature" }
    $open = $text.IndexOf('{', $start)
    $end = $open + 1
    $depth = 1
    while ($depth -gt 0) {
        if ($text[$end] -eq '{') { $depth++ }
        if ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    $text.Substring($start, $end - $start)
}

$subscriptions = (ExtractListViewMethod $chatListView 'private void SetItemsStack(') +
    (ExtractListViewMethod $chatListView 'private void SetScrollingHost(')
$subscriptionFixture = @'
using System;
public class SizeChangedEventArgs : EventArgs { }
public class ScrollViewerViewChangedEventArgs : EventArgs { }
public class ItemsStackPanel {
 public event EventHandler<SizeChangedEventArgs> SizeChanged;
 public void Raise(){SizeChanged?.Invoke(this,new SizeChangedEventArgs());}
}
public class ScrollViewer {
 public event EventHandler<ScrollViewerViewChangedEventArgs> ViewChanged;
 public void Raise(){ViewChanged?.Invoke(this,new ScrollViewerViewChangedEventArgs());}
}
public class ChatListViewSubscriptionFixture {
 public ItemsStackPanel ItemsStack {get;private set;}
 public ScrollViewer ScrollingHost {get;private set;}
 public int PanelCallbacks, ScrollCallbacks;
 private void Panel_SizeChanged(object sender,SizeChangedEventArgs e){PanelCallbacks++;}
 private void ScrollingHost_ViewChanged(object sender,ScrollViewerViewChangedEventArgs e){ScrollCallbacks++;}
'@ + $subscriptions + @'
 public static void Verify(){
  var owner=new ChatListViewSubscriptionFixture();
  var panel1=new ItemsStackPanel();var panel2=new ItemsStackPanel();
  owner.SetItemsStack(panel1);owner.SetItemsStack(panel1);panel1.Raise();
  if(owner.PanelCallbacks!=1)throw new Exception("Repeated load duplicated panel subscription");
  owner.SetItemsStack(panel2);panel1.Raise();panel2.Raise();
  if(owner.PanelCallbacks!=2)throw new Exception("Replaced panel retained callback or new panel missed callback");
  owner.SetItemsStack(null);panel2.Raise();
  if(owner.PanelCallbacks!=2)throw new Exception("Detached panel still called the list");
  var scroll1=new ScrollViewer();var scroll2=new ScrollViewer();
  owner.SetScrollingHost(scroll1);owner.SetScrollingHost(scroll1);scroll1.Raise();
  if(owner.ScrollCallbacks!=1)throw new Exception("Repeated template application duplicated scroll subscription");
  owner.SetScrollingHost(scroll2);scroll1.Raise();scroll2.Raise();
  if(owner.ScrollCallbacks!=2)throw new Exception("Replaced scroll host retained callback or new host missed callback");
  owner.SetScrollingHost(null);scroll2.Raise();
  if(owner.ScrollCallbacks!=2)throw new Exception("Detached scroll host still called the list");
 }
}
'@
Add-Type -TypeDefinition ($subscriptionFixture) -Language CSharp
[ChatListViewSubscriptionFixture]::Verify()
Write-Output 'PASS: chat list re-loads/template replacement keep one current panel and scroll-host subscription, detaching replaced surfaces.'
