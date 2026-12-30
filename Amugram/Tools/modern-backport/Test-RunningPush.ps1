$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/NotificationsService.cs'))
$begin=$source.IndexOf('        private async void OnPushNotificationReceived(')
if ($begin -lt 0) { throw 'Could not find the foreground push handler.' }
$end=$source.IndexOf('        private async Task EnsureToastCollectionAsync',$begin)
if ($end -lt 0) { throw 'Could not find the end of the foreground push handler.' }
$method=$source.Substring($begin,$end-$begin)
$stubs=@'
using System;using System.Threading.Tasks;
public enum PushNotificationType{Raw,Toast}public class PushNotificationChannel{}
public class RawNotification{public string Content;}
public class PushNotificationReceivedEventArgs{public PushNotificationType NotificationType;public bool Cancel;public RawNotification RawNotification;}
public class GetPushReceiverId{public string Payload;public GetPushReceiverId(string p){Payload=p;}}
public class PushReceiverId{public long Id;}
public class ProcessPushNotification{public string Payload;public ProcessPushNotification(string p){Payload=p;}}
public static class Client{public static object Receiver=new PushReceiverId{Id=7};public static object Execute(GetPushReceiverId r)=>Receiver;}
public class PushSettings{public long PushReceiverId=7;}
public class Proto{public int Requests;public string Payload;public TaskCompletionSource<object> Response=new TaskCompletionSource<object>();public Task<object> SendAsync(ProcessPushNotification f){Requests++;Payload=f.Payload;return Response.Task;}}
public static class StartupDiagnostics{public static int Failures;public static void Trace(string s){}public static void Failure(Exception e,string s){Failures++;}}
public class RunningPushProbe{
 Proto _protoService=new Proto();PushSettings _settings=new PushSettings();TaskCompletionSource<bool> Drained=new TaskCompletionSource<bool>();
 private Task<bool> DrainNotificationWorkAsync(){Drained.TrySetResult(true);return Task.FromResult(true);}
'@
$tests=@'
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 static PushNotificationReceivedEventArgs Raw()=>new PushNotificationReceivedEventArgs{NotificationType=PushNotificationType.Raw,RawNotification=new RawNotification{Content="mock encrypted payload"}};
 public static async Task Run(){
  var p=new RunningPushProbe();var args=Raw();p.OnPushNotificationReceived(null,args);
  Check(args.Cancel&&p._protoService.Requests==1&&!p.Drained.Task.IsCompleted,"Raw push canceled without being processed, or delivery not awaited");
  p._protoService.Response.SetResult(new object());Check(await Task.WhenAny(p.Drained.Task,Task.Delay(2000))==p.Drained.Task,"Push callbacks not drained");Check(p._protoService.Payload==args.RawNotification.Content,"Raw payload changed");
  p=new RunningPushProbe();Client.Receiver=new PushReceiverId{Id=8};p.OnPushNotificationReceived(null,Raw());Check(p._protoService.Requests==0,"Push processed in wrong account");
  Client.Receiver=null;p.OnPushNotificationReceived(null,Raw());Check(p._protoService.Requests==0,"Unknown receiver processed");
  var toast=new PushNotificationReceivedEventArgs{NotificationType=PushNotificationType.Toast};p.OnPushNotificationReceived(null,toast);Check(!toast.Cancel,"System toast canceled");
  Client.Receiver=new PushReceiverId{Id=7};p=new RunningPushProbe();p._protoService.Response.SetException(new Exception("mock failure"));p.OnPushNotificationReceived(null,Raw());Check(StartupDiagnostics.Failures==1,"Push failure unobserved");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$method+$tests)
[RunningPushProbe]::Run().GetAwaiter().GetResult() | Out-Null
'PASS: actual running WNS callback processes canceled raw payload, drains notification work, routes accounts, ignores unknown receivers, preserves system toasts and observes failures.'
