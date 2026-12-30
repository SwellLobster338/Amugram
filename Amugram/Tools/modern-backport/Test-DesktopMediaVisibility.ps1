$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/DesktopMediaVisibility.cs'))
$source = $source.Substring($source.IndexOf('namespace Amugram.Common'))
$inline = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/InlineEmojiPlayback.cs'))
$start = $inline.IndexOf('internal static bool IntersectsViewport(')
$end = $inline.IndexOf(';', $start) + 1
$math = $inline.Substring($start, $end - $start)
$probe = @'
using System;using Windows.Foundation;using Windows.UI.Xaml;using Windows.UI.Xaml.Media;
namespace Windows.Foundation { public struct Rect { public double X,Y,Width,Height;public Rect(double x,double y,double width,double height){X=x;Y=y;Width=width;Height=height;} } }
namespace Windows.UI.Xaml {
 public enum Visibility{Visible,Collapsed}public class DependencyObject{public DependencyObject Parent;}
 public class UIElement:DependencyObject{public Visibility Visibility;public double Opacity=1;}
 public class FrameworkElement:UIElement{public double ActualWidth=80,ActualHeight=80,X=20,Y=20;public bool Detached;public Transform TransformToVisual(UIElement root){if(Detached)throw new ArgumentException("Detached view");return new Transform{Owner=this};}}
 public class Transform{public FrameworkElement Owner;public Rect TransformBounds(Rect input)=>new Rect(Owner.X,Owner.Y,input.Width,input.Height);}
 public class Window{public static Window Current;public bool Visible=true;public UIElement Content=new UIElement();public Rect Bounds=new Rect(0,0,400,800);}
}
namespace Windows.UI.Xaml.Controls.Primitives{public class Popup{public bool IsOpen;public Windows.UI.Xaml.UIElement Child;}}
namespace Windows.UI.Xaml.Media{public static class VisualTreeHelper{public static System.Collections.Generic.List<Windows.UI.Xaml.Controls.Primitives.Popup> Popups=new System.Collections.Generic.List<Windows.UI.Xaml.Controls.Primitives.Popup>();public static System.Collections.Generic.IEnumerable<Windows.UI.Xaml.Controls.Primitives.Popup> GetOpenPopups(Window window)=>Popups;public static DependencyObject GetParent(DependencyObject value)=>value.Parent;}}
namespace Amugram.Controls{internal static class InlineEmojiPlayback{MATH}}
SOURCE
public static class Probe{
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static void Run(){
  var view=new FrameworkElement();Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"View runs without a window");Window.Current=new Window();
  Check(Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Visible row rejected");
  Window.Current.Visible=false;Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Hidden window resumes media");Window.Current.Visible=true;
  var parent=new UIElement{Visibility=Visibility.Collapsed};view.Parent=parent;Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Collapsed drawer resumes media");
  parent.Visibility=Visibility.Visible;parent.Opacity=0;Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Transparent hidden section resumes media");parent.Opacity=1;
  view.X=450;Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Off-screen pivot resumes media");view.X=-40;Check(Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Partially visible list rejected");
  view.ActualWidth=0;Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Unmeasured view resumes media");view.ActualWidth=80;
  view.Detached=true;Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Detached recycled view resumes media");
  var popup=new Windows.UI.Xaml.Controls.Primitives.Popup{IsOpen=true,Child=parent};VisualTreeHelper.Popups.Add(popup);
  Check(Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Live popup with a separate visual root rejected");popup.IsOpen=false;
  Check(!Amugram.Common.DesktopMediaVisibility.IsVisible(view),"Closed popup resumes a retained drawer");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('MATH', $math).Replace('SOURCE', $source)
[Probe]::Run()
'PASS: production visibility gate rejects hidden windows/ancestors, off-screen pivots, unmeasured and recycled views while allowing visible portions. No Windows UI was launched.'
