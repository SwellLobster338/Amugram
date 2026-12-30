$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = [IO.File]::ReadAllText((Join-Path $root 'Views/Host/RootPage.xaml.cs'))
$start = $source.IndexOf('        private bool IsStartupContentReady(')
$end = $source.IndexOf('        public void UpdateComponent()', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Startup methods missing' }
$methods = $source.Substring($start, $end - $start)
$prefix = @'
using System;
public enum Visibility { Visible, Collapsed }
public delegate void RoutedEventHandler(object sender, EventArgs args);
public class FrameworkElement {
 public double ActualWidth, ActualHeight;
 public event RoutedEventHandler Loaded;
 public void Show() { ActualWidth=320; ActualHeight=480; Loaded?.Invoke(this, EventArgs.Empty); }
}
public class BlankPage: FrameworkElement {}
public class Frame { public object Content; }
public class Nav { public Frame Frame = new Frame(); }
public class Overlay { public Visibility Visibility; }
public static class StartupDiagnostics { public static int Frames; public static void Stage(string s){Frames++;} }
public class StartupProbe {
 private Nav _navigationService = new Nav();
 private Overlay StartupOverlay = new Overlay();
 public void Mount(FrameworkElement p) { _navigationService.Frame.Content=p; WaitForStartupContent(p); }
 public void Poll(FrameworkElement p) { if(IsStartupContentReady(p)) HideStartupOverlay(); }
 public bool Hidden { get { return StartupOverlay.Visibility==Visibility.Collapsed; } }
'@
$suffix = @'
 public static void Run() {
  var probe=new StartupProbe();
  probe.Mount(null);
  if(probe.Hidden)throw new Exception("Null frame hid overlay");
  var blank=new BlankPage(); blank.Show(); probe.Mount(blank); probe.Poll(blank);
  if(probe.Hidden)throw new Exception("Blank page hid overlay");
  var obsolete=new FrameworkElement();probe.Mount(obsolete);
  var current=new FrameworkElement();probe.Mount(current);
  obsolete.Show();
  if(probe.Hidden)throw new Exception("Obsolete page hid overlay");
  probe.Poll(current);
  if(probe.Hidden)throw new Exception("Unmeasured page hid overlay");
  current.Show();
  if(!probe.Hidden)throw new Exception("Loaded page retained overlay");
  probe.Poll(current);current.Show();
  if(StartupDiagnostics.Frames!=1)throw new Exception("Overlay completed more than once");
  var cached=new FrameworkElement();cached.Show();
  var cachedProbe=new StartupProbe();cachedProbe.Mount(cached);
  if(!cachedProbe.Hidden)throw new Exception("Already loaded page retained overlay");
 }
}
'@
Add-Type -TypeDefinition ($prefix + $methods + $suffix)
[StartupProbe]::Run()
[xml]$login = [IO.File]::ReadAllText((Join-Path $root 'Views/SignIn/SignInPage.xaml'))
foreach ($name in @('Logo1','Logo2')) {
 $logo = $login.SelectSingleNode('//*[local-name()="Border" and @*[local-name()="Name"]="'+$name+'"]')
 if ($null -eq $logo -or $logo.Background -ne '#2AABEE' -or $null -eq $logo.SelectSingleNode('*[local-name()="Path"]')) {throw "Original Telegram login logo missing: $name"}
}
[xml]$hostMarkup = [IO.File]::ReadAllText((Join-Path $root 'Views/Host/RootPage.xaml'))
$overlay = $hostMarkup.SelectSingleNode('//*[local-name()="Grid" and @*[local-name()="Name"]="StartupOverlay"]')
if ($null -eq $overlay.SelectSingleNode('.//*[local-name()="Image" and @Source="/Assets/Logos/SplashScreen.png"]')) {throw 'Root splash does not match application splash'}
Write-Output 'PASS: null, blank, stale and unmeasured pages retain splash; loaded/current and cached pages reveal UI once; login keeps Telegram; startup keeps Amugram.'
