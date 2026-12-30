$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/SignIn/SignUpViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Get-MethodSource([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method not found: $signature" }

    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method body not found: $signature" }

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

    throw "Unbalanced method body: $signature"
}

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$sendCore = Get-MethodSource $source 'private async Task SendCoreAsync()'
$confirmTerms = Get-MethodSource $source 'private async Task<bool> ConfirmTermsAsync('
$errorMessage = Get-MethodSource $source 'private string GetRegistrationErrorMessage('
$showMessage = Get-MethodSource $source 'private async Task ShowRegistrationMessageAsync('
$isCurrent = Get-MethodSource $source 'private bool IsCurrent('
$navigatingFrom = Get-MethodSource $source 'public override void OnNavigatingFrom('
$floodWait = Get-MethodSource $source 'private static string GetFloodWaitText('

Require ($sendCore.Contains('if (IsLoading)') -and $sendCore.Contains('IsLoading = true;') -and
    $sendCore.Contains('finally') -and $sendCore.Contains('IsLoading = false;')) 'Registration must reject duplicates and restore loading in finally.'
Require ($sendCore.Contains('SendCommand.RaiseCanExecuteChanged();') -and
    $sendCore.IndexOf('SendCommand.RaiseCanExecuteChanged();', [StringComparison]::Ordinal) -lt $sendCore.IndexOf('try', [StringComparison]::Ordinal) -and
    $sendCore.LastIndexOf('SendCommand.RaiseCanExecuteChanged();', [StringComparison]::Ordinal) -gt $sendCore.IndexOf('finally', [StringComparison]::Ordinal)) 'Command availability must be notified at both loading transitions.'
Require ($sendCore.Contains('if (!IsCurrent(operationVersion))') -and $confirmTerms.Contains('if (!IsCurrent(operationVersion))')) 'Stale navigation must suppress registration and ToS continuations.'

$code = @"
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Navigation.Services;
using Windows.UI.Xaml.Controls;

namespace Windows.UI.Xaml.Controls
{
    public enum ContentDialogResult { None, Primary, Secondary }
}

namespace Amugram.Navigation.Services
{
    public class NavigatingEventArgs { public bool Suspending; }
    public class ViewModelBase
    {
        public virtual void OnNavigatingFrom(NavigatingEventArgs args) { }
    }
}

namespace Telegram.Td.Api
{
    public class BaseObject { }
    public class Function : BaseObject { }
    public sealed class Ok : BaseObject { }
    public sealed class OtherObject : BaseObject { }
    public enum ErrorType
    {
        FIRSTNAME_INVALID,
        LASTNAME_INVALID,
        PHONE_NUMBER_INVALID,
        PHONE_CODE_EMPTY,
        PHONE_CODE_INVALID,
        PHONE_CODE_EXPIRED
    }
    public sealed class Error : BaseObject
    {
        public int Code { get; private set; }
        public string Message { get; private set; }
        public Error(int code, string message) { Code = code; Message = message; }
    }
    public class AuthorizationState : BaseObject { }
    public sealed class TermsOfService
    {
        public object Text;
        public int MinUserAge;
        public bool ShowPopup;
    }
    public sealed class AuthorizationStateWaitRegistration : AuthorizationState
    {
        public TermsOfService TermsOfService;
    }
    public sealed class RegisterUser : Function
    {
        public string FirstName;
        public string LastName;
        public bool DisableNotification;
        public RegisterUser(string firstName, string lastName, bool disableNotification)
        { FirstName = firstName; LastName = lastName; DisableNotification = disableNotification; }
    }
    public sealed class LogOut : Function { }
}

namespace Amugram.Services
{
    using Telegram.Td.Api;
    public sealed class FakeProtoService
    {
        public AuthorizationState State;
        public int Calls;
        public int LogoutCalls;
        public Function LastFunction;
        public BaseObject Response;
        public Exception Failure;
        public TaskCompletionSource<BaseObject> Pending;
        public AuthorizationState GetAuthorizationState() { return State; }
        public Task<BaseObject> SendAsync(Function function)
        {
            Calls++;
            LastFunction = function;
            if (Failure != null) throw Failure;
            return Pending != null ? Pending.Task : Task.FromResult(Response);
        }
        public void Send(Function function)
        {
            if (function is LogOut) LogoutCalls++;
        }
    }
    public static class TdExtensions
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

namespace Amugram.Common
{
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
    public static class Locale
    {
        public static string FormatCallDuration(int seconds)
        { return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture); }
    }
}

namespace Amugram.Controls
{
    using Windows.UI.Xaml.Controls;
    public sealed class MessageCall
    {
        public object Message;
        public string Title;
        public string Primary;
        public string Secondary;
    }
    public static class MessagePopup
    {
        public static readonly List<MessageCall> Calls = new List<MessageCall>();
        public static readonly Queue<ContentDialogResult> Results = new Queue<ContentDialogResult>();
        public static TaskCompletionSource<ContentDialogResult> Pending;
        public static bool ThrowOnShow;
        public static Task<ContentDialogResult> ShowAsync(object message, string title = null, string primary = null, string secondary = null)
        {
            if (ThrowOnShow) throw new InvalidOperationException("Dialog host unavailable.");
            Calls.Add(new MessageCall { Message = message, Title = title, Primary = primary, Secondary = secondary });
            if (Pending != null)
            {
                var pending = Pending;
                Pending = null;
                return pending.Task;
            }
            return Task.FromResult(Results.Count == 0 ? ContentDialogResult.Primary : Results.Dequeue());
        }
        public static void Reset()
        {
            Calls.Clear(); Results.Clear(); Pending = null; ThrowOnShow = false;
        }
    }
}

namespace Amugram.Strings
{
    public static class Resources
    {
        public static string InvalidFirstName = "localized-invalid-first-name";
        public static string InvalidLastName = "localized-invalid-last-name";
        public static string InvalidPhoneNumber = "localized-invalid-phone";
        public static string InvalidCode = "localized-invalid-code";
        public static string CodeExpired = "localized-code-expired";
        public static string FloodWait = "localized-flood-wait";
        public static string FloodWaitTime = "localized-flood-wait:{0}";
        public static string ErrorOccurred = "localized-error-occurred";
        public static string TermsOfService = "terms-title";
        public static string SignUp = "sign-up";
        public static string Decline = "decline";
        public static string TosAgeText = "age:{0}";
        public static string TosAgeTitle = "age-title";
        public static string Agree = "agree";
        public static string Cancel = "cancel";
        public static string TosUpdateDecline = "decline-terms";
        public static string DeclineDeactivate = "decline-deactivate";
        public static string Back = "back";
        public static string TosDeclineDeleteAccount = "deactivate-account";
        public static string AppName = "app";
        public static string Deactivate = "deactivate";
        public static string OK = "ok";
    }
}

namespace Amugram.Logs
{
    using System.Collections.Generic;
    public enum Target { API }
    public static class Logger
    {
        public static readonly List<string> Errors = new List<string>();
        public static void Error(Target target, string message) { Errors.Add(message); }
    }
}

namespace Amugram.ViewModels.SignIn
{
    using Amugram.Common;
    using Amugram.Controls;
    using Amugram.Navigation.Services;
    using Amugram.Services;
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Controls;

    public sealed class SignUpProbe : ViewModelBase
    {
        public FakeProtoService ProtoService = new FakeProtoService();
        public bool IsLoading;
        public RelayCommand SendCommand;
        private string _firstName;
        private string _lastName;
        private int _operationVersion;
        public readonly List<string> PropertyChanges = new List<string>();
        public string FirstName { get { return _firstName; } set { _firstName = value; } }
        public string LastName { get { return _lastName; } set { _lastName = value; } }

        public SignUpProbe()
        {
            SendCommand = new RelayCommand(SendExecute, () => !IsLoading);
        }
        private async void SendExecute() { await SendCoreAsync(); }
        public Task RunAsync() { return SendCoreAsync(); }
        public void LeavePage() { OnNavigatingFrom(new NavigatingEventArgs()); }
        private void RaisePropertyChanged(string name) { PropertyChanges.Add(name); }
        $sendCore
        $confirmTerms
        $errorMessage
        $showMessage
        $isCurrent
        $navigatingFrom
        $floodWait
    }

    public static class SignUpLifecycleTests
    {
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static SignUpProbe Create(BaseObject response, string first = "Ada", string last = "Lovelace")
        {
            var probe = new SignUpProbe { FirstName = first, LastName = last };
            probe.ProtoService.Response = response;
            return probe;
        }
        private static void AssertRecovered(SignUpProbe probe, int expectedCalls, string scenario)
        {
            Assert(!probe.IsLoading, scenario + " left loading active.");
            Assert(probe.SendCommand.CanExecute(), scenario + " left signup unavailable.");
            Assert(probe.SendCommand.RaiseCount >= 2, scenario + " did not notify both command state transitions.");
            Assert(probe.ProtoService.Calls == expectedCalls, scenario + " sent a duplicate or missing request.");
            Assert(probe.FirstName == "Ada" && probe.LastName == "Lovelace", scenario + " cleared the user's name fields.");
        }
        private static AuthorizationStateWaitRegistration WithTerms(int age)
        {
            return new AuthorizationStateWaitRegistration
            {
                TermsOfService = new TermsOfService { Text = "terms body", MinUserAge = age, ShowPopup = true }
            };
        }
        public static void Run()
        {
            MessagePopup.Reset();

            var invalidName = Create(new Ok(), "");
            invalidName.RunAsync().GetAwaiter().GetResult();
            Assert(invalidName.ProtoService.Calls == 0 && !invalidName.IsLoading &&
                invalidName.PropertyChanges.Contains("FIRSTNAME_INVALID"), "Blank first name was sent or did not signal validation.");

            var success = Create(new Ok());
            success.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var operation = success.RunAsync();
            Assert(success.IsLoading && !success.SendCommand.CanExecute(), "Registration did not disable retry while in flight.");
            var register = success.ProtoService.LastFunction as RegisterUser;
            Assert(success.ProtoService.Calls == 1 && register != null && register.FirstName == "Ada" && register.LastName == "Lovelace" && !register.DisableNotification,
                "Signup did not send the expected single RegisterUser request.");
            success.SendCommand.Execute();
            success.RunAsync().GetAwaiter().GetResult();
            Assert(success.ProtoService.Calls == 1, "A duplicate registration was sent while the first was pending.");
            success.ProtoService.Pending.SetResult(new Ok());
            operation.GetAwaiter().GetResult();
            AssertRecovered(success, 1, "Ok response");
            Assert(MessagePopup.Calls.Count == 0, "Successful registration showed an error dialog.");

            MessagePopup.Reset();
            var firstInvalid = Create(new Error(400, "FIRSTNAME_INVALID"));
            firstInvalid.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(firstInvalid, 1, "Invalid first name");
            Assert(firstInvalid.PropertyChanges.Contains("FIRSTNAME_INVALID") && MessagePopup.Calls.Count == 1 &&
                (string)MessagePopup.Calls[0].Message == "localized-invalid-first-name", "Invalid first name did not trigger validation feedback.");

            MessagePopup.Reset();
            var lastInvalid = Create(new Error(400, "LASTNAME_INVALID"));
            lastInvalid.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(lastInvalid, 1, "Invalid last name");
            Assert(MessagePopup.Calls.Count == 1 && (string)MessagePopup.Calls[0].Message == "localized-invalid-last-name", "Invalid last name did not use localized feedback.");

            MessagePopup.Reset();
            var invalidPhone = Create(new Error(400, "PHONE_NUMBER_INVALID"));
            invalidPhone.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(invalidPhone, 1, "Invalid phone number");
            Assert(MessagePopup.Calls.Count == 1 && (string)MessagePopup.Calls[0].Message == "localized-invalid-phone", "Invalid phone number did not use localized feedback.");

            MessagePopup.Reset();
            var expiredCode = Create(new Error(400, "PHONE_CODE_EXPIRED"));
            expiredCode.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(expiredCode, 1, "Expired code");
            Assert(MessagePopup.Calls.Count == 1 && (string)MessagePopup.Calls[0].Message == "localized-code-expired", "Expired code did not use localized feedback.");

            MessagePopup.Reset();
            var flood = Create(new Error(420, "FLOOD_WAIT_61"));
            flood.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(flood, 1, "Flood wait");
            Assert(MessagePopup.Calls.Count == 1 && (string)MessagePopup.Calls[0].Message == "localized-flood-wait:1:01", "Flood wait was not formatted using the localized duration.");

            MessagePopup.Reset();
            var generic = Create(new Error(500, "SERVER_ERROR: try again"));
            generic.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(generic, 1, "Generic TDLib error");
            Assert(MessagePopup.Calls.Count == 1 && (string)MessagePopup.Calls[0].Message == "SERVER_ERROR: try again", "Unexpected TDLib error was hidden.");

            MessagePopup.Reset();
            var internalError = Create(new Error(-1000, "internal cancellation"));
            internalError.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(internalError, 1, "Internal cancellation");
            Assert(MessagePopup.Calls.Count == 0, "Internal cancellation unexpectedly displayed an error.");

            MessagePopup.Reset();
            var unexpected = Create(new OtherObject());
            unexpected.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(unexpected, 1, "Unexpected response");
            Assert(MessagePopup.Calls.Count == 1 && (string)MessagePopup.Calls[0].Message == "localized-error-occurred", "Unexpected response did not produce the fallback error.");

            MessagePopup.Reset();
            var failed = Create(new Ok());
            failed.ProtoService.Failure = new InvalidOperationException("transport failure");
            failed.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(failed, 1, "Thrown request");
            Assert(MessagePopup.Calls.Count == 1 && (string)MessagePopup.Calls[0].Message == "localized-error-occurred", "Thrown request did not produce a retryable localized error.");

            MessagePopup.Reset();
            MessagePopup.ThrowOnShow = true;
            var dialogFailure = Create(new Error(400, "FIRSTNAME_INVALID"));
            dialogFailure.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(dialogFailure, 1, "Dialog host failure");
            MessagePopup.Reset();

            var acceptedTerms = Create(new Ok());
            acceptedTerms.ProtoService.State = WithTerms(0);
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);
            acceptedTerms.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(acceptedTerms, 1, "Terms accepted");
            Assert(MessagePopup.Calls.Count == 1 && MessagePopup.Calls[0].Message.Equals("terms body"), "Terms were not shown before registration.");

            MessagePopup.Reset();
            var acceptedAge = Create(new Ok());
            acceptedAge.ProtoService.State = WithTerms(16);
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);
            acceptedAge.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(acceptedAge, 1, "Age accepted");
            Assert(MessagePopup.Calls.Count == 2 && MessagePopup.Calls[1].Message.Equals("age:16"), "Minimum-age confirmation was skipped.");

            MessagePopup.Reset();
            var ageDeclined = Create(new Ok());
            ageDeclined.ProtoService.State = WithTerms(16);
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);   // Accept terms
            MessagePopup.Results.Enqueue(ContentDialogResult.Secondary); // Decline minimum age
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);   // Choose to deactivate
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);   // Confirm deactivation
            ageDeclined.RunAsync().GetAwaiter().GetResult();
            Assert(!ageDeclined.IsLoading && ageDeclined.ProtoService.Calls == 0 && ageDeclined.ProtoService.LogoutCalls == 1,
                "Declining the minimum age proceeded to RegisterUser instead of the existing account deactivation flow.");
            Assert(MessagePopup.Calls.Count == 4 && MessagePopup.Calls[1].Message.Equals("age:16"), "Minimum-age refusal skipped the decline/deactivation flow.");

            MessagePopup.Reset();
            var backedOut = Create(new Ok());
            backedOut.ProtoService.State = WithTerms(0);
            MessagePopup.Results.Enqueue(ContentDialogResult.Secondary); // Decline terms
            MessagePopup.Results.Enqueue(ContentDialogResult.Secondary); // Back to terms
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);   // Accept on retry
            backedOut.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(backedOut, 1, "Terms back navigation");
            Assert(MessagePopup.Calls.Count == 3 && MessagePopup.Calls[0].Message.Equals("terms body") && MessagePopup.Calls[2].Message.Equals("terms body"),
                "Backing out of the decline dialog did not return to the terms prompt exactly once.");

            MessagePopup.Reset();
            var declined = Create(new Ok());
            declined.ProtoService.State = WithTerms(0);
            MessagePopup.Results.Enqueue(ContentDialogResult.Secondary);
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);
            MessagePopup.Results.Enqueue(ContentDialogResult.Primary);
            declined.RunAsync().GetAwaiter().GetResult();
            Assert(!declined.IsLoading && declined.ProtoService.Calls == 0 && declined.ProtoService.LogoutCalls == 1 && declined.SendCommand.CanExecute(),
                "Confirmed terms decline did not log out cleanly or continued to registration.");

            MessagePopup.Reset();
            var inFlightTerms = Create(new Ok());
            inFlightTerms.ProtoService.State = WithTerms(0);
            var inFlightDialog = new TaskCompletionSource<ContentDialogResult>();
            MessagePopup.Pending = inFlightDialog;
            var termsOperation = inFlightTerms.RunAsync();
            inFlightTerms.SendCommand.Execute();
            inFlightTerms.RunAsync().GetAwaiter().GetResult();
            Assert(inFlightTerms.IsLoading && MessagePopup.Calls.Count == 1 && inFlightTerms.ProtoService.Calls == 0,
                "Repeated signup opened duplicate ToS dialogs or registered before consent.");
            inFlightDialog.SetResult(ContentDialogResult.Primary);
            termsOperation.GetAwaiter().GetResult();
            AssertRecovered(inFlightTerms, 1, "In-flight terms confirmation");

            MessagePopup.Reset();
            var staleTerms = Create(new Ok());
            staleTerms.ProtoService.State = WithTerms(0);
            var staleDialog = new TaskCompletionSource<ContentDialogResult>();
            MessagePopup.Pending = staleDialog;
            var staleTermsOperation = staleTerms.RunAsync();
            staleTerms.LeavePage();
            staleDialog.SetResult(ContentDialogResult.Primary);
            staleTermsOperation.GetAwaiter().GetResult();
            Assert(!staleTerms.IsLoading && staleTerms.ProtoService.Calls == 0 && MessagePopup.Calls.Count == 1,
                "Stale ToS continuation registered or showed another dialog after navigation.");

            var staleResponse = Create(new Error(500, "SERVER_ERROR"));
            staleResponse.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var staleResponseOperation = staleResponse.RunAsync();
            staleResponse.LeavePage();
            staleResponse.ProtoService.Pending.SetResult(new Error(500, "SERVER_ERROR"));
            staleResponseOperation.GetAwaiter().GetResult();
            Assert(!staleResponse.IsLoading && staleResponse.ProtoService.Calls == 1 && MessagePopup.Calls.Count == 1,
                "Stale API response displayed a dialog after navigation.");
        }
    }
}
"@

Add-Type -TypeDefinition $code -CompilerOptions '/langversion:7.3' -ErrorAction Stop
[Amugram.ViewModels.SignIn.SignUpLifecycleTests]::Run()

foreach ($language in @('en', 'ru')) {
    $resourcePath = Join-Path $PSScriptRoot "../../Amugram/Strings/$language/Resources.resw"
    [xml]$resources = Get-Content -LiteralPath $resourcePath -Raw
    foreach ($key in @('InvalidFirstName', 'InvalidLastName', 'InvalidPhoneNumber', 'InvalidCode', 'CodeExpired', 'FloodWait', 'FloodWaitTime', 'ErrorOccurred', 'TermsOfService', 'SignUp', 'Decline', 'TosAgeText', 'TosAgeTitle', 'Agree', 'Cancel', 'TosUpdateDecline', 'DeclineDeactivate', 'Back', 'TosDeclineDeleteAccount', 'AppName', 'Deactivate', 'OK')) {
        if (@($resources.root.data | Where-Object { $_.name -eq $key -and -not [string]::IsNullOrWhiteSpace($_.value) }).Count -ne 1) {
            throw "$language resource $key is missing or empty."
        }
    }
}

'PASS: extracted signup lifecycle handles duplicate submissions, stale navigation, ToS/age/decline loops, TDLib Ok/Error/exception, localized retryable errors, and loading recovery (C# 7.3 harness).'
