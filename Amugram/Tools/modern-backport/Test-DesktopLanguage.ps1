$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsLanguageViewModel.cs'))
function Method([string]$signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw $signature }
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = (Method 'internal static bool MatchesLanguage(') + (Method 'public async void ChangeTranslateChat(')
$prefs = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/DesktopTranslationPreferences.cs')) -replace '(?m)^using [^;]+;\r?\n', ''
$probe = @'
using System;using System.Threading.Tasks;using System.Collections.Generic;using Amugram.Common;using Amugram.Services;using Windows.Storage;
namespace Windows.Storage{
 public class Values{private Dictionary<string,object> data=new Dictionary<string,object>();public object this[string key]{get=>data.TryGetValue(key,out var value)?value:null;set=>data[key]=value;}}
 public class Container{public Values Values=new Values();}public class ApplicationData{public static ApplicationData Current=new ApplicationData();public Container LocalSettings=new Container();}
}
namespace Amugram.Services{
 public class Options{public long MyId;}public interface IProtoService{int SessionId{get;}Options Options{get;}}
 public class Service:IProtoService{public int SessionId{get;set;}public Options Options{get;}=new Options();}
 public class LocaleService{public static LocaleService Current=new LocaleService();public string GetString(string key)=>key;}
}
class LanguagePackInfo{public string Name,NativeName;}
static class Strings{public static class Resources{public static string AppName="App",OK="OK";}}
static class MessagePopup{public static int Promos;public static Task ShowAsync(string a,string b,string c){Promos++;return Task.CompletedTask;}}
public class Probe{
 private bool IsPremium;private Service ProtoService=new Service();private bool TranslateChats=>IsPremium&&DesktopTranslationPreferences.Chats(ProtoService);private void RaisePropertyChanged(string name){}
 __METHODS__
 static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
 public static string Run(){
  var p=new Probe();p.ProtoService.SessionId=1;p.ProtoService.Options.MyId=42;
  Check(DesktopTranslationPreferences.Messages(p.ProtoService),"manual translation default changed");
  DesktopTranslationPreferences.SetMessages(p.ProtoService,false);Check(!DesktopTranslationPreferences.Messages(p.ProtoService),"message choice not retained");
  var second=new Service{SessionId=2};second.Options.MyId=42;Check(DesktopTranslationPreferences.Messages(second),"session isolation lost");
  second.SessionId=1;second.Options.MyId=99;Check(DesktopTranslationPreferences.Messages(second),"account isolation lost");
  DesktopTranslationPreferences.SetChats(p.ProtoService,false);p.ChangeTranslateChat();Check(!DesktopTranslationPreferences.Chats(p.ProtoService)&&MessagePopup.Promos==1,"free account enabled paid setting");
  p.IsPremium=true;p.ChangeTranslateChat();Check(DesktopTranslationPreferences.Chats(p.ProtoService),"mock capability could not toggle");
  var sr=new LanguagePackInfo{Name="Serbian",NativeName="Српски"};Check(MatchesLanguage(sr,"срп")&&MatchesLanguage(sr," Ser "),"native/English prefix search failed");
  Check(!MatchesLanguage(sr,"hr")&&MatchesLanguage(sr," "),"search reset failed");
  return "PASS: actual language search covers native names and trimmed prefixes; translation choices are account/session scoped; protected chat setting uses mocks and cannot be enabled by a free account. No paid feature was enabled.";
 }
}
'@
Add-Type -TypeDefinition ($probe.Replace('__METHODS__', $methods).Replace('namespace Windows.Storage{', $prefs + "`nnamespace Windows.Storage{"))
[Probe]::Run()
