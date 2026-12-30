$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$vm = [IO.File]::ReadAllText((Join-Path $root 'ViewModels/Settings/SettingsDataAutoViewModel.cs'))
$prefs = [IO.File]::ReadAllText((Join-Path $root 'Services/Settings/AutoDownloadSettings.cs'))
function RemoveMethod([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature); if ($start -lt 0) { throw $signature }
    $open = $text.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($text[$end] -eq '{') { $depth++ }; if ($text[$end] -eq '}') { $depth-- }; $end++ }
    $text.Remove($start, $end - $start)
}
# Only replace the OS persistence boundary; retain the production clone/mask logic.
$prefs = RemoveMethod $prefs 'public AutoDownloadSettings(ApplicationDataContainer container)'
$prefs = RemoveMethod $prefs 'public void Save(ApplicationDataContainer container)'
$prefs = RemoveMethod $prefs 'public static AutoDownloadSettings FromPreset('
$prefs = $prefs -replace '(?m)^using [^;]+;\r?\n', ''
$vm = $vm -replace '(?m)^using [^;]+;\r?\n', ''
$stub = @'
using System;using System.Collections.Generic;using System.Threading.Tasks;
using Amugram.Common;using Amugram.Services;using Amugram.Services.Settings;using Windows.UI.Xaml.Navigation;using Telegram.Td.Api;
namespace Telegram.Td.Api{public class NetworkType{}public class NetworkTypeWiFi:NetworkType{}public class NetworkTypeNone:NetworkType{}}
namespace Windows.UI.Xaml.Navigation{public enum NavigationMode{New,Back}}
namespace Amugram.Common{public class RelayCommand{public RelayCommand(Action action){}}}
namespace Amugram.Services{
 public interface IProtoService{}public interface ICacheService{}public interface IEventAggregator{}
 public interface ISettingsService{AutoDownloadSettings AutoDownload{get;set;}}
 public class MockSettings:ISettingsService{private AutoDownloadSettings _value=AutoDownloadSettings.Default;public int Writes;public AutoDownloadSettings AutoDownload{get=>_value;set{Writes++;_value=value;}}}
}
namespace Amugram.ViewModels{
 public class Nav{public int Backs;public void GoBack(){Backs++;}}
 public class TLViewModelBase{
  protected ISettingsService Settings;public Nav NavigationService=new Nav();
  public TLViewModelBase(IProtoService p,ICacheService c,ISettingsService s,IEventAggregator a){Settings=s;}
  protected bool Set<T>(ref T target,T value){if(EqualityComparer<T>.Default.Equals(target,value))return false;target=value;return true;}
  protected void RaisePropertyChanged(string name){}
  public virtual Task OnNavigatedToAsync(object p,NavigationMode n,IDictionary<string,object> s)=>Task.CompletedTask;
 }
}
namespace Amugram.ViewModels.Settings{
 static class Strings{public static class Resources{public static string AutoDownloadPhotos="Photos",AutoDownloadPhotosTitle="Photos",AutoDownloadVideos="Videos",AutoDownloadVideosTitle="Videos",AudioAutodownload="Audio",AutoDownloadFiles="Files",AutoDownloadFilesTitle="Files";}public static class Additional{public static string AutoDownloadAudioTitle="Audio";}}
}
'@
$checks = @'
public static class Probe{
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
 public static string Run(){RunAsync().GetAwaiter().GetResult();return "PASS: production inline download editor makes no initialization writes, preserves cellular flags, disabled state, limits and other categories, and changes preferences without navigating away.";}
 static async Task RunAsync(){
  var s=new Amugram.Services.MockSettings();
  s.AutoDownload=s.AutoDownload.UpdatePhotosMode(AutoDownloadMode.CellularContacts|AutoDownloadMode.WifiGroups).UpdateVideosMode(AutoDownloadMode.CellularChannels,1234567).UpdateDisabled(true);
  s.Writes=0;var vm=new Amugram.ViewModels.Settings.SettingsDataAutoViewModel(null,null,s,null){AutoSave=true};
  vm.Limit=999;Check(s.Writes==0,"binding wrote uninitialized preferences");
  await vm.OnNavigatedToAsync(AutoDownloadType.Photos,NavigationMode.New,null);Check(s.Writes==0,"initialization wrote preferences");
  vm.Contacts=true;Check(s.Writes==1,"inline edit not saved");
  Check(s.AutoDownload.Photos==(AutoDownloadMode.CellularContacts|AutoDownloadMode.WifiGroups|AutoDownloadMode.WifiContacts),"cellular flags changed");
  Check(s.AutoDownload.Disabled&&s.AutoDownload.Videos==AutoDownloadMode.CellularChannels&&s.AutoDownload.MaximumVideoSize==1234567,"other preferences lost");
  Check(vm.NavigationService.Backs==0,"inline edit navigated away");
  var count=s.Writes;await vm.OnNavigatedToAsync(AutoDownloadType.Videos,NavigationMode.New,null);Check(count==s.Writes,"reload wrote preferences");
  vm.Limit=5555555;Check(s.AutoDownload.MaximumVideoSize==5555555&&s.AutoDownload.Videos==AutoDownloadMode.CellularChannels,"limit edit changed network mask");
  var legacy=new Amugram.ViewModels.Settings.SettingsDataAutoViewModel(null,null,s,null);
  await legacy.OnNavigatedToAsync(AutoDownloadType.Documents,NavigationMode.New,null);count=s.Writes;legacy.Groups=false;Check(s.Writes==count,"legacy page lost explicit save behavior");
 }
}
'@
Add-Type -TypeDefinition ($stub + $prefs + $vm + $checks)
[Probe]::Run()
