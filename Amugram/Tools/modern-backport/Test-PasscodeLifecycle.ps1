$ErrorActionPreference = 'Stop'

$app = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$sourcePath = Join-Path $app 'ViewModels/Settings/SettingsPasscodeViewModel.cs'
$source = [IO.File]::ReadAllText($sourcePath)
$sourceBody = [regex]::Replace($source, '(?m)^using [^;]+;\r?\n', '')

$stubs = @'
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Amugram.Services.Updates;
using Amugram.Views.Popups;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Navigation;

namespace Windows.UI.Xaml.Controls { public enum ContentDialogResult { None, Primary, Secondary } }
namespace Windows.UI.Xaml.Navigation { public enum NavigationMode { New, Back, Forward, Refresh } }

namespace Amugram.Services {
    public interface IProtoService { }
    public interface ICacheService { }
    public interface ISettingsService { }
    public interface IHandle<T> { void Handle(T update); }
    public interface IEventAggregator { void Subscribe(object subscriber); void Unsubscribe(object subscriber); }
    public interface IPasscodeService {
        bool IsEnabled { get; }
        bool IsSimple { get; }
        bool IsBiometricsEnabled { get; set; }
        int AutolockTimeout { get; set; }
        void Set(string passcode, bool simple, int timeout);
        void Reset();
    }
    public sealed class MockEventAggregator : IEventAggregator {
        public int SubscribeCount;
        public int UnsubscribeCount;
        public void Subscribe(object subscriber) { SubscribeCount++; }
        public void Unsubscribe(object subscriber) { UnsubscribeCount++; }
    }
    public sealed class MockPasscodeService : IPasscodeService {
        private int _timeout;
        public bool IsEnabled { get; private set; }
        public bool IsSimple { get; private set; } = true;
        public bool IsBiometricsEnabled { get; set; }
        public int SetCalls;
        public int ResetCalls;
        public string Passcode;
        public bool ThrowOnSet;
        public bool ThrowOnReset;
        public bool ThrowOnTimeoutWrite;
        public int AutolockTimeout {
            get { return _timeout; }
            set { if (ThrowOnTimeoutWrite) throw new InvalidOperationException("timeout write failed"); _timeout = value; }
        }
        public MockPasscodeService(int timeout) { _timeout = timeout; }
        public void Set(string passcode, bool simple, int timeout) {
            SetCalls++;
            if (ThrowOnSet) throw new InvalidOperationException("passcode write failed");
            Passcode = passcode;
            IsSimple = simple;
            _timeout = timeout;
            IsEnabled = true;
        }
        public void Reset() {
            ResetCalls++;
            if (ThrowOnReset) throw new InvalidOperationException("passcode reset failed");
            Passcode = null;
            IsEnabled = false;
            IsBiometricsEnabled = false;
        }
        public void Seed(string passcode, bool simple, int timeout) {
            Passcode = passcode;
            IsSimple = simple;
            _timeout = timeout;
            IsEnabled = true;
        }
    }
}

namespace Amugram.Services.Updates { public sealed class UpdatePasscodeLock { } }

namespace Amugram.Common {
    public sealed class RelayCommand {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;
        public event EventHandler CanExecuteChanged;
        public int CanExecuteChangedCount;
        public RelayCommand(Action execute, Func<bool> canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute(object parameter = null) { return _canExecute == null || _canExecute(); }
        public void Execute(object parameter = null) { if (CanExecute(parameter)) _execute(); }
        public void RaiseCanExecuteChanged() { CanExecuteChangedCount++; CanExecuteChanged?.Invoke(this, EventArgs.Empty); }
    }
    public static class InactivityHelper {
        public static int LastTimeout = int.MinValue;
        public static int InitializeCount;
        public static bool ThrowOnInitialize;
        public static void Initialize(int timeout) {
            InitializeCount++;
            if (ThrowOnInitialize) throw new InvalidOperationException("inactivity timer failed");
            LastTimeout = timeout;
        }
    }
    public static class Locale { public static string FormatAutoLock(int timeout) { return "timeout:" + timeout; } }
}

namespace Amugram.Controls {
    public static class MessagePopup {
        public static readonly List<string> Messages = new List<string>();
        public static bool Throw;
        public static async Task ShowAsync(string message, string title, string button) {
            if (Throw) throw new InvalidOperationException("message popup unavailable");
            Messages.Add(message);
            await Task.CompletedTask;
        }
    }
}

namespace Amugram.Strings {
    public static class Resources {
        public static string AutoLock = "Auto lock";
        public static string OK = "OK";
        public static string Cancel = "Cancel";
        public static string AppName = "Amugram";
        public static string ErrorOccurred = "Error occurred";
        public static string EnterNewFirstPasscode = "Enter a passcode";
    }
}

namespace Amugram.Views.Popups {
    public sealed class PasscodePopupPlan {
        public ContentDialogResult Result;
        public string Passcode;
        public bool IsSimple;
        public Exception Error;
        public Task<ContentDialogResult> Pending;
    }
    public static class PopupPlans { public static PasscodePopupPlan NextPasscode; public static SelectPopupPlan NextSelect; }
    public sealed class SettingsPasscodeInputPopup {
        public bool IsSimple { get; set; }
        public string Passcode { get; private set; }
        public Task<ContentDialogResult> ShowQueuedAsync() {
            var plan = PopupPlans.NextPasscode;
            PopupPlans.NextPasscode = null;
            if (plan == null) throw new InvalidOperationException("missing passcode popup plan");
            if (plan.Error != null) throw plan.Error;
            Passcode = plan.Passcode;
            IsSimple = plan.IsSimple;
            return plan.Pending ?? Task.FromResult(plan.Result);
        }
    }
    public sealed class SelectRadioItem {
        public object Value { get; set; }
        public string Text { get; set; }
        public bool IsChecked { get; set; }
        public SelectRadioItem(object value, string text, bool check) { Value = value; Text = text; IsChecked = check; }
    }
    public sealed class SelectPopupPlan {
        public ContentDialogResult Result;
        public object SelectedIndex;
        public Exception Error;
        public Task<ContentDialogResult> Pending;
    }
    public sealed class SelectRadioPopup {
        public static SelectRadioPopup LastCreated;
        public readonly SelectRadioItem[] Items;
        public object SelectedIndex { get; private set; }
        public string Title;
        public string PrimaryButtonText;
        public string SecondaryButtonText;
        public SelectRadioPopup(params SelectRadioItem[] options) { Items = options; LastCreated = this; }
        public Task<ContentDialogResult> ShowQueuedAsync() {
            var plan = PopupPlans.NextSelect;
            PopupPlans.NextSelect = null;
            if (plan == null) throw new InvalidOperationException("missing select popup plan");
            if (plan.Error != null) throw plan.Error;
            SelectedIndex = plan.SelectedIndex;
            return plan.Pending ?? Task.FromResult(plan.Result);
        }
    }
}

namespace Amugram.ViewModels {
    public class TLViewModelBase : INotifyPropertyChanged {
        public event PropertyChangedEventHandler PropertyChanged;
        protected TLViewModelBase(Amugram.Services.IProtoService proto, Amugram.Services.ICacheService cache, Amugram.Services.ISettingsService settings, Amugram.Services.IEventAggregator aggregator) { Aggregator = aggregator; }
        public Amugram.Services.IEventAggregator Aggregator { get; private set; }
        public bool IsLoading { get; set; }
        protected void RaisePropertyChanged([CallerMemberName] string name = null) { PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name)); }
        protected void RaisePropertyChanged<T>(Expression<Func<T>> property) {
            var member = property.Body as System.Linq.Expressions.MemberExpression;
            if (member != null) RaisePropertyChanged(member.Member.Name);
        }
        protected void BeginOnUIThread(Action action) { action(); }
        public virtual Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state) { return Task.CompletedTask; }
        public virtual Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending) { return Task.CompletedTask; }
    }
}
'@

$checks = @'
public static class PasscodeLifecycleChecks {
    private static void Require(bool condition, string message) { if (!condition) throw new System.Exception(message); }
    private static async System.Threading.Tasks.Task WaitForIdle(Amugram.ViewModels.Settings.SettingsPasscodeViewModel viewModel) {
        for (var attempt = 0; attempt < 100 && viewModel.IsLoading; attempt++) await System.Threading.Tasks.Task.Delay(5);
        Require(!viewModel.IsLoading, "Passcode operation did not leave IsLoading.");
    }
    private static Amugram.Views.Popups.PasscodePopupPlan PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult result, string value, bool simple) {
        return new Amugram.Views.Popups.PasscodePopupPlan { Result = result, Passcode = value, IsSimple = simple };
    }
    public static async System.Threading.Tasks.Task RunAsync() {
        var service = new Amugram.Services.MockPasscodeService(300);
        var aggregator = new Amugram.Services.MockEventAggregator();
        var viewModel = new Amugram.ViewModels.Settings.SettingsPasscodeViewModel(null, null, null, aggregator, service);
        Require(!viewModel.IsLoading, "Passcode view model must start idle.");
        Require(!viewModel.EditCommand.CanExecute(null) && !viewModel.AutolockCommand.CanExecute(null), "Commands must be disabled until a passcode is enabled.");

        await viewModel.OnNavigatedToAsync(null, Windows.UI.Xaml.Navigation.NavigationMode.New, new System.Collections.Generic.Dictionary<string, object>());
        Require(aggregator.SubscribeCount == 1, "Passcode updates must be subscribed while page is active.");

        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Secondary, "", true);
        await viewModel.TogglePasscode();
        Require(!service.IsEnabled && service.SetCalls == 0 && !viewModel.IsLoading, "Canceling passcode creation must leave local state untouched and idle.");
        Require(Amugram.Common.InactivityHelper.InitializeCount == 0, "Canceling creation must not start or stop the local timer.");

        var pending = new System.Threading.Tasks.TaskCompletionSource<Windows.UI.Xaml.Controls.ContentDialogResult>();
        Amugram.Views.Popups.PopupPlans.NextPasscode = new Amugram.Views.Popups.PasscodePopupPlan { Result = Windows.UI.Xaml.Controls.ContentDialogResult.Primary, Passcode = "1234", IsSimple = true, Pending = pending.Task };
        var createTask = viewModel.TogglePasscode();
        Require(viewModel.IsLoading, "Creating a passcode must expose IsLoading while the confirmation popup is pending.");
        Require(!viewModel.EditCommand.CanExecute(null) && !viewModel.AutolockCommand.CanExecute(null), "Edit and autolock must be blocked while a passcode operation is pending.");
        Require(viewModel.EditCommand.CanExecuteChangedCount > 0 && viewModel.AutolockCommand.CanExecuteChangedCount > 0, "Busy state must refresh command availability.");
        pending.SetResult(Windows.UI.Xaml.Controls.ContentDialogResult.Primary);
        await createTask;
        Require(service.IsEnabled && service.Passcode == "1234" && service.IsSimple, "Confirming creation must save the selected local passcode.");
        Require(service.AutolockTimeout == 300 && Amugram.Common.InactivityHelper.LastTimeout == 300, "Creation must preserve the current local autolock timeout.");
        Require(!viewModel.IsLoading && viewModel.EditCommand.CanExecute(null) && viewModel.AutolockCommand.CanExecute(null), "Successful creation must restore enabled commands.");

        var setCount = service.SetCalls;
        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Primary, "", false);
        viewModel.EditCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.SetCalls == setCount && service.Passcode == "1234", "An empty password must not replace an existing passcode.");
        Require(Amugram.Controls.MessagePopup.Messages.Contains("Enter a passcode"), "An empty password must produce a recoverable prompt.");

        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Secondary, "9876", false);
        viewModel.EditCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.SetCalls == setCount && service.Passcode == "1234", "Canceling an edit must preserve the current passcode.");

        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Primary, "9876", false);
        viewModel.EditCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.SetCalls == setCount + 1 && service.Passcode == "9876" && !service.IsSimple, "Confirming edit must replace the local passcode without changing its timeout.");
        Require(service.AutolockTimeout == 300 && Amugram.Common.InactivityHelper.LastTimeout == 300, "Editing must preserve and reapply the local timeout.");

        var initializeCount = Amugram.Common.InactivityHelper.InitializeCount;
        Amugram.Views.Popups.PopupPlans.NextSelect = new Amugram.Views.Popups.SelectPopupPlan { Result = Windows.UI.Xaml.Controls.ContentDialogResult.Secondary, SelectedIndex = 60 };
        viewModel.AutolockCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.AutolockTimeout == 300 && Amugram.Common.InactivityHelper.InitializeCount == initializeCount, "Canceling autolock selection must not change local settings or timer.");
        var options = Amugram.Views.Popups.SelectRadioPopup.LastCreated.Items;
        var expected = new[] { 0, 60, 300, 3600, 18000 };
        Require(options.Length == expected.Length, "Autolock must expose exactly the supported local timeout choices.");
        for (var index = 0; index < expected.Length; index++) {
            Require((int)options[index].Value == expected[index], "Autolock choice order/value changed.");
            Require(options[index].IsChecked == (expected[index] == 300), "Current timeout selection must be checked exactly once.");
        }

        Amugram.Views.Popups.PopupPlans.NextSelect = new Amugram.Views.Popups.SelectPopupPlan { Result = Windows.UI.Xaml.Controls.ContentDialogResult.Primary, SelectedIndex = 3600 };
        viewModel.AutolockCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.AutolockTimeout == 3600 && Amugram.Common.InactivityHelper.LastTimeout == 3600, "Confirming autolock must update only local timeout state.");

        initializeCount = Amugram.Common.InactivityHelper.InitializeCount;
        Amugram.Views.Popups.PopupPlans.NextSelect = new Amugram.Views.Popups.SelectPopupPlan { Result = Windows.UI.Xaml.Controls.ContentDialogResult.Primary, SelectedIndex = 42 };
        viewModel.AutolockCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.AutolockTimeout == 3600 && Amugram.Common.InactivityHelper.InitializeCount == initializeCount, "Invalid timeout values must be rejected.");
        viewModel.AutolockTimeout = 42;
        Require(service.AutolockTimeout == 3600, "The local timeout setter must reject unsupported values.");

        service.ThrowOnTimeoutWrite = true;
        Amugram.Views.Popups.PopupPlans.NextSelect = new Amugram.Views.Popups.SelectPopupPlan { Result = Windows.UI.Xaml.Controls.ContentDialogResult.Primary, SelectedIndex = 60 };
        viewModel.AutolockCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.AutolockTimeout == 3600 && viewModel.AutolockCommand.CanExecute(null), "Timeout write errors must restore idle command state without changing the saved value.");
        service.ThrowOnTimeoutWrite = false;

        service.ThrowOnSet = true;
        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Primary, "2468", true);
        viewModel.EditCommand.Execute(null);
        await WaitForIdle(viewModel);
        Require(service.Passcode == "9876" && viewModel.EditCommand.CanExecute(null), "Passcode write errors must preserve the old passcode and recover command state.");
        service.ThrowOnSet = false;

        service.ThrowOnReset = true;
        initializeCount = Amugram.Common.InactivityHelper.InitializeCount;
        await viewModel.TogglePasscode();
        Require(service.IsEnabled && Amugram.Common.InactivityHelper.InitializeCount == initializeCount && !viewModel.IsLoading, "Failed disable must preserve the enabled passcode and avoid stopping its timer.");
        service.ThrowOnReset = false;

        await viewModel.TogglePasscode();
        Require(!service.IsEnabled && service.ResetCalls == 2, "Disabling must clear the local passcode.");
        Require(Amugram.Common.InactivityHelper.LastTimeout == 0 && Amugram.Common.InactivityHelper.InitializeCount == initializeCount + 1, "Disabling must stop the local inactivity timer.");
        Require(!viewModel.EditCommand.CanExecute(null) && !viewModel.AutolockCommand.CanExecute(null), "Disabling must turn off protected settings commands.");

        var emptyService = new Amugram.Services.MockPasscodeService(0);
        var emptyViewModel = new Amugram.ViewModels.Settings.SettingsPasscodeViewModel(null, null, null, new Amugram.Services.MockEventAggregator(), emptyService);
        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Primary, "", false);
        await emptyViewModel.TogglePasscode();
        Require(!emptyService.IsEnabled && emptyService.SetCalls == 0 && !emptyViewModel.IsLoading, "An empty non-PIN must never enable passcode protection.");

        Amugram.Views.Popups.PopupPlans.NextPasscode = new Amugram.Views.Popups.PasscodePopupPlan { Error = new System.InvalidOperationException("popup failed") };
        await emptyViewModel.TogglePasscode();
        Require(!emptyService.IsEnabled && !emptyViewModel.IsLoading, "Dialog failure during creation must leave the feature disabled and recoverable.");

        emptyService.ThrowOnSet = true;
        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Primary, "1357", true);
        await emptyViewModel.TogglePasscode();
        Require(!emptyService.IsEnabled && !emptyViewModel.IsLoading, "Storage failure during creation must not leave the UI busy or falsely enabled.");
        emptyService.ThrowOnSet = false;

        Amugram.Views.Popups.PopupPlans.NextPasscode = PasscodePlan(Windows.UI.Xaml.Controls.ContentDialogResult.Primary, "1357", true);
        await emptyViewModel.TogglePasscode();
        Require(emptyService.IsEnabled && emptyService.Passcode == "1357", "Creation must be retryable after a prior storage error.");

        Amugram.Controls.MessagePopup.Throw = true;
        emptyService.ThrowOnReset = true;
        await emptyViewModel.TogglePasscode();
        Require(emptyService.IsEnabled && !emptyViewModel.IsLoading, "Failure to show an error dialog must not leave the view model busy.");
        Amugram.Controls.MessagePopup.Throw = false;
        emptyService.ThrowOnReset = false;

        var notifications = new System.Collections.Generic.List<string>();
        viewModel.PropertyChanged += (sender, args) => notifications.Add(args.PropertyName);
        viewModel.Handle(new Amugram.Services.Updates.UpdatePasscodeLock());
        Require(notifications.Contains("IsEnabled") && notifications.Contains("AutolockTimeout") && notifications.Contains("IsBiometricsEnabled"), "Passcode lock updates must refresh all exposed setting properties.");
        await viewModel.OnNavigatedFromAsync(new System.Collections.Generic.Dictionary<string, object>(), false);
        Require(aggregator.UnsubscribeCount == 1, "Leaving the page must unsubscribe from passcode updates.");
    }
}
'@

$all = $stubs + $sourceBody + $checks
Add-Type -TypeDefinition $all
[void]([PasscodeLifecycleChecks]::RunAsync().GetAwaiter().GetResult())

# Windows Hello capability is checked before the settings toggle is shown; the
# lock screen falls back to passcode entry when the capability is unavailable.
$settingsPage = [IO.File]::ReadAllText((Join-Path $app 'Views/Settings/SettingsPasscodePage.xaml.cs'))
if ($settingsPage -notmatch 'KeyCredentialManager\.IsSupportedAsync\(\)\s*\?\s*Visibility\.Visible\s*:\s*Visibility\.Collapsed') {
    throw 'Settings page must hide Windows Hello when the platform reports it unavailable.'
}
if ($settingsPage -match 'RequestCreateAsync|OpenAsync') {
    throw 'Settings page must not enroll or open Windows Hello credentials.'
}

$lockPage = [IO.File]::ReadAllText((Join-Path $app 'Views/PasscodePage.xaml.cs'))
$verifyCount = [regex]::Matches($lockPage, '_passcodeService\.Check\(Field\.Password\)').Count
if ($verifyCount -lt 3) { throw 'Passcode unlock paths must verify the entered value before unlocking.' }
if ($lockPage -notmatch 'else\s*\{\s*Field\.Focus\(FocusState\.Keyboard\);\s*\}') {
    throw 'Unavailable Windows Hello must preserve keyboard passcode entry.'
}

'PASS: production passcode view model handles busy commands, create/edit/disable, nonempty codes, supported local timeouts, cancel/error recovery, update subscription and timer shutdown; Windows Hello remains capability-gated and unlock continues to verify codes.'
