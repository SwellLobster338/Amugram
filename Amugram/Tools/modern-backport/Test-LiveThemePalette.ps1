$ErrorActionPreference='Stop'
$app=(Resolve-Path "$PSScriptRoot/../../Amugram").Path
$source=[IO.File]::ReadAllText("$app/Common/Theme.cs")
function Member($name){$start=$source.IndexOf($name);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++};$source.Substring($start,$end-$start)}
$stub=@'
using System;using System.Linq;using System.Collections.Generic;
namespace Windows.UI {public struct Color {public byte A,R,G,B;public static Color FromArgb(byte a,byte r,byte g,byte b){return new Color{A=a,R=r,G=g,B=b};}}public static class Colors{public static Color Transparent{get{return Color.FromArgb(0,0,0,0);}}public static Color White{get{return Color.FromArgb(255,255,255,255);}}public static Color Black{get{return Color.FromArgb(255,0,0,0);}}}}
namespace Windows.UI.Xaml {public enum ElementTheme{Default,Light,Dark}public class ResourceDictionary:Dictionary<object,object>{public Uri Source;public bool RejectWrites;public new object this[object key]{get{return base[key];}set{if(RejectWrites)throw new System.Runtime.InteropServices.COMException("Read-only framework dictionary",unchecked((int)0x800F0902));if(Source!=null)throw new InvalidOperationException("Local values are not allowed in resource dictionary with Source set");base[key]=value;}}public List<ResourceDictionary> MergedDictionaries=new List<ResourceDictionary>();public Dictionary<object,object> ThemeDictionaries=new Dictionary<object,object>();}public class Application{public static Application Current=new Application();public ResourceDictionary Resources=new ResourceDictionary();}}
namespace Windows.UI.Xaml.Media{public class SolidColorBrush{private Windows.UI.Color color;public SolidColorBrush(){}public SolidColorBrush(Windows.UI.Color value){color=value;}public bool RejectChanges;public Windows.UI.Color Color{get{return color;}set{if(RejectChanges)throw new System.Runtime.InteropServices.COMException("Immutable framework brush",unchecked((int)0x800F0902));color=value;}}public double Opacity;}}
namespace Windows.UI.ViewManagement{public enum UIColorType{Accent}public class UISettings{public Windows.UI.Color GetColorValue(UIColorType t){return Windows.UI.Colors.Black;}}}
namespace Windows.ApplicationModel {public class Package{public static Package Current=new Package();public Location InstalledLocation=new Location();}public class Location{public string Path;}}
namespace Amugram.Services{public static class SettingsService{public static Setting Current=new Setting();}public class Setting{public Appearance Appearance=new Appearance();}public class Appearance{public Windows.UI.Xaml.ElementTheme Mode;public Windows.UI.Xaml.ElementTheme GetCalculatedElementTheme(){return Mode;}}}
namespace Amugram.Common{public static class StartupDiagnostics{public static void Trace(string s){}}
public class ThemeProbe:Windows.UI.Xaml.ResourceDictionary{
private readonly List<WeakReference<Windows.UI.Xaml.ResourceDictionary>> _outgoing=new List<WeakReference<Windows.UI.Xaml.ResourceDictionary>>();
private readonly Dictionary<string,SolidColorBrush> _paletteBrushes=new Dictionary<string,SolidColorBrush>();
private static int _externalResourceFailures;
internal ElementTheme AppliedMode { get; private set; }
'@
$test=@'
 public static void Run(string path){
  Windows.ApplicationModel.Package.Current.InstalledLocation.Path=path;
  var resources=Application.Current.Resources;resources.ThemeDictionaries["Default"]=new ResourceDictionary{{"AppBackgroundBrush",new SolidColorBrush()}};resources.ThemeDictionaries["Light"]=new ResourceDictionary{{"AppBackgroundBrush",new SolidColorBrush()}};
  var sourced=new ResourceDictionary();var sourcedBrush=new SolidColorBrush();sourced["ApplicationPageBackgroundThemeBrush"]=sourcedBrush;sourced["SystemBaseHighColor"]=Colors.Black;sourced.Source=new Uri("ms-appx:///Themes/Accent.xaml");resources.MergedDictionaries.Add(sourced);
  var framework=new ResourceDictionary();var frameworkBrush=new SolidColorBrush();framework["ApplicationPageBackgroundThemeBrush"]=frameworkBrush;framework["SystemBaseHighColor"]=Colors.Black;framework["SystemControlTransparentBrush"]=frameworkBrush;framework["ListViewItemBackground"]=frameworkBrush;framework["SystemControlDisabledChromeDisabledLowBrush"]=frameworkBrush;framework.RejectWrites=true;resources.MergedDictionaries.Add(framework);
  var frozen=new ResourceDictionary();var frozenBrush=new SolidColorBrush{Color=Colors.Black,RejectChanges=true};frozen["PageHeaderForegroundBrush"]=frozenBrush;frozen.RejectWrites=true;resources.MergedDictionaries.Add(frozen);
  foreach(bool system in new[]{false,true})foreach(bool dark in new[]{false,true}){
   var resolved=ThemePalette.Resolve(dark,system,new Dictionary<string,Color>{{"SystemAccentColor",Colors.Black}});
   if(resolved.Count<1100)throw new Exception("Incomplete palette: "+resolved.Count);
   if(!resolved["SystemBaseHighColor"].Color.Equals(dark?Colors.White:Colors.Black))throw new Exception("Contrast color wrong");
  }
  var t=new ThemeProbe();SettingsService.Current.Appearance.Mode=ElementTheme.Light;t.ApplyPalette(null,false);
  var foreground=(SolidColorBrush)t["PageHeaderForegroundBrush"];var background=(SolidColorBrush)t["ApplicationPageBackgroundThemeBrush"];var light=background.Color;
  SettingsService.Current.Appearance.Mode=ElementTheme.Dark;t.ApplyPalette(null,false);
  if(!ReferenceEquals(foreground,t["PageHeaderForegroundBrush"])||!foreground.Color.Equals(Colors.White)||background.Color.Equals(light))throw new Exception("Live brushes were replaced or kept old colors");
  if(!frozenBrush.Color.Equals(Colors.Black)||_externalResourceFailures!=0)throw new Exception("Framework resource was touched");
  if(((SolidColorBrush)t["ListViewItemBackground"]).Color.A!=0||ReferenceEquals(t["ListViewItemBackground"],t["SystemControlDisabledChromeDisabledLowBrush"]))throw new Exception("Transparent row brush corrupted by alias recoloring");
  foreach(var dictionary in resources.ThemeDictionaries.Values.Cast<ResourceDictionary>())if(!((SolidColorBrush)dictionary["AppBackgroundBrush"]).Color.Equals(((SolidColorBrush)t["AppBackgroundBrush"]).Color))throw new Exception("App dictionary shadows active palette");
  var outgoing=new ResourceDictionary();var bubble=new SolidColorBrush();outgoing["MessageBackgroundBrush"]=bubble;outgoing.Source=new Uri("ms-appx:///Themes/OutgoingOverride.xaml");t.RegisterOutgoingResources(outgoing);
  var custom=Color.FromArgb(255,20,40,60);t.ApplyPalette(new Dictionary<string,Color>{{"MessageBackgroundOutColor",custom},{"ApplicationPageBackgroundThemeBrush",custom}},false);
  if(!bubble.Color.Equals(custom)||!background.Color.Equals(custom)||!((SolidColorBrush)t["AppContentBackgroundBrush"]).Color.Equals(custom))throw new Exception("Outgoing/cached UI not refreshed for same-mode theme");
  if(!ReferenceEquals(sourcedBrush,sourced["ApplicationPageBackgroundThemeBrush"])||!sourcedBrush.Color.Equals(default(Color)))throw new Exception("Sourced brush was mutated");
  if(!ReferenceEquals(frameworkBrush,framework["ListViewItemBackground"])||!frameworkBrush.Color.Equals(default(Color))||!((Color)framework["SystemBaseHighColor"]).Equals(Colors.Black))throw new Exception("Shared framework brush was recolored");
  if(sourced.Source.OriginalString!="ms-appx:///Themes/Accent.xaml"||!((Color)sourced["SystemBaseHighColor"]).Equals(Colors.Black))throw new Exception("Source-backed dictionary or immutable resource was rewritten");
  t.ApplyPalette(null,false);if(bubble.Color.Equals(custom)||background.Color.Equals(custom))throw new Exception("Custom overrides leaked into next palette");
  for(int i=0;i<12;i++){SettingsService.Current.Appearance.Mode=i%2==0?ElementTheme.Light:ElementTheme.Dark;t.ApplyPalette(null,false);}
  if(!ReferenceEquals(background,t["ApplicationPageBackgroundThemeBrush"]))throw new Exception("Repeated switching replaced brush identity");
 }
}}
'@
$ownership='private static bool IsApplicationBrush(string key) { return key == "AppBackgroundBrush" || key == "AppContentBackgroundBrush" || key == "ContentSpacerBrush"; }'
$all=[IO.File]::ReadAllText("$app/Common/ThemePalette.cs")+$stub+$ownership+(Member 'private void ApplyPalette(')+(Member 'private void ApplyResolvedPalette(')+(Member 'private static void UpdateExistingResource(')+(Member 'internal void RegisterOutgoingResources(')+(Member 'private void UpdateOutgoingResources(')+$test
$all="using Windows.UI;using Windows.UI.Xaml;using Windows.UI.Xaml.Media;using Amugram.Services;`n"+$all
$all=$all.Replace(';using ',";`nusing ")
$imports=[regex]::Matches($all,'(?m)^using [^\r\n]+;') | ForEach-Object Value | Select-Object -Unique
$body=[regex]::Replace($all,'(?m)^using [^\r\n]+;','')
Add-Type -AssemblyName System.Xml.Linq
Add-Type -AssemblyName System.Xml
Add-Type -TypeDefinition (($imports -join "`n")+"`n"+$body)
[Amugram.Common.ThemeProbe]::Run($app)
'PASS: palettes/contrast, stable owned brushes, transparent rows and shared framework aliases left intact; repeated switching, cached bubbles and both startup crash regressions.'
