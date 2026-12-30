$ErrorActionPreference = 'Stop'

$appRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$sourcePath = Join-Path $appRoot 'ViewModels/SignIn/SignInRecoveryViewModel.cs'
$source = [IO.File]::ReadAllText($sourcePath)
$productionBody = [regex]::Replace($source, '(?m)^using [^;]+;\r?\n', '')

$stubs = @'
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Reflection;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Windows.UI.Xaml.Controls { public enum ContentDialogResult { None, Primary, Secondary } }
namespace Windows.UI.Xaml.Navigation { public enum NavigationMode { New, Back, Forward, Refresh } }

namespace Telegram.Td.Api {
    public class BaseObject { }
    public sealed class Ok : BaseObject { }
    public sealed class OtherObject : BaseObject { }
    public sealed class AuthorizationStateWaitPassword : BaseObject {
        public bool HasRecoveryEmailAddress { get; set; }
        public string RecoveryEmailAddressPattern { get; set; }
    }
    public sealed class RecoverAuthenticationPassword : BaseObject {
        public string RecoveryCode { get; private set; }
        public string NewPassword { get; private set; }
        public string NewHint { get; private set; }
        public RecoverAuthenticationPassword(string recoveryCode, string newPassword, string newHint) { RecoveryCode = recoveryCode; NewPassword = newPassword; NewHint = newHint; }
    }
    public sealed class RequestAuthenticationPasswordRecovery : BaseObject { }
    public sealed class DeleteAccount : BaseObject {
        public string Reason { get; private set; }
        public string Password { get; private set; }
        public DeleteAccount(string reason, string password) { Reason = reason; Password = password; }
    }
    public sealed class Error : BaseObject {
        public ErrorType Type { get; private set; }
        public int Code { get; private set; }
        public string Message { get; private set; }
        public Error(ErrorType type, int code, string message) { Type = type; Code = code; Message = message; }
        public bool TypeEquals(ErrorType type) { return Type == type; }
        public bool CodeEquals(ErrorCode code) { return Code == (int)code; }
        public override string ToString() { return Message ?? Type.ToString(); }
    }
}

namespace Amugram.Entities {
    public enum ErrorType { CODE_INVALID, CODE_EMPTY, PASSWORD_RECOVERY_EXPIRED, PASSWORD_RECOVERY_NA, FLOOD_WAIT, OTHER }
    public enum ErrorCode { FLOOD = 420 }
}

namespace Amugram.Services {
    public interface IProtoService {
        BaseObject GetAuthorizationState();
        Task<BaseObject> SendAsync(BaseObject request);
    }
    public interface ICacheService { }
    public interface ISettingsService { }
    public interface IEventAggregator { }
    public sealed class MockProtoService : IProtoService {
        public BaseObject AuthorizationState;
        public BaseObject Response = new Ok();
        public TaskCompletionSource<BaseObject> Pending;
        public Exception Failure;
        public readonly List<BaseObject> Requests = new List<BaseObject>();
        public BaseObject GetAuthorizationState() { return AuthorizationState; }
        public Task<BaseObject> SendAsync(BaseObject request) {
            Requests.Add(request);
            if (Failure != null) return Task.FromException<BaseObject>(Failure);
            if (Pending != null) return Pending.Task;
            return Task.FromResult(Response);
        }
    }
    public static class Logs {
        public enum Target { API }
        public static class Logger {
            public static readonly List<string> Errors = new List<string>();
            public static void Error(Target target, string message) { Errors.Add(message); }
        }
    }
}

namespace Amugram.Common {
    public sealed class RelayCommand {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;
        public int RaiseCount;
        public RelayCommand(Action execute, Func<bool> canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute() { return _canExecute == null || _canExecute(); }
        public void Execute() { if (CanExecute()) _execute(); }
        public void RaiseCanExecuteChanged() { RaiseCount++; }
    }
}

namespace Amugram.Controls {
    public static class MessagePopup {
        public static readonly List<string> Messages = new List<string>();
        public static readonly List<string> Titles = new List<string>();
        public static ContentDialogResult NextResult;
        public static TaskCompletionSource<ContentDialogResult> PendingResult;
        public static Exception Failure;
        public static int ConfirmationCount;
        public static int MessageCount;
        public static void Reset() {
            Messages.Clear(); Titles.Clear(); NextResult = ContentDialogResult.None;
            PendingResult = null; Failure = null; ConfirmationCount = 0; MessageCount = 0;
        }
        public static Task ShowAsync(string message, string title, string primary) {
            MessageCount++; Messages.Add(message); Titles.Add(title);
            if (Failure != null) return Task.FromException(Failure);
            return Task.CompletedTask;
        }
        public static Task<ContentDialogResult> ShowAsync(string message, string title, string primary, string secondary) {
            ConfirmationCount++; Messages.Add(message); Titles.Add(title);
            if (Failure != null) return Task.FromException<ContentDialogResult>(Failure);
            var pending = PendingResult;
            PendingResult = null;
            if (pending != null) return pending.Task;
            var result = NextResult;
            NextResult = ContentDialogResult.None;
            return Task.FromResult(result);
        }
    }
}

namespace Amugram.Services {
    public static class Strings {
        public static class Resources {
            public const string AppName = "app";
            public const string OK = "ok";
            public const string Cancel = "cancel";
            public const string ErrorOccurred = "localized-error";
            public const string FloodWait = "localized-flood";
            public const string FloodWaitTime = "localized-flood:{0}";
            public const string CodeExpired = "localized-code-expired";
            public const string RestorePasswordNoEmailText = "localized-no-email";
            public const string RestorePasswordNoEmailTitle = "localized-no-email-title";
            public const string ResetMyAccountWarningText = "localized-reset-warning";
            public const string ResetMyAccountWarning = "localized-warning-title";
            public const string ResetMyAccountWarningReset = "localized-reset-confirm";
            public const string ResetAccountCancelledAlert = "localized-reset-cancelled";
            public const string ResetAccountStatus = "localized-reset-wait";
            public const string ResetAccount = "localized-reset-title";
        }
    }
    public static class LocaleFallback { }
}

namespace Amugram.ViewModels {
    public class TLViewModelBase : INotifyPropertyChanged {
        private bool _isLoading;
        protected TLViewModelBase(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator) { ProtoService = protoService; }
        public IProtoService ProtoService { get; private set; }
        public virtual bool IsLoading {
            get { return _isLoading; }
            set { if (_isLoading != value) { _isLoading = value; RaisePropertyChanged("IsLoading"); } }
        }
        public event PropertyChangedEventHandler PropertyChanged;
        protected bool Set<T>(ref T field, T value, string name = null) {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value; RaisePropertyChanged(name ?? string.Empty); return true;
        }
        protected void RaisePropertyChanged(string name) { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name)); }
        public virtual Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state) { return Task.CompletedTask; }
        public virtual Task OnNavigatedFromAsync(IDictionary<string, object> state, bool suspending) { return Task.CompletedTask; }
    }
}

namespace Amugram.ViewModels.SignIn {
    public static class Strings {
        public static class Resources {
            public const string AppName = "app";
            public const string OK = "ok";
            public const string Cancel = "cancel";
            public const string ErrorOccurred = "localized-error";
            public const string FloodWait = "localized-flood";
            public const string FloodWaitTime = "localized-flood:{0}";
            public const string CodeExpired = "localized-code-expired";
            public const string RestorePasswordNoEmailText = "localized-no-email";
            public const string RestorePasswordNoEmailTitle = "localized-no-email-title";
            public const string ResetMyAccountWarningText = "localized-reset-warning";
            public const string ResetMyAccountWarning = "localized-warning-title";
            public const string ResetMyAccountWarningReset = "localized-reset-confirm";
            public const string ResetAccountCancelledAlert = "localized-reset-cancelled";
            public const string ResetAccountStatus = "localized-reset-wait";
            public const string ResetAccount = "localized-reset-title";
        }
    }
}

'@

$checks = @'
namespace Amugram.Test {
    public static class SignInRecoveryLifecycleChecks {
        private static void Require(bool condition, string message) {
            if (!condition) throw new System.InvalidOperationException(message);
        }
        private static System.Threading.Tasks.Task InvokeAsync(Amugram.ViewModels.SignIn.SignInRecoveryViewModel viewModel, string name) {
            var method = viewModel.GetType().GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (method == null) throw new System.InvalidOperationException("Missing production method: " + name);
            return (System.Threading.Tasks.Task)method.Invoke(viewModel, null);
        }
        private static Amugram.ViewModels.SignIn.SignInRecoveryViewModel Create(Amugram.Services.MockProtoService proto, bool hasEmail, string pattern = "m***@example.test") {
            proto.AuthorizationState = new Telegram.Td.Api.AuthorizationStateWaitPassword { HasRecoveryEmailAddress = hasEmail, RecoveryEmailAddressPattern = pattern };
            var viewModel = new Amugram.ViewModels.SignIn.SignInRecoveryViewModel(proto, null, null, null);
            viewModel.OnNavigatedToAsync(null, Windows.UI.Xaml.Navigation.NavigationMode.New, new System.Collections.Generic.Dictionary<string, object>()).GetAwaiter().GetResult();
            return viewModel;
        }
        private static void Leave(Amugram.ViewModels.SignIn.SignInRecoveryViewModel viewModel) {
            viewModel.OnNavigatedFromAsync(new System.Collections.Generic.Dictionary<string, object>(), false).GetAwaiter().GetResult();
        }

        public static async System.Threading.Tasks.Task<string> RunAsync() {
            var proto = new Amugram.Services.MockProtoService();
            var viewModel = Create(proto, true);
            Require(viewModel.RecoveryEmailAddressPattern == "m***@example.test", "Authorization state pattern was not applied.");
            Require(viewModel.SendCommand.CanExecute() && viewModel.ForgotCommand.CanExecute() && !viewModel.ResetCommand.CanExecute(), "Commands do not reflect active authorization and reset visibility.");

            viewModel.RecoveryCode = string.Empty;
            var validationCount = 0;
            viewModel.PropertyChanged += (sender, args) => { if (args.PropertyName == "RECOVERY_CODE_INVALID") validationCount++; };
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(proto.Requests.Count == 0 && validationCount == 1 && !viewModel.IsLoading, "Empty recovery code reached TDLib or did not signal validation.");

            proto.Pending = new System.Threading.Tasks.TaskCompletionSource<Telegram.Td.Api.BaseObject>();
            viewModel.RecoveryCode = "test-code-123";
            var send = InvokeAsync(viewModel, "SendCoreAsync");
            Require(proto.Requests.Count == 1 && proto.Requests[0] is Telegram.Td.Api.RecoverAuthenticationPassword, "Recovery did not issue exactly one recovery request.");
            var recovery = (Telegram.Td.Api.RecoverAuthenticationPassword)proto.Requests[0];
            Require(recovery.RecoveryCode == "test-code-123" && recovery.NewPassword == string.Empty && recovery.NewHint == string.Empty, "Recovery parameters changed from the existing auth flow.");
            Require(viewModel.IsLoading && !viewModel.SendCommand.CanExecute() && !viewModel.ForgotCommand.CanExecute(), "Pending recovery did not disable duplicate submits.");
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(proto.Requests.Count == 1, "A duplicate recovery request was sent while the first was pending.");
            proto.Pending.SetResult(new Telegram.Td.Api.Ok());
            await send;
            proto.Pending = null;
            Require(!viewModel.IsLoading && viewModel.SendCommand.CanExecute() && viewModel.ForgotCommand.CanExecute(), "Successful recovery did not restore command availability.");

            proto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.CODE_INVALID, 400, "CODE_INVALID");
            viewModel.RecoveryCode = "wrong-code";
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(viewModel.RecoveryCode == string.Empty && validationCount == 2 && !viewModel.IsLoading && viewModel.SendCommand.CanExecute(), "Invalid recovery code was not cleared and kept retryable.");
            Require(Amugram.Controls.MessagePopup.MessageCount == 0, "Inline invalid-code feedback unexpectedly displayed a dialog.");

            proto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.CODE_EMPTY, 400, "CODE_EMPTY");
            viewModel.RecoveryCode = "empty-error-fixture";
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(viewModel.RecoveryCode == string.Empty && !viewModel.IsLoading, "CODE_EMPTY response did not restore the retry state.");

            Amugram.Controls.MessagePopup.Reset();
            proto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.PASSWORD_RECOVERY_EXPIRED, 400, "PASSWORD_RECOVERY_EXPIRED");
            viewModel.RecoveryCode = "expired-code";
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(viewModel.RecoveryCode == string.Empty && Amugram.Controls.MessagePopup.Messages.Contains("localized-code-expired") && viewModel.SendCommand.CanExecute(), "Expired recovery code did not get clear feedback and a retry path.");

            Amugram.Controls.MessagePopup.Reset();
            proto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.FLOOD_WAIT, 420, "FLOOD_WAIT_90");
            viewModel.RecoveryCode = "retry-code";
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("localized-flood:duration:90") && !viewModel.IsLoading && viewModel.SendCommand.CanExecute(), "Flood wait feedback or recovery retry state was missing.");

            Amugram.Controls.MessagePopup.Reset();
            proto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.OTHER, 500, "synthetic recovery error");
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("synthetic recovery error") && !viewModel.IsLoading && viewModel.SendCommand.CanExecute(), "Unexpected recovery error was not understandable and retryable.");

            Amugram.Controls.MessagePopup.Reset();
            proto.Response = new Telegram.Td.Api.OtherObject();
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("localized-error") && !viewModel.IsLoading, "Unexpected response did not get safe fallback feedback.");

            Amugram.Controls.MessagePopup.Reset();
            proto.Failure = new System.InvalidOperationException("synthetic transport failure");
            await InvokeAsync(viewModel, "SendCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("localized-error") && !viewModel.IsLoading && viewModel.SendCommand.CanExecute(), "Transport exception did not recover loading and retry state.");
            proto.Failure = null;
            proto.Response = new Telegram.Td.Api.Ok();

            var staleProto = new Amugram.Services.MockProtoService();
            var stale = Create(staleProto, true);
            stale.RecoveryCode = "stale-code";
            staleProto.Pending = new System.Threading.Tasks.TaskCompletionSource<Telegram.Td.Api.BaseObject>();
            var staleSend = InvokeAsync(stale, "SendCoreAsync");
            Leave(stale);
            Amugram.Controls.MessagePopup.Reset();
            staleProto.Pending.SetResult(new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.CODE_INVALID, 400, "CODE_INVALID"));
            await staleSend;
            Require(stale.RecoveryCode == "stale-code" && Amugram.Controls.MessagePopup.MessageCount == 0 && !stale.IsLoading, "Stale response mutated the form or showed UI after navigation.");

            var reusedProto = new Amugram.Services.MockProtoService();
            var reused = Create(reusedProto, true);
            reused.RecoveryCode = "old-operation";
            var oldPending = new System.Threading.Tasks.TaskCompletionSource<Telegram.Td.Api.BaseObject>();
            reusedProto.Pending = oldPending;
            var oldOperation = InvokeAsync(reused, "SendCoreAsync");
            Leave(reused);
            reusedProto.Pending = null;
            reused.OnNavigatedToAsync(null, Windows.UI.Xaml.Navigation.NavigationMode.Back, new System.Collections.Generic.Dictionary<string, object>()).GetAwaiter().GetResult();
            var newPending = new System.Threading.Tasks.TaskCompletionSource<Telegram.Td.Api.BaseObject>();
            reusedProto.Pending = newPending;
            reused.RecoveryCode = "new-operation";
            var newOperation = InvokeAsync(reused, "SendCoreAsync");
            oldPending.SetResult(new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.CODE_INVALID, 400, "CODE_INVALID"));
            await oldOperation;
            Require(reused.IsLoading && reused.RecoveryCode == "new-operation", "An earlier navigation generation changed the newer operation.");
            newPending.SetResult(new Telegram.Td.Api.Ok());
            await newOperation;
            reusedProto.Pending = null;
            Require(!reused.IsLoading && reused.SendCommand.CanExecute(), "Re-entered view model did not return to idle after the current response.");

            var requestProto = new Amugram.Services.MockProtoService();
            var requestRecovery = Create(requestProto, true);
            requestProto.Response = new Telegram.Td.Api.Ok();
            await InvokeAsync(requestRecovery, "ForgotCoreAsync");
            Require(requestProto.Requests.Count == 1 && requestProto.Requests[0] is Telegram.Td.Api.RequestAuthenticationPasswordRecovery, "Forgot did not request password recovery through the existing TDLib function.");
            Require(!requestRecovery.IsLoading && requestRecovery.ForgotCommand.CanExecute(), "Successful recovery-code request left commands busy.");

            requestProto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.OTHER, 500, "synthetic request error");
            await InvokeAsync(requestRecovery, "ForgotCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("synthetic request error") && !requestRecovery.IsLoading && requestRecovery.ForgotCommand.CanExecute(), "Recovery-code request error was not retryable.");

            var noEmailProto = new Amugram.Services.MockProtoService();
            var noEmail = Create(noEmailProto, false);
            Amugram.Controls.MessagePopup.Reset();
            await InvokeAsync(noEmail, "ForgotCoreAsync");
            Require(noEmailProto.Requests.Count == 0 && Amugram.Controls.MessagePopup.Messages.Contains("localized-no-email") && noEmail.IsResettable && noEmail.ResetCommand.CanExecute(), "No-email info flow did not expose the existing reset path without an API write.");

            var reusedResetProto = new Amugram.Services.MockProtoService();
            var reusedReset = Create(reusedResetProto, false);
            await InvokeAsync(reusedReset, "ForgotCoreAsync");
            Require(reusedReset.IsResettable, "No-email path did not expose reset confirmation.");
            Leave(reusedReset);
            reusedResetProto.AuthorizationState = new Telegram.Td.Api.AuthorizationStateWaitPassword { HasRecoveryEmailAddress = true, RecoveryEmailAddressPattern = "r***@example.test" };
            reusedReset.OnNavigatedToAsync(null, Windows.UI.Xaml.Navigation.NavigationMode.Back, new System.Collections.Generic.Dictionary<string, object>()).GetAwaiter().GetResult();
            Amugram.Controls.MessagePopup.Reset();
            Require(!reusedReset.IsResettable && !reusedReset.ResetCommand.CanExecute(), "Re-entering with a recovery email retained the destructive reset action.");
            await InvokeAsync(reusedReset, "ResetCoreAsync");
            Require(reusedResetProto.Requests.Count == 0 && Amugram.Controls.MessagePopup.ConfirmationCount == 0, "Stale reset permission issued a deletion request after the auth state changed.");

            Amugram.Controls.MessagePopup.Reset();
            await InvokeAsync(noEmail, "ResetCoreAsync");
            Require(noEmailProto.Requests.Count == 0 && Amugram.Controls.MessagePopup.ConfirmationCount == 1 && !noEmail.IsLoading, "Cancelled reset confirmation issued DeleteAccount or left loading active.");

            Amugram.Controls.MessagePopup.Reset();
            Amugram.Controls.MessagePopup.NextResult = ContentDialogResult.Primary;
            noEmailProto.Response = new Telegram.Td.Api.Ok();
            await InvokeAsync(noEmail, "ResetCoreAsync");
            Require(noEmailProto.Requests.Count == 1 && noEmailProto.Requests[0] is Telegram.Td.Api.DeleteAccount, "Confirmed reset did not issue exactly one DeleteAccount request.");
            var deletion = (Telegram.Td.Api.DeleteAccount)noEmailProto.Requests[0];
            Require(deletion.Reason == "Forgot password" && deletion.Password == string.Empty && !noEmail.IsLoading && noEmail.ResetCommand.CanExecute(), "Confirmed DeleteAccount parameters or post-response state changed.");

            Amugram.Controls.MessagePopup.Reset();
            noEmailProto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.OTHER, 400, "2FA_CONFIRM_WAIT_86400");
            Amugram.Controls.MessagePopup.NextResult = ContentDialogResult.Primary;
            await InvokeAsync(noEmail, "ResetCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("localized-reset-wait duration:86400") && !noEmail.IsLoading && noEmail.ResetCommand.CanExecute(), "Reset wait response was not localized or retryable.");

            Amugram.Controls.MessagePopup.Reset();
            noEmailProto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.OTHER, 400, "2FA_RECENT_CONFIRM");
            Amugram.Controls.MessagePopup.NextResult = ContentDialogResult.Primary;
            await InvokeAsync(noEmail, "ResetCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("localized-reset-cancelled") && !noEmail.IsLoading, "Recent-confirm reset restriction was not explained or recovered.");

            Amugram.Controls.MessagePopup.Reset();
            noEmailProto.Response = new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.OTHER, 500, "synthetic delete error");
            Amugram.Controls.MessagePopup.NextResult = ContentDialogResult.Primary;
            await InvokeAsync(noEmail, "ResetCoreAsync");
            Require(Amugram.Controls.MessagePopup.Messages.Contains("synthetic delete error") && !noEmail.IsLoading && noEmail.ResetCommand.CanExecute(), "DeleteAccount error did not restore retry state.");

            var staleConfirmProto = new Amugram.Services.MockProtoService();
            var staleConfirm = Create(staleConfirmProto, false);
            staleConfirm.IsResettable = true;
            Amugram.Controls.MessagePopup.Reset();
            var confirmationResult = new System.Threading.Tasks.TaskCompletionSource<ContentDialogResult>();
            Amugram.Controls.MessagePopup.PendingResult = confirmationResult;
            var resetConfirmation = InvokeAsync(staleConfirm, "ResetCoreAsync");
            Require(!staleConfirm.ResetCommand.CanExecute() && staleConfirmProto.Requests.Count == 0, "Open reset confirmation did not guard duplicate submits.");
            Leave(staleConfirm);
            confirmationResult.SetResult(ContentDialogResult.Primary);
            await resetConfirmation;
            Require(staleConfirmProto.Requests.Count == 0 && !staleConfirm.IsLoading, "Late reset confirmation after navigation reached DeleteAccount.");

            var staleDeleteProto = new Amugram.Services.MockProtoService();
            var staleDelete = Create(staleDeleteProto, false);
            staleDelete.IsResettable = true;
            staleDeleteProto.Pending = new System.Threading.Tasks.TaskCompletionSource<Telegram.Td.Api.BaseObject>();
            Amugram.Controls.MessagePopup.NextResult = ContentDialogResult.Primary;
            var deleteOperation = InvokeAsync(staleDelete, "ResetCoreAsync");
            Require(staleDeleteProto.Requests.Count == 1 && staleDelete.IsLoading, "Confirmed reset did not enter guarded request state.");
            Leave(staleDelete);
            Amugram.Controls.MessagePopup.Reset();
            staleDeleteProto.Pending.SetResult(new Telegram.Td.Api.Error(Amugram.Entities.ErrorType.OTHER, 500, "late delete error"));
            await deleteOperation;
            Require(Amugram.Controls.MessagePopup.MessageCount == 0 && !staleDelete.IsLoading, "Late DeleteAccount response showed UI after navigation.");

            var suspendedProto = new Amugram.Services.MockProtoService();
            var suspended = Create(suspendedProto, true);
            suspended.RecoveryCode = "suspended-code";
            suspendedProto.Pending = new System.Threading.Tasks.TaskCompletionSource<Telegram.Td.Api.BaseObject>();
            var suspendedSend = InvokeAsync(suspended, "SendCoreAsync");
            suspended.OnNavigatedFromAsync(new System.Collections.Generic.Dictionary<string, object>(), true).GetAwaiter().GetResult();
            suspendedProto.Pending.SetResult(new Telegram.Td.Api.Ok());
            await suspendedSend;
            Require(!suspended.IsLoading, "Application suspension stranded the active recovery request.");

            return "Mock-only recovery lifecycle scenarios passed.";
        }
    }
}
'@

$localeStub = @'
namespace Amugram.Common {
    public static class Locale { public static string FormatCallDuration(int seconds) { return "duration:" + seconds; } }
}
'@

$code = $stubs + "`r`n" + $localeStub + "`r`n" + $productionBody + "`r`n" + $checks
Add-Type -TypeDefinition $code -CompilerOptions '/langversion:7.3' -ErrorAction Stop
try {
    $result = [Amugram.Test.SignInRecoveryLifecycleChecks]::RunAsync().GetAwaiter().GetResult()
}
catch {
    $failure = $_.Exception.InnerException
    if ($failure -ne $null) { throw $failure.ToString() }
    throw
}

if ($result -ne 'Mock-only recovery lifecycle scenarios passed.') {
    throw "Unexpected test result: $result"
}

'PASS: production SignInRecoveryViewModel methods exercised with mock authorization state, TDLib request fixtures, dialogs, and navigation; no real TDLib/account operations were possible.'
