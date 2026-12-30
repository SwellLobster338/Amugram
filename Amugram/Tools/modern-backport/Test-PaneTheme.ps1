$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/NavigationView.cs'))
$start=$source.IndexOf('internal void RefreshPaneTheme(');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$stub=@'
using System;using System.Collections.Generic;
namespace Windows.UI.Xaml.Media {public class Brush{}}
enum ElementTheme{Default,Light,Dark}
class FrameworkElement{public ElementTheme RequestedTheme;}
class Border{public Windows.UI.Xaml.Media.Brush Background;}
class ResourceDictionary:Dictionary<string,object>{public Dictionary<string,object> ThemeDictionaries=new Dictionary<string,object>();}
class Application{public static Application Current=new Application();public ResourceDictionary Resources=new ResourceDictionary();}
namespace Services{static class SettingsService{public static Settings Current=new Settings();}class Settings{public Appearance Appearance=new Appearance();}class Appearance{public ElementTheme GetCalculatedElementTheme()=>ElementTheme.Dark;}}
public class Probe{
 FrameworkElement PaneContentGrid=new FrameworkElement();object PaneFooter=new FrameworkElement();Border PaneBodyBackground=new Border();
'@
$checks=@'
 public static void Run(){var p=new Probe();foreach(var theme in new[]{ElementTheme.Dark,ElementTheme.Light}){var brush=new Windows.UI.Xaml.Media.Brush();Application.Current.Resources.ThemeDictionaries[theme==ElementTheme.Dark?"Default":"Light"]=new ResourceDictionary{{"AppBackgroundBrush",brush}};
 p.RefreshPaneTheme(theme);if(p.PaneContentGrid.RequestedTheme!=theme||((FrameworkElement)p.PaneFooter).RequestedTheme!=theme||!ReferenceEquals(p.PaneBodyBackground.Background,brush))throw new Exception("Detached pane kept mixed theme");}
 p.RefreshPaneTheme(ElementTheme.Default);if(p.PaneContentGrid.RequestedTheme!=ElementTheme.Dark)throw new Exception("System dark resolved as light");
 p.PaneContentGrid=null;p.PaneFooter=null;p.PaneBodyBackground=null;p.RefreshPaneTheme(ElementTheme.Dark);
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$checks)
[Probe]::Run()
'PASS: actual pane refresh updates detached content/footer and application background for both themes; tolerates an unapplied template.'
