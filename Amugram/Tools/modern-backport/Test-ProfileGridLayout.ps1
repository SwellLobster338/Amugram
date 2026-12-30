$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$source = [IO.File]::ReadAllText((Join-Path $root 'Views/Popups/ProfileMediaGrid.cs'))
$start = $source.IndexOf('_gifts = gifts;')
$end = $source.IndexOf('_grid.ItemsPanel =', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Grid initialization missing' }
$initialization = $source.Substring($start, $end - $start)
$start = $source.IndexOf('private void Resize()'); $body = $source.IndexOf('{', $start); $depth = 0
for ($i = $body; $i -lt $source.Length; ++$i) {
    if ($source[$i] -eq '{') { ++$depth }
    if ($source[$i] -eq '}' -and --$depth -eq 0) { $resize = $source.Substring($start, $i - $start + 1); break }
}
if (!$resize) { throw 'Resize missing' }
$stubs = @'
using System;
public class UIElement {public object Parent;}
public class UserControl:UIElement {
 object _content;
 public object Content {get=>_content;set {
  if(_content is UIElement old && old.Parent==this)old.Parent=null;
  if(value is UIElement next){if(next.Parent!=null&&next.Parent!=this)throw new InvalidOperationException("Element has two parents");next.Parent=this;}
  _content=value;
 }}
}
public class ScrollViewer:UserControl {}
public class StackPanel:UIElement {public Thickness Margin;}
public struct Thickness {public Thickness(double value){}}
public enum HorizontalAlignment {Stretch}
public enum ListViewSelectionMode {None}
public class ItemsWrapGrid {
 double _width=96,_height=120;public int Writes;
 public double ItemWidth {get=>_width;set{if(double.IsNaN(value)||double.IsInfinity(value)||value<=0)throw new Exception("Invalid cell width");_width=value;Writes++;}}
 public double ItemHeight {get=>_height;set{if(double.IsNaN(value)||double.IsInfinity(value)||value<=0)throw new Exception("Invalid cell height");_height=value;Writes++;}}
}
public class GridView:UIElement {
 object _header;public object Header {get=>_header;set{
  if(value is UIElement element){if(element.Parent!=null&&element.Parent!=this)throw new InvalidOperationException("Element has two parents");element.Parent=this;}_header=value;
 }}
 public object ItemsSource;public ListViewSelectionMode SelectionMode;public bool IsItemClickEnabled;
 public Thickness Padding;public HorizontalAlignment HorizontalAlignment;public double ActualWidth;
 public object ItemsPanelRoot=new ItemsWrapGrid();
}
public class ProfileGridLayoutProbe:UserControl {
 StackPanel Panel=new StackPanel();object Tiles=new object();GridView _grid;bool _gifts;bool _catalog=false;
 ScrollViewer Original;
 public ProfileGridLayoutProbe(){Original=new ScrollViewer{Content=Panel};Content=Original;}
 void Initialize(bool gifts,bool catalog=false){
'@
$checks = @'
 }
 static void Check(bool value,string name){if(!value)throw new Exception(name);}
 public static void Run(){
  var bad=new ProfileGridLayoutProbe();
  try{new GridView{Header=bad.Panel};throw new Exception("ownership stub missed original bug");}catch(InvalidOperationException){}
  var probe=new ProfileGridLayoutProbe();probe.Initialize(true);
  Check(probe.Original.Content==null&&probe.Panel.Parent==probe._grid,"header still owned by old scroll viewer");
  probe.Content=probe._grid;Check(probe._grid.Parent==probe,"grid not installed into root");
  var panel=(ItemsWrapGrid)probe._grid.ItemsPanelRoot;
  foreach(var width in new[]{0d,double.NaN,double.PositiveInfinity}){probe._grid.ActualWidth=width;probe.Resize();}
  Check(panel.Writes==0,"transient size changed cell dimensions");
  probe._grid.ActualWidth=360;probe.Resize();Check(panel.ItemWidth==117&&panel.ItemHeight==117,"gift grid sizing");
  var writes=panel.Writes;probe.Resize();Check(panel.Writes==writes,"unchanged resize invalidates layout");
  probe._gifts=false;probe.Resize();Check(panel.ItemHeight==146.25,"story grid sizing");
  probe._grid.ActualWidth=20;probe.Resize();Check(panel.ItemWidth==4&&panel.ItemHeight==5,"small finite viewport");
 }
}
'@
$checkMarker = ' static void Check'
$checkIndex = $checks.IndexOf($checkMarker, [StringComparison]::Ordinal)
if ($checkIndex -lt 0) { throw 'Resize test insertion point missing' }
$checks = $checks.Insert($checkIndex, "`r`n$resize`r`n")
Add-Type -TypeDefinition ($stubs + $initialization + $checks)
[ProfileGridLayoutProbe]::Run()
Write-Output 'PASS: actual grid initialization: single header parent; actual Resize: finite, transient and small sizes, unchanged dimensions'
