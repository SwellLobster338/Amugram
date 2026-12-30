$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/SignIn/SignInPasswordViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-MethodSource([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method not found: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Method body not found: $signature" }

    $depth = 0
    $state = 'Code'
    for ($i = $open; $i -lt $text.Length; $i++) {
        $c = $text[$i]
        $n = if ($i + 1 -lt $text.Length) { $text[$i + 1] } else { [char]0 }
        switch ($state) {
            'Code' {
                if ($c -eq '/' -and $n -eq '/') { $state = 'LineComment'; $i++ }
                elseif ($c -eq '/' -and $n -eq '*') { $state = 'BlockComment'; $i++ }
                elseif ($c -eq '@' -and $n -eq '"') { $state = 'VerbatimString'; $i++ }
                elseif ($c -eq '"') { $state = 'String' }
                elseif ($c -eq "'") { $state = 'Char' }
                elseif ($c -eq '{') { $depth++ }
                elseif ($c -eq '}') {
                    $depth--
                    if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
                }
            }
            'LineComment' { if ($c -eq "`n") { $state = 'Code' } }
            'BlockComment' { if ($c -eq '*' -and $n -eq '/') { $state = 'Code'; $i++ } }
            'String' { if ($c -eq '\') { $i++ } elseif ($c -eq '"') { $state = 'Code' } }
            'VerbatimString' { if ($c -eq '"' -and $n -eq '"') { $i++ } elseif ($c -eq '"') { $state = 'Code' } }
            'Char' { if ($c -eq '\') { $i++ } elseif ($c -eq "'") { $state = 'Code' } }
        }
    }
    throw "Unbalanced method body: $signature"
}

$methods = @(
    (Get-MethodSource $source 'public override Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)'),
    (Get-MethodSource $source 'private async Task SendCoreAsync()'),
    (Get-MethodSource $source 'private async Task ForgotCoreAsync()'),
    (Get-MethodSource $source 'private async Task ResetCoreAsync()'),
    (Get-MethodSource $source 'private void SetBusy(bool busy)'),
    (Get-MethodSource $source 'private void RaiseCommandsCanExecuteChanged()'),
    (Get-MethodSource $source 'private async Task ShowMessageAsync(string message, int operationVersion)'),
    (Get-MethodSource $source 'private string GetErrorMessage(Error error)'),
    (Get-MethodSource $source 'private string GetResetErrorMessage(Error error)'),
    (Get-MethodSource $source 'private bool IsCurrent(int operationVersion)'),
    (Get-MethodSource $source 'public override void OnNavigatingFrom(NavigatingEventArgs args)')
) -join "`n"

Require ($source.Contains('SendCommand = new RelayCommand(SendExecute, () => CanStartOperation);')) 'Password submit is not gated by active authorization lifecycle.'
Require ($source.Contains('ForgotCommand = new RelayCommand(ForgotExecute, () => CanStartOperation);')) 'Recovery action is not gated by active authorization lifecycle.'
Require ($source.Contains('ResetCommand = new RelayCommand(ResetExecute, () => CanStartOperation && IsResettable);')) 'Account reset is not hidden behind the active no-email reset path.'
Require ($source.Contains('_parameters = null;') -and $source.Contains('_isActive = false;')) 'Navigation lifecycle does not invalidate stale authorization state.'
Require ($source.Contains('new DeleteAccount("Forgot password", string.Empty)') -and $source.Contains('confirm != ContentDialogResult.Primary')) 'Account reset no longer requires the existing explicit confirmation.'

$fixture = @'
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Telegram.Td.Api {
 public class BaseObject { }
 public class Function : BaseObject { }
 public sealed class Ok : BaseObject { }
 public sealed class OtherObject : BaseObject { }
 public sealed class AuthorizationStateWaitPassword : BaseObject { public bool HasRecoveryEmailAddress; public string PasswordHint; }
 public sealed class CheckAuthenticationPassword : Function { public string Password; public CheckAuthenticationPassword(string value){Password=value;} }
 public sealed class RequestAuthenticationPasswordRecovery : Function { }
 public sealed class DeleteAccount : Function { public string Reason,Password; public DeleteAccount(string reason,string password){Reason=reason;Password=password;} }
 public sealed class Error : BaseObject {
  public int Code;public string Message,Type;
  public Error(string type,int code,string message){Type=type;Code=code;Message=message;}
  public bool TypeEquals(ErrorType value){return Type==value.ToString();}
  public bool CodeEquals(ErrorCode value){return Code==(int)value;}
 }
}
namespace Amugram.Entities {
 public enum ErrorType { PASSWORD_HASH_INVALID, PASSWORD_EMPTY, OTHER }
 public enum ErrorCode { FLOOD=420 }
}
namespace Windows.UI.Xaml.Controls { public enum ContentDialogResult { None, Primary, Secondary } }
namespace Windows.UI.Xaml.Navigation {
 public enum NavigationMode { New, Back, Forward, Refresh }
 public sealed class NavigatingEventArgs { public bool Suspending; }
}
namespace Amugram.Services {
 using Telegram.Td.Api;
 public interface IProtoService { BaseObject GetAuthorizationState(); Task<BaseObject> SendAsync(Function function); }
 public sealed class MockProtoService : IProtoService {
  public BaseObject AuthorizationState;
  public BaseObject Response=new Ok();
  public Exception Failure;
  public Func<Function,Task<BaseObject>> Respond;
  public readonly List<Function> Requests=new List<Function>();
  public BaseObject GetAuthorizationState(){return AuthorizationState;}
  public Task<BaseObject> SendAsync(Function function){Requests.Add(function);if(Respond!=null)return Respond(function);if(Failure!=null)return Task.FromException<BaseObject>(Failure);return Task.FromResult(Response);}
 }
 public static class Strings { public static class Resources {
  public const string ErrorOccurred="localized-error",AppName="app",OK="ok",Cancel="cancel";
  public const string FloodWait="localized-flood",FloodWaitTime="localized-flood:{0}";
  public const string RestorePasswordNoEmailText="localized-no-email",RestorePasswordNoEmailTitle="localized-no-email-title";
  public const string ResetMyAccountWarningText="localized-reset-warning",ResetMyAccountWarning="localized-reset-title",ResetMyAccountWarningReset="localized-reset-confirm";
  public const string ResetAccountCancelledAlert="localized-reset-cancelled";
 } }
}
namespace Amugram.Common {
 using Amugram.Services;
 public sealed class RelayCommand {
  private readonly Func<bool> _canExecute;public int RaiseCount;
  public RelayCommand(Action execute,Func<bool> canExecute=null){_canExecute=canExecute;}
  public bool CanExecute(){return _canExecute==null||_canExecute();}
  public void RaiseCanExecuteChanged(){RaiseCount++;}
 }
 public static class Logs { public static class Logger { public static readonly List<string> Errors=new List<string>();public static void Error(Target target,string message){Errors.Add(message);} } public enum Target { API } }
}
namespace Amugram.Controls {
 using System.Collections.Generic;
 using Windows.UI.Xaml.Controls;
 public static class MessagePopup {
  public static readonly List<string> Messages=new List<string>();
  public static ContentDialogResult NextConfirm;
  public static TaskCompletionSource<ContentDialogResult> PendingConfirm;
  public static Exception Failure;
  public static void Reset(){Messages.Clear();NextConfirm=ContentDialogResult.None;PendingConfirm=null;Failure=null;}
  public static Task ShowAsync(string message,string title,string primary){Messages.Add(message);if(Failure!=null)return Task.FromException(Failure);return Task.CompletedTask;}
  public static Task<ContentDialogResult> ShowAsync(string message,string title,string primary,string secondary){Messages.Add(message);if(Failure!=null)return Task.FromException<ContentDialogResult>(Failure);var pending=PendingConfirm;PendingConfirm=null;if(pending!=null)return pending.Task;var result=NextConfirm;NextConfirm=ContentDialogResult.None;return Task.FromResult(result);}
 }
}
namespace Amugram.Services { public static class AlertsService { public static readonly List<string> Floods=new List<string>();public static void ShowFloodWaitAlert(string message){Floods.Add(message);} } }
namespace Amugram.ViewModels {
 using System.Collections.Generic;
 using System.ComponentModel;
 using System.Threading.Tasks;
 using Amugram.Services;
 using Windows.UI.Xaml.Navigation;
 public class TLViewModelBase : INotifyPropertyChanged {
  protected TLViewModelBase(IProtoService proto,object cache,object settings,object aggregator){ProtoService=proto;}
  public IProtoService ProtoService{get;private set;}
  public bool IsLoading{get;set;}
  public event PropertyChangedEventHandler PropertyChanged;
  protected bool Set<T>(ref T field,T value){if(EqualityComparer<T>.Default.Equals(field,value))return false;field=value;return true;}
  protected void RaisePropertyChanged(string name){PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(name));}
  public virtual Task OnNavigatedToAsync(object parameter,NavigationMode mode,IDictionary<string,object> state){return Task.CompletedTask;}
  public virtual void OnNavigatingFrom(NavigatingEventArgs args){}
 }
}
namespace Amugram.ViewModels.SignIn {
 using System;
 using System.Collections.Generic;
 using System.Threading.Tasks;
 using Telegram.Td.Api;
 using Amugram.Common;
 using Amugram.Controls;
 using Amugram.Entities;
 using Amugram.Services;
 using Windows.UI.Xaml.Controls;
 using Windows.UI.Xaml.Navigation;
 public sealed class SignInPasswordHarness : Amugram.ViewModels.TLViewModelBase {
  private AuthorizationStateWaitPassword _parameters;private int _operationVersion;private bool _isActive,_isResettable;private string _password,_passwordHint;
  public RelayCommand SendCommand{get;}public RelayCommand ForgotCommand{get;}public RelayCommand ResetCommand{get;}
  public string Password{get{return _password;}set{_password=value;}}
  public string PasswordHint{get{return _passwordHint;}set{_passwordHint=value;}}
  public bool IsResettable{get{return _isResettable;}set{if(_isResettable!=value){_isResettable=value;ResetCommand?.RaiseCanExecuteChanged();}}}
  private bool CanStartOperation=>_isActive&&_parameters!=null&&!IsLoading;
  public SignInPasswordHarness(IProtoService proto):base(proto,null,null,null){SendCommand=new RelayCommand(()=>{},()=>CanStartOperation);ForgotCommand=new RelayCommand(()=>{},()=>CanStartOperation);ResetCommand=new RelayCommand(()=>{},()=>CanStartOperation&&IsResettable);}
'@ + $methods + @'
 }
}
namespace Amugram.Test {
 using System;
 using System.Threading.Tasks;
 using Telegram.Td.Api;
 using Amugram.Entities;
 using Amugram.Services;
 using Amugram.Controls;
 using Amugram.ViewModels.SignIn;
 using Windows.UI.Xaml.Controls;
 using Windows.UI.Xaml.Navigation;
 public static class SignInPasswordLifecycleChecks {
  private static void Check(bool value,string name){if(!value)throw new InvalidOperationException(name);}
  private static async Task Invoke(SignInPasswordHarness vm,string method){var m=vm.GetType().GetMethod(method,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);if(m==null)throw new InvalidOperationException("Missing "+method);await (Task)m.Invoke(vm,null);}
  private static SignInPasswordHarness Create(MockProtoService proto,bool hasEmail=true){proto.AuthorizationState=new AuthorizationStateWaitPassword{HasRecoveryEmailAddress=hasEmail,PasswordHint="hint"};var vm=new SignInPasswordHarness(proto);vm.OnNavigatedToAsync(null,NavigationMode.New,new System.Collections.Generic.Dictionary<string,object>()).GetAwaiter().GetResult();return vm;}
  public static async Task Run(){
   MessagePopup.Reset();
   var noAuthProto=new MockProtoService{AuthorizationState=new OtherObject()};var noAuth=new SignInPasswordHarness(noAuthProto);
   Check(!noAuth.SendCommand.CanExecute()&&!noAuth.ForgotCommand.CanExecute()&&!noAuth.ResetCommand.CanExecute(),"Inactive page exposed authentication commands.");
   await noAuth.OnNavigatedToAsync(null,NavigationMode.New,new System.Collections.Generic.Dictionary<string,object>());
   Check(!noAuth.SendCommand.CanExecute()&&!noAuth.ForgotCommand.CanExecute()&&noAuth.PasswordHint==null,"A non-password auth state reused stale authorization state.");
   await Invoke(noAuth,"SendCoreAsync");await Invoke(noAuth,"ForgotCoreAsync");await Invoke(noAuth,"ResetCoreAsync");
   Check(noAuthProto.Requests.Count==0,"A stale page sent an authentication or account-reset request.");

   var proto=new MockProtoService();var vm=Create(proto,true);
   Check(vm.PasswordHint=="hint"&&vm.SendCommand.CanExecute()&&vm.ForgotCommand.CanExecute()&&!vm.ResetCommand.CanExecute(),"WaitPassword state did not initialize the active commands safely.");
   var invalid=0;vm.PropertyChanged+=(s,e)=>{if(e.PropertyName=="PASSWORD_INVALID")invalid++;};
   vm.Password="";await Invoke(vm,"SendCoreAsync");Check(proto.Requests.Count==0&&invalid==1&&!vm.IsLoading,"Empty password was submitted or validation state was not restored.");

   var pendingSend=new TaskCompletionSource<BaseObject>();proto.Respond=f=>pendingSend.Task;vm.Password="wrong";var send=Invoke(vm,"SendCoreAsync");
   Check(proto.Requests.Count==1&&proto.Requests[0] is CheckAuthenticationPassword&&((CheckAuthenticationPassword)proto.Requests[0]).Password=="wrong","Password request did not preserve the entered password.");
   Check(vm.IsLoading&&!vm.SendCommand.CanExecute()&&!vm.ForgotCommand.CanExecute()&&!vm.ResetCommand.CanExecute(),"Pending password operation did not block duplicate commands.");
   await Invoke(vm,"SendCoreAsync");Check(proto.Requests.Count==1,"Duplicate password request was sent.");
   pendingSend.SetResult(new Error(ErrorType.PASSWORD_HASH_INVALID.ToString(),400,"PASSWORD_HASH_INVALID"));await send;proto.Respond=null;
   Check(vm.Password==""&&invalid==2&&!vm.IsLoading&&vm.SendCommand.CanExecute(),"Invalid password response did not clear input and restore retry state.");
   MessagePopup.Reset();proto.Response=new Error(ErrorType.OTHER.ToString(),500,"synthetic password error");vm.Password="retry";await Invoke(vm,"SendCoreAsync");
   Check(MessagePopup.Messages.Contains("synthetic password error")&&!vm.IsLoading&&vm.SendCommand.CanExecute(),"Unexpected password error was not shown or retryable.");
   MessagePopup.Reset();proto.Failure=new InvalidOperationException("transport failure");await Invoke(vm,"SendCoreAsync");proto.Failure=null;
   Check(MessagePopup.Messages.Contains("localized-error")&&!vm.IsLoading&&vm.SendCommand.CanExecute(),"Password exception left the flow stuck or lacked fallback feedback.");
   MessagePopup.Reset();proto.Response=new Error(ErrorType.OTHER.ToString(),420,"FLOOD_WAIT_30");await Invoke(vm,"SendCoreAsync");
   Check(AlertsService.Floods.Contains("FLOOD_WAIT_30")&&!vm.IsLoading&&vm.SendCommand.CanExecute(),"Password flood wait was not surfaced or retryable.");
   MessagePopup.Reset();proto.Response=new OtherObject();await Invoke(vm,"SendCoreAsync");
   Check(MessagePopup.Messages.Contains("localized-error")&&!vm.IsLoading,"Unexpected password response had no safe fallback.");
   MessagePopup.Reset();proto.Response=new Ok();await Invoke(vm,"SendCoreAsync");
   Check(MessagePopup.Messages.Count==0&&!vm.IsLoading&&vm.SendCommand.CanExecute(),"Successful password response showed an error or stayed busy.");

   MessagePopup.Reset();var noEmail=Create(new MockProtoService(),false);var noEmailProto=(MockProtoService)GetProto(noEmail);
   await Invoke(noEmail,"ForgotCoreAsync");
   Check(noEmailProto.Requests.Count==0&&MessagePopup.Messages.Contains("localized-no-email")&&noEmail.IsResettable&&noEmail.ResetCommand.CanExecute(),"No-email recovery did not expose its confirmed reset option.");
   MessagePopup.Reset();MessagePopup.NextConfirm=ContentDialogResult.Secondary;await Invoke(noEmail,"ResetCoreAsync");
   Check(noEmailProto.Requests.Count==0&&!noEmail.IsLoading&&noEmail.ResetCommand.CanExecute(),"Canceling account reset sent DeleteAccount or left the command busy.");

   MessagePopup.Reset();var delayedConfirm=new TaskCompletionSource<ContentDialogResult>();MessagePopup.PendingConfirm=delayedConfirm;
   var staleReset=Invoke(noEmail,"ResetCoreAsync");Check(noEmail.IsLoading&&!noEmail.ResetCommand.CanExecute()&&MessagePopup.Messages.Count==1,"Reset confirmation did not hold the busy guard.");
   noEmail.OnNavigatingFrom(new NavigatingEventArgs{Suspending=false});delayedConfirm.SetResult(ContentDialogResult.Primary);await staleReset;
   Check(noEmailProto.Requests.Count==0&&!noEmail.SendCommand.CanExecute()&&!noEmail.ForgotCommand.CanExecute()&&!noEmail.ResetCommand.CanExecute(),"Stale confirmation deleted an account or re-enabled commands after navigation.");

   var recoveryProto=new MockProtoService();var recovery=Create(recoveryProto,true);
   var pendingRecovery=new TaskCompletionSource<BaseObject>();recoveryProto.Respond=f=>pendingRecovery.Task;
   var forgot=Invoke(recovery,"ForgotCoreAsync");Check(recoveryProto.Requests.Count==1&&recoveryProto.Requests[0] is RequestAuthenticationPasswordRecovery,"Forgot-password did not request the existing recovery code.");
   Check(recovery.IsLoading&&!recovery.ForgotCommand.CanExecute(),"Recovery request did not block duplicate calls.");await Invoke(recovery,"ForgotCoreAsync");Check(recoveryProto.Requests.Count==1,"Duplicate recovery request was sent.");pendingRecovery.SetResult(new Error(ErrorType.OTHER.ToString(),500,"synthetic request error"));await forgot;recoveryProto.Respond=null;
   Check(MessagePopup.Messages.Contains("synthetic request error")&&!recovery.IsLoading&&recovery.ForgotCommand.CanExecute(),"Recovery request error was not retryable.");
   MessagePopup.Reset();recoveryProto.Response=new Ok();await Invoke(recovery,"ForgotCoreAsync");
   Check(recoveryProto.Requests.Count==2&&MessagePopup.Messages.Count==0&&!recovery.IsLoading,"Successful recovery request produced an error or remained busy.");
   recoveryProto.Failure=new InvalidOperationException("request transport");MessagePopup.Reset();await Invoke(recovery,"ForgotCoreAsync");recoveryProto.Failure=null;
   Check(MessagePopup.Messages.Contains("localized-error")&&!recovery.IsLoading&&recovery.ForgotCommand.CanExecute(),"Recovery request exception left the flow stuck or lacked fallback feedback.");

   var resetProto=new MockProtoService();var reset=Create(resetProto,false);await Invoke(reset,"ForgotCoreAsync");MessagePopup.Reset();
   var pendingDelete=new TaskCompletionSource<BaseObject>();resetProto.Respond=f=>pendingDelete.Task;MessagePopup.NextConfirm=ContentDialogResult.Primary;
   var resetTask=Invoke(reset,"ResetCoreAsync");Check(resetProto.Requests.Count==1&&resetProto.Requests[0] is DeleteAccount,"Explicit reset confirmation did not dispatch the existing DeleteAccount call.");
   var deletion=(DeleteAccount)resetProto.Requests[0];Check(deletion.Reason=="Forgot password"&&deletion.Password==string.Empty,"DeleteAccount parameters changed.");
   Check(reset.IsLoading&&!reset.ResetCommand.CanExecute(),"Pending reset did not block duplicate confirmations.");await Invoke(reset,"ResetCoreAsync");Check(resetProto.Requests.Count==1,"Duplicate DeleteAccount request was sent.");
   pendingDelete.SetResult(new Error(ErrorType.OTHER.ToString(),400,"2FA_CONFIRM_WAIT_86400"));await resetTask;resetProto.Respond=null;
   Check(MessagePopup.Messages.Contains("2FA_CONFIRM_WAIT_86400")&&!reset.IsLoading&&reset.ResetCommand.CanExecute(),"Reset wait/error response was not shown and retryable.");

   MessagePopup.Reset();resetProto.Response=new Error(ErrorType.OTHER.ToString(),400,"2FA_RECENT_CONFIRM");MessagePopup.NextConfirm=ContentDialogResult.Primary;await Invoke(reset,"ResetCoreAsync");
   Check(MessagePopup.Messages.Contains("localized-reset-cancelled")&&!reset.IsLoading,"Recent-confirm reset error lost its existing localized handling.");
   MessagePopup.Reset();resetProto.Response=new Ok();MessagePopup.NextConfirm=ContentDialogResult.Primary;await Invoke(reset,"ResetCoreAsync");
   Check(resetProto.Requests.Count==3&&!reset.IsLoading&&MessagePopup.Messages.Count==1&&MessagePopup.Messages[0]=="localized-reset-warning","Confirmed successful reset did not complete cleanly.");
   resetProto.Failure=new InvalidOperationException("delete transport");MessagePopup.Reset();MessagePopup.NextConfirm=ContentDialogResult.Primary;await Invoke(reset,"ResetCoreAsync");resetProto.Failure=null;
   Check(MessagePopup.Messages.Contains("localized-error")&&!reset.IsLoading&&reset.ResetCommand.CanExecute(),"Reset exception left the flow stuck or lacked fallback feedback.");

   MessagePopup.Reset();var staleProto=new MockProtoService();var stale=Create(staleProto,true);var pendingStale=new TaskCompletionSource<BaseObject>();staleProto.Respond=f=>pendingStale.Task;stale.Password="secret";var staleSend=Invoke(stale,"SendCoreAsync");
   stale.OnNavigatingFrom(new NavigatingEventArgs{Suspending=false});pendingStale.SetResult(new Error(ErrorType.OTHER.ToString(),500,"stale error"));await staleSend;
   Check(!MessagePopup.Messages.Contains("stale error")&&stale.Password==""&&!stale.IsLoading&&!stale.SendCommand.CanExecute(),"Stale password response updated UI or retained secret after leaving.");

   MessagePopup.Reset();var reentryProto=new MockProtoService();var reentry=Create(reentryProto,true);
   var oldResponse=new TaskCompletionSource<BaseObject>();var currentResponse=new TaskCompletionSource<BaseObject>();
   reentryProto.Respond=f=>reentryProto.Requests.Count==1?oldResponse.Task:currentResponse.Task;
   reentry.Password="old-password";var oldOperation=Invoke(reentry,"SendCoreAsync");
   reentry.OnNavigatingFrom(new NavigatingEventArgs{Suspending=false});
   reentryProto.AuthorizationState=new AuthorizationStateWaitPassword{HasRecoveryEmailAddress=true,PasswordHint="new-hint"};
   await reentry.OnNavigatedToAsync(null,NavigationMode.New,new System.Collections.Generic.Dictionary<string,object>());
   reentry.Password="new-password";var currentOperation=Invoke(reentry,"SendCoreAsync");
   Check(reentryProto.Requests.Count==2&&reentry.IsLoading,"Re-entered password flow did not start its own guarded request.");
   oldResponse.SetResult(new Error(ErrorType.OTHER.ToString(),500,"old screen response"));await oldOperation;
   Check(reentry.IsLoading&&!reentry.SendCommand.CanExecute()&&!MessagePopup.Messages.Contains("old screen response"),"Old operation cleared the new busy state or showed stale UI after re-entry.");
   currentResponse.SetResult(new Ok());await currentOperation;
   Check(!reentry.IsLoading&&reentry.SendCommand.CanExecute(),"Current operation did not restore commands after the stale operation completed.");
  }
  private static object GetProto(SignInPasswordHarness vm){var property=typeof(Amugram.ViewModels.TLViewModelBase).GetProperty("ProtoService");return property.GetValue(vm);}
 }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp
$null = [Amugram.Test.SignInPasswordLifecycleChecks]::Run().GetAwaiter().GetResult()

Write-Output 'PASS: SignInPassword production lifecycle, command gating, validation/retry, recovery request, confirmed reset mock, errors/exceptions, stale navigation, and C# 7.3 behavior passed; no real authentication or account requests were made.'
