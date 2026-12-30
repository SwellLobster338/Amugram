$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/ChatsViewModel.cs'))
function Extract([string]$signature){
 $start=$source.IndexOf($signature);if($start -lt 0){throw "Missing $signature"};$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$methods=(Extract 'private void AddMembershipChat(Chat chat)')+(Extract 'private void Handle(Chat chat, long order, bool lastMessage)')+(Extract 'private void UpdateChatOrder(Chat chat, long order, bool lastMessage)')+(Extract 'private int NextIndexOf(Chat chat, long order)')
$prefix=@'
using System;using System.Linq;using System.Threading.Tasks;using System.Collections.Generic;using System.Collections.ObjectModel;
public class Chat {public long Id,Order;public long GetOrder(object list){return Order;}}
public class Gate {private class Token:IDisposable {public void Dispose(){}}public Task<IDisposable> WaitAsync(){return Task.FromResult<IDisposable>(new Token());}}
public class Delegate {public void SetSelectedItem(Chat c){}public void SetSelectedItems(object items){}public void UpdateChatLastMessage(Chat c){}}
public class VM {public Dictionary<long,bool> _deletedChats=new Dictionary<long,bool>();public long _selectedItem;public List<Chat> SelectedItems=new List<Chat>();public object _selectedItems;public Delegate Delegate=new Delegate();public void BeginOnUIThread(Action action){action();}}
public class Probe:ObservableCollection<Chat>{
 private VM _viewModel=new VM();private HashSet<long> _pendingAddedToList=new HashSet<long>();private bool _didInitialSnapshot;private bool _hasMoreItems=true;
 private long _lastOrder=90,_lastChatId=2;private Gate _loadMoreLock=new Gate();private object _chatList=new object();
 private Task LoadMoreItemsCoreAsync(){return Task.CompletedTask;}
'@
$suffix=@'
 public static void Run(){
  var p=new Probe();p.Handle(new Chat{Id=8,Order=200},200,false);if(p.Count!=1||p[0].Id!=8)throw new Exception("Incoming bootstrap row waited for network");
  for(long id=9;id<40;id++)p.Handle(new Chat{Id=id,Order=id},id,false);if(p.Count!=20||p[0].Id!=8||p[1].Id!=39)throw new Exception("Bootstrap page not sorted or bounded");p.Clear();
  p.Add(new Chat{Id=1,Order=100});p.Add(new Chat{Id=2,Order=90});p._didInitialSnapshot=true;p._hasMoreItems=false;
  p.AddMembershipChat(new Chat{Id=3,Order=0});if(p.Count!=2)throw new Exception("Zero-position membership appended unsorted row");
  p.AddMembershipChat(new Chat{Id=4,Order=50});if(p.Count!=2)throw new Exception("Membership exceeded loaded window");
  var newest=new Chat{Id=5,Order=110};p.AddMembershipChat(newest);if(p[0].Id!=5||p.Count!=3)throw new Exception("Membership not sorted");
  p.AddMembershipChat(new Chat{Id=6,Order=95});if(p[2].Id!=6||p.Count!=4)throw new Exception("Middle membership not sorted");
  p.AddMembershipChat(newest);if(p.Count!=4)throw new Exception("Duplicate membership row");
  newest.Order=0;p.Handle(newest,0,false);if(p.Any(x=>x.Id==5))throw new Exception("Removed position retained row");
 }
}
'@
Add-Type -TypeDefinition ($prefix+$methods+$suffix) -WarningAction SilentlyContinue
[Probe]::Run()
Write-Output 'PASS: bootstrap shows sorted incoming rows without waiting and bounds first page; zero-order and out-of-window membership stay hidden; loaded-window membership is sorted/deduplicated; zero position removes row.'
