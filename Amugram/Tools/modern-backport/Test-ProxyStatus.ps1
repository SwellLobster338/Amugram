$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsProxiesViewModel.cs'))
function Member($name) {
 $start=$source.IndexOf($name);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$stub=@'
using System;using System.Threading.Tasks;using System.Collections.Generic;
public class BaseObject {}public class Seconds:BaseObject {public double SecondsValue=0.1;}public class Error:BaseObject{public Error(int c,string s){}}
public class PingProxy {public PingProxy(object p){}}
public class ConnectionState{}public class ConnectionStateReady:ConnectionState{}public class ConnectionStateUpdating:ConnectionState{}
public class ConnectionStateWaitingForNetwork:ConnectionState{}public class ConnectionStateConnecting:ConnectionState{}public class ConnectionStateConnectingToProxy:ConnectionState{}
public class ConnectionStatusReady {public bool Connected;public ConnectionStatusReady(bool c,double s){Connected=c;}}
public class ConnectionStatusError {public ConnectionStatusError(Error e){}}public class ConnectionStatusConnecting{}
public class ConnectionViewModel {public int Id;public bool IsEnabled;public double Seconds;public Error Error;public object Status;}
public class ProxyViewModel:ConnectionViewModel{public bool IsBuiltIn;public object Proxy=>this;}
public class Proto {public TaskCompletionSource<BaseObject> Response=new TaskCompletionSource<BaseObject>();public Task<BaseObject> SendAsync(PingProxy p)=>Response.Task;}
public class Cache{public ConnectionState State;public ConnectionState GetConnectionState()=>State;}
public static class StartupDiagnostics {public static void Failure(Exception e,string s){}}
public class Probe{
 int _enabledProxyId=1;Proto ProtoService=new Proto();Cache CacheService=new Cache();List<ConnectionViewModel> Items=new List<ConnectionViewModel>();
 Task OnProxyUIAsync(Action a){a();return Task.CompletedTask;}
'@
$checks=@'
 public static void Run(){
  foreach(var state in new ConnectionState[]{new ConnectionStateReady(),new ConnectionStateUpdating(),new ConnectionStateConnecting()}){
   var p=new Probe();var row=new ProxyViewModel{Id=1,IsEnabled=true};p.Items.Add(row);p.CacheService.State=state;
   p.ProtoService.Response.SetResult(new Error(500,"Probe timeout"));p.UpdateAsync(row).GetAwaiter().GetResult();
   if(state is ConnectionStateConnecting){if(!(row.Status is ConnectionStatusConnecting))throw new Exception("Connecting masked by probe");}
   else if(!(row.Status is ConnectionStatusReady ready)||!ready.Connected||row.Error!=null)throw new Exception("Working proxy marked unavailable");
  }
  var q=new Probe();var old=new ProxyViewModel{Id=1,IsEnabled=true};q.Items.Add(old);q.CacheService.State=new ConnectionStateReady();
  var request=q.UpdateAsync(old);q._enabledProxyId=2;old.IsEnabled=false;q.ProtoService.Response.SetResult(new Error(500,"Timeout"));request.GetAwaiter().GetResult();
  if(!(old.Status is ConnectionStatusError))throw new Exception("Deselected failing probe falsely connected");
 }
}
'@
Add-Type -TypeDefinition ($stub+(Member 'private async Task UpdateAsync(')+(Member 'private void Handle(ConnectionState state,')+$checks)
[Probe]::Run()
'PASS: actual asynchronous proxy status preserves ready/updating/connecting and handles selection changes during a probe.'
