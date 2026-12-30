$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/DesktopPowerSavingPolicy.cs'))
$source = [regex]::Replace($source, '(?m)^using .*;\r?\n', '')
$probe = @'
using System;using System.Threading.Tasks;
using Windows.ApplicationModel.Core;using Windows.UI.Core;using Windows.System.Power;using Windows.UI.Composition;using Windows.UI.ViewManagement;
namespace Amugram.Services{}
namespace Windows.UI.Core{
 public enum CoreDispatcherPriority{Normal}
 public class CoreDispatcher{public bool HasThreadAccess=>true;public Task RunAsync(CoreDispatcherPriority priority,Action action){action();return Task.CompletedTask;}}
}
namespace Windows.ApplicationModel.Core{
 public static class CoreApplication{public static View MainView=new View();}public class View{public CoreWindow CoreWindow=new CoreWindow();}public class CoreWindow{public Windows.UI.Core.CoreDispatcher Dispatcher=new Windows.UI.Core.CoreDispatcher();}
}
namespace Windows.System.Power{
 public enum EnergySaverStatus{Off,On}public enum BatteryStatus{Discharging,Charging,NotPresent}
 public static class PowerManager{
  public static event EventHandler<object> EnergySaverStatusChanged;public static EnergySaverStatus EnergySaverStatus;public static BatteryStatus BatteryStatus;
  public static void Set(EnergySaverStatus status){EnergySaverStatus=status;EnergySaverStatusChanged?.Invoke(null,null);}
 }
}
namespace Windows.Foundation.Metadata{public static class ApiInformation{public static bool IsEventPresent(string type,string name)=>true;}}
namespace Windows.UI.Composition{
 public class CompositionCapabilities{
  public static CompositionCapabilities Instance=new CompositionCapabilities();public bool Fast=true;
  public static CompositionCapabilities GetForCurrentView()=>Instance;public event Action<CompositionCapabilities,object> Changed;public bool AreEffectsFast()=>Fast;
  public void Set(bool fast){Fast=fast;Changed?.Invoke(this,null);}
 }
}
namespace Windows.UI.ViewManagement{
 public class UISettings{
  public static UISettings Instance;public UISettings(){Instance=this;}public bool AdvancedEffectsEnabled=true;public bool AnimationsEnabled=true;
  public event Action<UISettings,object> AdvancedEffectsEnabledChanged;
  public void Set(bool enabled){AdvancedEffectsEnabled=enabled;AdvancedEffectsEnabledChanged?.Invoke(this,null);}
 }
}
namespace Amugram.Common{
 internal static class DesktopPowerSavingPreferences{
  public static void Migrate(){}
  public static bool IsPowerSavingEnabled=true,AreMaterialsEnabled=true,AutoPlayAnimations=true,AutoPlayVideos=true,AutoPlayStickers=true,AutoPlayStickersInChats=true,AutoPlayEmoji=true,AutoPlayEmojiInChats=true,AreSmoothTransitionsEnabled=true,AreCallsAnimated=true;
 }
}
SOURCE
public static class Probe{
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static void Run(){
  Check(Amugram.Common.DesktopPowerSavingPolicy.IsSupported,"Battery support not detected");
  int changes=0;Amugram.Common.DesktopPowerSavingPolicy.Changed+=(s,e)=>changes++;
  Check(Amugram.Common.DesktopPowerSavingPolicy.AutoPlayAnimations&&Amugram.Common.DesktopPowerSavingPolicy.AutoPlayEmojiInChats,"Initial preferences not applied");
  Amugram.Common.DesktopPowerSavingPolicy.AutoPlayEmojiInChats=false;
  Check(changes==1&&!Amugram.Common.DesktopPowerSavingPolicy.AutoPlayEmojiInChats&&Amugram.Common.DesktopPowerSavingPolicy.AutoPlayEmoji,"Individual setting leaked to another category or failed notification");
  Windows.System.Power.PowerManager.Set(Windows.System.Power.EnergySaverStatus.On);
  Check(Amugram.Common.DesktopPowerSavingPolicy.Status==Amugram.Common.DesktopPowerSavingStatus.On&&!Amugram.Common.DesktopPowerSavingPolicy.AutoPlayAnimations&&!Amugram.Common.DesktopPowerSavingPolicy.AutoPlayStickersInChats,"Energy saver did not stop automatic media");
  Check(Amugram.Common.DesktopPowerSavingPreferences.AutoPlayAnimations&&Amugram.Common.DesktopPowerSavingPreferences.AutoPlayStickersInChats,"Temporary energy saver overwrote saved preferences");
  Windows.System.Power.PowerManager.Set(Windows.System.Power.EnergySaverStatus.Off);
  Check(Amugram.Common.DesktopPowerSavingPolicy.AutoPlayAnimations&&!Amugram.Common.DesktopPowerSavingPolicy.AutoPlayEmojiInChats,"Leaving saver mode lost user preferences");
  Windows.UI.Composition.CompositionCapabilities.Instance.Set(false);
  Check(Amugram.Common.DesktopPowerSavingPolicy.IsDisabledByPolicy&&Amugram.Common.DesktopPowerSavingPolicy.Status==Amugram.Common.DesktopPowerSavingStatus.Off&&Amugram.Common.DesktopPowerSavingPolicy.AutoPlayVideos,"Slow material effects incorrectly disabled all media");
  Windows.System.Power.PowerManager.Set(Windows.System.Power.EnergySaverStatus.On);Amugram.Common.DesktopPowerSavingPolicy.Mode=Amugram.Common.DesktopPowerSavingMode.Off;
  Check(Amugram.Common.DesktopPowerSavingPolicy.AutoPlayAnimations,"Disabling automatic saver did not restore stored preference");
  Windows.UI.ViewManagement.UISettings.Instance.AnimationsEnabled=false;
  Check(!Amugram.Common.DesktopPowerSavingPolicy.AreSmoothTransitionsEnabled,"System reduced motion ignored");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('SOURCE', $source)
[Probe]::Run()
'PASS: actual Desktop policy respects energy saver and system motion, keeps category preferences independent, restores saved choices and separates slow visual effects from media playback. Windows APIs were mocked.'
