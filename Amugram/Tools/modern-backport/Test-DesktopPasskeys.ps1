$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopPasskeysPage.xaml.cs'))
$view = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopPasskeysPage.xaml')
if (-not $view.Contains('Additional.PasskeyNone') -or -not $view.Contains('ViewModel.CanRetryLoad') -or
    -not $view.Contains('Additional.PasskeyPlatformLimit') -or $view.Contains('Desktop.PasskeyAdd')) {
    throw 'The available capabilities, empty state and load-retry route must be visible.'
}
function Read-Method([string]$name) {
    $start = $source.IndexOf("internal async Task $name(")
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = (Read-Method 'RemoveAsync') + "`n" + (Read-Method 'LoadAsync')
$probe = @'
using System;using System.Threading.Tasks;using System.Collections.ObjectModel;
class Passkey{public string Id="existing";}class BaseObject{}class Ok:BaseObject{}class Error:BaseObject{public string Message="mock rejected";}
class RemoveLoginPasskey{public string Id;public RemoveLoginPasskey(string id){Id=id;}}
class GetLoginPasskeys{}
class Passkeys:BaseObject{public Passkey[] PasskeysValue;}
static class Strings { internal static class Resources { internal const string ErrorOccurred = "mock fallback"; } }
class Service {
 public int Reads,Writes;
 public TaskCompletionSource<BaseObject> Pending;
 public Task<BaseObject> SendAsync(RemoveLoginPasskey request){Writes++;Pending=new TaskCompletionSource<BaseObject>();return Pending.Task;}
 public Task<BaseObject> SendAsync(GetLoginPasskeys request){Reads++;Pending=new TaskCompletionSource<BaseObject>();return Pending.Task;}
}
public class Probe{
 private bool _removing,IsLoading,CanRetryLoad,HasNoPasskeys;private string ErrorText;private Service ProtoService=new Service();private ObservableCollection<Passkey> Items=new ObservableCollection<Passkey>();
 __METHOD__
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
 public static string Run(){RunAsync().GetAwaiter().GetResult();return "PASS: production passkey loading, retry, empty state, acknowledged removal and duplicate request guards. No account requests executed.";}
 static async Task RunAsync(){
  var p=new Probe();var key=new Passkey();
  var loading=p.LoadAsync();await p.LoadAsync();Check(p.IsLoading&&p.ProtoService.Reads==1&&!p.HasNoPasskeys,"duplicate or premature empty load");
  p.ProtoService.Pending.SetResult(new Error());await loading;Check(p.CanRetryLoad&&p.ErrorText!=null&&!p.IsLoading,"failed load cannot retry");
  var empty=p.LoadAsync();p.ProtoService.Pending.SetResult(new Passkeys());await empty;Check(p.HasNoPasskeys&&!p.CanRetryLoad&&p.ErrorText==null,"empty state after retry");
  var loaded=p.LoadAsync();p.ProtoService.Pending.SetResult(new Passkeys{PasskeysValue=new[]{key}});await loaded;Check(!p.HasNoPasskeys&&p.Items.Contains(key),"key list not shown");
  await p.RemoveAsync(new Passkey());Check(p.ProtoService.Writes==0,"stale key request");
  var request=p.RemoveAsync(key);await p.RemoveAsync(key);Check(p.ProtoService.Writes==1&&p.Items.Contains(key)&&p.IsLoading,"concurrent delete or optimistic loss");
  p.ProtoService.Pending.SetResult(new Error());await request;Check(p.Items.Contains(key)&&!p.IsLoading&&p.ErrorText!=null,"failed removal lost key");
  var retry=p.RemoveAsync(key);p.ProtoService.Pending.SetResult(new Ok());await retry;Check(!p.Items.Contains(key)&&!p.IsLoading&&p.HasNoPasskeys,"acknowledged removal not committed");
  await p.RemoveAsync(key);Check(p.ProtoService.Writes==2,"removed row sent again");
 }
}
'@
Add-Type -TypeDefinition ($probe.Replace('__METHOD__', $methods)) -CompilerOptions '/langversion:7.3'
[Probe]::Run()
