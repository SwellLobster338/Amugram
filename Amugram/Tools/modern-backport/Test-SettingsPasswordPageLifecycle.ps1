$ErrorActionPreference = 'Stop'

$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsPasswordViewModel.cs'
$pagePath = Join-Path $PSScriptRoot '../../Amugram/Views/Settings/SettingsPasswordPage.xaml'
$schemaPath = Join-Path $PSScriptRoot 'upstream/td_api.tl'
$englishResourcesPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'
$russianResourcesPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'
$source = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $viewModelPath))
$pageText = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $pagePath))
$schema = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $schemaPath))

try { [xml]$pageXml = $pageText }
catch { throw "SettingsPasswordPage.xaml is not valid XML: $_" }
$pageNamespaces = New-Object Xml.XmlNamespaceManager($pageXml.NameTable)
$pageNamespaces.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$pageNamespaces.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')
$pageNamespaces.AddNamespace('controls', 'using:Amugram.Controls')
$recoveryPanel = $pageXml.SelectSingleNode("//*[@x:Name='RecoveryPanel']", $pageNamespaces)
$changeRecoveryEmail = $pageXml.SelectSingleNode("//controls:BadgeButton[@Content='{CustomResource ChangeRecoveryEmail}']", $pageNamespaces)
if ($null -eq $recoveryPanel -or
    $null -eq $pageXml.SelectSingleNode("//p:VisualState[@x:Name='Recovery']", $pageNamespaces) -or
    $null -eq $recoveryPanel.SelectSingleNode(".//controls:BadgeButton[@Command='{x:Bind ViewModel.RetryCommand}']", $pageNamespaces)) {
    throw 'Recovery state must show the localized retry command in its existing RecoveryPanel.'
}
if ($null -eq $changeRecoveryEmail -or $changeRecoveryEmail.GetAttribute('Command') -ne '{x:Bind ViewModel.ChangeRecoveryEmailCommand}') {
    throw 'Changing the recovery email must be connected to the verified-password flow.'
}
if (-not $pageText.Contains('Content="{CustomResource Retry}"') -or -not $pageText.Contains('Text="{CustomResource ErrorOccurred}"')) {
    throw 'The recovery panel must provide localized error and retry labels.'
}

foreach ($signature in @(
    'getPasswordState = PasswordState;',
    'getRecoveryEmailAddress password:string = RecoveryEmailAddress;',
    'setRecoveryEmailAddress password:string new_recovery_email_address:string = PasswordState;',
    'setPassword old_password:string new_password:string new_hint:string set_recovery_email_address:Bool new_recovery_email_address:string = PasswordState;'
)) {
    if (-not $schema.Contains($signature)) {
        throw "Checked-in TDLib schema is missing the expected password operation: $signature"
    }
}

foreach ($resourcePath in @($englishResourcesPath, $russianResourcesPath)) {
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $resourcePath))
    foreach ($key in @('ErrorOccurred', 'Retry', 'FloodWait', 'PasswordDoNotMatch', 'PasswordAsHintError', 'PasswordEmailInvalid', 'PleaseEnterCurrentPassword', 'ChangeRecoveryEmail', 'RecoveryEmail', 'Continue', 'TurnPasswordOffQuestion', 'TurnPasswordOffPassport', 'YourEmailSkipWarningText', 'YourEmailSkipWarning', 'YourEmailSkip', 'Cancel', 'AppName', 'OK')) {
        if ($null -eq $resources.SelectSingleNode("/root/data[@name='$key']/value")) {
            throw "Missing localized resource '$key' in $resourcePath."
        }
    }
}

$stubs = @'
namespace Telegram.Td.Api
{
    public class BaseObject { }
    public class Function : BaseObject { }
    public class GetPasswordState : Function { }
    public class GetRecoveryEmailAddress : Function
    {
        public readonly string Password;
        public GetRecoveryEmailAddress(string password) { Password = password; }
    }
    public class SetRecoveryEmailAddress : Function
    {
        public readonly string Password;
        public readonly string NewRecoveryEmailAddress;
        public SetRecoveryEmailAddress(string password, string address) { Password = password; NewRecoveryEmailAddress = address; }
    }
    public class SetPassword : Function
    {
        public readonly string OldPassword;
        public readonly string NewPassword;
        public readonly string NewHint;
        public readonly bool SetRecoveryEmailAddress;
        public readonly string NewRecoveryEmailAddress;
        public SetPassword(string oldPassword, string newPassword, string newHint, bool setRecoveryEmailAddress, string newRecoveryEmailAddress)
        {
            OldPassword = oldPassword;
            NewPassword = newPassword;
            NewHint = newHint;
            SetRecoveryEmailAddress = setRecoveryEmailAddress;
            NewRecoveryEmailAddress = newRecoveryEmailAddress;
        }
    }
    public class PasswordState : BaseObject
    {
        public bool HasPassword { get; set; }
        public string PasswordHint { get; set; }
        public bool HasPassportData { get; set; }
        public EmailAddressAuthenticationCodeInfo RecoveryEmailAddressCodeInfo { get; set; }
    }
    public class EmailAddressAuthenticationCodeInfo : BaseObject
    {
        public string EmailAddressPattern { get; set; }
        public int Length { get; set; }
        public EmailAddressAuthenticationCodeInfo(string pattern, int length) { EmailAddressPattern = pattern; Length = length; }
    }
    public class RecoveryEmailAddress : BaseObject { }
    public class Error : BaseObject
    {
        public int Code { get; private set; }
        public string Message { get; private set; }
        public ErrorType Type { get; private set; }
        public Error(ErrorType type, string message = null, int code = 400) { Type = type; Message = message; Code = code; }
    }
    public enum ErrorType { PASSWORD_HASH_INVALID, NEW_PASSWORD_BAD, EMAIL_INVALID, EMAIL_UNCONFIRMED, OTHER }
}

namespace Amugram.Entities
{
    public enum ErrorCode { FLOOD = 420, BAD_REQUEST = 400, INTERNAL = 500 }
}

namespace Amugram.Services
{
    using System;
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Telegram.Td.Api;

    public interface IProtoService { Task<BaseObject> SendAsync(Function function); }
    public interface ICacheService { }
    public interface ISettingsService { }
    public interface IEventAggregator { }
    public sealed class MockProtoService : IProtoService, ICacheService
    {
        public readonly List<Function> Calls = new List<Function>();
        public readonly List<SetPassword> AccountWrites = new List<SetPassword>();
        public readonly List<SetRecoveryEmailAddress> RecoveryEmailWrites = new List<SetRecoveryEmailAddress>();
        public readonly Queue<Task<BaseObject>> PlannedResponses = new Queue<Task<BaseObject>>();
        public BaseObject DefaultResponse;
        public Exception Failure;
        public Task<BaseObject> SendAsync(Function function)
        {
            Calls.Add(function);
            if (function is SetPassword passwordWrite) AccountWrites.Add(passwordWrite);
            if (function is SetRecoveryEmailAddress emailWrite) RecoveryEmailWrites.Add(emailWrite);
            if (Failure != null)
            {
                var failure = Failure;
                Failure = null;
                throw failure;
            }
            if (PlannedResponses.Count > 0) return PlannedResponses.Dequeue();
            return Task.FromResult(DefaultResponse);
        }
    }
    public static class ErrorExtensions
    {
        public static bool TypeEquals(this Error error, ErrorType type) { return error != null && error.Type == type; }
        public static bool CodeEquals(this Error error, Amugram.Entities.ErrorCode code) { return error != null && error.Code == (int)code; }
    }
}

namespace Amugram.Navigation
{
    using System;
    using System.Collections.Generic;
    using Amugram.Services;
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Navigation;

    public sealed class FakeNavigationService
    {
        public int BackCount;
        public readonly List<Type> Pages = new List<Type>();
        public IDictionary<string, object> LastState;
        public void GoBack() { BackCount++; }
        public bool Navigate(Type page, object parameter = null, IDictionary<string, object> state = null, object transition = null)
        {
            Pages.Add(page);
            LastState = state;
            return true;
        }
    }
}

namespace Amugram.ViewModels
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Amugram.Navigation;
    using Amugram.Services;
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Navigation;

    public class TLViewModelBase
    {
        protected TLViewModelBase(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
        {
            ProtoService = protoService;
            CacheService = cacheService;
            NavigationService = new FakeNavigationService();
        }
        public IProtoService ProtoService { get; private set; }
        public ICacheService CacheService { get; private set; }
        public FakeNavigationService NavigationService { get; private set; }
        public virtual bool IsLoading { get; set; }
        protected bool Set<T>(ref T storage, T value)
        {
            if (EqualityComparer<T>.Default.Equals(storage, value)) return false;
            storage = value;
            return true;
        }
        public virtual Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state) { return Task.CompletedTask; }
        public virtual Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending) { return Task.CompletedTask; }
    }
}

namespace Amugram.Common
{
    using System;
    public sealed class RelayCommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;
        public event EventHandler CanExecuteChanged;
        public RelayCommand(Action execute, Func<bool> canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute() { return _canExecute == null || _canExecute(); }
        public void Execute() { if (CanExecute()) _execute(); }
        public void RaiseCanExecuteChanged() { CanExecuteChanged?.Invoke(this, EventArgs.Empty); }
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
        public static readonly Queue<Task<ContentDialogResult>> PlannedResults = new Queue<Task<ContentDialogResult>>();
        public static ContentDialogResult NextResult = ContentDialogResult.None;
        private static Task<ContentDialogResult> Record(string message)
        {
            Messages.Add(message);
            return PlannedResults.Count > 0 ? PlannedResults.Dequeue() : Task.FromResult(NextResult);
        }
        public static Task<ContentDialogResult> ShowAsync(string message) { return Record(message); }
        public static Task<ContentDialogResult> ShowAsync(string message, string title, string primary) { return Record(message); }
        public static Task<ContentDialogResult> ShowAsync(string message, string title, string primary, string secondary) { return Record(message); }
        public static void Reset()
        {
            Messages.Clear();
            PlannedResults.Clear();
            NextResult = ContentDialogResult.None;
        }
    }
}

namespace Windows.UI.Xaml.Controls
{
    using System.Threading.Tasks;
    using Windows.UI.Xaml;
    using Windows.UI.Xaml.Input;
    public enum ContentDialogResult { None, Primary, Secondary }
    public enum ContentDialogButton { None, Primary, Secondary }
    public sealed class TextBox
    {
        public string PlaceholderText { get; set; }
        public InputScope InputScope { get; set; }
        public double MinHeight { get; set; }
        public double MaxWidth { get; set; }
        public HorizontalAlignment HorizontalAlignment { get; set; }
        public string Text { get; set; }
    }
    public sealed class ContentDialog
    {
        public static ContentDialogResult NextResult = ContentDialogResult.None;
        public static string NextText = string.Empty;
        public object Content { get; set; }
        public object Title { get; set; }
        public string PrimaryButtonText { get; set; }
        public string SecondaryButtonText { get; set; }
        public ContentDialogButton DefaultButton { get; set; }
        public Task<ContentDialogResult> ShowAsync()
        {
            if (Content is TextBox textBox) textBox.Text = NextText;
            return Task.FromResult(NextResult);
        }
    }
}

namespace Windows.UI.Xaml
{
    public enum HorizontalAlignment { Stretch }
}

namespace Windows.UI.Xaml.Input
{
    using System.Collections.Generic;
    public enum InputScopeNameValue { EmailNameOrAddress }
    public sealed class InputScopeName
    {
        public InputScopeName(InputScopeNameValue value) { }
    }
    public sealed class InputScope
    {
        public IList<InputScopeName> Names { get; } = new List<InputScopeName>();
    }
}

namespace Windows.UI.Xaml.Automation
{
    using Windows.UI.Xaml.Controls;
    public static class AutomationProperties
    {
        public static void SetName(TextBox element, string name) { }
    }
}

namespace Windows.UI.Xaml.Navigation
{
    public enum NavigationMode { New, Back, Forward, Refresh }
}

namespace Amugram.Views.Settings.Password
{
    public sealed class SettingsPasswordConfirmPage { }
}

public static class Strings
{
    public static class Resources
    {
        public static string AppName = "Amugram";
        public static string OK = "OK";
        public static string Cancel = "Cancel";
        public static string RecoveryEmail = "Recovery email";
        public static string ChangeRecoveryEmail = "Change recovery email";
        public static string Continue = "Continue";
        public static string ErrorOccurred = "localized-error";
        public static string FloodWait = "localized-flood";
        public static string PasswordDoNotMatch = "localized-mismatch";
        public static string PasswordAsHintError = "localized-hint-error";
        public static string PasswordEmailInvalid = "localized-email-error";
        public static string PleaseEnterCurrentPassword = "localized-enter-password";
        public static string TurnPasswordOffQuestion = "localized-disable-question";
        public static string TurnPasswordOffPassport = "localized-passport-warning";
        public static string YourEmailSkipWarningText = "localized-skip-email-warning";
        public static string YourEmailSkipWarning = "localized-skip-email-title";
        public static string YourEmailSkip = "Skip";
    }
}
'@

$checks = @'
namespace Amugram.ViewModels.Settings
{
    using System;
    using System.Collections.Generic;
    using System.Threading;
    using System.Threading.Tasks;
    using Amugram.Services;
    using Amugram.Controls;
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Navigation;
    using Windows.UI.Xaml.Controls;
    using Amugram.Views.Settings.Password;

    public static class SettingsPasswordPageLifecycleTests
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }
        private static void WaitFor(Func<bool> condition, string message)
        {
            var until = DateTime.UtcNow.AddSeconds(5);
            while (!condition() && DateTime.UtcNow < until) Thread.Sleep(10);
            Check(condition(), message);
        }
        private static TaskCompletionSource<BaseObject> Pending()
        {
            return new TaskCompletionSource<BaseObject>(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        private static Task<BaseObject> Result(BaseObject value) { return Task.FromResult(value); }
        private static SettingsPasswordViewModel Create(MockProtoService service)
        {
            return new SettingsPasswordViewModel(service, service, null, null);
        }
        private static void Open(SettingsPasswordViewModel vm, MockProtoService service, PasswordState state)
        {
            service.PlannedResponses.Enqueue(Result(state));
            vm.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
        }
        private static int Count<T>(List<Function> requests) where T : Function
        {
            var count = 0;
            foreach (var request in requests) if (request is T) count++;
            return count;
        }

        public static void Run()
        {
            MessagePopup.Reset();

            var loadService = new MockProtoService();
            var loadVm = Create(loadService);
            Check(!loadVm.SendCommand.CanExecute() && !loadVm.EnableCommand.CanExecute() && !loadVm.DisableCommand.CanExecute(),
                "Password actions were enabled before password state was loaded.");
            var staleLoad = Pending();
            loadService.PlannedResponses.Enqueue(staleLoad.Task);
            var firstLoad = loadVm.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>());
            Check(loadVm.IsLoading && !loadVm.SendCommand.CanExecute(), "Password state loading did not disable actions.");
            loadService.PlannedResponses.Enqueue(Result(new PasswordState { HasPassword = false }));
            var latestLoad = loadVm.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>());
            latestLoad.GetAwaiter().GetResult();
            Check(loadVm.State == SettingsPasswordState.Create && !loadVm.IsLoading && loadVm.EnableCommand.CanExecute(),
                "A no-password state did not enable the create route after loading.");
            staleLoad.SetResult(new PasswordState { HasPassword = true, PasswordHint = "stale hint" });
            firstLoad.GetAwaiter().GetResult();
            Check(loadVm.State == SettingsPasswordState.Create && loadVm.PasswordHint == null,
                "A stale GetPasswordState result overwrote the latest page state.");
            Check(loadService.AccountWrites.Count == 0 && Count<GetPasswordState>(loadService.Calls) == 2,
                "Password state materialization caused an account write or used the wrong number of reads.");

            var verifyService = new MockProtoService();
            var verifyVm = Create(verifyService);
            Open(verifyVm, verifyService, new PasswordState { HasPassword = true, PasswordHint = "hint from service" });
            Check(verifyVm.State == SettingsPasswordState.Confirm && verifyVm.PasswordHint == "hint from service",
                "Existing two-step password did not load into the confirmation state.");
            verifyVm.Password = "synthetic-old-password";
            var verifyPending = Pending();
            verifyService.PlannedResponses.Enqueue(verifyPending.Task);
            verifyVm.SendCommand.Execute();
            Check(verifyVm.IsLoading && !verifyVm.SendCommand.CanExecute() && !verifyVm.DisableCommand.CanExecute(),
                "Old-password verification did not lock account actions while pending.");
            Check(Count<GetRecoveryEmailAddress>(verifyService.Calls) == 1 && verifyService.AccountWrites.Count == 0,
                "Old-password verification did not use the read-only GetRecoveryEmailAddress request.");
            verifyVm.SendCommand.Execute();
            Check(Count<GetRecoveryEmailAddress>(verifyService.Calls) == 1,
                "Repeated confirmation started a duplicate password-verification request.");
            verifyPending.SetResult(new RecoveryEmailAddress());
            WaitFor(() => !verifyVm.IsLoading && verifyVm.State == SettingsPasswordState.Manage,
                "Successful old-password verification did not enter management state.");
            Check(verifyVm.Password == string.Empty && verifyVm.DisableCommand.CanExecute() && verifyService.AccountWrites.Count == 0,
                "Verified password was not retained privately for management or was written during verification.");

            MessagePopup.Reset();
            ContentDialog.NextResult = ContentDialogResult.Secondary;
            ContentDialog.NextText = "cancelled@example.net";
            verifyVm.ChangeRecoveryEmailCommand.Execute();
            Check(verifyService.RecoveryEmailWrites.Count == 0 && !verifyVm.IsLoading,
                "Canceling recovery-email change sent a TDLib request or left account actions locked.");

            ContentDialog.NextResult = ContentDialogResult.Primary;
            ContentDialog.NextText = "not-an-email";
            verifyVm.ChangeRecoveryEmailCommand.Execute();
            Check(verifyService.RecoveryEmailWrites.Count == 0 && MessagePopup.Messages.Count == 1 &&
                MessagePopup.Messages[0] == "localized-email-error" && !verifyVm.IsLoading,
                "An invalid recovery-email address was sent or did not leave the form retryable.");

            ContentDialog.NextResult = ContentDialogResult.Primary;
            ContentDialog.NextText = "recovery@example.net";
            verifyService.PlannedResponses.Enqueue(Result(new PasswordState
            {
                HasPassword = true,
                RecoveryEmailAddressCodeInfo = new EmailAddressAuthenticationCodeInfo("r***@example.net", 6)
            }));
            verifyVm.ChangeRecoveryEmailCommand.Execute();
            Check(verifyService.RecoveryEmailWrites.Count == 1 &&
                verifyService.RecoveryEmailWrites[0].Password == "synthetic-old-password" &&
                verifyService.RecoveryEmailWrites[0].NewRecoveryEmailAddress == "recovery@example.net" &&
                verifyVm.NavigationService.Pages.Count == 1 && verifyVm.NavigationService.Pages[0] == typeof(SettingsPasswordConfirmPage) &&
                verifyVm.NavigationService.LastState["pattern"].ToString() == "r***@example.net" &&
                (int)verifyVm.NavigationService.LastState["length"] == 6 && !verifyVm.IsLoading,
                "Recovery-email change did not use the verified password/address or route to the existing code confirmation screen.");

            MessagePopup.Reset();
            var wrongService = new MockProtoService();
            var wrongVm = Create(wrongService);
            Open(wrongVm, wrongService, new PasswordState { HasPassword = true });
            wrongVm.Password = "synthetic-wrong-password";
            wrongService.PlannedResponses.Enqueue(Result(new Error(ErrorType.PASSWORD_HASH_INVALID, "PASSWORD_HASH_INVALID")));
            wrongVm.SendCommand.Execute();
            Check(wrongVm.State == SettingsPasswordState.Confirm && wrongVm.Password == string.Empty && !wrongVm.IsLoading,
                "Invalid old password did not leave confirmation retryable and clear the typed secret.");
            Check(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "PASSWORD_HASH_INVALID" && wrongService.AccountWrites.Count == 0,
                "Invalid old password did not surface the server error or issued an account write.");

            var staleVerifyService = new MockProtoService();
            var staleVerifyVm = Create(staleVerifyService);
            Open(staleVerifyVm, staleVerifyService, new PasswordState { HasPassword = true });
            staleVerifyVm.Password = "synthetic-stale-password";
            var staleVerify = Pending();
            staleVerifyService.PlannedResponses.Enqueue(staleVerify.Task);
            staleVerifyVm.SendCommand.Execute();
            staleVerifyVm.OnNavigatedFromAsync(new Dictionary<string, object>(), false).GetAwaiter().GetResult();
            staleVerify.SetResult(new RecoveryEmailAddress());
            Thread.Sleep(100);
            Check(staleVerifyVm.State == SettingsPasswordState.Confirm && !staleVerifyVm.DisableCommand.CanExecute() && !staleVerifyVm.IsLoading,
                "An old password-verification result changed state after the page was left.");
            Check(staleVerifyService.AccountWrites.Count == 0 && MessagePopup.Messages.Count == 1,
                "Stale verification caused an account write or unexpected dialog.");

            var createService = new MockProtoService();
            var createVm = Create(createService);
            Open(createVm, createService, new PasswordState { HasPassword = false });
            createVm.EnableCommand.Execute();
            Check(createVm.State == SettingsPasswordState.Input && createVm.Input.SendCommand.CanExecute(),
                "Enable did not open the password input route.");
            createVm.Input.Password = "synthetic-new-password";
            createVm.Input.PasswordRetype = "different-password";
            createVm.Input.SendCommand.Execute();
            Check(createService.AccountWrites.Count == 0 && !createVm.IsLoading && MessagePopup.Messages[MessagePopup.Messages.Count - 1] == "localized-mismatch",
                "Mismatched new passwords were sent or not reported.");

            createVm.Input.PasswordRetype = "synthetic-new-password";
            createVm.Input.PasswordHint = "synthetic-new-password";
            createVm.Input.SendCommand.Execute();
            Check(createService.AccountWrites.Count == 0 && MessagePopup.Messages[MessagePopup.Messages.Count - 1] == "localized-hint-error",
                "A password equal to its hint was sent or not rejected.");

            createVm.Input.PasswordHint = "safe synthetic hint";
            createVm.Input.EmailAddress = string.Empty;
            MessagePopup.NextResult = ContentDialogResult.None;
            createVm.Input.SendCommand.Execute();
            Check(createService.AccountWrites.Count == 0 && !createVm.IsLoading && MessagePopup.Messages[MessagePopup.Messages.Count - 1] == "localized-skip-email-warning",
                "Declining the optional recovery-email warning still sent SetPassword.");

            MessagePopup.NextResult = ContentDialogResult.Primary;
            createService.PlannedResponses.Enqueue(Result(new PasswordState { HasPassword = true, PasswordHint = "safe synthetic hint", HasPassportData = true }));
            createVm.Input.SendCommand.Execute();
            Check(createService.AccountWrites.Count == 1 && createService.AccountWrites[0].OldPassword == string.Empty &&
                createService.AccountWrites[0].NewPassword == "synthetic-new-password" && !createService.AccountWrites[0].SetRecoveryEmailAddress &&
                createVm.State == SettingsPasswordState.Manage && createVm.DisableCommand.CanExecute(),
                "New password creation mismatch: writes=" + createService.AccountWrites.Count +
                "; old=" + (createService.AccountWrites.Count > 0 ? createService.AccountWrites[0].OldPassword : "<none>") +
                "; new=" + (createService.AccountWrites.Count > 0 ? createService.AccountWrites[0].NewPassword : "<none>") +
                "; emailFlag=" + (createService.AccountWrites.Count > 0 && createService.AccountWrites[0].SetRecoveryEmailAddress) +
                "; state=" + createVm.State + "; disable=" + createVm.DisableCommand.CanExecute());
            Check(createVm.Input.Password == null && createVm.Input.PasswordRetype == null,
                "Successful creation left the new password inputs populated.");

            createVm.EnableCommand.Execute();
            createVm.Input.Password = "synthetic-changed-password";
            createVm.Input.PasswordRetype = "synthetic-changed-password";
            createVm.Input.PasswordHint = "changed safe hint";
            createVm.Input.EmailAddress = "valid@example.net";
            var changePending = Pending();
            createService.PlannedResponses.Enqueue(changePending.Task);
            createVm.Input.SendCommand.Execute();
            Check(createVm.IsLoading && createService.AccountWrites.Count == 2 &&
                createService.AccountWrites[1].OldPassword == "synthetic-new-password" &&
                createService.AccountWrites[1].NewPassword == "synthetic-changed-password" &&
                createService.AccountWrites[1].NewRecoveryEmailAddress == "valid@example.net" &&
                createService.AccountWrites[1].SetRecoveryEmailAddress,
                "Password change did not use the previously verified password and entered values.");
            createVm.Input.SendCommand.Execute();
            Check(createService.AccountWrites.Count == 2, "Repeated Input activation duplicated a pending SetPassword request.");
            changePending.SetResult(new PasswordState { HasPassword = true, PasswordHint = "changed safe hint", HasPassportData = true });
            WaitFor(() => !createVm.IsLoading && createVm.State == SettingsPasswordState.Manage,
                "Successful password change did not restore Manage state.");
            Check(createVm.Input.Password == null && createVm.DisableCommand.CanExecute(),
                "Successful password change did not clear the form or enable password management.");

            MessagePopup.Reset();
            MessagePopup.NextResult = ContentDialogResult.Secondary;
            createVm.DisableCommand.Execute();
            Check(createService.AccountWrites.Count == 2 && !createVm.IsLoading && createVm.State == SettingsPasswordState.Manage,
                "Canceling disable confirmation issued SetPassword or left actions locked.");
            Check(MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0].Contains("localized-passport-warning"),
                "Disable confirmation omitted the passport-data warning.");

            MessagePopup.Reset();
            MessagePopup.NextResult = ContentDialogResult.Primary;
            var disablePending = Pending();
            createService.PlannedResponses.Enqueue(disablePending.Task);
            createVm.DisableCommand.Execute();
            Check(createVm.IsLoading && createService.AccountWrites.Count == 3 &&
                createService.AccountWrites[2].OldPassword == "synthetic-changed-password" &&
                createService.AccountWrites[2].NewPassword == string.Empty &&
                !createService.AccountWrites[2].SetRecoveryEmailAddress,
                "Disable did not preserve confirmation and send the currently verified password.");
            createVm.DisableCommand.Execute();
            Check(createService.AccountWrites.Count == 3 && MessagePopup.Messages.Count == 1,
                "Repeated disable activation duplicated confirmation or account write.");
            disablePending.SetResult(new PasswordState { HasPassword = false });
            WaitFor(() => createVm.NavigationService.BackCount == 1 && !createVm.IsLoading,
                "Successful password removal did not clear state and return to the prior page.");
            Check(createVm.State == SettingsPasswordState.Create && !createVm.DisableCommand.CanExecute() && createService.AccountWrites.Count == 3,
                "Successful disable retained Manage credentials or sent extra writes.");

            var rejectedService = new MockProtoService();
            var rejectedVm = Create(rejectedService);
            Open(rejectedVm, rejectedService, new PasswordState { HasPassword = false });
            rejectedVm.EnableCommand.Execute();
            rejectedVm.Input.Password = "synthetic-password";
            rejectedVm.Input.PasswordRetype = "synthetic-password";
            rejectedVm.Input.PasswordHint = "safe hint";
            rejectedVm.Input.EmailAddress = "valid@example.net";
            rejectedService.PlannedResponses.Enqueue(Result(new Error(ErrorType.NEW_PASSWORD_BAD, "NEW_PASSWORD_BAD")));
            rejectedVm.Input.SendCommand.Execute();
            Check(rejectedService.AccountWrites.Count == 1 && rejectedVm.State == SettingsPasswordState.Input &&
                !rejectedVm.IsLoading && MessagePopup.Messages[MessagePopup.Messages.Count - 1] == "NEW_PASSWORD_BAD",
                "SetPassword error was not surfaced with its retry state restored.");
            Check(rejectedVm.Input.SendCommand.CanExecute(), "A rejected SetPassword left the form command locked.");

            var pendingEmailService = new MockProtoService();
            var pendingEmailVm = Create(pendingEmailService);
            Open(pendingEmailVm, pendingEmailService, new PasswordState { HasPassword = true });
            pendingEmailVm.Password = "synthetic-old-password";
            pendingEmailService.PlannedResponses.Enqueue(Result(new RecoveryEmailAddress()));
            pendingEmailVm.SendCommand.Execute();
            WaitFor(() => pendingEmailVm.State == SettingsPasswordState.Manage, "Email-pending setup did not verify existing password.");
            pendingEmailVm.EnableCommand.Execute();
            pendingEmailVm.Input.Password = "synthetic-next-password";
            pendingEmailVm.Input.PasswordRetype = "synthetic-next-password";
            pendingEmailVm.Input.PasswordHint = "safe hint";
            pendingEmailVm.Input.EmailAddress = "valid@example.net";
            pendingEmailService.PlannedResponses.Enqueue(Result(new PasswordState
            {
                HasPassword = true,
                RecoveryEmailAddressCodeInfo = new EmailAddressAuthenticationCodeInfo("m***@example.net", 6)
            }));
            pendingEmailVm.Input.SendCommand.Execute();
            Check(pendingEmailVm.Input.NavigationService.Pages.Count == 1 &&
                pendingEmailVm.Input.NavigationService.Pages[0] == typeof(SettingsPasswordConfirmPage),
                "Pending recovery-email confirmation did not open the existing code screen.");
            Check(pendingEmailVm.Input.NavigationService.LastState["pattern"].ToString() == "m***@example.net" &&
                (int)pendingEmailVm.Input.NavigationService.LastState["length"] == 6,
                "Email confirmation route did not preserve TDLib's mask and code length.");

            var staleInputService = new MockProtoService();
            var staleInputVm = Create(staleInputService);
            Open(staleInputVm, staleInputService, new PasswordState { HasPassword = false });
            staleInputVm.EnableCommand.Execute();
            staleInputVm.Input.Password = "synthetic-stale-new-password";
            staleInputVm.Input.PasswordRetype = "synthetic-stale-new-password";
            staleInputVm.Input.PasswordHint = "safe hint";
            staleInputVm.Input.EmailAddress = "valid@example.net";
            var staleSet = Pending();
            staleInputService.PlannedResponses.Enqueue(staleSet.Task);
            staleInputVm.Input.SendCommand.Execute();
            Check(staleInputService.AccountWrites.Count == 1 && staleInputVm.IsLoading,
                "Input SetPassword request did not enter its pending state.");
            staleInputVm.OnNavigatedFromAsync(new Dictionary<string, object>(), false).GetAwaiter().GetResult();
            staleSet.SetResult(new PasswordState { HasPassword = true });
            Thread.Sleep(100);
            Check(staleInputVm.State == SettingsPasswordState.Input && staleInputVm.Input.NavigationService.Pages.Count == 0 && !staleInputVm.IsLoading,
                "A stale SetPassword response changed UI state after leaving the page.");

            var failedLoadService = new MockProtoService { Failure = new InvalidOperationException("synthetic transport failure") };
            var failedLoadVm = Create(failedLoadService);
            MessagePopup.Reset();
            failedLoadVm.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
            Check(failedLoadVm.State == SettingsPasswordState.Recovery && !failedLoadVm.IsLoading &&
                failedLoadVm.RetryCommand.CanExecute() && MessagePopup.Messages.Count == 1 && MessagePopup.Messages[0] == "localized-error" &&
                failedLoadService.AccountWrites.Count == 0,
                "A failed password-state read did not restore loading and show a safe fallback.");

            var retryPending = Pending();
            failedLoadService.PlannedResponses.Enqueue(retryPending.Task);
            failedLoadVm.RetryCommand.Execute();
            Check(failedLoadVm.IsLoading && !failedLoadVm.RetryCommand.CanExecute() &&
                Count<GetPasswordState>(failedLoadService.Calls) == 2,
                "Retry did not start a single guarded password-state read.");
            failedLoadVm.RetryCommand.Execute();
            Check(Count<GetPasswordState>(failedLoadService.Calls) == 2,
                "A second retry was sent while the first retry was pending.");
            retryPending.SetResult(new PasswordState { HasPassword = true, PasswordHint = "recovered hint" });
            WaitFor(() => !failedLoadVm.IsLoading && failedLoadVm.State == SettingsPasswordState.Confirm,
                "A successful retry did not restore the loaded password state.");
            Check(failedLoadVm.PasswordHint == "recovered hint" && !failedLoadVm.RetryCommand.CanExecute() &&
                Count<GetPasswordState>(failedLoadService.Calls) == 2 && failedLoadService.AccountWrites.Count == 0,
                "Retry success did not close the recovery state without an account write.");
        }
    }
}
'@

$productionUsings = ([regex]::Matches($source, '(?m)^using [^;]+;') | ForEach-Object { $_.Value }) -join "`r`n"
$productionBody = [regex]::Replace($source, '(?m)^using [^;]+;\s*', '')
Add-Type -TypeDefinition ($productionUsings + "`r`n" + $stubs + $productionBody + $checks) -CompilerOptions '/langversion:7.3' -ErrorAction Stop
[Amugram.ViewModels.Settings.SettingsPasswordPageLifecycleTests]::Run()
'PASS: production SettingsPasswordViewModel and password/recovery XAML exercised with mocked TDLib/navigation/dialogs; cancel/invalid recovery-email inputs sent no request, verified password/address reached SetRecoveryEmailAddress and the existing code screen, while loading/retry/create/change/disable/stale-response boundaries passed.'
