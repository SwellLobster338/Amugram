$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/RetiredTunnelMigration.cs'))
$stubs=@'
namespace Telegram.Td.Api {
 public class BaseObject {} public class Function:BaseObject {}
 public class ProxyType {} public class ProxyTypeSocks5:ProxyType {public string Username;}
 public class ProxyTypeMtproto:ProxyType {}
 public class Proxy {public string Server;public int Port;public ProxyType Type;}
 public class AddedProxy:BaseObject {public int Id;public bool IsEnabled;public Proxy Proxy;}
 public class AddedProxies:BaseObject {public System.Collections.Generic.List<AddedProxy> Proxies;}
 public class Error:BaseObject {public string Message="mock failure";} public class Ok:BaseObject {}
 public class GetProxies:Function {} public class DisableProxy:Function {}
 public class AddProxy:Function {public Proxy Proxy;public AddProxy(Proxy p,bool enabled,string comment){Proxy=p;}}
 public class EnableProxy:Function {public int Id;public EnableProxy(int id){Id=id;}}
 public class RemoveProxy:Function {public int Id;public RemoveProxy(int id){Id=id;}}
}
namespace Amugram.Services {
 internal static class TgWsProxyService {
  internal static bool IsBuiltIn(Telegram.Td.Api.Proxy p)=>p.Server=="127.0.0.1"&&p.Type is Telegram.Td.Api.ProxyTypeMtproto;
  internal static Telegram.Td.Api.Proxy CreateEntry(int session)=>new Telegram.Td.Api.Proxy{Server="127.0.0.1",Port=24000+session,Type=new Telegram.Td.Api.ProxyTypeMtproto()};
 }
 public class MigrationProbe {
  public static void Run(){
   foreach(bool active in new[]{false,true})foreach(bool existing in new[]{false,true}){
    var rows=new System.Collections.Generic.List<Telegram.Td.Api.AddedProxy>();
    rows.Add(new Telegram.Td.Api.AddedProxy{Id=1,IsEnabled=active,Proxy=new Telegram.Td.Api.Proxy{Server="127.0.0.1",Port=45001,Type=new Telegram.Td.Api.ProxyTypeSocks5{Username="amugram-warp"}}});
    rows.Add(new Telegram.Td.Api.AddedProxy{Id=2,IsEnabled=!active,Proxy=new Telegram.Td.Api.Proxy{Server="custom.example",Port=1080,Type=new Telegram.Td.Api.ProxyTypeSocks5{Username="user"}}});
    if(existing)rows.Add(new Telegram.Td.Api.AddedProxy{Id=3,Proxy=TgWsProxyService.CreateEntry(1)});
    System.Func<Telegram.Td.Api.Function,System.Threading.Tasks.Task<Telegram.Td.Api.BaseObject>> send=f=>{
     Telegram.Td.Api.BaseObject r=new Telegram.Td.Api.Ok();
     if(f is Telegram.Td.Api.GetProxies)r=new Telegram.Td.Api.AddedProxies{Proxies=rows};
     if(f is Telegram.Td.Api.DisableProxy)rows.ForEach(p=>p.IsEnabled=false);
     if(f is Telegram.Td.Api.AddProxy add){var row=new Telegram.Td.Api.AddedProxy{Id=4,Proxy=add.Proxy};rows.Add(row);r=row;}
     if(f is Telegram.Td.Api.EnableProxy enable)rows.ForEach(p=>p.IsEnabled=p.Id==enable.Id);
     if(f is Telegram.Td.Api.RemoveProxy remove)rows.RemoveAll(p=>p.Id==remove.Id);
     return System.Threading.Tasks.Task.FromResult(r);
    };
    RetiredTunnelMigration.RemoveAsync(send,1).GetAwaiter().GetResult();
    if(rows.Any(p=>p.Id==1)||rows.Count(p=>p.IsEnabled)!=1)throw new System.Exception("Migration lost connection state");
    if(active&&!TgWsProxyService.IsBuiltIn(rows.Single(p=>p.IsEnabled).Proxy))throw new System.Exception("Active tunnel was not replaced with TG WS");
    if(!active&&rows.Single(p=>p.IsEnabled).Id!=2)throw new System.Exception("User proxy selection changed");
    int count=rows.Count;
    RetiredTunnelMigration.RemoveAsync(send,1).GetAwaiter().GetResult();
    if(rows.Count!=count)throw new System.Exception("Repeated migration added duplicate entries");
   }
   foreach(var proxy in new[]{new Telegram.Td.Api.Proxy{Server="remote.example",Port=45001,Type=new Telegram.Td.Api.ProxyTypeSocks5{Username="amugram-warp"}},new Telegram.Td.Api.Proxy{Server="127.0.0.1",Port=45001,Type=new Telegram.Td.Api.ProxyTypeSocks5{Username="user"}}})
    if(RetiredTunnelMigration.IsRetired(proxy))throw new System.Exception("Unrelated proxy classified as retired");
   bool failed=false;
   try{RetiredTunnelMigration.RemoveAsync(f=>System.Threading.Tasks.Task.FromResult<Telegram.Td.Api.BaseObject>(new Telegram.Td.Api.Error()),1).GetAwaiter().GetResult();}catch(System.InvalidOperationException){failed=true;}
   if(!failed)throw new System.Exception("TDLib failure was ignored");
  }
 }
}
'@
Add-Type -TypeDefinition ($source+$stubs)
[Amugram.Services.MigrationProbe]::Run()
'PASS: active retired tunnel -> existing/new TG WS; inactive cleanup preserves custom proxy; idempotence, unrelated entries and errors.'
