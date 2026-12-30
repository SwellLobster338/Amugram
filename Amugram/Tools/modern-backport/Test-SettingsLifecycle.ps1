$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/SettingsViewModel.cs'))
function Method([string]$marker){
 $start=$source.IndexOf($marker);if($start-lt 0){throw $marker};$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$refresh=Method 'public Task RefreshAccountAsync()'
$load=Method 'private async Task LoadAccountAsync()'
$stub=@'
using System;using System.Threading.Tasks;
class GetMe{}class CreatePrivateChat{public long Id;public bool Force;public CreatePrivateChat(long id,bool force){Id=id;Force=force;}}class GetUserFullInfo{public GetUserFullInfo(long id){}}
class User{public long Id=42;public bool IsPremium=true;}class UserFullInfo{}class Chat{public long Id=100;}class ProfileAccentColor{}
class AggregatorStub{public void Subscribe(object o){}}
class Service{public TaskCompletionSource<object> Pending;public int MeCalls;public User CurrentUser=new User();public Task<object> SendAsync(object r){if(r is GetMe){MeCalls++;return Pending!=null?Pending.Task:Task.FromResult<object>(CurrentUser);}if(r is CreatePrivateChat c){if(c.Id!=42||!c.Force)throw new Exception("Wrong self chat");return Task.FromResult<object>(new Chat());}return Task.FromResult<object>(new UserFullInfo());}public UserFullInfo GetUserFull(long id)=>null;public System.Collections.Generic.List<ProfileAccentColor> GetAvailableProfileAccentColors()=>new System.Collections.Generic.List<ProfileAccentColor>{new ProfileAccentColor()};}
class View{public int Chats,Users,Full;public void UpdateChat(Chat c){Chats++;}public void UpdateUser(Chat c,User u,bool s){Users++;}public void UpdateUserFullInfo(Chat c,User u,UserFullInfo f,bool a,bool b){Full++;}}
class Harness{public Service ProtoService=new Service();public View Delegate;public Chat Chat;public AggregatorStub Aggregator=new AggregatorStub();private Task _accountRefresh;private long _selfUserId;private User _selfUser;private bool _isPremium,_hasProfileAccentColors;public long SelfUserId{get{return _selfUserId;}}public User SelfUser{get{return _selfUser;}}public bool IsPremium{get{return _isPremium;}}public bool HasProfileAccentColors{get{return _hasProfileAccentColors;}}public int ProfileAccentColorButtonVisibility{get{return 0;}}public void RaisePropertyChanged(string name){ }
'@
$checks=@'
}
public static class SettingsTests{public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){
  var h=new Harness();await h.RefreshAccountAsync();if(h.Chat==null)throw new Exception("Account not loaded before view");if(h.SelfUserId!=42||!object.ReferenceEquals(h.SelfUser,h.ProtoService.CurrentUser)||!h.IsPremium||!h.HasProfileAccentColors)throw new Exception("Self identity or profile accent state was not preserved.");
  h.Delegate=new View();await h.RefreshAccountAsync();if(h.Delegate.Chats!=1||h.Delegate.Users!=1||h.Delegate.Full!=1)throw new Exception("Late attached settings remained blank");
  var pending=new TaskCompletionSource<object>();h.ProtoService.Pending=pending;var first=h.RefreshAccountAsync();var second=h.RefreshAccountAsync();if(!ReferenceEquals(first,second))throw new Exception("Concurrent settings duplicated account requests");
  pending.SetResult(new User());await first;if(h.Delegate.Users!=2)throw new Exception("Pending account not delivered to attached view");
 }
}
'@
Add-Type -TypeDefinition ($stub+$refresh+$load+$checks)
[SettingsTests]::Run()
'PASS: actual account loader hydrates a late-attached settings page and shares concurrent refreshes; self identity/chat/full info preserved.'
