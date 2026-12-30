$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopSettingsProfileViewModel.cs'))
function Method([string]$signature) {
    $start = $source.IndexOf($signature); if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$canSendStart = $source.IndexOf('private bool CanSend()')
$canSend = $source.Substring($canSendStart, $source.IndexOf(';', $canSendStart) + 1 - $canSendStart)
$methods = $canSend + (Method 'internal async Task<BaseObject> SaveAsync(') + (Method 'internal async Task RefreshAsync(')
$probe = @'
using System;using System.Threading.Tasks;using System.Collections.Generic;
class BaseObject{}class Ok:BaseObject{}class Error:BaseObject{public string Message;public Error(int code,string message){Message=message;}}
class User:BaseObject{public long Id=42;public string FirstName="Original",LastName="Name";}
class UserFullInfo:BaseObject{public FormattedText Bio=new FormattedText("Original bio",new TextEntity[0]);}
class TextEntity{}class FormattedText{public string Text;public FormattedText(string text,TextEntity[] entities){Text=text;}}
class GetMe{}class GetUserFullInfo{public GetUserFullInfo(long id){}}
class UserPrivacySettingShowBirthdate{}class GetUserPrivacySettingRules{public GetUserPrivacySettingRules(UserPrivacySettingShowBirthdate rule){}}
class UserPrivacySettingRule{}class UserPrivacySettingRuleAllowContacts:UserPrivacySettingRule{}class UserPrivacySettingRuleAllowAll:UserPrivacySettingRule{}class UserPrivacySettingRuleRestrictAll:UserPrivacySettingRule{}
class UserPrivacySettingRules:BaseObject{public List<UserPrivacySettingRule> Rules=new List<UserPrivacySettingRule>{new UserPrivacySettingRuleAllowContacts()};}
class SetName{public string First,Last;public SetName(string first,string last){First=first;Last=last;}}
class SetBio{public string Bio;public SetBio(string value){Bio=value;}}
class Options{public long MyId=42;}class Command{public void RaiseCanExecuteChanged(){}}
class Service{
 public Options Options=new Options();public User Me=new User();public UserFullInfo Full=new UserFullInfo();public int NameWrites,BioWrites,IdentityReads;public bool RejectBio;
 public User GetUser(long id)=>Me;public UserFullInfo GetUserFull(long id)=>Full;
 public Task<BaseObject> SendAsync(object request){
  if(request is GetMe){IdentityReads++;return Task.FromResult<BaseObject>(Me);}if(request is GetUserFullInfo){IdentityReads++;return Task.FromResult<BaseObject>(Full);}
  if(request is SetName){NameWrites++;return Task.FromResult<BaseObject>(new Ok());}if(request is SetBio){BioWrites++;return Task.FromResult<BaseObject>(RejectBio?(BaseObject)new Error(500,"mock failed") :new Ok());}
  return Task.FromResult<BaseObject>(new UserPrivacySettingRules());
 }
}
static class Strings{public static class Resources{public static string Loading="Loading";}}
public class Probe{
 Service ProtoService=new Service();User User;UserFullInfo FullInfo;bool _initialized,_saving,IsLoading,IsBirthdateContactsOnly;string FirstName="",LastName="",Bio="";int BioMaxLength=70;
 Command SendCommand=new Command();event EventHandler ProfileChanged;string LastError;
 void UpdateEditorState(){SendCommand.RaiseCanExecuteChanged();}
 Task ShowErrorAsync(string error){LastError=error;return Task.CompletedTask;}
 METHODS
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static async Task Run(){
  var view=new Probe();await view.RefreshAsync();Check(view.FirstName=="Original"&&view.Bio=="Original bio"&&view.IsBirthdateContactsOnly,"Cached profile did not hydrate");
  Check(view.ProtoService.IdentityReads==0,"Warm profile introduced an identity network round-trip");
  await view.SaveAsync();Check(view.ProtoService.NameWrites==0&&view.ProtoService.BioWrites==0,"Unchanged profile caused writes");
  view.FirstName="Draft";view.Bio="Draft bio";await view.RefreshAsync();Check(view.FirstName=="Draft"&&view.Bio=="Draft bio","Child navigation reset an unsaved draft");
  view.ProtoService.RejectBio=true;Check(await view.SaveAsync() is Error&&view.ProtoService.NameWrites==1&&view.User.FirstName=="Draft","Partial save did not preserve acknowledged name");
  view.ProtoService.RejectBio=false;await view.SaveAsync();Check(view.ProtoService.NameWrites==1&&view.FullInfo.Bio.Text=="Draft bio","Retry repeated a successful name write or lost bio");
  int writes=view.ProtoService.BioWrites;view.FirstName=" ";Check(await view.SaveAsync() is Error&&view.ProtoService.BioWrites==writes,"Whitespace name was sent");
  view.FirstName="Draft";view.Bio=new string('x',71);Check(!view.CanSend(),"Over-limit bio accepted");view.Bio="ok";view._saving=true;Check(!view.CanSend(),"Concurrent save enabled");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHODS', $methods) -WarningAction SilentlyContinue
[void]([Probe]::Run().GetAwaiter().GetResult())
'PASS: actual profile loader uses warm account data, retains drafts across child navigation, skips unchanged writes, handles partial-save retry and rejects invalid/concurrent saves. No live account requests.'
