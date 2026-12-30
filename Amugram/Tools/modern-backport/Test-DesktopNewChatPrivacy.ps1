$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopPrivacyNewChatViewModel.cs'))
function Method([string]$signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = (Method 'internal NewChatPrivacySettings GetSettings(') + (Method 'internal async Task<BaseObject> SaveAsync(')
$probe = @'
using System;using System.Threading.Tasks;
enum PrivacyValue{AllowAll,AllowContacts,DisallowAll}
class BaseObject{} class Ok:BaseObject{} class Error:BaseObject{public Error(int code,string message){}}
class NewChatPrivacySettings{public bool AllowNewChatsFromUnknownUsers;public long IncomingPaidMessageStarCount;public NewChatPrivacySettings(bool allow,long price){AllowNewChatsFromUnknownUsers=allow;IncomingPaidMessageStarCount=price;}}
class SetNewChatPrivacySettings{public NewChatPrivacySettings Settings;public SetNewChatPrivacySettings(NewChatPrivacySettings value){Settings=value;}}
class Service{public int Writes;public BaseObject Result=new Ok();public Task<BaseObject> SendAsync(SetNewChatPrivacySettings request){Writes++;return Task.FromResult(Result);}}
class Rules{public int Writes;public Task<BaseObject> SendAsync(){Writes++;return Task.FromResult<BaseObject>(new Ok());}}
static class Strings{public static class Resources{public static string Loading="Loading";}}
public class Probe{
 NewChatPrivacySettings _cached;PrivacyValue SelectedItem;int IncomingPaidMessageStarCount=1;bool CanSetNewChatPrivacySettings;
 Service ProtoService=new Service();Rules AllowUnpaidRules=new Rules();static string Label(string key)=>key;
 METHODS
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static async Task Run(){
  var view=new Probe();Check(await view.SaveAsync() is Error&&view.ProtoService.Writes==0,"Unloaded rules were saved");
  view._cached=new NewChatPrivacySettings(true,0);view.SelectedItem=PrivacyValue.DisallowAll;view.IncomingPaidMessageStarCount=25;
  Check(await view.SaveAsync() is Error&&view.ProtoService.Writes==0&&view.AllowUnpaidRules.Writes==0,"Missing capability enabled a paid feature");
  view.SelectedItem=PrivacyValue.AllowAll;await view.SaveAsync();Check(view.ProtoService.Writes==0,"Read-only unchanged screen caused a write");
  view._cached=new NewChatPrivacySettings(true,25000);view.SelectedItem=PrivacyValue.DisallowAll;view.IncomingPaidMessageStarCount=10000;
  Check(view.GetSettings().IncomingPaidMessageStarCount==25000,"Viewing an unfamiliar server price silently reduced it");
  view.CanSetNewChatPrivacySettings=true;view.IncomingPaidMessageStarCount=50;view.ProtoService.Result=new Error(500,"mock offline");
  Check(await view.SaveAsync() is Error&&view.AllowUnpaidRules.Writes==0&&view._cached.IncomingPaidMessageStarCount==25000,"Failed paid setting wrote exceptions or changed cached state");
  view.ProtoService.Result=new Ok();await view.SaveAsync();Check(view._cached.IncomingPaidMessageStarCount==50&&view.AllowUnpaidRules.Writes==1,"Successful mock save lost fee exceptions");
  view.SelectedItem=PrivacyValue.AllowContacts;Check(!view.GetSettings().AllowNewChatsFromUnknownUsers&&view.GetSettings().IncomingPaidMessageStarCount==0,"Contacts option retains a fee");
  await view.SaveAsync();Check(view.AllowUnpaidRules.Writes==1,"Unrelated option overwrote unpaid exceptions");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHODS', $methods)
[void]([Probe]::Run().GetAwaiter().GetResult())
'PASS: production new-chat privacy logic respects server capability, does not write read-only state, preserves unknown prices and exceptions, and stops on errors. All paid paths used mocks only; no live requests.'
