$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml.cs'))
function Read-Method([string]$signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing $signature" }
    $body = $source.IndexOf('{', $start); $depth = 0
    for ($i=$body; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        if ($source[$i] -eq '}' -and --$depth -eq 0) { return $source.Substring($start, $i-$start+1) }
    }
    throw 'Unbalanced method'
}
$measure = Read-Method 'protected override Size MeasureOverride'
$resize = Read-Method 'private void UpdateSharedMediaHeight'
$xaml = [xml][IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml'))
$shared = $xaml.SelectSingleNode('//*[local-name()="ChatSharedMediaView"]')
if ([double]$shared.Height -le 40 -or [double]$shared.MinHeight -le 40) { throw 'Initial Pivot viewport must exceed the 40px header' }
$stub = @'
using System;
public struct Size {public double Width,Height; public Size(double w,double h){Width=w;Height=h;}}
public class Element {public double Height=64;}
public class HostedPage {
 public Action BeforeNativeMeasure;
 protected virtual Size MeasureOverride(Size size){BeforeNativeMeasure?.Invoke();return size;}
}
public class ProfileProbe:HostedPage {
 public Element SharedMedia=new Element();
'@
$checks = @'
 public static void Run(){
  var page=new ProfileProbe();
  page.SharedMedia.Height=0; // State captured by the .139 phone crash log.
  page.BeforeNativeMeasure=()=>{if(page.SharedMedia.Height<=40)throw new Exception("Pivot received zero viewport");};
  page.MeasureOverride(new Size(480,733.3333));
  if(Math.Abs(page.SharedMedia.Height-717.3333)>0.001)throw new Exception("Viewport not initialized before Measure");
  page.MeasureOverride(new Size(480,0));
  if(page.SharedMedia.Height!=64)throw new Exception("Transient zero height unsafe");
  page.MeasureOverride(new Size(480,double.PositiveInfinity));
  page.MeasureOverride(new Size(480,double.NaN));
  if(page.SharedMedia.Height!=64)throw new Exception("Unbounded input changed height");
  page.MeasureOverride(new Size(480,400));
  if(page.SharedMedia.Height!=384)throw new Exception("Resize failed");
 }
}
'@
Add-Type -TypeDefinition ($stub+$measure+$resize+$checks)
[ProfileProbe]::Run()
'PASS: initial XAML viewport; viewport established before native Measure; zero/unbounded sizes; resize.'
