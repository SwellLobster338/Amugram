$ErrorActionPreference = 'Stop'

# This harness executes the production method bodies inside an isolated C# host.
# No application services, live TDLib client, account, or real password is used.
# The TDLib request/response shapes were checked against the project's existing
# ARM Telegram.Td.winmd (SetPassword, PasswordState, recovery-email code types);
# project notes identify the shipped TDLib as 1.8.67. See BATCH_LOG.md and
# Inspect-TdApi.ps1. The schema operations exercised here are setPassword,
# checkRecoveryEmailAddressCode, and resendRecoveryEmailAddressCode.

function Get-ProductionBlock([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production block not found: $signature" }

    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production block body not found: $signature" }

    $depth = 0
    $state = 'Code'
    $index = $open
    while ($index -lt $text.Length) {
        $character = $text[$index]
        $next = if ($index + 1 -lt $text.Length) { $text[$index + 1] } else { [char]0 }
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
                    if ($depth -eq 0) { return $text.Substring($start, $index - $start + 1) }
                }
            }
            'LineComment' { if ($character -eq "`n") { $state = 'Code' } }
            'BlockComment' {
                if ($character -eq '*' -and $next -eq '/') { $state = 'Code'; $index++ }
            }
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
        $index++
    }
    throw "Unbalanced production block: $signature"
}

function Read-ProductionFile([string]$relativePath) {
    $path = Join-Path $PSScriptRoot $relativePath
    return [IO.File]::ReadAllText((Resolve-Path -LiteralPath $path))
}

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$confirmSource = Read-ProductionFile '../../Amugram/ViewModels/Settings/Password/SettingsPasswordConfirmViewModel.cs'
$createSource = Read-ProductionFile '../../Amugram/ViewModels/Settings/Password/SettingsPasswordCreateViewModel.cs'
$hintSource = Read-ProductionFile '../../Amugram/ViewModels/Settings/Password/SettingsPasswordHintViewModel.cs'
$emailSource = Read-ProductionFile '../../Amugram/ViewModels/Settings/Password/SettingsPasswordEmailViewModel.cs'
$doneSource = Read-ProductionFile '../../Amugram/ViewModels/Settings/Password/SettingsPasswordDoneViewModel.cs'

$confirmNavigate = Get-ProductionBlock $confirmSource 'public override Task OnNavigatedToAsync('
$confirmFrom = Get-ProductionBlock $confirmSource 'public override Task OnNavigatedFromAsync('
$confirmCode = Get-ProductionBlock $confirmSource 'public string Code'
$confirmCode = $confirmCode.Replace('SendExecute();', 'RunSendAsync().GetAwaiter();')
$confirmResend = Get-ProductionBlock $confirmSource 'private async void ResendExecute()'
$confirmResend = $confirmResend.Replace('private async void ResendExecute()', 'public async Task RunResendAsync()')
$confirmSend = Get-ProductionBlock $confirmSource 'private async void SendExecute()'
$confirmSend = $confirmSend.Replace('private async void SendExecute()', 'public async Task RunSendAsync()')
$confirmCurrent = Get-ProductionBlock $confirmSource 'private bool IsCurrentPage('
$confirmLoading = Get-ProductionBlock $confirmSource 'private void SetLoading('
$confirmFailure = Get-ProductionBlock $confirmSource 'private async Task ShowFailureAsync('
$confirmError = Get-ProductionBlock $confirmSource 'private async Task ShowErrorAsync('

$createSend = Get-ProductionBlock $createSource 'private async void SendExecute()'
$createSend = $createSend.Replace('private async void SendExecute()', 'public async Task RunCreateAsync()')
$hintNavigate = Get-ProductionBlock $hintSource 'public override Task OnNavigatedToAsync('
$hintSend = Get-ProductionBlock $hintSource 'private async void SendExecute()'
$hintSend = $hintSend.Replace('private async void SendExecute()', 'public async Task RunHintAsync()')
$emailNavigate = Get-ProductionBlock $emailSource 'public override Task OnNavigatedToAsync('
$emailFrom = Get-ProductionBlock $emailSource 'public override Task OnNavigatedFromAsync('
$emailSend = Get-ProductionBlock $emailSource 'private async void SendExecute()'
$emailSend = $emailSend.Replace('private async void SendExecute()', 'public async Task RunEmailAsync()')
$emailCurrent = Get-ProductionBlock $emailSource 'private bool IsCurrentPage('
$emailLoading = Get-ProductionBlock $emailSource 'private void SetLoading('
$emailFailure = Get-ProductionBlock $emailSource 'private async Task ShowFailureAsync('
$emailError = Get-ProductionBlock $emailSource 'private async Task ShowErrorAsync('

Require $confirmSource.Contains('new RelayCommand(ResendExecute, () => !IsLoading)') 'Confirm ResendCommand must be unavailable while a request is pending.'
Require $confirmSource.Contains('new RelayCommand(SendExecute, () => !IsLoading)') 'Confirm SendCommand must be unavailable while a request is pending.'
Require $emailSource.Contains('new RelayCommand(SendExecute, () => !IsLoading)') 'Email SendCommand must be unavailable while a request is pending.'
$doneSend = Get-ProductionBlock $doneSource 'private void SendExecute()'
$doneSend = $doneSend.Replace('private void SendExecute()', 'public void RunDone()')

$code = @"
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Services;
using Amugram.Controls;
using Amugram.Views.Settings.Password;
using Amugram.Views.Settings;
using Windows.UI.Xaml.Navigation;
using Windows.UI.Xaml.Controls;

namespace Telegram.Td.Api
{
    public class BaseObject { }
    public abstract class Function : BaseObject { }
    public sealed class OtherObject : BaseObject { }
    public enum ErrorType { EMAIL_INVALID, EMAIL_UNCONFIRMED, CODE_EMPTY, CODE_INVALID, PASSWORD_RECOVERY_EXPIRED, OTHER }
    public sealed class Error : BaseObject
    {
        public ErrorType Type { get; private set; }
        public string Message { get; private set; }
        public int Code { get; private set; }
        public Error(ErrorType type, string message = null, int code = 400) { Type = type; Message = message; Code = code; }
    }
    public sealed class EmailAddressAuthenticationCodeInfo : BaseObject
    {
        public string EmailAddressPattern { get; private set; }
        public int Length { get; private set; }
        public EmailAddressAuthenticationCodeInfo(string pattern, int length) { EmailAddressPattern = pattern; Length = length; }
    }
    public sealed class PasswordState : BaseObject
    {
        public bool HasPassword { get; set; }
        public EmailAddressAuthenticationCodeInfo RecoveryEmailAddressCodeInfo { get; set; }
    }
    public sealed class SetPassword : Function
    {
        public string OldPassword { get; private set; }
        public string NewPassword { get; private set; }
        public string NewHint { get; private set; }
        public bool SetRecoveryEmailAddress { get; private set; }
        public string NewRecoveryEmailAddress { get; private set; }
        public SetPassword(string oldPassword, string newPassword, string newHint, bool setRecoveryEmailAddress, string newRecoveryEmailAddress)
        {
            OldPassword = oldPassword; NewPassword = newPassword; NewHint = newHint;
            SetRecoveryEmailAddress = setRecoveryEmailAddress; NewRecoveryEmailAddress = newRecoveryEmailAddress;
        }
    }
    public sealed class CheckRecoveryEmailAddressCode : Function
    {
        public string Code { get; private set; }
        public CheckRecoveryEmailAddressCode(string code) { Code = code; }
    }
    public sealed class ResendRecoveryEmailAddressCode : Function { }
}

namespace Amugram.Services
{
    using Telegram.Td.Api;
    public sealed class FakeProtoService
    {
        public readonly List<Function> Calls = new List<Function>();
        public BaseObject Response;
        public Exception Failure;
        public TaskCompletionSource<BaseObject> Pending;
        public Task<BaseObject> SendAsync(Function function)
        {
            Calls.Add(function);
            if (Failure != null) throw Failure;
            return Pending != null ? Pending.Task : Task.FromResult(Response);
        }
    }
    public sealed class FakeNavigationService
    {
        public readonly List<Type> Pages = new List<Type>();
        public object LastState;
        public void Navigate(Type page, object parameter = null, object state = null)
        {
            Pages.Add(page); LastState = state;
        }
        public Type LastPage { get { return Pages.Count == 0 ? null : Pages[Pages.Count - 1]; } }
    }
    public static class TdErrorExtensions
    {
        public static bool TypeEquals(this Error error, ErrorType type) { return error != null && error.Type == type; }
    }
}

namespace Windows.UI.Xaml.Navigation
{
    public enum NavigationMode { New, Back, Forward, Refresh }
}
namespace Windows.UI.Xaml.Controls
{
    public enum ContentDialogResult { None, Primary, Secondary }
}
namespace Amugram.Common
{
    using Amugram.Services;
    using Windows.UI.Xaml.Navigation;
    public class TLViewModelBase
    {
        public FakeProtoService ProtoService = new FakeProtoService();
        public FakeNavigationService NavigationService = new FakeNavigationService();
        public bool IsLoading;
        public virtual Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state) { return Task.CompletedTask; }
        public virtual Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending) { return Task.CompletedTask; }
        protected bool Set<T>(ref T field, T value) { field = value; return true; }
    }
    public sealed class RelayCommand
    {
        private readonly Func<bool> _canExecute;
        public int RaiseCount;
        public RelayCommand(Action execute, Func<bool> canExecute) { _canExecute = canExecute; }
        public bool CanExecute() { return _canExecute == null || _canExecute(); }
        public void RaiseCanExecuteChanged() { RaiseCount++; }
    }
    public static class StateExtensions
    {
        public static bool TryGet<T>(this IDictionary<string, object> state, string key, out T value)
        {
            object raw;
            if (state != null && state.TryGetValue(key, out raw) && raw is T) { value = (T)raw; return true; }
            value = default(T); return false;
        }
    }
}
namespace Amugram.Controls
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Windows.UI.Xaml.Controls;
    public static class MessagePopup
    {
        public static readonly List<string> Messages = new List<string>();
        public static ContentDialogResult NextResult = ContentDialogResult.None;
        public static int Count { get { return Messages.Count; } }
        public static Task<ContentDialogResult> ShowAsync(string message, string title, string primary)
        {
            Messages.Add(message); return Task.FromResult(ContentDialogResult.None);
        }
        public static Task<ContentDialogResult> ShowAsync(string message, string title, string primary, string secondary)
        {
            Messages.Add(message); return Task.FromResult(NextResult);
        }
        public static void Reset() { Messages.Clear(); NextResult = ContentDialogResult.None; }
    }
}
namespace Amugram.Strings
{
    public static class Resources
    {
        public const string PasswordDoNotMatch = "resource-password-mismatch";
        public const string PasswordAsHintError = "resource-password-hint";
        public const string YourEmailSkipWarningText = "resource-email-skip-text";
        public const string YourEmailSkipWarning = "resource-email-skip-title";
        public const string YourEmailSkip = "resource-email-skip";
        public const string PasswordEmailInvalid = "resource-email-invalid";
        public const string InvalidCode = "resource-invalid-code";
        public const string CodeExpired = "resource-code-expired";
        public const string ErrorOccurred = "resource-error-occurred";
        public const string AppName = "resource-app-name";
        public const string OK = "resource-ok";
        public const string Cancel = "resource-cancel";
    }
}
namespace Amugram.Views.Settings.Password
{
    public sealed class SettingsPasswordHintPage { }
    public sealed class SettingsPasswordEmailPage { }
    public sealed class SettingsPasswordConfirmPage { }
    public sealed class SettingsPasswordDonePage { }
    public sealed class SettingsPasswordIntroPage { }
}
namespace Amugram.Views.Settings
{
    public sealed class SettingsPasswordPage { }
}
namespace Amugram.ViewModels.Settings.Password
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Telegram.Td.Api;
    using Amugram.Common;
    using Amugram.Services;
    using Amugram.Controls;
    using Amugram.Views.Settings.Password;
    using Windows.UI.Xaml.Navigation;

    public sealed class ConfirmProbe : TLViewModelBase
    {
        private int _length;
        private int _navigationVersion;
        private bool _isActive;
        private string _pattern;
        public string Pattern { get { return _pattern; } set { _pattern = value; } }
        private string _code;
        public RelayCommand ResendCommand { get; private set; }
        public RelayCommand SendCommand { get; private set; }
        public ConfirmProbe()
        {
            ResendCommand = new RelayCommand(delegate { }, delegate { return !IsLoading; });
            SendCommand = new RelayCommand(delegate { }, delegate { return !IsLoading; });
        }
        $confirmCode
        $confirmNavigate
        $confirmFrom
        $confirmResend
        $confirmSend
        $confirmCurrent
        $confirmLoading
        $confirmFailure
        $confirmError
    }
    public sealed class CreateProbe : TLViewModelBase
    {
        private string _field1;
        public string Field1 { get { return _field1; } set { _field1 = value; } }
        private string _field2;
        public string Field2 { get { return _field2; } set { _field2 = value; } }
        $createSend
    }
    public sealed class HintProbe : TLViewModelBase
    {
        private string _password;
        private string _hint;
        public string Hint { get { return _hint; } set { _hint = value; } }
        $hintNavigate
        $hintSend
    }
    public sealed class EmailProbe : TLViewModelBase
    {
        private string _password;
        private string _hint;
        private string _address;
        private int _navigationVersion;
        private bool _isActive;
        public RelayCommand SendCommand { get; private set; }
        public EmailProbe() { SendCommand = new RelayCommand(delegate { }, delegate { return !IsLoading; }); }
        public string Address { get { return _address; } set { _address = value; } }
        $emailNavigate
        $emailFrom
        $emailSend
        $emailCurrent
        $emailLoading
        $emailFailure
        $emailError
    }
    public sealed class DoneProbe : TLViewModelBase
    {
        $doneSend
    }
}
namespace Amugram.PasswordLifecycleTest
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Telegram.Td.Api;
    using Amugram.Services;
    using Amugram.Controls;
    using Windows.UI.Xaml.Controls;
    using Amugram.ViewModels.Settings.Password;
    using Amugram.Views.Settings.Password;
    using Amugram.Views.Settings;

    public static class TestEntry
    {
        private static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static Dictionary<string, object> State(params object[] entries)
        {
            var state = new Dictionary<string, object>();
            for (var index = 0; index < entries.Length; index += 2) state[(string)entries[index]] = entries[index + 1];
            return state;
        }
        private static void OpenHint(HintProbe probe, string password)
        {
            probe.OnNavigatedToAsync(null, Windows.UI.Xaml.Navigation.NavigationMode.New, State("password", password)).GetAwaiter().GetResult();
        }
        private static void OpenEmail(EmailProbe probe, string password, string hint)
        {
            probe.OnNavigatedToAsync(null, Windows.UI.Xaml.Navigation.NavigationMode.New, State("password", password, "hint", hint)).GetAwaiter().GetResult();
        }
        private static void OpenConfirm(ConfirmProbe probe, string email, string pattern, int length)
        {
            probe.OnNavigatedToAsync(null, Windows.UI.Xaml.Navigation.NavigationMode.New, State("email", email, "pattern", pattern, "length", length)).GetAwaiter().GetResult();
        }
        private static void Leave(EmailProbe probe)
        {
            probe.OnNavigatedFromAsync(null, false).GetAwaiter().GetResult();
        }
        private static void Leave(ConfirmProbe probe)
        {
            probe.OnNavigatedFromAsync(null, false).GetAwaiter().GetResult();
        }
        private static void Suspend(EmailProbe probe)
        {
            probe.OnNavigatedFromAsync(null, true).GetAwaiter().GetResult();
        }
        private static PasswordState CodeRequiredState()
        {
            return new PasswordState { HasPassword = true, RecoveryEmailAddressCodeInfo = new EmailAddressAuthenticationCodeInfo("m***@example.com", 6) };
        }
        public static string Run()
        {
            MessagePopup.Reset();
            var blankCreate = new CreateProbe { Field1 = "  ", Field2 = "  " };
            blankCreate.RunCreateAsync().GetAwaiter().GetResult();
            Assert(blankCreate.ProtoService.Calls.Count == 0 && blankCreate.NavigationService.LastPage == null, "Blank password was not guarded before navigation or TDLib.");

            MessagePopup.Reset();
            var mismatched = new CreateProbe { Field1 = "synthetic-password-one", Field2 = "synthetic-password-two" };
            mismatched.RunCreateAsync().GetAwaiter().GetResult();
            Assert(mismatched.ProtoService.Calls.Count == 0 && mismatched.NavigationService.LastPage == null, "Mismatch reached navigation or TDLib.");
            Assert(MessagePopup.Count == 1, "Password mismatch did not show the production validation dialog.");

            var create = new CreateProbe { Field1 = "synthetic-password-one", Field2 = "synthetic-password-one" };
            create.RunCreateAsync().GetAwaiter().GetResult();
            Assert(create.ProtoService.Calls.Count == 0, "Create sent an account write before Hint/Email.");
            Assert(create.NavigationService.LastPage == typeof(SettingsPasswordHintPage), "Matching password did not continue to Hint.");
            var createState = create.NavigationService.LastState as IDictionary<string, object>;
            Assert(createState != null && (string)createState["password"] == "synthetic-password-one", "Create did not pass the password state to Hint.");

            MessagePopup.Reset();
            var equalHint = new HintProbe();
            OpenHint(equalHint, "synthetic-password-one");
            equalHint.Hint = "synthetic-password-one";
            equalHint.RunHintAsync().GetAwaiter().GetResult();
            Assert(MessagePopup.Count == 1 && equalHint.NavigationService.LastPage == null && equalHint.ProtoService.Calls.Count == 0, "Password-as-hint guard failed.");

            var skipHint = new HintProbe();
            OpenHint(skipHint, "synthetic-password-one");
            skipHint.Hint = string.Empty;
            skipHint.RunHintAsync().GetAwaiter().GetResult();
            Assert(skipHint.NavigationService.LastPage == typeof(SettingsPasswordEmailPage) && skipHint.ProtoService.Calls.Count == 0, "Empty hint did not continue locally to Email.");
            var hintState = skipHint.NavigationService.LastState as IDictionary<string, object>;
            Assert(hintState != null && (string)hintState["password"] == "synthetic-password-one" && (string)hintState["hint"] == string.Empty, "Hint state was not carried to Email.");

            var cancelSkip = new EmailProbe();
            OpenEmail(cancelSkip, "synthetic-password-one", string.Empty);
            cancelSkip.Address = string.Empty;
            MessagePopup.Reset();
            MessagePopup.NextResult = ContentDialogResult.Secondary;
            cancelSkip.RunEmailAsync().GetAwaiter().GetResult();
            Assert(MessagePopup.Count == 1 && cancelSkip.ProtoService.Calls.Count == 0 && cancelSkip.NavigationService.LastPage == null, "Cancelling recovery-email skip still wrote account state.");

            var skipEmail = new EmailProbe();
            OpenEmail(skipEmail, "synthetic-password-one", string.Empty);
            skipEmail.Address = "not-an-email";
            MessagePopup.Reset();
            MessagePopup.NextResult = ContentDialogResult.Primary;
            skipEmail.ProtoService.Response = new PasswordState();
            skipEmail.RunEmailAsync().GetAwaiter().GetResult();
            Assert(skipEmail.ProtoService.Calls.Count == 1 && skipEmail.ProtoService.Calls[0] is SetPassword, "Confirmed skip did not send exactly one final SetPassword.");
            var skippedRequest = (SetPassword)skipEmail.ProtoService.Calls[0];
            Assert(skippedRequest.OldPassword == string.Empty && skippedRequest.SetRecoveryEmailAddress == false && skippedRequest.NewRecoveryEmailAddress == string.Empty, "Confirmed invalid-email skip did not use the TDLib 1.8.67 SetPassword contract.");
            Assert(skipEmail.NavigationService.LastPage == typeof(SettingsPasswordDonePage), "PasswordState without recovery code did not continue to Done.");
            Assert(!skipEmail.IsLoading && skipEmail.SendCommand.CanExecute() && skipEmail.SendCommand.RaiseCount >= 2, "Email completion did not restore loading/command state in finally.");

            var emailCode = new EmailProbe();
            OpenEmail(emailCode, "synthetic-password-one", "memory cue");
            emailCode.Address = "lifecycle@example.com";
            emailCode.ProtoService.Response = CodeRequiredState();
            emailCode.RunEmailAsync().GetAwaiter().GetResult();
            Assert(emailCode.ProtoService.Calls.Count == 1 && emailCode.ProtoService.Calls[0] is SetPassword, "Valid email did not issue one SetPassword request.");
            var emailRequest = (SetPassword)emailCode.ProtoService.Calls[0];
            Assert(emailRequest.SetRecoveryEmailAddress && emailRequest.NewRecoveryEmailAddress == "lifecycle@example.com", "Valid email was not sent with SetRecoveryEmailAddress enabled.");
            Assert(emailCode.NavigationService.LastPage == typeof(SettingsPasswordConfirmPage), "Code-required PasswordState did not route to Confirm.");
            var confirmState = emailCode.NavigationService.LastState as IDictionary<string, object>;
            Assert(confirmState != null && (string)confirmState["email"] == "lifecycle@example.com" && (int)confirmState["length"] == 6 && (string)confirmState["pattern"] == "m***@example.com", "TDLib recovery-email code info was not carried into Confirm.");

            MessagePopup.Reset();
            var invalidEmail = new EmailProbe();
            OpenEmail(invalidEmail, "synthetic-password-one", string.Empty);
            invalidEmail.Address = "lifecycle@example.com";
            MessagePopup.NextResult = ContentDialogResult.None;
            invalidEmail.ProtoService.Response = new Error(ErrorType.EMAIL_INVALID);
            invalidEmail.RunEmailAsync().GetAwaiter().GetResult();
            Assert(invalidEmail.ProtoService.Calls.Count == 1 && MessagePopup.Count == 1, "TDLib EMAIL_INVALID did not show its validation dialog for a syntactically valid input.");
            Assert(invalidEmail.NavigationService.LastPage == null, "Invalid email response navigated away from Email.");
            Assert(MessagePopup.Messages[0] == "resource-email-invalid" && !invalidEmail.IsLoading && invalidEmail.SendCommand.CanExecute(), "EMAIL_INVALID feedback or retry state was not restored.");

            MessagePopup.Reset();
            var otherEmailError = new EmailProbe();
            OpenEmail(otherEmailError, "synthetic-password-one", string.Empty);
            otherEmailError.Address = "lifecycle@example.com";
            otherEmailError.ProtoService.Response = new Error(ErrorType.OTHER, "synthetic server error");
            otherEmailError.RunEmailAsync().GetAwaiter().GetResult();
            Assert(otherEmailError.NavigationService.LastPage == null && MessagePopup.Count == 1 && MessagePopup.Messages[0] == "synthetic server error", "Unexpected TDLib error did not provide retryable feedback.");
            Assert(!otherEmailError.IsLoading && otherEmailError.SendCommand.CanExecute(), "Unexpected Email error left the command loading.");

            var confirm = new ConfirmProbe();
            OpenConfirm(confirm, "lifecycle@example.com", "ignored-pattern", 6);
            Assert(confirm.Pattern == "lifecycle@example.com", "Confirm did not prefer the explicit email state.");
            confirm.ProtoService.Response = new PasswordState { HasPassword = true };
            confirm.Code = "12345";
            Assert(confirm.ProtoService.Calls.Count == 0, "Partial recovery code submitted before the configured TDLib length.");
            confirm.Code = "123456";
            Assert(confirm.ProtoService.Calls.Count == 1 && confirm.ProtoService.Calls[0] is CheckRecoveryEmailAddressCode, "Complete recovery code did not auto-submit the production check request.");
            Assert(((CheckRecoveryEmailAddressCode)confirm.ProtoService.Calls[0]).Code == "123456", "Confirm sent a different recovery code.");
            Assert(confirm.NavigationService.LastPage == typeof(SettingsPasswordDonePage), "Confirmed recovery code did not complete setup at Done.");
            Assert(!confirm.IsLoading && confirm.SendCommand.CanExecute() && confirm.ResendCommand.CanExecute(), "Successful code check did not restore loading/commands.");
            Assert(confirm.SendCommand.RaiseCount >= 2 && confirm.ResendCommand.RaiseCount >= 2, "Successful code check did not raise command availability on both loading transitions.");

            var emptyConfirm = new ConfirmProbe();
            OpenConfirm(emptyConfirm, null, "code pattern", 6);
            emptyConfirm.RunSendAsync().GetAwaiter().GetResult();
            Assert(emptyConfirm.ProtoService.Calls.Count == 0, "Empty recovery code reached TDLib.");

            var invalidConfirm = new ConfirmProbe();
            OpenConfirm(invalidConfirm, null, "code pattern", 6);
            invalidConfirm.ProtoService.Response = new PasswordState { HasPassword = true, RecoveryEmailAddressCodeInfo = new EmailAddressAuthenticationCodeInfo("m***@example.com", 6) };
            invalidConfirm.Code = "111111";
            Assert(invalidConfirm.ProtoService.Calls.Count == 1 && invalidConfirm.NavigationService.LastPage == null, "Invalid recovery code navigated away from Confirm.");
            Assert(invalidConfirm.Code == string.Empty && MessagePopup.Messages[MessagePopup.Count - 1] == "resource-invalid-code", "Invalid code did not clear the field and show retryable feedback.");
            Assert(!invalidConfirm.IsLoading && invalidConfirm.SendCommand.CanExecute(), "Invalid code did not restore the retry command.");

            var expiredConfirm = new ConfirmProbe();
            OpenConfirm(expiredConfirm, null, "code pattern", 6);
            expiredConfirm.ProtoService.Response = new PasswordState { HasPassword = false };
            expiredConfirm.Code = "222222";
            Assert(expiredConfirm.NavigationService.LastPage == null && MessagePopup.Messages[MessagePopup.Count - 1] == "resource-code-expired", "Expired confirmation did not remain retryable and show the expiry message.");

            var apiInvalidConfirm = new ConfirmProbe();
            OpenConfirm(apiInvalidConfirm, null, "code pattern", 6);
            apiInvalidConfirm.ProtoService.Response = new Error(ErrorType.CODE_INVALID, "CODE_INVALID");
            apiInvalidConfirm.Code = "333333";
            Assert(apiInvalidConfirm.NavigationService.LastPage == null && MessagePopup.Messages[MessagePopup.Count - 1] == "resource-invalid-code", "TDLib CODE_INVALID did not map to retryable invalid-code feedback.");

            var apiExpiredConfirm = new ConfirmProbe();
            OpenConfirm(apiExpiredConfirm, null, "code pattern", 6);
            apiExpiredConfirm.ProtoService.Response = new Error(ErrorType.PASSWORD_RECOVERY_EXPIRED, "PASSWORD_RECOVERY_EXPIRED");
            apiExpiredConfirm.Code = "444444";
            Assert(apiExpiredConfirm.NavigationService.LastPage == null && MessagePopup.Messages[MessagePopup.Count - 1] == "resource-code-expired", "TDLib recovery expiry did not map to retryable expiry feedback.");

            var unexpectedConfirm = new ConfirmProbe();
            OpenConfirm(unexpectedConfirm, null, "code pattern", 6);
            unexpectedConfirm.ProtoService.Response = new OtherObject();
            unexpectedConfirm.Code = "555555";
            Assert(unexpectedConfirm.NavigationService.LastPage == null && MessagePopup.Messages[MessagePopup.Count - 1] == "resource-error-occurred", "Unexpected confirmation response did not show a retryable fallback.");

            var resend = new ConfirmProbe();
            OpenConfirm(resend, null, "code pattern", 6);
            resend.Code = "12345";
            MessagePopup.Reset();
            resend.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var resendOperation = resend.RunResendAsync();
            Assert(resend.ProtoService.Calls.Count == 1 && resend.ProtoService.Calls[0] is ResendRecoveryEmailAddressCode, "Resend did not issue the TDLib recovery-email resend function.");
            Assert(resend.IsLoading && !resend.SendCommand.CanExecute() && !resend.ResendCommand.CanExecute(), "Resend did not disable both code commands while pending.");
            resend.RunResendAsync().GetAwaiter().GetResult();
            Assert(resend.ProtoService.Calls.Count == 1, "A second resend was sent while the first resend was pending.");
            resend.ProtoService.Pending.SetResult(new PasswordState { HasPassword = true, RecoveryEmailAddressCodeInfo = new EmailAddressAuthenticationCodeInfo("n***@example.net", 8) });
            resendOperation.GetAwaiter().GetResult();
            Assert(resend.Pattern == "n***@example.net" && resend.Code == string.Empty && MessagePopup.Count == 0, "Resend did not refresh the visible code pattern and clear the old code.");
            Assert(!resend.IsLoading && resend.SendCommand.CanExecute() && resend.ResendCommand.CanExecute(), "Resend did not restore both commands after the response.");
            resend.ProtoService.Pending = null;
            resend.ProtoService.Response = new PasswordState { HasPassword = true };
            resend.Code = "1234567";
            Assert(resend.ProtoService.Calls.Count == 1, "Resend did not update the expected code length.");
            resend.Code = "12345678";
            Assert(resend.ProtoService.Calls.Count == 2 && resend.ProtoService.Calls[1] is CheckRecoveryEmailAddressCode, "Updated code length did not trigger a check at the new length.");
            Assert(resend.NavigationService.LastPage == typeof(SettingsPasswordDonePage), "Code accepted after resend did not complete setup.");
            Assert(!resend.IsLoading && resend.SendCommand.CanExecute() && resend.ResendCommand.CanExecute(), "Resend/code sequence did not restore command availability.");

            var resendError = new ConfirmProbe();
            OpenConfirm(resendError, null, "old pattern", 6);
            resendError.ProtoService.Response = new Error(ErrorType.OTHER, "synthetic resend error");
            resendError.RunResendAsync().GetAwaiter().GetResult();
            Assert(MessagePopup.Count == 1 && MessagePopup.Messages[0] == "synthetic resend error" && !resendError.IsLoading, "Resend error did not restore loading and show retryable feedback.");

            var resendUnexpected = new ConfirmProbe();
            OpenConfirm(resendUnexpected, null, "old pattern", 6);
            resendUnexpected.ProtoService.Response = new OtherObject();
            resendUnexpected.RunResendAsync().GetAwaiter().GetResult();
            Assert(MessagePopup.Messages[MessagePopup.Count - 1] == "resource-error-occurred" && !resendUnexpected.IsLoading, "Unexpected resend response did not show a retryable fallback.");

            var busyConfirm = new ConfirmProbe();
            OpenConfirm(busyConfirm, null, "pattern", 6);
            busyConfirm.IsLoading = true;
            busyConfirm.RunResendAsync().GetAwaiter().GetResult();
            busyConfirm.RunSendAsync().GetAwaiter().GetResult();
            Assert(busyConfirm.ProtoService.Calls.Count == 0 && busyConfirm.IsLoading, "Confirm request guard allowed a second operation while busy.");

            var done = new DoneProbe();
            done.RunDone();
            Assert(done.NavigationService.LastPage == typeof(SettingsPasswordPage) && done.ProtoService.Calls.Count == 0, "Done did not return to Password settings without another account write.");

            var duplicate = new EmailProbe();
            OpenEmail(duplicate, "synthetic-password-one", string.Empty);
            duplicate.Address = "lifecycle@example.com";
            duplicate.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var firstRequest = duplicate.RunEmailAsync();
            var secondRequest = duplicate.RunEmailAsync();
            Assert(duplicate.ProtoService.Calls.Count == 1 && duplicate.IsLoading && !duplicate.SendCommand.CanExecute(), "Concurrent Email submission was not guarded while the first request was pending.");
            duplicate.ProtoService.Pending.SetResult(new PasswordState());
            Task.WaitAll(firstRequest, secondRequest);
            Assert(!duplicate.IsLoading && duplicate.SendCommand.CanExecute() && duplicate.SendCommand.RaiseCount >= 2, "Email duplicate guard did not restore command state after completion.");

            var stale = new EmailProbe();
            OpenEmail(stale, "synthetic-password-one", string.Empty);
            stale.Address = "lifecycle@example.com";
            MessagePopup.Reset();
            stale.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var staleOperation = stale.RunEmailAsync();
            Leave(stale);
            stale.ProtoService.Pending.SetResult(CodeRequiredState());
            staleOperation.GetAwaiter().GetResult();
            Assert(stale.NavigationService.LastPage == null && MessagePopup.Count == 0, "Stale Email response navigated or displayed feedback after leaving the page.");
            Assert(!stale.IsLoading, "Stale Email response did not restore loading in finally.");

            var suspended = new EmailProbe();
            OpenEmail(suspended, "synthetic-password-one", string.Empty);
            suspended.Address = "lifecycle@example.com";
            suspended.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var suspendedOperation = suspended.RunEmailAsync();
            Suspend(suspended);
            suspended.ProtoService.Pending.SetResult(new PasswordState());
            suspendedOperation.GetAwaiter().GetResult();
            Assert(suspended.NavigationService.LastPage == typeof(SettingsPasswordDonePage), "App suspension was incorrectly treated as leaving the current Email page.");

            var staleConfirm = new ConfirmProbe();
            OpenConfirm(staleConfirm, null, "pattern", 6);
            staleConfirm.Code = "12345";
            MessagePopup.Reset();
            staleConfirm.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var staleConfirmOperation = staleConfirm.RunSendAsync();
            Assert(staleConfirm.IsLoading && !staleConfirm.SendCommand.CanExecute(), "Confirm check did not disable retry while in flight.");
            staleConfirm.RunSendAsync().GetAwaiter().GetResult();
            staleConfirm.RunResendAsync().GetAwaiter().GetResult();
            Assert(staleConfirm.ProtoService.Calls.Count == 1, "Confirm allowed duplicate Check or concurrent Resend during an in-flight check.");
            Leave(staleConfirm);
            staleConfirm.ProtoService.Pending.SetResult(new PasswordState { HasPassword = true });
            staleConfirmOperation.GetAwaiter().GetResult();
            Assert(staleConfirm.NavigationService.LastPage == null && MessagePopup.Count == 0 && !staleConfirm.IsLoading, "Stale Confirm response was applied or left loading active.");

            var staleResend = new ConfirmProbe();
            OpenConfirm(staleResend, null, "old pattern", 6);
            MessagePopup.Reset();
            staleResend.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var staleResendOperation = staleResend.RunResendAsync();
            Leave(staleResend);
            staleResend.ProtoService.Pending.SetResult(new PasswordState { HasPassword = true, RecoveryEmailAddressCodeInfo = new EmailAddressAuthenticationCodeInfo("new***@example.net", 8) });
            staleResendOperation.GetAwaiter().GetResult();
            Assert(staleResend.Pattern == "old pattern" && staleResend.NavigationService.LastPage == null && MessagePopup.Count == 0 && !staleResend.IsLoading, "Stale resend response changed code state or UI after leaving Confirm.");

            var thrown = new EmailProbe();
            OpenEmail(thrown, "synthetic-password-one", string.Empty);
            thrown.Address = "lifecycle@example.com";
            thrown.ProtoService.Failure = new InvalidOperationException("synthetic transport failure");
            thrown.RunEmailAsync().GetAwaiter().GetResult();
            Assert(thrown.NavigationService.LastPage == null && MessagePopup.Count == 1 && MessagePopup.Messages[0] == "resource-error-occurred", "Email transport exception did not show retryable fallback feedback.");
            Assert(!thrown.IsLoading && thrown.SendCommand.CanExecute(), "Email transport exception did not restore loading and command state.");

            var confirmThrown = new ConfirmProbe();
            OpenConfirm(confirmThrown, null, "pattern", 6);
            MessagePopup.Reset();
            confirmThrown.ProtoService.Failure = new InvalidOperationException("synthetic transport failure");
            confirmThrown.Code = "666666";
            Assert(MessagePopup.Count == 1 && MessagePopup.Messages[0] == "resource-error-occurred" && !confirmThrown.IsLoading, "Confirm transport exception did not show fallback feedback and restore loading.");

            var resendThrown = new ConfirmProbe();
            OpenConfirm(resendThrown, null, "pattern", 6);
            MessagePopup.Reset();
            resendThrown.ProtoService.Failure = new InvalidOperationException("synthetic transport failure");
            resendThrown.RunResendAsync().GetAwaiter().GetResult();
            Assert(MessagePopup.Count == 1 && MessagePopup.Messages[0] == "resource-error-occurred" && !resendThrown.IsLoading, "Resend transport exception did not show fallback feedback and restore loading.");

            return "All lifecycle scenarios passed.";
        }
    }
}
"@

Add-Type -TypeDefinition $code -CompilerOptions '/langversion:7.3' -ErrorAction Stop
$testResult = [Amugram.PasswordLifecycleTest.TestEntry]::Run()

# Confirm the UI message identifiers used by the extracted production methods
# exist for both shipped locales. This is a resource check only.
$appRoot = Join-Path $PSScriptRoot '../../Amugram'
foreach ($language in @('en', 'ru')) {
    $resourcePath = Join-Path $appRoot "Strings/$language/Resources.resw"
    [xml]$resources = Get-Content -LiteralPath $resourcePath -Raw
    foreach ($key in @('PasswordDoNotMatch', 'PasswordAsHintError', 'YourEmailSkipWarningText', 'YourEmailSkipWarning', 'YourEmailSkip', 'PasswordEmailInvalid', 'InvalidCode', 'CodeExpired', 'ErrorOccurred')) {
        if (@($resources.root.data | Where-Object { $_.name -eq $key -and -not [string]::IsNullOrWhiteSpace($_.value) }).Count -ne 1) {
            throw "$language resource $key is missing or empty."
        }
    }
}

'PASS: extracted production Confirm/Create/Hint/Email/Done methods exercised with mock TDLib, navigation, lifecycle, and dialogs; validation, code retries, resend state, loading/CanExecute, duplicate guards, stale responses, exceptions, and write boundaries passed.'
