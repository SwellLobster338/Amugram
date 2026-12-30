$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/MasterDetailPanel.cs'))
$start = $source.IndexOf('public static string LastLayoutFailure')
$end = $source.IndexOf('protected override Size MeasureOverride', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Layout diagnostics missing' }
$members = $source.Substring($start, $end - $start)
$stubs = @'
using System;
using System.Collections.Generic;
using Windows.Foundation;
using Windows.UI.Xaml;
namespace Windows.Foundation {
 public struct Size { public double Width,Height; public Size(double w,double h){Width=w;Height=h;} }
 public struct Rect { public double X,Y,Width,Height; public Rect(double x,double y,double w,double h){X=x;Y=y;Width=w;Height=h;} }
}
namespace Windows.UI.Xaml {
 public class DependencyObject { public List<DependencyObject> Children = new List<DependencyObject>(); }
 public class UIElement:DependencyObject {
  public Action MeasureAction; public Action<Rect> ArrangeAction;
  public void Measure(Size size){MeasureAction?.Invoke();}
  public void Arrange(Rect rect){ArrangeAction?.Invoke(rect);}
 }
 public class FrameworkElement:UIElement {
  public string Name; public double ActualWidth,ActualHeight,Width,Height,MinWidth,MinHeight; public Size DesiredSize; public string Visibility="Visible";
 }
}
namespace Windows.UI.Xaml.Media { public static class VisualTreeHelper {
 public static int GetChildrenCount(DependencyObject e){return e.Children.Count;}
 public static DependencyObject GetChild(DependencyObject e,int index){return e.Children[index];}
} }
public class LayoutProbe {
'@
$test = @'
 public static void Run(){
  var native = new System.Runtime.InteropServices.COMException("native failure",unchecked((int)0x80004005));
  var root = new FrameworkElement {Name="ScrollingHost",Width=320,Height=480};
  for(int i=0;i<100;i++) root.Children.Add(new FrameworkElement{Name="tile"+i});
  root.MeasureAction = () => {throw native;};
  try {MeasureChild(root,new Size(320,480),"detail.Measure");throw new Exception("Failure swallowed");}
  catch(System.Runtime.InteropServices.COMException ex){if(!ReferenceEquals(ex,native))throw new Exception("Original exception replaced");}
  if(!LastLayoutFailure.Contains("detail.Measure available=320x480") || !LastLayoutFailure.Contains("name=ScrollingHost"))throw new Exception("Failure boundary missing");
  if(LastLayoutFailure.Contains("name=tile59"))throw new Exception("Tree size unbounded");
  root.ArrangeAction = slot => {if(slot.Width!=320 || slot.Height!=0 || slot.Y!=500)throw new Exception("Invalid clipped slot");};
  ArrangeChild(root,new Rect(0,500,320,-20),"detail.Arrange");
  root.ArrangeAction = slot => {throw native;};
  try {ArrangeChild(root,new Rect(0,50,320,480),"detail.Arrange");throw new Exception("Arrange failure swallowed");}
  catch(System.Runtime.InteropServices.COMException ex){if(!ReferenceEquals(ex,native))throw new Exception("Arrange exception replaced");}
  if(!LastLayoutFailure.Contains("detail.Arrange origin=0,50 available=320x480"))throw new Exception("Arrange boundary missing");
  for(int i=0;i<100;i++)RecordLayoutFailure("repeat",root,new Size(320,480));
  if(LastLayoutFailure.Length>20000)throw new Exception("Report unbounded");
 }
}
'@
Add-Type -TypeDefinition ($stubs + $members + $test)
[LayoutProbe]::Run()
'PASS: Measure/Arrange failures preserved; negative slot clipped; boundaries captured; report bounded.'
