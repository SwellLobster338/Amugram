$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopPrivacyViewModels.cs'))
$source = $source.Substring($source.IndexOf('public class DesktopPrivacyGiftsViewModel'))
function Method([string]$signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = (Method 'internal GiftSettings GetSettings(') + (Method 'public override async Task<BaseObject> SendAsync(')
$probe = @'
using System;using System.Threading.Tasks;
public class BaseObject{} class Ok:BaseObject{} class Error:BaseObject{public Error(int code,string message){}}
class AcceptedGiftTypes{public bool LimitedGifts,UnlimitedGifts,UpgradedGifts,GiftsFromChannels,PremiumSubscription;}
class GiftSettings{public bool ShowGiftButton;public AcceptedGiftTypes AcceptedGiftTypes;}
class SetGiftSettings{public GiftSettings Settings;public SetGiftSettings(GiftSettings value){Settings=value;}}
static class Strings{public static class Resources{public static string Loading="Loading";}}
class Service{public BaseObject Result=new Ok();public int Writes;public Task<BaseObject> SendAsync(SetGiftSettings request){Writes++;return Task.FromResult(Result);}}
public class Model{public int RuleWrites;public virtual Task<BaseObject> SendAsync(){RuleWrites++;return Task.FromResult<BaseObject>(new Ok());}}
public class Probe:Model{
 bool IsPremium,IsGiftSettingsLoaded,ShowIcon,AllowLimited,AllowUnlimited,AllowUnique,AllowFromChannels,AllowPremium;
 GiftSettings _cached;Service ProtoService=new Service();
 METHODS
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static async Task Run(){
  var view=new Probe();Check(await view.SendAsync() is Error&&view.RuleWrites==0&&view.ProtoService.Writes==0,"Unloaded gift settings were written");
  view.IsGiftSettingsLoaded=true;view._cached=new GiftSettings{ShowGiftButton=true,AcceptedGiftTypes=new AcceptedGiftTypes{LimitedGifts=true,UpgradedGifts=true,PremiumSubscription=true}};
  view.ShowIcon=true;var built=view.GetSettings();
  Check(object.ReferenceEquals(built.AcceptedGiftTypes,view._cached.AcceptedGiftTypes),"Non-Premium model replaced protected settings");
  await view.SendAsync();Check(view.ProtoService.Writes==0&&view.RuleWrites==1,"Unchanged gift settings caused an extra write");
  view.ShowIcon=false;view.ProtoService.Result=new Error(500,"mock offline");Check(await view.SendAsync() is Error&&view.RuleWrites==1,"Failed gift save continued with privacy writes");
  view.ProtoService.Result=new Ok();await view.SendAsync();Check(!view._cached.ShowGiftButton&&view._cached.AcceptedGiftTypes.PremiumSubscription,"Free button setting reset protected gift types");
  view.IsPremium=true;view.AllowLimited=true;view.AllowUnique=false;view.AllowUnlimited=true;view.AllowFromChannels=true;view.AllowPremium=false;
  built=view.GetSettings();Check(built.AcceptedGiftTypes.LimitedGifts&&built.AcceptedGiftTypes.UnlimitedGifts&&built.AcceptedGiftTypes.GiftsFromChannels&&!built.AcceptedGiftTypes.PremiumSubscription&&!built.AcceptedGiftTypes.UpgradedGifts,"Independent protected settings collapsed into one flag");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHODS', $methods)
[void]([Probe]::Run().GetAwaiter().GetResult())
'PASS: actual gift privacy model preserves all protected server flags without Premium, allows free gift-button changes, avoids unchanged writes and stops on errors. Premium paths tested exclusively with mocks; no purchases or live requests.'
