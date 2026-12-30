$ErrorActionPreference='Stop'
function Extract-Method([string]$source,[string]$marker) {
 $start=$source.IndexOf($marker);if($start-lt 0){throw $marker};$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$main=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$proto=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'))
$navigation=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/TLRootNavigationService.cs'))
$settings=Extract-Method $main '        private SettingsPage EnsureSettingsView()'
$settings=$settings.Replace('_ = ViewModel.Settings.RefreshAccountAsync();','ViewModel.Settings.RefreshAccountAsync();')
$loaded=Extract-Method $main '        private void OnLoaded(object sender, RoutedEventArgs e)'
$ready=Extract-Method $proto '        private async void InitializeReady()'
$ready=$ready.Replace('_ = GetChatListAsync(new ChatListMain(), 0, 20);','GetChatListAsync(new ChatListMain(), 0, 20).Wait();')
$stub=@'
using System;using System.Collections.Generic;using System.Threading;using System.Threading.Tasks;
class SettingsPage
{
 public static Action Created;public static Action Attached;
 public object DataContext;public object MasterDetail;
 public SettingsPage(){if(Created!=null)Created();}
 public void Attach(SettingsModel model){DataContext=model;model.Delegate=this;if(Attached!=null)Attached();}
}
class SettingsHostStub{public object Content;}
class SettingsModel
{
 public object Delegate;public int RefreshCount;
 public Task RefreshAccountAsync(){RefreshCount++;return Task.CompletedTask;}
}
class MainModel{public SettingsModel Settings=new SettingsModel();}
class StartupDiagnostics{public static void Stage(string s){}public static void Failure(Exception e,string boundary){}}
class SettingsHarness{
 private bool _settingsMaterializing;
 public object MasterDetail=new object();public SettingsHostStub SettingsHost=new SettingsHostStub();
 public SettingsPage SettingsView;public MainModel ViewModel=new MainModel();public int Materializations;
 public SettingsHarness(){SettingsPage.Created=()=>Materializations++;}
 public SettingsPage Show(){return EnsureSettingsView();}
'@
$middle=@'
}
class ChatListMain{}class ChatListArchive{}class GetMe{}class User{public long Id=42;}class UpdateUser{public UpdateUser(User u){}}
class OptionValueInteger{public OptionValueInteger(long i){}}class UpdateOption{public UpdateOption(string s,OptionValueInteger v){}}
class ReadyHarness{
 int _session=1;long _diagMeId;public List<string> Calls=new List<string>();public TaskCompletionSource<object> Me=new TaskCompletionSource<object>();
 public Task<object> SendAsync(GetMe m){Calls.Add("me");return Me.Task;}
 public Task GetChatListAsync(object list,int offset,int limit){Calls.Add(list is ChatListMain?"main":"archive");return Task.CompletedTask;}
 public void OnResult(object u){Calls.Add("update");}public void UpdateVersion(){Calls.Add("version");}
 public void Start(){InitializeReady();}
'@
$tests=@'
}
public static class StartupTests{public static void Run(){
 var settings=new SettingsHarness();if(settings.Materializations!=0)throw new Exception("Settings eager");
 var reentryCount=0;SettingsPage.Attached=()=>{reentryCount++;if(settings.Show()!=null)throw new Exception("Reentrant materialization returned a partial page");};
 var first=settings.Show();SettingsPage.Attached=null;
 if(settings.Materializations!=1||reentryCount!=1||!ReferenceEquals(first.DataContext,settings.ViewModel.Settings)||!ReferenceEquals(settings.ViewModel.Settings.Delegate,first))throw new Exception("Settings binding/delegate or reentrancy guard lost");
 if(!ReferenceEquals(first.MasterDetail,settings.MasterDetail)||!ReferenceEquals(settings.SettingsHost.Content,first)||settings.ViewModel.Settings.RefreshCount!=1)throw new Exception("Settings page host/master-detail/refresh wiring lost");
 if(!ReferenceEquals(settings.Show(),first)||settings.Materializations!=1||settings.ViewModel.Settings.RefreshCount!=1)throw new Exception("Settings rematerialized or refreshed again on return");
 var ready=new ReadyHarness();ready.Start();if(string.Join(",",ready.Calls)!="main,me")throw new Exception("Cached chats wait for account request");
 ready.Me.SetResult(new User());if(!SpinWait.SpinUntil(()=>ready.Calls.Contains("version"),2000))throw new Exception("Ready never completed");
 if(string.Join(",",ready.Calls)!="main,me,update,update,version")throw new Exception("Account bootstrap lost or archive returned to the critical TDLib-ready path");
}}
'@
Add-Type -TypeDefinition ($stub + $settings + "`r`n" + $middle + "`r`n" + $ready + $tests)
[void]$loaded
if(!$loaded.Contains('ArchivedChats.UpdateChatList(ViewModel.ProtoService, ViewModel.Chats, new ChatListArchive())')){throw 'Archive load must remain attached to MainPage load after first content.'}
if($navigation -notmatch 'case AuthorizationStateReady ready:\s*// This is the first content shown after startup\. Do not spend\s*// time animating the full chat-list page in from the loading\s*// shell; keep the normal transitions for in-app navigation\.\s*if \(!\(Frame\.Content is MainPage\)\)\s*Navigate\(typeof\(MainPage\), infoOverride: new SuppressNavigationTransitionInfo\(\)\);') {throw 'The startup-only chat-list navigation must suppress its entrance transition.'}
[StartupTests]::Run()
'PASS: extracted settings materializer creates/binds/hosts once; TDLib Ready starts cached chats before GetMe and preserves account bootstrap; archive loads after MainPage materialization.'
