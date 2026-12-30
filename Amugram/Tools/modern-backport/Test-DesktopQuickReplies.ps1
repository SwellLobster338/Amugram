$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../../Amugram'
$store = [IO.File]::ReadAllText((Join-Path $project 'Services/ModernFeaturesStore.cs'))
$store = $store.Substring($store.IndexOf('namespace Amugram.Services'))
$view = [IO.File]::ReadAllText((Join-Path $project 'Views/Desktop/DesktopBusinessRepliesView.xaml.cs'))
function Read-Method($signature) {
    $start = $view.IndexOf($signature); if ($start -lt 0) { throw "Missing $signature" }
    $open = $view.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($view[$end] -eq '{') { $depth++ }; if ($view[$end] -eq '}') { $depth-- }; $end++ }
    $view.Substring($start, $end - $start)
}
$order = Read-Method 'internal static QuickReplyShortcut[] OrderShortcuts('
$reconcile = Read-Method 'private void Reconcile()'
$probe = @'
using System; using System.Linq; using System.Threading; using System.Collections.Generic;
using System.Collections.Concurrent; using System.Collections.ObjectModel; using System.Collections.Specialized;
using Telegram.Td.Api;
namespace Telegram.Td.Api {
 public class BaseObject {} public class ChatActiveStories {public long ChatId;}
 public class DirectMessagesChatTopic {public long ChatId,Id;}
 public class QuickReplyShortcut {public int Id;public string Name;}
 public class QuickReplyMessage {}
 public class UpdateChatActiveStories:BaseObject {public ChatActiveStories ActiveStories;}
 public class UpdateDirectMessagesChatTopic:BaseObject {public DirectMessagesChatTopic Topic;}
 public class UpdateQuickReplyShortcut:BaseObject {public QuickReplyShortcut Shortcut;}
 public class UpdateQuickReplyShortcuts:BaseObject {public IList<int> ShortcutIds;}
 public class UpdateQuickReplyShortcutDeleted:BaseObject {public int ShortcutId;}
 public class UpdateQuickReplyShortcutMessages:BaseObject {public int ShortcutId;public IList<QuickReplyMessage> Messages;}
 public class UpdateAuthorizationState:BaseObject {public object AuthorizationState;}
 public class AuthorizationStateClosed {} public class AuthorizationStateLoggingOut {}
}
STORE
public class QuickRepliesProbe {
 class Service {public readonly Amugram.Services.ModernFeaturesStore ModernFeatures=new Amugram.Services.ModernFeaturesStore();}
 readonly Service _service=new Service(); readonly ObservableCollection<QuickReplyShortcut> _items=new ObservableCollection<QuickReplyShortcut>();
METHODS
 static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 public static void Run(){
  var probe=new QuickRepliesProbe();var store=probe._service.ModernFeatures;int resets=0;
  probe._items.CollectionChanged+=(s,e)=>{if(e.Action==NotifyCollectionChangedAction.Reset)resets++;};
  var one=new QuickReplyShortcut{Id=1,Name="one"};var two=new QuickReplyShortcut{Id=2,Name="two"};
  store.Update(new UpdateQuickReplyShortcut{Shortcut=one});store.Update(new UpdateQuickReplyShortcut{Shortcut=two});
  var nativeIds=new List<int>{2,1};store.Update(new UpdateQuickReplyShortcuts{ShortcutIds=nativeIds});nativeIds[0]=77;
  Check(store.IsQuickReplyOrderLoaded&&store.QuickReplyOrder[0]==2,"Mutable native order leaked into cache");
  var callerIds=store.QuickReplyOrder;callerIds[0]=88;Check(store.QuickReplyOrder[0]==2,"Caller modified shared cached order");
  probe.Reconcile();Check(probe._items.Select(x=>x.Id).SequenceEqual(new[]{2,1}),"Server order ignored");
  store.Update(new UpdateQuickReplyShortcuts{ShortcutIds=new[]{1,2}});probe.Reconcile();
  Check(ReferenceEquals(probe._items[0],one)&&ReferenceEquals(probe._items[1],two),"Reordering recreated unchanged rows");
  var renamed=new QuickReplyShortcut{Id=2,Name="renamed"};store.Update(new UpdateQuickReplyShortcut{Shortcut=renamed});probe.Reconcile();
  Check(ReferenceEquals(probe._items[0],one)&&ReferenceEquals(probe._items[1],renamed),"Rename replaced unrelated row");
  store.Update(new UpdateQuickReplyShortcuts{ShortcutIds=new[]{2}});probe.Reconcile();
  Check(probe._items.Count==1&&probe._items[0].Id==2,"Authoritative server order retained a stale row");
  store.Update(new UpdateQuickReplyShortcuts{ShortcutIds=new int[0]});probe.Reconcile();Check(probe._items.Count==0,"Authoritative empty list ignored");
  Check(resets==0,"List was cleared instead of updating individual rows");
  store.Update(new UpdateQuickReplyShortcutMessages{ShortcutId=2,Messages=new[]{new QuickReplyMessage()}});
  store.Update(new UpdateQuickReplyShortcutDeleted{ShortcutId=2});
  Check(!store.QuickReplies.ContainsKey(2)&&!store.QuickReplyMessages.ContainsKey(2),"Deleted shortcut retained messages");
  store.Update(new UpdateAuthorizationState{AuthorizationState=new AuthorizationStateLoggingOut()});
  Check(store.QuickReplies.Count==0&&store.QuickReplyOrder.Length==0&&!store.IsQuickReplyOrderLoaded,"Logout retained account data/order");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('STORE', $store).Replace('METHODS', "$order`n$reconcile")
[QuickRepliesProbe]::Run()
'PASS: actual store/diff code honors server order and empty lists, isolates mutable IDs, preserves unchanged rows without Reset, updates rename/delete and clears account state on logout; no network requests.'
