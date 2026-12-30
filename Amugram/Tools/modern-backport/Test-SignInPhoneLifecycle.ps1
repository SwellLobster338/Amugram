$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
$sourcePath = Join-Path $repoRoot 'Amugram\Amugram\ViewModels\SignIn\SignInViewModel.cs'
$rootNavigationPath = Join-Path $repoRoot 'Amugram\Amugram\Common\TLRootNavigationService.cs'
$protoServicePath = Join-Path $repoRoot 'Amugram\Amugram\Services\ProtoService.cs'
$source = [System.IO.File]::ReadAllText($sourcePath)
$rootNavigation = [System.IO.File]::ReadAllText($rootNavigationPath)
$protoService = [System.IO.File]::ReadAllText($protoServicePath)

function Assert-Condition([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAIL: $Message" }
    Write-Output "PASS: $Message"
}

function Get-MethodSource([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "FAIL: Production method not found: $Signature" }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "FAIL: Production method body missing: $Signature" }

    $depth = 0
    $state = 'Code'
    for ($index = $open; $index -lt $Text.Length; $index++) {
        $character = $Text[$index]
        $next = if ($index + 1 -lt $Text.Length) { $Text[$index + 1] } else { [char]0 }
        switch ($state) {
            'Code' {
                if ($character -eq '/' -and $next -eq '/') { $state = 'LineComment'; $index++ }
                elseif ($character -eq '/' -and $next -eq '*') { $state = 'BlockComment'; $index++ }
                elseif ($character -eq '@' -and $next -eq '"') { $state = 'VerbatimString'; $index++ }
                elseif ($character -eq '"') { $state = 'String' }
                elseif ($character -eq "'") { $state = 'Char' }
                elseif ($character -eq '{') { $depth++ }
                elseif ($character -eq '}') {
                    $depth--
                    if ($depth -eq 0) { return $Text.Substring($start, $index - $start + 1) }
                }
            }
            'LineComment' { if ($character -eq "`n") { $state = 'Code' } }
            'BlockComment' { if ($character -eq '*' -and $next -eq '/') { $state = 'Code'; $index++ } }
            'String' {
                if ($character -eq '\') { $index++ }
                elseif ($character -eq '"') { $state = 'Code' }
            }
            'VerbatimString' {
                if ($character -eq '"' -and $next -eq '"') { $index++ }
                elseif ($character -eq '"') { $state = 'Code' }
            }
            'Char' {
                if ($character -eq '\') { $index++ }
                elseif ($character -eq "'") { $state = 'Code' }
            }
        }
    }
    throw "FAIL: Unterminated production method: $Signature"
}

$methodSignatures = @(
    'public override bool IsLoading',
    'private async void SendExecute()',
    'private bool CanSendPhoneNumber()',
    'private static bool IsPhoneNumberAuthenticationState(AuthorizationState state)',
    'private async Task SendCoreAsync()',
    'private bool IsCurrentSignInView(int generation)',
    'private async Task ShowSignInMessageAsync(string message, int generation)',
    'public override Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending)'
)
$productionMethods = ($methodSignatures | ForEach-Object { Get-MethodSource $source $_ }) -join "`r`n"

Assert-Condition ($source -match 'SendCommand = new RelayCommand\(SendExecute, CanSendPhoneNumber\)' -and
    $source -match 'private bool CanSendPhoneNumber\(\)[\s\S]*?!IsLoading && !_sendingPhoneNumber[\s\S]*?IsPhoneNumberAuthenticationState\(ProtoService.GetAuthorizationState\(\)\)' -and
    $source -match 'private static bool IsPhoneNumberAuthenticationState\(AuthorizationState state\)[\s\S]*?AuthorizationStateWaitPhoneNumber[\s\S]*?AuthorizationStateWaitPassword') 'Send command allows only TDLib authorization input states and rejects null/pre-parameter states'
Assert-Condition ($source -match '!_countryCodeRequested && authState != null[\s\S]*?AuthorizationStateWaitTdlibParameters[\s\S]*?AuthorizationStateClosed[\s\S]*?ProtoService\.Send\(new GetCountryCode\(\)' -and
    $source -match 'signin\.country\.request\.deferred:state=') 'Country detection waits until TDLib initialization has left its parameter setup state'
Assert-Condition ($source -match 'GlobalizationPreferences\.HomeGeographicRegion[\s\S]*?GotUserCountry\(homeRegion\)' -and
    $source -match 'SelectedCountry == null && string\.IsNullOrEmpty\(PhoneNumber\)') 'Phone entry can show a local device region immediately without replacing a selected country or number'
Assert-Condition ($source -match 'signin\.phone\.loading:' -and $source -match 'signin\.auth\.navigate:state=' -and
    $protoService -match 'TDLib\.parameters\.response:') 'Sign-in and TDLib parameter transitions leave bounded diagnostics for future hangs'
Assert-Condition ($source -match 'public override bool IsLoading[\s\S]*?base\.IsLoading = value[\s\S]*?SendCommand\?\.RaiseCanExecuteChanged\(\)') 'Loading changes notify the sign-in command so the real button recovers its enabled state'
Assert-Condition ($source -match 'SetAuthenticationPhoneNumber\(phoneNumber, new PhoneNumberAuthenticationSettings\(false, false, false, false, false, null, new string\[0\]\)\)') 'The established TDLib request and authentication settings are unchanged'
Assert-Condition ($source -match 'if \(ProtoService\.AuthorizationState is AuthorizationStateWaitOtherDeviceConfirmation\)[\s\S]*?_sessionService\.SetAuthenticationPhoneNumberAsync\(function\)[\s\S]*?ProtoService\.SendAsync\(function\)') 'Existing normal and device-confirmation request routes remain intact'
Assert-Condition ($source -match 'finally[\s\S]*?_sendingPhoneNumber = false[\s\S]*?SendCommand\.RaiseCanExecuteChanged\(\)') 'Every completed attempt releases the reentrant guard and refreshes the command'
Assert-Condition ($source -match 'requestAccepted = true[\s\S]*?if \(!requestAccepted \|\| !IsCurrentSignInView\(viewGeneration\)\)[\s\S]*?IsLoading = false') 'Only a current accepted request keeps loading until authorization routing advances'
Assert-Condition ($source -match 'OnNavigatedFromAsync[\s\S]*?if \(!suspending\)[\s\S]*?_signInViewGeneration\+\+') 'Leaving the page marks pending callbacks stale without invalidating suspension'
Assert-Condition ($rootNavigation -match 'AuthorizationStateWaitCode[\s\S]*?Navigate\(typeof\(SignInSentCodePage\)\)') 'Accepted TDLib authorization continues into the existing code-entry route'

$code = @"
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml.Controls;

namespace Windows.UI.Xaml.Controls { public enum ContentDialogResult { None, Primary, Secondary } }

namespace Telegram.Td.Api
{
    public class BaseObject { }
    public class Function : BaseObject { }
    public sealed class Ok : BaseObject { }
    public sealed class OtherObject : BaseObject { }
    public class AuthorizationState { }
    public sealed class AuthorizationStateWaitPhoneNumber : AuthorizationState { }
    public sealed class AuthorizationStateWaitTdlibParameters : AuthorizationState { }
    public sealed class AuthorizationStateWaitPremiumPurchase : AuthorizationState { }
    public sealed class AuthorizationStateWaitEmailAddress : AuthorizationState { }
    public sealed class AuthorizationStateWaitEmailCode : AuthorizationState { }
    public sealed class AuthorizationStateWaitCode : AuthorizationState { }
    public sealed class AuthorizationStateWaitRegistration : AuthorizationState { }
    public sealed class AuthorizationStateWaitPassword : AuthorizationState { }
    public sealed class AuthorizationStateWaitOtherDeviceConfirmation : AuthorizationState { }
    public sealed class Destroy : Function { }
    public sealed class PhoneNumberAuthenticationSettings
    {
        public readonly bool AllowFlashCall, AllowMissedCall, IsCurrentPhoneNumber, AllowSmsRetrieverApi, AllowFirebase;
        public readonly object AuthenticationTokens;
        public readonly string[] FirebaseTokens;
        public PhoneNumberAuthenticationSettings(bool flash, bool missed, bool current, bool sms, bool firebase, object authTokens, string[] firebaseTokens)
        {
            AllowFlashCall = flash; AllowMissedCall = missed; IsCurrentPhoneNumber = current;
            AllowSmsRetrieverApi = sms; AllowFirebase = firebase; AuthenticationTokens = authTokens; FirebaseTokens = firebaseTokens;
        }
    }
    public sealed class SetAuthenticationPhoneNumber : Function
    {
        public readonly string PhoneNumber;
        public readonly PhoneNumberAuthenticationSettings Settings;
        public SetAuthenticationPhoneNumber(string phone, PhoneNumberAuthenticationSettings settings) { PhoneNumber = phone; Settings = settings; }
    }
    public enum ErrorType { PHONE_NUMBER_INVALID, PHONE_PASSWORD_FLOOD, PHONE_NUMBER_FLOOD, PHONE_NUMBER_BANNED, PHONE_CODE_EMPTY, PHONE_CODE_INVALID, PHONE_CODE_EXPIRED }
    public sealed class Error : BaseObject
    {
        public readonly int Code;
        public readonly string Message;
        public Error(int code, string message) { Code = code; Message = message; }
    }
    public sealed class User { public string PhoneNumber; }
}

namespace Amugram.Common
{
    public static class Settings { public static bool UseTestDC; }
    public sealed class RelayCommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;
        public int RaiseCount;
        public RelayCommand(Action execute, Func<bool> canExecute) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute() { return _canExecute == null || _canExecute(); }
        public void Execute() { if (CanExecute()) _execute(); }
        public void RaiseCanExecuteChanged() { RaiseCount++; }
    }
    public static class StartupDiagnostics
    {
        public static readonly List<string> Failures = new List<string>();
        public static readonly List<string> Stages = new List<string>();
        public static void Stage(string value) { Stages.Add(value); }
        public static void Failure(Exception exception, string context) { Failures.Add(context + ":" + exception.Message); }
    }
}

namespace Amugram.Services
{
    using Telegram.Td.Api;
    public sealed class FakeProtoService
    {
        public AuthorizationState AuthorizationState = new AuthorizationStateWaitPhoneNumber();
        public AuthorizationState GetAuthorizationState() { return AuthorizationState; }
        public int Calls, DestroyCalls;
        public Function LastFunction;
        public BaseObject Response;
        public Exception Failure;
        public TaskCompletionSource<BaseObject> Pending;
        public Task<BaseObject> SendAsync(Function function)
        {
            Calls++;
            LastFunction = function;
            if (Failure != null) throw Failure;
            return Pending != null ? Pending.Task : Task.FromResult(Response);
        }
        public void Send(Function function) { if (function is Destroy) DestroyCalls++; }
        public User GetUser(long id) { return null; }
    }
    public sealed class FakeSessionService
    {
        public int Calls;
        public Function LastFunction;
        public BaseObject Response = new Ok();
        public Exception Failure;
        public TaskCompletionSource<BaseObject> Pending;
        public Task<BaseObject> SetAuthenticationPhoneNumberAsync(SetAuthenticationPhoneNumber function)
        {
            Calls++; LastFunction = function;
            if (Failure != null) throw Failure;
            return Pending != null ? Pending.Task : Task.FromResult(Response);
        }
    }
    public sealed class FakeNotificationsService
    {
        public int Calls;
        public Exception Failure;
        public TaskCompletionSource<bool> Pending;
        public Task CloseAsync()
        {
            Calls++;
            if (Failure != null) throw Failure;
            return Pending != null ? Pending.Task : Task.CompletedTask;
        }
    }
    public sealed class FakeSessionSettings { public bool UseTestDC; }
    public sealed class FakeSession
    {
        public long UserId;
        public FakeSessionSettings Settings = new FakeSessionSettings();
        public FakeProtoService ProtoService = new FakeProtoService();
    }
    public sealed class FakeLifetimeService
    {
        public readonly List<FakeSession> Items = new List<FakeSession>();
        public FakeSession PreviousItem;
    }
    public static class ErrorExtensions
    {
        public static bool TypeEquals(this Error error, ErrorType type)
        {
            if (error == null || error.Message == null) return false;
            var value = error.Message.Split(':')[0];
            ErrorType parsed;
            return Enum.TryParse<ErrorType>(value, true, out parsed) && parsed == type;
        }
    }
}

namespace Amugram.Controls
{
    using Windows.UI.Xaml.Controls;
    public static class MessagePopup
    {
        public static readonly List<string> Messages = new List<string>();
        public static bool ThrowOnShow;
        public static TaskCompletionSource<ContentDialogResult> Pending;
        public static ContentDialogResult Confirmation = ContentDialogResult.None;
        public static Task<ContentDialogResult> ShowAsync(string message, string title = null, string primary = null, string secondary = null)
        {
            Messages.Add(message);
            if (ThrowOnShow) throw new InvalidOperationException("Mock dialog host failure.");
            if (Pending != null) return Pending.Task;
            return Task.FromResult(Confirmation);
        }
        public static void Reset()
        {
            Messages.Clear(); ThrowOnShow = false; Pending = null; Confirmation = ContentDialogResult.None;
        }
    }
}

namespace Amugram.Strings
{
    public static class Resources
    {
        public static readonly string AccountAlreadyLoggedIn = "localized-account-already-logged-in";
        public static readonly string AppName = "Amugram";
        public static readonly string AccountSwitch = "Switch";
        public static readonly string OK = "OK";
        public static readonly string InvalidPhoneNumber = "localized-invalid-phone";
        public static readonly string FloodWait = "localized-flood-wait";
        public static readonly string PhoneNumberFlood = "localized-phone-flood";
        public static readonly string BannedPhoneNumber = "localized-banned-phone";
        public static readonly string InvalidCode = "localized-invalid-code";
        public static readonly string CodeExpired = "localized-code-expired";
        public static readonly string ErrorOccurred = "localized-error-occurred";
    }
}

namespace Amugram.Testing
{
    using Amugram.Common;
    using Amugram.Controls;
    using Amugram.Services;
    using Telegram.Td.Api;
    public abstract class NavigationBase
    {
        public virtual bool IsLoading { get; set; }
        public virtual Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending) { return Task.CompletedTask; }
    }
    public sealed class SignInPhoneProbe : NavigationBase
    {
        public readonly FakeProtoService ProtoService = new FakeProtoService();
        private readonly FakeSessionService _sessionService = new FakeSessionService();
        private readonly FakeLifetimeService _lifetimeService = new FakeLifetimeService();
        private readonly FakeNotificationsService _notificationsService = new FakeNotificationsService();
        public string _phoneNumber = "+1 555 123 4567";
        private bool _sendingPhoneNumber;
        private int _signInViewGeneration;
        public int InvalidInputSignals;
        public RelayCommand SendCommand;
        public SignInPhoneProbe() { SendCommand = new RelayCommand(SendExecute, CanSendPhoneNumber); }
        public Task RunAsync() { return SendCoreAsync(); }
        public Task LeaveAsync(bool suspending = false) { return OnNavigatedFromAsync(null, suspending); }
        public TaskCompletionSource<BaseObject> ProtoPending { get { return ProtoService.Pending; } set { ProtoService.Pending = value; } }
        public TaskCompletionSource<BaseObject> SessionPending { set { _sessionService.Pending = value; } }
        public TaskCompletionSource<ContentDialogResult> PopupPending { set { MessagePopup.Pending = value; } }
        public FakeNotificationsService Notifications { get { return _notificationsService; } }
        public FakeSessionService SessionService { get { return _sessionService; } }
        public void SetAuthState(AuthorizationState state) { ProtoService.AuthorizationState = state; }
        public bool PhoneStateAllowed(object state) { return IsPhoneNumberAuthenticationState((AuthorizationState)state); }
        private void RaisePropertyChanged(string name) { if (name == "PHONE_NUMBER_INVALID") InvalidInputSignals++; }
        $productionMethods
    }
}

namespace Amugram.Testing
{
    using System;
    using System.Threading.Tasks;
    using Amugram.Common;
    using Amugram.Controls;
    using Telegram.Td.Api;
    public static class SignInPhoneLifecycleTests
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
            Console.WriteLine("PASS: " + message);
        }
        private static SignInPhoneProbe Create()
        {
            MessagePopup.Reset();
            return new SignInPhoneProbe();
        }
        public static void Run()
        {
            var beforeFirstState = Create();
            Check(!beforeFirstState.PhoneStateAllowed(null), "Phone authentication is blocked before the first TDLib state arrives");

            var parametersPending = Create();
            parametersPending.SetAuthState(new AuthorizationStateWaitTdlibParameters());
            Check(!parametersPending.SendCommand.CanExecute(), "Phone sign-in remains disabled while TDLib parameters are pending");
            parametersPending.RunAsync().GetAwaiter().GetResult();
            Check(parametersPending.ProtoService.Calls == 0, "A pending TDLib setup cannot send the phone authentication request");
            parametersPending.SetAuthState(new AuthorizationStateWaitPhoneNumber());
            Check(parametersPending.SendCommand.CanExecute(), "Phone sign-in becomes available after TDLib reaches the phone-number state");

            var success = Create();
            success.ProtoPending = new TaskCompletionSource<BaseObject>();
            var successOperation = success.RunAsync();
            Check(success.IsLoading && !success.SendCommand.CanExecute() && success.ProtoService.Calls == 1, "Ok request enters loading and disables the command");
            var sentFunction = success.ProtoService.LastFunction as SetAuthenticationPhoneNumber;
            Check(sentFunction != null && sentFunction.PhoneNumber == "15551234567", "TDLib request uses the existing normalized phone number and function");
            Check(sentFunction.Settings != null && !sentFunction.Settings.AllowFlashCall && !sentFunction.Settings.AllowMissedCall && !sentFunction.Settings.IsCurrentPhoneNumber && !sentFunction.Settings.AllowSmsRetrieverApi && !sentFunction.Settings.AllowFirebase && sentFunction.Settings.AuthenticationTokens == null && sentFunction.Settings.FirebaseTokens.Length == 0, "Authentication settings remain unchanged");
            success.SendCommand.Execute();
            success.RunAsync().GetAwaiter().GetResult();
            Check(success.ProtoService.Calls == 1, "Reentrant command execution cannot send a duplicate request");
            success.ProtoPending.SetResult(new Ok());
            successOperation.GetAwaiter().GetResult();
            Check(success.IsLoading && !success.SendCommand.CanExecute() && MessagePopup.Messages.Count == 0, "Accepted phone request stays locked pending authorization routing");

            var serverError = Create();
            serverError.ProtoService.Response = new Error(400, "PHONE_NUMBER_INVALID: rejected");
            serverError.RunAsync().GetAwaiter().GetResult();
            Check(!serverError.IsLoading && serverError.SendCommand.CanExecute(), "TDLib Error restores the loading and retry state");
            Check(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-invalid-phone", "Known server validation error keeps its localized message");

            var unknownServerError = Create();
            const string serverMessage = "SERVER_REJECTED: phone cannot be used";
            unknownServerError.ProtoService.Response = new Error(500, serverMessage);
            unknownServerError.RunAsync().GetAwaiter().GetResult();
            Check(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == serverMessage, "Unrecognized server error remains visible instead of being replaced by a generic message");
            Check(!unknownServerError.IsLoading && unknownServerError.SendCommand.CanExecute(), "Unrecognized server rejection still restores retry availability");

            var requestException = Create();
            requestException.ProtoService.Failure = new InvalidOperationException("Mock transport failure.");
            requestException.RunAsync().GetAwaiter().GetResult();
            Check(!requestException.IsLoading && requestException.SendCommand.CanExecute(), "Synchronous transport exception restores loading and retry state");
            Check(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-error-occurred", "Transport exception shows the localized retryable error");

            var notificationException = Create();
            notificationException.Notifications.Failure = new InvalidOperationException("Mock notification close failure.");
            notificationException.RunAsync().GetAwaiter().GetResult();
            Check(notificationException.ProtoService.Calls == 0 && !notificationException.IsLoading && notificationException.SendCommand.CanExecute(), "Notification-close exception is recovered before an auth request is sent");

            var unexpected = Create();
            unexpected.ProtoService.Response = new OtherObject();
            unexpected.RunAsync().GetAwaiter().GetResult();
            Check(!unexpected.IsLoading && unexpected.SendCommand.CanExecute(), "Unexpected TDLib response restores the retryable state");
            Check(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-error-occurred", "Unexpected TDLib response surfaces a localized fallback error");

            var internalCancellation = Create();
            internalCancellation.ProtoService.Response = new Error(-1000, "internal cancellation");
            internalCancellation.RunAsync().GetAwaiter().GetResult();
            Check(!internalCancellation.IsLoading && internalCancellation.SendCommand.CanExecute() && MessagePopup.Messages.Count == 0, "Internal cancellation remains silent and unlocks retry");

            var dialogFailure = Create();
            dialogFailure.ProtoService.Response = new Error(400, "PHONE_NUMBER_INVALID");
            MessagePopup.ThrowOnShow = true;
            dialogFailure.RunAsync().GetAwaiter().GetResult();
            Check(!dialogFailure.IsLoading && dialogFailure.SendCommand.CanExecute(), "Error-dialog failure cannot strand loading or the command lock");

            var pendingError = Create();
            pendingError.ProtoPending = new TaskCompletionSource<BaseObject>();
            var delayedPopup = new TaskCompletionSource<ContentDialogResult>();
            pendingError.PopupPending = delayedPopup;
            var delayedErrorOperation = pendingError.RunAsync();
            pendingError.ProtoPending.SetResult(new Error(400, "PHONE_NUMBER_INVALID"));
            var popupWait = 0;
            while (MessagePopup.Messages.Count == 0 && popupWait++ < 1000) Task.Delay(1).GetAwaiter().GetResult();
            Check(!pendingError.IsLoading && !pendingError.SendCommand.CanExecute() && pendingError.ProtoService.Calls == 1, "A pending error dialog keeps an in-flight attempt locked after loading is cleared");
            pendingError.SendCommand.Execute();
            pendingError.RunAsync().GetAwaiter().GetResult();
            Check(pendingError.ProtoService.Calls == 1, "No second request starts while an earlier error path is still unwinding");
            delayedPopup.SetResult(ContentDialogResult.None);
            delayedErrorOperation.GetAwaiter().GetResult();
            Check(pendingError.SendCommand.CanExecute(), "Retry becomes available after the previous error path fully completes");

            var staleError = Create();
            staleError.ProtoPending = new TaskCompletionSource<BaseObject>();
            var staleErrorOperation = staleError.RunAsync();
            staleError.LeaveAsync().GetAwaiter().GetResult();
            staleError.ProtoPending.SetResult(new Error(400, "PHONE_NUMBER_INVALID: stale"));
            staleErrorOperation.GetAwaiter().GetResult();
            Check(MessagePopup.Messages.Count == 0, "Stale server error does not open a dialog after leaving the sign-in page");
            Check(!staleError.IsLoading && staleError.SendCommand.CanExecute(), "Stale rejection releases loading and re-enables retry on return");

            var staleSuccess = Create();
            staleSuccess.ProtoPending = new TaskCompletionSource<BaseObject>();
            var staleSuccessOperation = staleSuccess.RunAsync();
            staleSuccess.LeaveAsync().GetAwaiter().GetResult();
            staleSuccess.ProtoPending.SetResult(new Ok());
            staleSuccessOperation.GetAwaiter().GetResult();
            Check(!staleSuccess.IsLoading && staleSuccess.SendCommand.CanExecute(), "Stale accepted response cannot leave an obsolete loading lock");

            var deviceConfirmation = Create();
            deviceConfirmation.SetAuthState(new AuthorizationStateWaitOtherDeviceConfirmation());
            deviceConfirmation.SessionService.Response = new Ok();
            deviceConfirmation.RunAsync().GetAwaiter().GetResult();
            Check(deviceConfirmation.SessionService.Calls == 1 && deviceConfirmation.ProtoService.Calls == 0, "Device-confirmation auth state preserves the existing session-service request route");
            Check(deviceConfirmation.SessionService.LastFunction is SetAuthenticationPhoneNumber, "Device-confirmation route keeps the same SetAuthenticationPhoneNumber API");
        }
    }
}
"@

Add-Type -TypeDefinition $code -CompilerOptions '/langversion:7.3' -ErrorAction Stop
[Amugram.Testing.SignInPhoneLifecycleTests]::Run()
Write-Output 'PASS: SignInViewModel production-method mock lifecycle checks complete. No real TDLib, network, account, build, or install action was performed.'
