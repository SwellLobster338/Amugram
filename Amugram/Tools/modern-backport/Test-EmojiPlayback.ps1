$ErrorActionPreference = 'Stop'
function Read-Method($path,$signature) {
 $source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot $path));$start=$source.IndexOf($signature)
 if($start -lt 0){throw "Missing $signature"}
 $open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$tick=Read-Method '../../Amugram/Common/LoopThread.cs' 'private void OnTick('
$invalidate=Read-Method '../../Amugram/Common/LoopThread.cs' 'private void OnInvalidate('
$updated=Read-Method '../../Amugram/Controls/CustomEmojiInlineHelper.cs' 'public static void OnFileUpdated('
$download=Read-Method '../../Amugram/Controls/CustomEmojiInlineHelper.cs' 'private static async System.Threading.Tasks.Task<File> DownloadEmojiFileAsync('
$stub=@'
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
class StartupDiagnostics {public static int Errors;public static void Trace(string text){Errors++;}}
public class File {public int Id;public Local Local=new Local();}
public class Local {public bool IsDownloadingCompleted;}
public class DownloadFile {public int Id;public bool Synchronous;public DownloadFile(int id,int priority,int offset,int limit,bool sync){Id=id;Synchronous=sync;}}
public interface IProtoService {Task<object> SendAsync(DownloadFile request);}
class Service:IProtoService {
 public int Requests;public object Result;
 public Task<object> SendAsync(DownloadFile request){if(request.Synchronous)throw new Exception("Synchronous download");Requests++;return Task.FromResult(Result);}
}
public class ClockProbe {
 bool _dropTick,_dropInvalidate;
 EventHandler _tick,_invalidate;
'@
$clockChecks=@'
 public static void Run(){
  var p=new ClockProbe();int frames=0,draws=0;
  p._tick+=(s,e)=>{throw new Exception("Broken player");};p._tick+=(s,e)=>frames++;
  p._invalidate+=(s,e)=>{throw new Exception("Unloaded canvas");};p._invalidate+=(s,e)=>draws++;
  p.OnTick(null);p.OnTick(null);p.OnInvalidate(null,null);p.OnInvalidate(null,null);
  if(frames!=2 || draws!=2 || p._dropTick || p._dropInvalidate || StartupDiagnostics.Errors!=4)throw new Exception("A broken player poisoned the shared animation clock");
 }
}
public class DownloadProbe {
 private static readonly ConditionalWeakTable<IProtoService, Dictionary<int, TaskCompletionSource<File>>> _downloads = new ConditionalWeakTable<IProtoService, Dictionary<int, TaskCompletionSource<File>>>();
'@
$downloadChecks=@'
 public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){
  var initial=new File {Id=42};var complete=new File {Id=42,Local=new Local {IsDownloadingCompleted=true}};
  var service=new Service {Result=initial};
  var a=DownloadEmojiFileAsync(service,initial);var b=DownloadEmojiFileAsync(service,initial);
  if(a.IsCompleted || b.IsCompleted || service.Requests!=1)throw new Exception("Premature render or duplicate download");
  OnFileUpdated(new Service(),complete);
  if(a.IsCompleted)throw new Exception("File IDs leaked across accounts");
  OnFileUpdated(service,initial);if(a.IsCompleted)throw new Exception("Incomplete update triggered render");
  OnFileUpdated(service,complete);
  var joined=Task.WhenAll(a,b);
  if(await Task.WhenAny(joined,Task.Delay(1000))!=joined){
   if(!a.IsCompleted || !b.IsCompleted)throw new Exception("Download completion did not resume all emoji views");
  }
  if(!Object.ReferenceEquals(await a,complete) || !Object.ReferenceEquals(await b,complete))throw new Exception("Stale file used for rendering");
  var immediate=new Service {Result=complete};if(!Object.ReferenceEquals(await DownloadEmojiFileAsync(immediate,initial),complete))throw new Exception("Cached download reply lost");
 }
}
'@
Add-Type -TypeDefinition ($stub+$tick+$invalidate+$clockChecks+$updated+$download+$downloadChecks)
[ClockProbe]::Run();[DownloadProbe]::Run()
'PASS: real shared clock survives failed subscribers and continues every frame; real async file loader deduplicates downloads, waits for completion updates, isolates accounts, handles cached replies.'
