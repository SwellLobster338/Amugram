$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$diag = [IO.File]::ReadAllText((Join-Path $root 'Common/StartupDiagnostics.cs'))
# Windows PowerShell Add-Type uses the inbox compiler, which predates C# 7.
# Lower this single unrelated declaration in the extracted probe so the test
# exercises the production logic on both Windows PowerShell and newer SDKs.
$diag = $diag.Replace('Counts.TryGetValue(stage, out var count);', 'int count; Counts.TryGetValue(stage, out count);')
$diag = $diag.Replace('if (System.Threading.Interlocked.Increment(ref _samples) >= MaxSamples) _monitor?.Dispose();', 'if (System.Threading.Interlocked.Increment(ref _samples) >= MaxSamples && _monitor != null) _monitor.Dispose();')
$diag = $diag.Replace('runtime = RuntimeState?.Invoke();', 'runtime = RuntimeState == null ? null : RuntimeState();')
$diag = $diag.Replace('exception?.GetType().Name', '(exception == null ? null : exception.GetType().Name)')
$locale = [IO.File]::ReadAllText((Join-Path $root 'Services/LocaleService.cs'))
function Method([string]$text, [string]$signature) {
 $start=$text.IndexOf($signature); if($start -lt 0){throw "Missing: $signature"}
 $open=$text.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($text[$end] -eq '{'){$depth++};if($text[$end] -eq '}'){$depth--};$end++}
 $text.Substring($start,$end-$start)
}
$methods=(Method $locale 'private ConcurrentDictionary<string, string> GetLanguagePack(string key)')+"`n"+(Method $locale 'private string GetValue(string value)')
$folder=Join-Path $PSScriptRoot '../../_chat_archives/startup-test'
[IO.Directory]::CreateDirectory($folder)|Out-Null
$stubs=@'
namespace Windows.ApplicationModel {
 public class Package {public static Package Current=new Package();public Identity Id=new Identity();}
 public class Identity {public VersionInfo Version=new VersionInfo();}
 public class VersionInfo {public int Major=26,Minor=10,Build=6012,Revision=170;}
}
namespace Windows.Storage {
 public class ApplicationData {public static ApplicationData Current=new ApplicationData();public Folder LocalFolder=new Folder();}
 public class Folder {public string Path;}
}
namespace Windows.System {public static class MemoryManager {public static ulong AppMemoryUsage=123,AppMemoryUsageLimit=456;}}
namespace Windows.System.Profile {
 public static class AnalyticsInfo {public static Info VersionInfo=new Info();}
 public class Info {public string DeviceFamilyVersion="15063";}
}
namespace Amugram.Common {
 public static class StartupProbe {
  public static void Run(string folder){
   Windows.Storage.ApplicationData.Current.LocalFolder.Path=folder;
   System.IO.File.WriteAllText(System.IO.Path.Combine(folder,"PortStartup.txt"),"previous launch");
   StartupDiagnostics.Begin();
   if(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"PortStartupPrevious.txt"))!="previous launch")throw new System.Exception("Previous trace lost");
   StartupDiagnostics.Stage("Locator.create");
   StartupDiagnostics.Failure(new System.InvalidOperationException("probe"),"App.constructor");
   var report=System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"PortLastUnhandled.txt"));
   if(!report.Contains("Locator.create")||!report.Contains("App.constructor")||!report.Contains("123/456")||!report.Contains("probe"))throw new System.Exception("Incomplete error");
   StartupDiagnostics.Begin();
   if(System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"PortStartupPrevious.txt"))!="previous launch")throw new System.Exception("Begin rotated twice in one process");
   StartupDiagnostics.RuntimeState=()=>"probe counts";
   StartupDiagnostics.UiPulse();
   System.Threading.Thread.Sleep(2200);
   var trace=System.IO.File.ReadAllText(System.IO.Path.Combine(folder,"PortStartup.txt"));
   if(!trace.Contains("runtime=probe counts"))throw new System.Exception("Runtime counters missing");
   if(!trace.Contains("heartbeat stage=Locator.create uiGapMs="))throw new System.Exception("Background heartbeat absent while UI stopped");
   System.Threading.Tasks.Parallel.For(0,10000,i=>StartupDiagnostics.Stage("sample"));
   System.Threading.Thread.Sleep(200);
   if(new System.IO.FileInfo(System.IO.Path.Combine(folder,"PortStartup.txt")).Length>262200)throw new System.Exception("Unbounded trace");
   System.IO.File.Delete(System.IO.Path.Combine(folder,"PortStartup.txt"));
   Windows.Storage.ApplicationData.Current.LocalFolder.Path=System.IO.Path.Combine(folder,"missing","child");
   StartupDiagnostics.Begin();StartupDiagnostics.Stage("unwritable");StartupDiagnostics.Sample();StartupDiagnostics.Failure(new System.Exception("io"),"test");
  }
 }
}
public class LocaleProbe {
 private readonly System.Collections.Concurrent.ConcurrentDictionary<string,System.Collections.Concurrent.ConcurrentDictionary<string,string>> _languagePack=new System.Collections.Concurrent.ConcurrentDictionary<string,System.Collections.Concurrent.ConcurrentDictionary<string,string>>();
'@
$end=@'
 public static void Run(){
  var probe=new LocaleProbe();var first=probe.GetLanguagePack("id");
  System.Threading.Tasks.Parallel.For(0,10000,i=>{
   var current=probe.GetLanguagePack("id");
   if(!object.ReferenceEquals(first,current))throw new Exception("Cache replaced under readers");
   current["key"+i]=i.ToString();
  });
  if(first.Count!=10000)throw new Exception("Lost translations");
  if(probe.GetValue(null)!=""||probe.GetValue("%s")!="{0}"||probe.GetValue("%2$s")!="{1}")throw new Exception("Invalid nullable/format translation");
 }
}
'@
Add-Type -TypeDefinition ("using System.Collections.Concurrent;`n"+$diag+$stubs+$methods+$end)
[Amugram.Common.StartupProbe]::Run([IO.Path]::GetFullPath($folder))
[LocaleProbe]::Run()
$app=[IO.File]::ReadAllText((Join-Path $root 'App.xaml.cs'))
if($app.IndexOf('UnhandledException += (s, args) =>') -gt $app.IndexOf('Locator = new ViewModelLocator()')){throw 'Handler too late'}
if($app.Contains('Locator { get; } = new ViewModelLocator()')){throw 'Locator before handler'}
'PASS: early error saved; previous trace retained; diagnostics bounded; IO failures harmless; 10000 parallel translations retained; null supported; handler precedes services.'
if (-not $diag.Contains('private const long MaxBytes = 262144;')) { throw 'Startup trace must retain a bounded 256-KiB window for delayed Mini App reproductions.' }


$entry=[IO.File]::ReadAllText((Join-Path $root 'Program.cs'))
if($entry.IndexOf('StartupDiagnostics.Begin();') -gt $entry.IndexOf('Application.Start(')){throw 'Logging begins after XAML startup'}
$project=[IO.File]::ReadAllText((Join-Path $root 'Amugram.csproj'))
if(!$project.Contains('DISABLE_XAML_GENERATED_MAIN') -or !$project.Contains('Compile Include="Program.cs"')){throw 'Custom entry point not connected'}
$proto=[IO.File]::ReadAllText((Join-Path $root 'Services/ProtoService.cs'))
$core=Method $proto 'private void InitializeCore(bool online)'
if($core.IndexOf('EnsureClientRunStarted();') -gt $core.IndexOf('_client = Client.Create(this);')){throw 'TDLib receive loop starts after client creation'}
if($core.IndexOf('_client = Client.Create(this);') -gt $core.IndexOf('Task.Run(() =>')){throw 'Synchronous logger setup blocks client creation'}
if($core.IndexOf('InitializeDiagnostics();') -lt $core.IndexOf('Task.Run(() =>')){throw 'Native logger setup is not deferred to a worker'}
'PASS: journal begins before Application.Start; no second rotation; background heartbeat survives absent UI pulses; client receive loop precedes client creation and native logging runs asynchronously after it.'
