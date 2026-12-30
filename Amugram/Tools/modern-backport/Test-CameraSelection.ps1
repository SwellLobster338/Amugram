$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Services/CallsService.cs'))
$start = $source.IndexOf('                    var front = devices.FirstOrDefault')
$end = $source.IndexOf('                    completion.TrySetResult("OK");', $start)
$selection = $source.Substring($start, $end-$start)
function Read-Method($name) {
    $start = $source.IndexOf('        private static bool ' + $name)
    $open = $source.IndexOf('{', $start)
    $depth=1; $end=$open+1
    while($depth -gt 0) { if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++ }
    $source.Substring($start,$end-$start)
}
$stubs=@'
using System;using System.Linq;using System.Collections.Generic;
namespace Windows.Devices.Enumeration { public enum Panel { Unknown,Front,Back } }
public class Enclosure { public Windows.Devices.Enumeration.Panel Panel; }
public class Camera { public string Id; public string Name; public Enclosure EnclosureLocation; }
public class CameraSelection {
 string _groupVideoFrontDeviceId, _groupVideoBackDeviceId, _groupVideoDeviceId;
 bool _groupVideoUsingFront;
 List<string> _groupVideoDeviceIds = new List<string>(); object _groupControllerLock=new object();
 void TraceCall(string value) {}
 public string Front => _groupVideoFrontDeviceId;
 public string Back => _groupVideoBackDeviceId;
 public string Selected => _groupVideoDeviceId;
 public bool IsFront => _groupVideoUsingFront;
 public void Select(List<Camera> devices) {
'@
Add-Type ($stubs + $selection + "}`n" + (Read-Method 'CameraNameLooksFront') + (Read-Method 'CameraNameLooksBack') + "`n}")
function Select-Cameras($cameras) {
 $list=[Collections.Generic.List[Camera]]::new();foreach($camera in $cameras){$list.Add($camera)}
 $result=[CameraSelection]::new();$result.Select($list);return $result
}
$rear=[Camera]::new();$rear.Id='rear';$rear.Name='Camera';$rear.EnclosureLocation=[Enclosure]::new();$rear.EnclosureLocation.Panel='Back'
$r=Select-Cameras @($rear);if($r.Front -ne '' -or $r.IsFront -or $r.Selected -ne 'rear'){throw 'Single rear camera misclassified'}
$unknown=[Camera]::new();$unknown.Id='unknown';$unknown.Name='Camera'
$r=Select-Cameras @($unknown);if($r.IsFront -or $r.Front -ne '' -or $r.Back -ne 'unknown'){throw 'Single unlabelled camera misclassified'}
$front=[Camera]::new();$front.Id='front';$front.Name='Front camera';$front.EnclosureLocation=[Enclosure]::new();$front.EnclosureLocation.Panel='Front'
$r=Select-Cameras @($front);if(!$r.IsFront -or $r.Back -ne ''){throw 'Single front camera misclassified'}
$r=Select-Cameras @($front,$rear);if(!$r.IsFront -or $r.Front -eq $r.Back){throw 'Two labelled cameras not distinct'}
$r=Select-Cameras @($front,$unknown);if($r.Back -ne 'unknown' -or $r.Selected -ne 'front'){throw 'Unlabelled rear fallback duplicates front'}
Write-Output 'PASS: single rear/unlabelled/front cameras and distinct dual-camera fallbacks from actual selection source.'
