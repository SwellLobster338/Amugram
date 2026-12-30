$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsSessionsViewModel.cs'))
function Method([string]$signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing method $signature" }
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = (Method 'private void LoadTtl(') + (Method 'internal async Task<BaseObject> SaveTtlAsync(')
$probe = @'
using System;using System.Collections.Generic;using System.Threading.Tasks;
class BaseObject{}class Ok:BaseObject{}class Error:BaseObject{public Error(int code,string message){}}
class SetInactiveSessionTtl{public int Days;public SetInactiveSessionTtl(int days){Days=days;}}
static class Strings{public static class Resources{public static string Loading="Loading";}}
static class Locale{public static string Declension(string key,int n)=>n+key;}
class Service{
 public int Writes,Days;public TaskCompletionSource<BaseObject> Pending;
 public Task<BaseObject> SendAsync(SetInactiveSessionTtl request){Writes++;Days=request.Days;Pending=new TaskCompletionSource<BaseObject>();return Pending.Task;}
}
public class Probe{
 private readonly List<int> _ttlDays=new List<int>{7,30,90,180,365};private int _sessionTtl=-1;private bool _ttlLoaded,_ttlSaving;
 private List<string> SessionTtlOptions=new List<string>{"1w","1m","3m","6m","1y"};private Service ProtoService=new Service();
 private bool IsTtlEnabled=>_ttlLoaded&&!_ttlSaving;public int SessionTtl=>_sessionTtl;
 private void RaisePropertyChanged(string name){}
 __METHODS__
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 public static string Run(){RunAsync().GetAwaiter().GetResult();return "PASS: actual session TTL loading preserves unknown server values, sends no writes during initialization, serializes changes and restores selection after a rejected save. No real sessions were modified.";}
 static async Task RunAsync(){
  var p=new Probe();Check(await p.SaveTtlAsync(0) is Error,"write before load");Check(p.ProtoService.Writes==0,"unloaded write");
  p.LoadTtl(45);Check(p._sessionTtl==5&&p._ttlDays[5]==45,"unknown TTL lost");Check(p.ProtoService.Writes==0,"load wrote TTL");
  Check(await p.SaveTtlAsync(5) is Ok,"unchanged save");Check(p.ProtoService.Writes==0,"unchanged write");
  var first=p.SaveTtlAsync(1);Check(!p.IsTtlEnabled,"concurrent editing enabled");Check(await p.SaveTtlAsync(3) is Error,"concurrent save allowed");
  Check(p.ProtoService.Writes==1&&p.ProtoService.Days==30,"wrong request");p.ProtoService.Pending.SetResult(new Error(500,"mock"));
  Check(await first is Error&&p._sessionTtl==5&&p.IsTtlEnabled,"failure changed selection or blocked retry");
  var retry=p.SaveTtlAsync(1);p.ProtoService.Pending.SetResult(new Ok());Check(await retry is Ok&&p._sessionTtl==1,"retry not committed");
  Check(await p.SaveTtlAsync(-1) is Error&&await p.SaveTtlAsync(99) is Error,"invalid index accepted");
  p.LoadTtl(45);Check(p._ttlDays.Count==6,"duplicate unknown TTL option");
 }
}
'@
Add-Type -TypeDefinition ($probe.Replace('__METHODS__', $methods))
[Probe]::Run()
