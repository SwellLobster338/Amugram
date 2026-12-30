$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/CallsService.cs'))
$start = $source.IndexOf('        private async Task SelectCallAudioOutputAsync(')
$open = $source.IndexOf('{', $start)
$depth = 1; $end = $open + 1
while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
$method = $source.Substring($start, $end - $start).Replace('private async Task SelectCallAudioOutputAsync', 'public async Task SelectCallAudioOutputAsync')
function Read-SourceBlock([string]$signature) {
 $start=$source.IndexOf($signature); if($start -lt 0){throw "Missing $signature"}
 $open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 return $source.Substring($start,$end-$start).Replace('private ', 'public ')
}
$outputType=Read-SourceBlock '        private sealed class CallAudioOutput'
$classify=Read-SourceBlock '        private static AudioRoutingEndpoint? ClassifyCallAudioDevice('
$enumerate=Read-SourceBlock '        private async Task<List<CallAudioOutput>> GetCallAudioOutputsAsync('
$stubs = @'
using System; using System.Linq; using System.Collections.Generic; using System.Threading.Tasks;
public enum AudioRoutingEndpoint { Default, Earpiece, Speakerphone, Bluetooth }
public enum AudioDeviceRole { Default, Communications }
public static class MediaDevice {
 public static string Speaker = "speaker-guid", Phone = "earpiece-guid";
 // Reproduce the phone bug: both default roles report the loudspeaker.
 public static string GetDefaultAudioRenderId(AudioDeviceRole role) { return Speaker; }
 public static string GetAudioRenderSelector() { return "render"; }
}
public class DeviceInformation {
 public string Name, Id; public bool IsEnabled = true;
 public static List<DeviceInformation> Devices = new List<DeviceInformation>();
 public static Task<List<DeviceInformation>> FindAllAsync(string selector) { return Task.FromResult(Devices); }
}
public static class StartupDiagnostics { public static List<string> Logs = new List<string>(); public static void Trace(string s) { Logs.Add(s); } }
public class AudioRoutingManager {
 public AudioRoutingEndpoint Route; public List<string> Operations = new List<string>();
 public void SetAudioEndpoint(AudioRoutingEndpoint r) { Route = r; Operations.Add("route:" + r); }
 public AudioRoutingEndpoint GetAudioEndpoint() { return Route; }
}
public class RouteFixture {
 readonly System.Threading.SemaphoreSlim _audioRouteGate = new System.Threading.SemaphoreSlim(1,1);
 public AudioRoutingEndpoint _callAudioRoute; public event EventHandler CallAudioOutputChanged;
 public AudioRoutingManager Manager = new AudioRoutingManager(); public string Output = "old";
 public string CurrentAudioOutput { get { return Output; } set { Output = value; Manager.Operations.Add("output:" + value); } }
'@
Add-Type ($stubs + $outputType + $classify + $enumerate + $method + "`n}")
$r = [RouteFixture]::new()
foreach($spec in @(@('Speakers (QCAUD Driver)','speaker-guid'),@('Internal Handset Speaker (QCAUD Driver)','earpiece-guid'))) {
 $d=[DeviceInformation]::new();$d.Name=$spec[0];$d.Id=$spec[1];[DeviceInformation]::Devices.Add($d)
}
$outputs=$r.GetCallAudioOutputsAsync().GetAwaiter().GetResult()
if($outputs.Count -ne 2 -or $outputs[0].Route -ne 'Earpiece' -or $outputs[0].Id -ne 'earpiece-guid' -or $outputs[1].Id -ne 'speaker-guid') { throw 'Visible route names map to wrong Qualcomm devices' }
$null=$r.SelectCallAudioOutputAsync($r.Manager, $outputs[0].Route, $outputs[0].Id).GetAwaiter().GetResult()
if ($r.Output -ne 'earpiece-guid' -or ($r.Manager.Operations -join ',') -ne 'output:earpiece-guid') { throw 'Earpiece ID replaced by wrong system default or overridden by system route' }
$null=$r.SelectCallAudioOutputAsync($r.Manager, $outputs[1].Route, $outputs[1].Id).GetAwaiter().GetResult()
if ($r.Output -ne 'speaker-guid') { throw 'Speaker did not select media endpoint' }
$null=$r.SelectCallAudioOutputAsync($r.Manager, $null, 'oem-receiver-guid').GetAwaiter().GetResult()
if ($r.Output -ne 'oem-receiver-guid') { throw 'Direct driver endpoint was ignored' }
$null=$r.SelectCallAudioOutputAsync($r.Manager, [AudioRoutingEndpoint]::Earpiece, '').GetAwaiter().GetResult()
if ($r.Output -ne 'oem-receiver-guid') { throw 'Missing endpoint reset a working device to zero' }
[MediaDevice]::Phone = 'earpiece-guid'
$first = $r.SelectCallAudioOutputAsync($r.Manager, [AudioRoutingEndpoint]::Earpiece, 'earpiece-guid')
$second = $r.SelectCallAudioOutputAsync($r.Manager, [AudioRoutingEndpoint]::Speakerphone, 'speaker-guid')
$null=[Threading.Tasks.Task]::WhenAll($first, $second).GetAwaiter().GetResult()
if ($r.Output -ne 'speaker-guid') { throw 'Rapid route choices were applied out of order' }
if([RouteFixture]::ClassifyCallAudioDevice('Bluetooth Headset') -ne 'Bluetooth' -or
 [RouteFixture]::ClassifyCallAudioDevice('Headphones') -ne 'Default' -or
 [RouteFixture]::ClassifyCallAudioDevice('Разговорный динамик') -ne 'Earpiece') {throw 'Headset/Bluetooth/receiver classification incorrect'}
[DeviceInformation]::Devices.Reverse()
$outputs=$r.GetCallAudioOutputsAsync().GetAwaiter().GetResult()
if($outputs[0].Id -ne 'earpiece-guid'){throw 'Classification depends on driver enumeration order'}

$view = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/VoIPPage.xaml.cs'))
$guards = ''
foreach ($name in @('EnsureLocalVideoOutput', 'EnsureRemoteVideoOutput')) {
 $start = $view.IndexOf('        private void ' + $name + '()')
 $end = $view.IndexOf('            try', $start)
 $guards += $view.Substring($start, $end - $start) + "Count++; }`n"
}
# Compile the actual guards against a legacy page with no FrameworkElement.IsLoaded.
Add-Type (@'
public class LegacyPreviewFixture {
 public bool _disposed, _viewLoaded, _privateLocalVideoEnabled, _privateRemoteVideoActive;
 public object _privateLocalVideoSink, _privateRemoteVideoSink; public int Count;
 public void Ensure() { EnsureLocalVideoOutput(); EnsureRemoteVideoOutput(); }
'@ + $guards + "`n}")
$p = [LegacyPreviewFixture]::new(); $p._privateLocalVideoEnabled = $true; $p._privateRemoteVideoActive = $true
$p.Ensure(); if ($p.Count -ne 0) { throw 'Video surface created before Loaded' }
$p._viewLoaded = $true; $p.Ensure(); if ($p.Count -ne 2) { throw 'Video surfaces not created when loaded' }
$p._viewLoaded = $false; $p.Ensure(); if ($p.Count -ne 2) { throw 'Video surfaces created after Unloaded' }
$p._viewLoaded = $true; $p._disposed = $true; $p.Ensure(); if ($p.Count -ne 2) { throw 'Disposed page created surfaces' }
if ($view -notmatch 'OnLoaded[^{}]*\{\s*_viewLoaded = true;' -or $view -notmatch 'OnUnloaded[^{}]*\{\s*_viewLoaded = false;') { throw 'Loaded/Unloaded flags missing' }
Write-Output 'PASS: Qualcomm friendly route IDs despite wrong default roles; headset/Bluetooth; reordered devices; legacy preview lifecycle; no system route override.'
