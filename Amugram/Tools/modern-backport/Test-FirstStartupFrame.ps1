$ErrorActionPreference='Stop'
$root=Join-Path $PSScriptRoot '../../Amugram'
$frame=[IO.File]::ReadAllText((Join-Path $root 'Common/StartupFrameGate.cs'))
$app=[IO.File]::ReadAllText((Join-Path $root 'App.xaml.cs'))
function Method([string]$text,[string]$signature){
 $start=$text.IndexOf($signature);if($start -lt 0){throw "Missing: $signature"}
 $open=$text.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($text[$end] -eq '{'){$depth++};if($text[$end] -eq '}'){$depth--};$end++}
 $text.Substring($start,$end-$start)
}
$configure=Method $app 'private void EnsureServicesConfigured()'
$stubs=@'
namespace Windows.UI.Xaml.Media {
 public static class CompositionTarget {
  private static System.EventHandler<object> _handlers;
  public static int Count;
  public static event System.EventHandler<object> Rendering {
   add{_handlers+=value;Count++;}
   remove{_handlers-=value;Count--;}
  }
  public static void Raise(){if(_handlers!=null)_handlers.Invoke(null,null);}
 }
}
namespace Amugram.Common {
 public static class StartupDiagnostics {
  public static void Stage(string stage){}
  public static void Trace(string message){}
  public static void UiPulse(){}
  public static void Failure(System.Exception ex,string boundary){}
 }
}
public class ViewModelLocator {
 public static int Calls;
 public void Configure(){System.Threading.Interlocked.Increment(ref Calls);}
}
public class ServicesProbe {
 private readonly object _servicesGate=new object();
 private bool _servicesConfigured;
 public ViewModelLocator Locator {get;private set;}
'@
$middle=@'
 public static void Run(){
  var probe=new ServicesProbe();
  System.Threading.Tasks.Parallel.For(0,100,i=>probe.EnsureServicesConfigured());
  if(ViewModelLocator.Calls!=1||probe.Locator==null)throw new System.Exception("Services duplicated or missing");
 }
}
public class QueuedContext:System.Threading.SynchronizationContext {
 public readonly System.Collections.Concurrent.ConcurrentQueue<System.Action> Actions=new System.Collections.Concurrent.ConcurrentQueue<System.Action>();
 public readonly System.Threading.AutoResetEvent Ready=new System.Threading.AutoResetEvent(false);
 public override void Post(System.Threading.SendOrPostCallback callback,object state){Actions.Enqueue(()=>callback(state));Ready.Set();}
 public void Pump(){System.Action action;if(Actions.TryDequeue(out action))action();else Ready.WaitOne(100);}
}
public static class FrameProbe {
 public static void Run(){
  var old=System.Threading.SynchronizationContext.Current;
  var context=new QueuedContext();
  System.Threading.SynchronizationContext.SetSynchronizationContext(context);
  try{
   bool activated=false;
   var task=Amugram.Common.StartupFrameGate.ShowAsync(()=>activated=true);
   if(!activated||task.IsCompleted||Windows.UI.Xaml.Media.CompositionTarget.Count!=1)throw new System.Exception("First frame not awaited");
   Windows.UI.Xaml.Media.CompositionTarget.Raise();
   if(task.IsCompleted)throw new System.Exception("Continuation ran inside Rendering");
   var until=System.DateTime.UtcNow.AddSeconds(5);
   while(!task.IsCompleted&&System.DateTime.UtcNow<until)context.Pump();
   if(!task.IsCompleted)throw new System.Exception("First frame continuation timed out");
   task.GetAwaiter().GetResult();
   if(Windows.UI.Xaml.Media.CompositionTarget.Count!=0)throw new System.Exception("Rendering handler leaked");
   var failed=Amugram.Common.StartupFrameGate.ShowAsync(()=>{throw new System.InvalidOperationException("activate");});
   try{failed.GetAwaiter().GetResult();throw new System.Exception("Activation failure swallowed");}
   catch(System.InvalidOperationException){}
   if(Windows.UI.Xaml.Media.CompositionTarget.Count!=0)throw new System.Exception("Failed activation leaked handler");
  }finally{System.Threading.SynchronizationContext.SetSynchronizationContext(old);}
 }
}
'@
Add-Type -TypeDefinition ("using Amugram.Common;`n"+$frame+$stubs+$configure+$middle)
[FrameProbe]::Run()
[ServicesProbe]::Run()
$ctor=Method $app 'public App()'
if($ctor.Contains('Locator.Configure(') -or $ctor.Contains('new ViewModelLocator()')){throw 'Services still initialize before window'}
$foreground=Method $app 'public override async Task OnInitializeAsync(IActivatedEventArgs args)'
if($foreground.IndexOf('await StartupFrameGate.ShowAsync') -gt $foreground.IndexOf('EnsureServicesConfigured();')){throw 'Services precede first frame'}
if($foreground.IndexOf('EnsureServicesConfigured();') -gt $foreground.IndexOf('Theme.Current.Initialize();') -or $foreground.IndexOf('Theme.Current.Initialize();') -gt $foreground.IndexOf('await clientInitialization')){throw 'Theme application must overlap native client startup after the splash frame and finish before account navigation.'}
$windowCreated=Method $app 'protected override void OnWindowCreated(WindowCreatedEventArgs args)'
if($windowCreated.Contains('Theme.Current.Initialize();')){throw 'Theme palette application is blocking the initial startup frame.'}
$windowCreated=Method $app 'protected override void OnWindowCreated(WindowCreatedEventArgs args)'
if($windowCreated.Contains('Theme.Current.Initialize();')){throw 'Theme palette application is blocking the initial startup frame.'}
$wrapperReady=$windowCreated.IndexOf('base.OnWindowCreated(args);')
$preinitialize=$windowCreated.IndexOf('_servicesInitialization = Task.Run(() =>')
if($wrapperReady -lt 0 -or $preinitialize -lt $wrapperReady -or !$windowCreated.Contains('EnsureServicesConfigured();')){throw 'Services must preinitialize on a worker only after the foreground window wrapper exists.'}
$foreground=Method $app 'public override async Task OnInitializeAsync(IActivatedEventArgs args)'
$frameWait=$foreground.IndexOf('await StartupFrameGate.ShowAsync')
$serviceAwait=$foreground.IndexOf('await _servicesInitialization')
if($frameWait -lt 0 -or $serviceAwait -lt $frameWait){throw 'Foreground startup must show the splash frame before awaiting preinitialized services.'}$background=Method $app 'protected override async void OnBackgroundActivated(BackgroundActivatedEventArgs args)'
if(!$background.Contains('EnsureServicesConfigured();')){throw 'Background services missing'}
'PASS: first-frame gate yields past Rendering; services initialize once on a worker after the foreground wrapper exists and are awaited after the splash frame; background activation path remains.'

