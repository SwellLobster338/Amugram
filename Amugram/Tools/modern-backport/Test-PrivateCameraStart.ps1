$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '../../Amugram'
$source=[IO.File]::ReadAllText((Join-Path $root 'Services/CallsService.cs'))
function Method([string]$text,[string]$signature){
 $start=$text.IndexOf($signature);if($start -lt 0){throw "Missing $signature"}
 $open=$text.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($text[$end] -eq '{'){$depth++};if($text[$end] -eq '}'){$depth--};$end++}
 $text.Substring($start,$end-$start)
}
$wrapper=Method $source 'public async Task<bool> SetPrivateCallVideoEnabledAsync(bool enabled)'
$core=Method $source 'private async Task<bool> SetPrivateCallVideoEnabledCoreAsync(bool enabled)'
$metadata=Method $source 'private async Task TraceCameraSourcesAsync()'
$frame=[IO.File]::ReadAllText((Join-Path $root 'Common/CameraStartProbe.cs'))
$mutex=[IO.File]::ReadAllText((Join-Path $root 'Common/DisposableMutex.cs'))
$stubs=@'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Common;
using Windows.Devices.Enumeration;
namespace Windows.Devices.Enumeration {
 public enum DeviceClass {VideoCapture}
 public class DeviceAccessInformation {
  public string CurrentStatus="Allowed";
  public static DeviceAccessInformation CreateFromDeviceClass(DeviceClass value){return new DeviceAccessInformation();}
 }
}
namespace Windows.Media.Capture.Frames {
 public class Info {public string SourceKind="Color",MediaStreamType="VideoPreview";}
 public class Group {public List<Info> SourceInfos=new List<Info>{new Info()};}
 public static class MediaFrameSourceGroup {
  public static Task<List<Group>> FindAllAsync(){return Task.FromResult(new List<Group>{new Group()});}
 }
}
namespace Amugram.Common {
 public static class TaskExtensions {public static Task<T> AsTask<T>(this Task<T> task){return task;}}
}
public static class ApiInfo { public static bool IsFullExperience=false; }
public enum VoipVideoState {Active,Inactive}
public class VoipCaptureBase {}
public class VoipVideoOutputSink {}
public class VoipVideoCapture : VoipCaptureBase {
 public static bool NoFrames;public static int Owners,MaxOwners,Created;private bool stopped;
 public int CapturedFrameCount;public int CapturedWidth=640;public int CapturedHeight=480;
 public event Action<VoipCaptureBase,object> FatalErrorOccurred {add{}remove{}}
 public VoipVideoCapture(string id){Created++;Owners++;MaxOwners=Math.Max(MaxOwners,Owners);}
 public void SetPreferredAspectRatio(float ratio){}public void SetRotation(int rotation){}
 public void SetOutput(VoipVideoOutputSink sink){}
 public void SetState(VoipVideoState state){if(state==VoipVideoState.Active && !NoFrames)Task.Run(async ()=>{await Task.Delay(50);if(!stopped)Interlocked.Increment(ref CapturedFrameCount);});}
 public void Stop(){if(!stopped){stopped=true;Owners--;}}
}
public class VoipManager {public bool SupportsVideo=true;public VoipVideoCapture Attached;public void SetVideoCapture(VoipVideoCapture capture){Attached=capture;}}
public class Probe {
 private readonly object _controllerLock=new object();private readonly DisposableMutex _privateVideoOperationLock=new DisposableMutex();
 private VoipManager _controller=new VoipManager();private VoipVideoCapture _privateVideoCapture;private bool _privateVideoFailed;private bool _privateCameraSourcesTraced;private bool _privateVideoUsingFront;
 private string _groupVideoFrontDeviceId="front";private List<string> _groupVideoDeviceIds=new List<string>{"front","back"};
 private VoipVideoOutputSink _privateLocalVideoSink=new VoipVideoOutputSink();
 private void OnPrivateVideoFatalError(VoipCaptureBase sender,object args){}
 private void AttachPrivateVideoOrientationTracking(VoipVideoCapture capture){}private void DetachPrivateVideoOrientationTracking(){}
 private int GetDisplayCameraRotationDegrees(bool front){return 0;}
 private async Task<bool> EnsureCameraPermissionAsync(){await Task.Delay(5);return true;}
 private readonly List<string> messages=new List<string>();
 private void TraceCall(string message){lock(messages){messages.Add(message);}}
'@
$tests=@'
 public static void Run(){
  var probe=new Probe();
  var one=Task.Run(()=>probe.SetPrivateCallVideoEnabledAsync(true));var two=Task.Run(()=>probe.SetPrivateCallVideoEnabledAsync(true));
  if(!Task.WaitAll(new Task[]{one,two},10000)||!one.Result||!two.Result)throw new Exception("Concurrent enable failed");
  if(VoipVideoCapture.Created!=1||VoipVideoCapture.MaxOwners!=1)throw new Exception("Multiple camera owners");
  if(probe._privateVideoCapture.CapturedFrameCount==0)throw new Exception("Enabled without frames");
  probe.SetPrivateCallVideoEnabledAsync(false).GetAwaiter().GetResult();
  if(VoipVideoCapture.Owners!=0||probe._controller.Attached!=null)throw new Exception("Disable leak");
  VoipVideoCapture.NoFrames=true;
  if(probe.SetPrivateCallVideoEnabledAsync(true).GetAwaiter().GetResult())throw new Exception("No-frame capture reported enabled");
  if(probe._privateVideoCapture!=null||probe._controller.Attached!=null||VoipVideoCapture.Owners!=0)throw new Exception("Timeout leak");
  if(!probe.messages.Contains("camera access status=Allowed") || !probe.messages.Contains("camera source groups=1") || !probe.messages.Contains("camera source group=0 kind=Color stream=VideoPreview"))throw new Exception("Source metadata missing");
  VoipVideoCapture.NoFrames=false;
  if(!probe.SetPrivateCallVideoEnabledAsync(true).GetAwaiter().GetResult())throw new Exception("Retry failed");
  probe.SetPrivateCallVideoEnabledAsync(false).GetAwaiter().GetResult();
  var stale=CameraStartProbe.WaitAsync(()=>1,()=>false,TimeSpan.FromMilliseconds(50)).GetAwaiter().GetResult();
  if(stale)throw new Exception("Stale camera success");
 }
}
'@
$prefix=$frame.Substring(0,$frame.IndexOf('namespace Amugram.Common'))
$frameBody=$frame.Substring($frame.IndexOf('namespace Amugram.Common'))
$mutexBody=$mutex.Substring($mutex.IndexOf('namespace Amugram.Common'))
Add-Type -TypeDefinition ($prefix+$stubs+$wrapper+$core+$metadata+$tests+$frameBody+$mutexBody) -IgnoreWarnings
[Probe]::Run()
$proto=[IO.File]::ReadAllText((Join-Path $root 'Services/ProtoService.cs'))
$settings=[IO.File]::ReadAllText((Join-Path $root 'Services/SettingsService.cs'))
if(!$proto.Contains('16 * 1024 * 1024, false') -or $proto.Contains('Math.Max(4, SettingsService.Current.VerbosityLevel)')){throw 'Verbose startup logging still forced'}
if(!$settings.Contains('GetValueOrDefault(_local, "VerbosityLevel", 1)')){throw 'Debug default still dumps payloads'}
'PASS: actual private-camera methods serialize owners, require frames, detach/stop on timeout, support retry and reject stale capture; diagnostic log defaults reduced.'

