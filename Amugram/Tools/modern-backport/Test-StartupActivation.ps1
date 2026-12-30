$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '../../Amugram'
$app=[IO.File]::ReadAllText((Join-Path $root 'App.xaml.cs'))
$boot=[IO.File]::ReadAllText((Join-Path $root 'Navigation/BootStrapper.cs'))
function Method([string]$text,[string]$signature){
 $start=$text.IndexOf($signature);if($start -lt 0){throw "Missing method: $signature"}
 $open=$text.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($text[$end] -eq '{'){$depth++};if($text[$end] -eq '}'){$depth--};$end++}
 $text.Substring($start,$end-$start)
}
$media=Method $app 'private void RegisterMediaExtensions()'
$init=Method $boot 'private async Task CallOnInitializeAsync(bool canRepeat, IActivatedEventArgs e)'
$prefix=@'
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Windows.Media;
using Amugram.Common;
namespace Windows.Media {
 public class MediaExtensionManager {
  public static readonly ManualResetEventSlim Gate=new ManualResetEventSlim(false);
  public static readonly ManualResetEventSlim Entered=new ManualResetEventSlim(false);
  public static readonly List<string> Extensions=new List<string>();
  public static bool Fail;
  public void RegisterByteStreamHandler(string type,string extension,string mime){
   Entered.Set();Gate.Wait();
   if(Fail)throw new InvalidOperationException("registration failure");
   if(type!="Unigram.Native.Media.OpusByteStreamHandler"||mime!="audio/ogg")throw new Exception("Codec changed");
   Extensions.Add(extension);
  }
 }
}
namespace Amugram.Common {
 public static class ApiInfo {public static bool IsFullExperience=false;}
 public static class StartupDiagnostics {
  public static string FailureBoundary;
  public static void Stage(string value){}
  public static void Failure(Exception ex,string boundary){FailureBoundary=boundary;}
 }
}
public interface IActivatedEventArgs{}
public class MediaProbe {
 private MediaExtensionManager _mediaExtensionManager;
'@
$middle=@'
 public static void Run(){
  var probe=new MediaProbe();
  var task=Task.Run(()=>probe.RegisterMediaExtensions());
  if(!MediaExtensionManager.Entered.Wait(5000))throw new Exception("Worker did not start");
  if(task.IsCompleted)throw new Exception("Registration not awaited");
  MediaExtensionManager.Gate.Set();
  if(!task.Wait(5000))throw new Exception("Registration stuck");
  if(probe._mediaExtensionManager==null||MediaExtensionManager.Extensions.Count!=2||MediaExtensionManager.Extensions[0]!=".ogg"||MediaExtensionManager.Extensions[1]!=".oga")throw new Exception("Opus registrations lost");
  MediaExtensionManager.Fail=true;
  probe.RegisterMediaExtensions();
  if(StartupDiagnostics.FailureBoundary!="Media.register")throw new Exception("Failure not captured");
 }
}
public class InitProbe {
 private Task _initializationTask;
 private enum States {BeforeInit,AfterInit}
 private readonly Dictionary<int,States> CurrentStateHistory=new Dictionary<int,States>();
 private States CurrentState {set{CurrentStateHistory[CurrentStateHistory.Count]=value;}}
 private readonly TaskCompletionSource<bool> Gate=new TaskCompletionSource<bool>();
 private int Count;
 private void DebugWrite(){}
 private Task OnInitializeAsync(IActivatedEventArgs args){Count++;return Gate.Task;}
'@
$end=@'
 public static void Run(){
  var probe=new InitProbe();
  var first=probe.CallOnInitializeAsync(false,null);
  var second=probe.CallOnInitializeAsync(false,null);
  if(probe.Count!=1||first.IsCompleted||second.IsCompleted)throw new Exception("Reentrant activation escaped initialization");
  probe.Gate.SetResult(true);
  Task.WaitAll(first,second);
  if(!probe.CurrentStateHistory.ContainsValue(States.AfterInit))throw new Exception("Initialization incomplete");
  var failed=new InitProbe();
  var f1=failed.CallOnInitializeAsync(false,null);
  var f2=failed.CallOnInitializeAsync(false,null);
  failed.Gate.SetException(new InvalidOperationException("probe"));
  try{Task.WaitAll(f1,f2);throw new Exception("Failure swallowed");}
  catch(AggregateException){if(!f1.IsFaulted||!f2.IsFaulted)throw new Exception("Waiters did not receive failure");}
 }
}
'@
Add-Type -TypeDefinition ($prefix+$media+$middle+$init+$end)
[MediaProbe]::Run()
[InitProbe]::Run()
$foreground=Method $app 'public override async Task OnInitializeAsync(IActivatedEventArgs args)'
$foregroundActivation=$foreground.IndexOf('window.Activate();')
$foregroundMediaWait=$foreground.IndexOf('await _mediaInitialization;')
if($foregroundMediaWait -ge 0 -and $foregroundActivation -gt $foregroundMediaWait){throw 'Window activated too late'}
if($foregroundMediaWait -lt 0 -and !$foreground.Contains('StartupFrameGate.ShowAsync')){throw 'Foreground initialization lost its first-frame activation gate'}
if(!$foreground.Contains('!prelaunch') -or !$foreground.Contains('ContactPanelActivatedEventArgs')){throw 'Hosted/prelaunch activation guard lost'}
if(!$foreground.Contains('ReferenceEquals(window.Content, splash)')){throw 'Unrelated window content replaced'}
if(!$app.Contains('_mediaInitialization = Task.Run(() => RegisterMediaExtensions());')){throw 'Blocking constructor registration restored'}
$background=Method $app 'protected override async void OnBackgroundActivated(BackgroundActivatedEventArgs args)'
if($background.IndexOf('await _mediaInitialization;') -gt $background.IndexOf('await service.ProcessAsync(data);')){throw 'Background task precedes codec registration'}
'PASS: blocked codec registration stays on worker; .ogg/.oga registrations retained; failure captured; reentrant activations await one initialization and share failures; foreground activation does not wait on media when no foreground media wait exists; prelaunch/hosted paths protected.'

