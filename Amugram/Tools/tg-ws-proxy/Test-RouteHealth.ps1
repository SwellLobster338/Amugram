$ErrorActionPreference='Stop'
$routes=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/TgWsRoutes.cs'))
$stub=@'
namespace Amugram.Services {
 internal class TgWsProtocol {public int Dc=2;public bool Test=false,Media=false;public string[] Domains(){return new[]{"kws2.web.telegram.org"};}}
 internal class TgWsWebSocket {public static string[] Hosts(int dc,bool test,string domain){return new[]{domain};}}
 public class Probe {
  public static void Run(){
   var media=new TgWsProtocol{Media=true};var main=new TgWsProtocol();
   var route=TgWsRoutes.For(media).First();TgWsRoutes.Connected(media,route);
   if(!route.Fallback)throw new System.Exception("Blocked direct routes still delay CF on first connection");
   if(!object.ReferenceEquals(TgWsRoutes.For(main).First(),route))throw new System.Exception("Working CF route not shared with main/media connection");
   if(!object.ReferenceEquals(TgWsRoutes.For(media).First(),route))throw new System.Exception("Healthy route not retained");
   TgWsRoutes.Rejected(media,route);
   if(TgWsRoutes.For(media).Any(x=>x.Domain==route.Domain))throw new System.Exception("Backend EOF route retried immediately");
   if(!TgWsRoutes.For(media).First().Fallback)throw new System.Exception("Media did not advance to fallback");
   if(TgWsRoutes.For(main).Any(x=>x.Domain==route.Domain))throw new System.Exception("Parallel main connection repeated a failed CF domain");
   var direct=TgWsRoutes.For(media).First(x=>!x.Fallback);TgWsRoutes.Rejected(media,direct);
   if(!TgWsRoutes.For(main).Any(x=>x.Domain==direct.Domain))throw new System.Exception("Direct media failure poisoned main DC route");
   var field=typeof(TgWsRoutes).GetField("RejectedUntil",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic);
   var deadlines=(System.Collections.Generic.Dictionary<string,System.DateTime>)field.GetValue(null);
   foreach(var key in deadlines.Keys.ToArray())deadlines[key]=System.DateTime.UtcNow.AddSeconds(-1);
   if(!TgWsRoutes.For(media).Any(x=>x.Domain==route.Domain))throw new System.Exception("Expired route remained blocked");
  }
 }
}
'@
Add-Type -TypeDefinition ($routes+$stub)
[Amugram.Services.Probe]::Run()
'PASS: healthy CF cache and shared cooldown, isolated direct-media failures, timed retry without periodic timers.'

