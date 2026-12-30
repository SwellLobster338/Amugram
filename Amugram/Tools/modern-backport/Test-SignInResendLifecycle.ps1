$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/SignIn/SignInSentCodeViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Get-MethodSource([string]$text, [string]$signature, [int]$searchStart = 0) {
    $start = $text.IndexOf($signature, $searchStart, [StringComparison]::Ordinal)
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

$send = Get-MethodSource $source 'private async void SendExecute()'
$send = $send.Replace('private async void SendExecute()', 'private async Task SendCoreAsync()')
$phoneCodeStart = $source.IndexOf('public string PhoneCode', [StringComparison]::Ordinal)
if ($phoneCodeStart -lt 0) { throw 'PhoneCode property not found.' }
$phoneCodeSetter = Get-MethodSource $source 'set' $phoneCodeStart
$phoneCodeSetter = $phoneCodeSetter.Replace('Set(ref _phoneCode, value);', '_phoneCode = value;')
$resend = Get-MethodSource $source 'private async void ResendExecute()'
$resend = $resend.Replace('private async void ResendExecute()', 'private async Task ResendCoreAsync()')
$floodWait = Get-MethodSource $source 'private static string GetFloodWaitText(string message)'

$resendCommandInitialization = 'ResendCommand = new RelayCommand(ResendExecute, () => !IsLoading);'
$sendCommandInitialization = 'SendCommand = new RelayCommand(SendExecute, () => !IsLoading);'
Require $source.Contains($resendCommandInitialization) 'ResendCommand must retain the !IsLoading predicate.'
Require $source.Contains($sendCommandInitialization) 'SendCommand must retain the !IsLoading predicate.'
Require $send.Contains('if (_codeInfo == null || IsLoading)') 'Auto-submit must be guarded while resend is in flight.'
Require ($resend.IndexOf('if (error.Code == 406)', [StringComparison]::Ordinal) -ge 0 -and
    $resend.IndexOf('if (error.Code == 406)', [StringComparison]::Ordinal) -lt $resend.IndexOf('error.TypeEquals(', [StringComparison]::Ordinal)) 'Error 406 must be rejected before inspecting the error message.'
Require ($resend.Contains('finally') -and $resend.Contains('IsLoading = false;') -and
    $resend.Contains('ResendCommand.RaiseCanExecuteChanged();')) 'The resend operation does not restore loading/command state in finally.'

$code = @"
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;

namespace Telegram.Td.Api
{
    public class BaseObject { }
    public class Function : BaseObject { }
    public sealed class Ok : BaseObject { }
    public sealed class OtherObject : BaseObject { }
    public class AuthenticationCodeType { }
    public sealed class AuthenticationCodeTypeTelegramMessage : AuthenticationCodeType { public int Length; }
    public sealed class AuthenticationCodeTypeSms : AuthenticationCodeType { public int Length; }
    public sealed class AuthenticationCodeInfo { public AuthenticationCodeType NextType; public AuthenticationCodeType Type; }
    public class ResendCodeReason : BaseObject { }
    public sealed class ResendCodeReasonUserRequest : ResendCodeReason { }
    public sealed class CheckAuthenticationCode : Function
    {
        public string Code { get; private set; }
        public CheckAuthenticationCode(string code) { Code = code; }
    }
    public sealed class ResendAuthenticationCode : Function
    {
        public ResendCodeReason Reason { get; private set; }
        public ResendAuthenticationCode(ResendCodeReason reason) { Reason = reason; }
    }
    public enum ErrorType { PHONE_NUMBER_INVALID, PHONE_CODE_EMPTY, PHONE_CODE_INVALID, PHONE_CODE_EXPIRED, FIRSTNAME_INVALID, LASTNAME_INVALID }
    public sealed class Error : BaseObject
    {
        private readonly string _message;
        public int Code { get; set; }
        public bool ThrowOnMessageAccess { get; set; }
        public int MessageAccessCount { get; private set; }
        public string Message
        {
            get
            {
                MessageAccessCount++;
                if (ThrowOnMessageAccess) throw new InvalidOperationException("Message must not be inspected.");
                return _message;
            }
        }
        public Error(int code, string message) { Code = code; _message = message; }
        public override string ToString() { return "Error " + Code + ": " + Message; }
    }
}

namespace Amugram.Services
{
    using Telegram.Td.Api;
    public sealed class FakeProtoService
    {
        public int Calls;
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
        {
            return (seconds / 60).ToString(CultureInfo.InvariantCulture) + ":" + (seconds % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}

namespace Amugram.Controls
{
    public static class MessagePopup
    {
        public static readonly List<string> Messages = new List<string>();
        public static bool ThrowOnShow;
        public static Task<int> ShowAsync(string message, string title, string primary)
        {
            if (ThrowOnShow) throw new InvalidOperationException("Dialog host unavailable.");
            Messages.Add(message);
            return Task.FromResult(0);
        }
        public static void Reset() { Messages.Clear(); ThrowOnShow = false; }
    }
}

namespace Amugram.Strings
{
    public static class Resources
    {
        public static string InvalidPhoneNumber = "localized-invalid-phone";
        public static string InvalidCode = "localized-invalid-code";
        public static string CodeExpired = "localized-code-expired";
        public static string InvalidFirstName = "localized-invalid-first-name";
        public static string InvalidLastName = "localized-invalid-last-name";
        public static string FloodWait = "localized-flood-wait";
        public static string FloodWaitTime = "localized-flood-wait:{0}";
        public static string ErrorOccurred = "localized-error-occurred";
        public static string AppName = "Amugram";
        public static string OK = "OK";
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
    using Amugram.Services;
    using Telegram.Td.Api;
    public sealed class SignInResendProbe
    {
        public FakeProtoService ProtoService = new FakeProtoService();
        public FakeNavigationService NavigationService = new FakeNavigationService();
        private AuthenticationCodeInfo _codeInfo;
        private string _phoneCode;
        public bool IsLoading;
        public string PhoneCode { get { return _phoneCode; } $phoneCodeSetter }
        public RelayCommand SendCommand { get; private set; }
        public RelayCommand ResendCommand { get; private set; }
        public AuthenticationCodeInfo CodeInfo { get { return _codeInfo; } }
        public SignInResendProbe()
        {
            _phoneCode = "kept-code";
            $sendCommandInitialization
            $resendCommandInitialization
        }
        private async void SendExecute() { await SendCoreAsync(); }
        private async void ResendExecute() { await ResendCoreAsync(); }
        public void SetCodeInfo(AuthenticationCodeInfo info) { _codeInfo = info; }
        public Task RunSendAsync() { return SendCoreAsync(); }
        public Task RunAsync() { return ResendCoreAsync(); }
        private void RaisePropertyChanged(string name) { }
        $send
        $resend
        $floodWait
    }
    public sealed class FakeNavigationService
    {
        public FakeNavigationFrame Frame = new FakeNavigationFrame();
        public void GoBack() { }
    }
    public sealed class FakeNavigationFrame
    {
        public readonly List<object> ForwardStack = new List<object>();
    }
    public static class SignInResendTestEntry
    {
        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
        private static SignInResendProbe Create(BaseObject response)
        {
            var probe = new SignInResendProbe();
            probe.SetCodeInfo(new AuthenticationCodeInfo { NextType = new AuthenticationCodeType() });
            probe.ProtoService.Response = response;
            return probe;
        }
        private static void AssertRecovered(SignInResendProbe probe, int expectedCalls, string scenario)
        {
            Assert(!probe.IsLoading, scenario + " left IsLoading true.");
            Assert(probe.ResendCommand.CanExecute(), scenario + " left the resend command unavailable.");
            Assert(probe.SendCommand.CanExecute(), scenario + " left the send command unavailable.");
            Assert(probe.ResendCommand.RaiseCount >= 2 && probe.SendCommand.RaiseCount >= 2, scenario + " did not notify command availability on both transitions.");
            Assert(probe.ProtoService.Calls == expectedCalls, scenario + " sent a duplicate or missing request.");
            Assert(probe.CodeInfo != null && probe.CodeInfo.NextType != null && probe.PhoneCode == "kept-code", scenario + " replaced the authorization code state locally.");
        }
        public static void Run()
        {
            MessagePopup.Reset();

            var success = Create(new Ok());
            var originalCodeInfo = success.CodeInfo;
            success.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var operation = success.RunAsync();
            Assert(success.IsLoading && !success.ResendCommand.CanExecute(), "Ok request did not disable retry while in flight.");
            var resendFunction = success.ProtoService.LastFunction as ResendAuthenticationCode;
            Assert(success.ProtoService.Calls == 1 && resendFunction != null && resendFunction.Reason is ResendCodeReasonUserRequest, "Resend did not issue one TDLib user-request function.");
            success.RunAsync().GetAwaiter().GetResult();
            Assert(success.ProtoService.Calls == 1, "A second resend was sent while the first was pending.");
            success.ProtoService.Pending.SetResult(new Ok());
            operation.GetAwaiter().GetResult();
            AssertRecovered(success, 1, "Ok response");
            Assert(ReferenceEquals(originalCodeInfo, success.CodeInfo) && MessagePopup.Messages.Count == 0, "Ok locally changed code state or showed an error.");

            var autoSubmit = Create(new Ok());
            autoSubmit.ProtoService.Pending = new TaskCompletionSource<BaseObject>();
            var resendOperation = autoSubmit.RunAsync();
            autoSubmit.PhoneCode = "12345";
            Assert(autoSubmit.ProtoService.Calls == 1 && autoSubmit.PhoneCode == "12345", "Entering a full code during resend started a duplicate check or discarded the code.");
            autoSubmit.ProtoService.Pending.SetResult(new Ok());
            resendOperation.GetAwaiter().GetResult();
            Assert(!autoSubmit.IsLoading && autoSubmit.SendCommand.CanExecute(), "Code check was not re-enabled after resend completed.");
            autoSubmit.SendCommand.Execute();
            Assert(autoSubmit.ProtoService.Calls == 2 && autoSubmit.ProtoService.LastFunction is CheckAuthenticationCode, "A complete code entered during resend could not be submitted after resend completed.");

            var flood = Create(new Error(420, "FLOOD_WAIT_61"));
            flood.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(flood, 1, "Flood wait");
            Assert(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-flood-wait:1:01", "FLOOD_WAIT duration was not localized/formatted.");

            MessagePopup.Reset();
            var floodWithoutSeconds = Create(new Error(420, "FLOOD_WAIT"));
            floodWithoutSeconds.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(floodWithoutSeconds, 1, "Unspecified flood wait");
            Assert(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-flood-wait", "Unspecified FLOOD_WAIT did not use the localized fallback.");

            MessagePopup.Reset();
            var expired = Create(new Error(400, "PHONE_CODE_EXPIRED"));
            expired.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(expired, 1, "Expired code");
            Assert(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-code-expired", "Expired code did not use its localized message.");

            MessagePopup.Reset();
            var invalidNumber = Create(new Error(400, "PHONE_NUMBER_INVALID"));
            invalidNumber.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(invalidNumber, 1, "Invalid number");
            Assert(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-invalid-phone", "Invalid number did not use its localized message.");

            MessagePopup.Reset();
            var invalidCode = Create(new Error(400, "PHONE_CODE_INVALID"));
            invalidCode.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(invalidCode, 1, "Invalid code");
            Assert(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-invalid-code", "Invalid code did not use its localized message.");

            MessagePopup.Reset();
            var hidden = Create(new Error(406, "sensitive"));
            ((Error)hidden.ProtoService.Response).ThrowOnMessageAccess = true;
            hidden.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(hidden, 1, "Hidden 406 error");
            Assert(((Error)hidden.ProtoService.Response).MessageAccessCount == 0 && MessagePopup.Messages.Count == 0, "TDLib error 406 message was read or displayed.");

            MessagePopup.Reset();
            var internalError = Create(new Error(-1000, "internal cancellation"));
            internalError.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(internalError, 1, "Internal cancellation");
            Assert(MessagePopup.Messages.Count == 0, "Internal cancellation unexpectedly displayed an error.");

            MessagePopup.Reset();
            var unexpected = Create(new OtherObject());
            unexpected.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(unexpected, 1, "Unexpected TDLib response");
            Assert(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-error-occurred", "Unexpected TDLib response did not produce the localized fallback.");

            MessagePopup.Reset();
            var failed = Create(new Ok());
            failed.ProtoService.Response = null;
            failed.ProtoService.Failure = new InvalidOperationException("transport failure");
            failed.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(failed, 1, "Thrown request");
            Assert(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-error-occurred", "Thrown request did not produce the localized retryable error.");

            MessagePopup.Reset();
            var dialogFailure = Create(new Error(400, "PHONE_CODE_INVALID"));
            MessagePopup.ThrowOnShow = true;
            dialogFailure.RunAsync().GetAwaiter().GetResult();
            AssertRecovered(dialogFailure, 1, "Dialog failure");

            var missingInfo = new SignInResendProbe();
            missingInfo.RunAsync().GetAwaiter().GetResult();
            Assert(missingInfo.ProtoService.Calls == 0 && !missingInfo.IsLoading, "Missing CodeInfo sent a request or changed loading.");

            var missingNextType = new SignInResendProbe();
            missingNextType.SetCodeInfo(new AuthenticationCodeInfo());
            missingNextType.RunAsync().GetAwaiter().GetResult();
            Assert(missingNextType.ProtoService.Calls == 0 && !missingNextType.IsLoading, "Missing NextType sent a request or changed loading.");

            var alreadyLoading = Create(new Ok());
            alreadyLoading.IsLoading = true;
            alreadyLoading.RunAsync().GetAwaiter().GetResult();
            Assert(alreadyLoading.ProtoService.Calls == 0 && alreadyLoading.IsLoading, "An in-flight resend guard sent a duplicate request or cleared another operation's loading state.");
        }
    }
}
"@

Add-Type -TypeDefinition $code -CompilerOptions '/langversion:7.3' -ErrorAction Stop
[Amugram.ViewModels.SignIn.SignInResendTestEntry]::Run()

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
foreach ($language in @('en', 'ru')) {
    $resourcePath = Join-Path $appRoot "Strings/$language/Resources.resw"
    [xml]$resources = Get-Content -LiteralPath $resourcePath -Raw
    foreach ($key in @('InvalidPhoneNumber', 'InvalidCode', 'CodeExpired', 'FloodWait', 'FloodWaitTime', 'ErrorOccurred')) {
        if (@($resources.root.data | Where-Object { $_.name -eq $key -and -not [string]::IsNullOrWhiteSpace($_.value) }).Count -ne 1) {
            throw "$language resource $key is missing or empty."
        }
    }
}

'PASS: production resend/error lifecycle and extracted sign-in auto-submit guard handle TDLib Ok/Error/exception, prevent concurrent code-check/resend requests, restore retry state, and preserve flood/expired/invalid, 406 privacy, and missing-state behavior.'
