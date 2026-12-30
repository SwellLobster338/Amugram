$ErrorActionPreference = 'Stop'
# Exercise the actual margin algorithm without invoking unavailable phone UI APIs.
$stubs = @'
using System;
using System.Collections.Generic;
namespace Windows.Foundation { public struct Size {} }
namespace Windows.UI.Xaml {
 public enum Visibility { Visible, Collapsed }
 public struct Thickness {
  public double Left, Top, Right, Bottom;
  public Thickness(double l,double t,double r,double b) {Left=l;Top=t;Right=r;Bottom=b;}
 }
 public class UIElement {}
 public class FrameworkElement : UIElement {
  private Thickness margin; public int Writes;
  public Thickness Margin { get { return margin; } set { margin=value; Writes++; } }
  public Visibility Visibility {get;set;}
 }
}
namespace Windows.UI.Xaml.Controls {
 public enum Orientation { Vertical, Horizontal }
 public class StackPanel : Windows.UI.Xaml.FrameworkElement {
  public List<Windows.UI.Xaml.UIElement> Children = new List<Windows.UI.Xaml.UIElement>();
  public Orientation Orientation {get;set;}
  public void InvalidateMeasure() {}
  protected virtual Windows.Foundation.Size MeasureOverride(Windows.Foundation.Size size) {return size;}
 }
}
'@
$runner = @'
public class PanelProbe : Amugram.Controls.MobileStackPanel {
 public void Measure() { MeasureOverride(new Windows.Foundation.Size()); }
}
public static class PanelChecks {
 private static void Require(bool condition,string message) {if(!condition)throw new System.Exception(message);}
 public static void Run() {
  var panel=new PanelProbe {ItemSpacing=10};
  var first=new Windows.UI.Xaml.FrameworkElement {Margin=new Windows.UI.Xaml.Thickness(1,2,3,4)};
  var last=new Windows.UI.Xaml.FrameworkElement {Margin=new Windows.UI.Xaml.Thickness(5,6,7,8)};
  panel.Children.Add(first); panel.Children.Add(last); panel.Measure();
  Require(first.Margin.Bottom==14 && last.Margin.Bottom==8,"Vertical spacing / last child");
  var writes=first.Writes; panel.Measure(); panel.Measure();
  Require(first.Writes==writes,"Repeated measurement changes margins or accumulates spacing");
  last.Visibility=Windows.UI.Xaml.Visibility.Collapsed; panel.Measure();
  Require(first.Margin.Bottom==4,"Collapsed last child leaves trailing gap");
  last.Visibility=Windows.UI.Xaml.Visibility.Visible;
  panel.Orientation=Windows.UI.Xaml.Controls.Orientation.Horizontal; panel.Measure();
  Require(first.Margin.Bottom==4 && first.Margin.Right==13,"Orientation change");
  first.Margin=new Windows.UI.Xaml.Thickness(2,3,20,5); panel.Measure();
  Require(first.Margin.Right==30,"External margin update");
  panel.Children.Remove(last); panel.Measure();
  Require(first.Margin.Right==20,"Removed child leaves trailing gap");
  panel.Children.Add(last); panel.ItemSpacing=0; panel.Measure();
  Require(first.Margin.Right==20,"Zero spacing");
 }
}
'@
$source = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Controls/MobileStackPanel.cs') -Raw
# C# using directives must precede the stub namespaces.
$source = $source -replace '(?m)^using [^;]+;\r?\n',''
Add-Type -TypeDefinition ("using System.Runtime.CompilerServices; using Windows.Foundation; using Windows.UI.Xaml; using Windows.UI.Xaml.Controls;`n" + $stubs + $source + $runner)
[PanelChecks]::Run()
'PASS: actual MobileStackPanel margin algorithm: stable remeasure, collapsed/removed children, orientation, external margins, zero spacing.'
