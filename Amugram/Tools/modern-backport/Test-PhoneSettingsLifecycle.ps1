$ErrorActionPreference = 'Stop'

# Runs the production SettingsPhoneViewModel members against isolated TDLib-shaped
# fakes. No TDLib client, transport, account, phone call, or SMS is created.
$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/Phone/SettingsPhoneViewModel.cs'
$protoServicePath = Join-Path $PSScriptRoot '../../Amugram/Services/ProtoService.cs'
$relayCommandPath = Join-Path $PSScriptRoot '../../Amugram/Common/RelayCommand.cs'
$viewModelSource = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$protoServiceSource = [IO.File]::ReadAllText((Resolve-Path $protoServicePath))
$relayCommandSource = [IO.File]::ReadAllText((Resolve-Path $relayCommandPath))
$resourceRoot = Join-Path $PSScriptRoot '../../Amugram/Strings'
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path (Join-Path $resourceRoot $culture) 'Resources.resw'
    $resourceDocument = New-Object System.Xml.XmlDocument
    $resourceDocument.Load((Resolve-Path $resourcePath))
    $errorResource = $resourceDocument.SelectSingleNode("/root/data[@name='ErrorOccurred']/value")
    if ($null -eq $errorResource -or [string]::IsNullOrWhiteSpace($errorResource.InnerText)) {
        throw "Missing localized ErrorOccurred message in '$resourcePath'."
    }
}

function Get-CSharpMember([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production member not found: $signature" }

    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production member body not found: $signature" }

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

    throw "Unbalanced C# member: $signature"
}

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$constructor = Get-CSharpMember $viewModelSource 'public SettingsPhoneViewModel('
$selectedCountry = Get-CSharpMember $viewModelSource 'public Country SelectedCountry'
$phoneNumber = Get-CSharpMember $viewModelSource 'public string PhoneNumber'
$sendCommand = Get-CSharpMember $viewModelSource 'public RelayCommand SendCommand'
$navigatedTo = Get-CSharpMember $viewModelSource 'public override Task OnNavigatedToAsync('
$gotCountry = Get-CSharpMember $viewModelSource 'private void GotUserCountry(string code)'
$sendExecute = Get-CSharpMember $viewModelSource 'private async void SendExecute()'
$unexpectedError = Get-CSharpMember $viewModelSource 'private async Task ShowUnexpectedErrorAsync()'
$typeEquals = Get-CSharpMember $protoServiceSource 'public static bool TypeEquals(this Error error, ErrorType type)'
$commandExecute = Get-CSharpMember $relayCommandSource 'public void Execute(object p = null)'

Require ($constructor.Contains('SendCommand = new RelayCommand(SendExecute, () => !_isSending && !IsLoading);')) 'The production send command no longer guards both in-flight and loading requests.'
Require ($commandExecute.Contains('if (!CanExecute(p))') -and $commandExecute.Contains('return;')) 'The production RelayCommand no longer suppresses execution when CanExecute is false.'
Require ($sendExecute.Contains('phoneNumber = _phoneNumber?.Trim(''+'').Replace(" ", string.Empty);')) 'The production phone-number normalization changed; review and update the focused test cases.'
Require ($sendExecute.Contains('new SetOption("x_phonenumber", new OptionValueString(phoneNumber))')) 'The production TDLib option write changed.'
Require ($sendExecute.Contains('new SendPhoneNumberCode(phoneNumber, new PhoneNumberAuthenticationSettings(false, false, false, false, false, null, new string[0]), new PhoneNumberCodeTypeChange())')) 'The production TDLib phone-code request schema changed.'
Require ($sendExecute.Contains('if (_isSending)') -and $sendExecute.Contains('finally')) 'The production send path no longer has an in-flight guard and finally cleanup.'

$prefix = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Entities;
using Amugram.Services;
using Amugram.Views.Settings;
using Windows.UI.Xaml.Navigation;

namespace Telegram.Td.Api
{
    public class BaseObject { }
    public class Function : BaseObject { }
    public sealed class Ok : BaseObject { }
    public sealed class OtherObject : BaseObject { }
    public sealed class Text : BaseObject { public string TextValue { get; set; } public Text(string value) { TextValue = value; } }
    public sealed class Error : BaseObject
    {
        public int Code { get; private set; }
        public string Message { get; private set; }
        public Error(int code, string message) { Code = code; Message = message; }
    }
    public sealed class AuthenticationCodeInfo : BaseObject { }
    public sealed class GetCountryCode : Function { }
    public abstract class OptionValue : BaseObject { }
    public sealed class OptionValueString : OptionValue { public string Value { get; private set; } public OptionValueString(string value) { Value = value; } }
    public sealed class SetOption : Function
    {
        public string Name { get; private set; }
        public OptionValue Value { get; private set; }
        public SetOption(string name, OptionValue value) { Name = name; Value = value; }
    }
    public sealed class PhoneNumberAuthenticationSettings : BaseObject
    {
        public bool AllowFlashCall { get; private set; }
        public bool AllowMissedCall { get; private set; }
        public bool IsCurrentPhoneNumber { get; private set; }
        public bool HasUnknownPhoneNumber { get; private set; }
        public bool AllowSmsRetrieverApi { get; private set; }
        public object FirebaseAuthenticationSettings { get; private set; }
        public string[] AuthenticationTokens { get; private set; }
        public PhoneNumberAuthenticationSettings(bool allowFlashCall, bool allowMissedCall, bool isCurrentPhoneNumber, bool hasUnknownPhoneNumber, bool allowSmsRetrieverApi, object firebaseAuthenticationSettings, string[] authenticationTokens)
        {
            AllowFlashCall = allowFlashCall;
            AllowMissedCall = allowMissedCall;
            IsCurrentPhoneNumber = isCurrentPhoneNumber;
            HasUnknownPhoneNumber = hasUnknownPhoneNumber;
            AllowSmsRetrieverApi = allowSmsRetrieverApi;
            FirebaseAuthenticationSettings = firebaseAuthenticationSettings;
            AuthenticationTokens = authenticationTokens;
        }
    }
    public abstract class PhoneNumberCodeType : BaseObject { }
    public sealed class PhoneNumberCodeTypeChange : PhoneNumberCodeType { }
    public sealed class SendPhoneNumberCode : Function
    {
        public string PhoneNumber { get; private set; }
        public PhoneNumberAuthenticationSettings Settings { get; private set; }
        public PhoneNumberCodeType Type { get; private set; }
        public SendPhoneNumberCode(string phoneNumber, PhoneNumberAuthenticationSettings settings, PhoneNumberCodeType type)
        {
            PhoneNumber = phoneNumber;
            Settings = settings;
            Type = type;
        }
    }
    public enum ErrorType { PHONE_NUMBER_FLOOD }
}

namespace Windows.UI.Xaml.Navigation
{
    public enum NavigationMode { New, Back, Forward, Refresh }
}

namespace Amugram.Entities
{
    public sealed class Country
    {
        public string Code { get; set; }
        public string PhoneCode { get; set; }
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public static readonly IList<Country> Countries = new List<Country>
        {
            new Country { Code = "US", PhoneCode = "1", Name = "United States", DisplayName = "United States" },
            new Country { Code = "GB", PhoneCode = "44", Name = "United Kingdom", DisplayName = "United Kingdom" }
        };
    }
}

namespace Amugram.Services
{
    using Telegram.Td.Api;
    public interface IProtoService
    {
        void Send(Function function, Action<BaseObject> handler = null);
        Task<BaseObject> SendAsync(Function function);
    }
    public interface ICacheService { }
    public interface ISettingsService { }
    public interface IEventAggregator { }

    public sealed class PendingRequest
    {
        public Function Function { get; private set; }
        public TaskCompletionSource<BaseObject> Completion { get; private set; }
        public PendingRequest(Function function, TaskCompletionSource<BaseObject> completion) { Function = function; Completion = completion; }
    }

    public sealed class FakeProtoService : IProtoService
    {
        public readonly List<Function> Sent = new List<Function>();
        public readonly List<Action<BaseObject>> CountryCallbacks = new List<Action<BaseObject>>();
        public readonly List<PendingRequest> Requests = new List<PendingRequest>();
        public void Send(Function function, Action<BaseObject> handler = null)
        {
            Sent.Add(function);
            if (handler != null) CountryCallbacks.Add(handler);
        }
        public Task<BaseObject> SendAsync(Function function)
        {
            Sent.Add(function);
            var completion = new TaskCompletionSource<BaseObject>();
            Requests.Add(new PendingRequest(function, completion));
            return completion.Task;
        }
        public void CompleteRequest(int index, BaseObject response) { Requests[index].Completion.SetResult(response); }
        public void FailRequest(int index, Exception exception) { Requests[index].Completion.SetException(exception); }
        public void CompleteCountry(int index, BaseObject response) { CountryCallbacks[index](response); }
    }

    public static class ProtoServiceTestExtensions
    {
        __TYPE_EQUALS__
    }
}

namespace Amugram.Common
{
    public sealed class RelayCommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;
        public int RaiseCount { get; private set; }
        public RelayCommand(Action execute, Func<bool> canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute(object parameter = null) { return _canExecute == null || _canExecute(); }
        public void Execute(object parameter = null) { if (CanExecute(parameter)) _execute(); }
        public void RaiseCanExecuteChanged() { RaiseCount++; }
    }
}

namespace Amugram.Navigation
{
    public sealed class FakeNavigationService
    {
        public readonly List<Type> Navigated = new List<Type>();
        public void Navigate(Type pageType) { Navigated.Add(pageType); }
    }
}

namespace Amugram.ViewModels
{
    using System.ComponentModel;
    using System.Runtime.CompilerServices;
    using Amugram.Navigation;
    using Amugram.Services;
    public class TLViewModelBase
    {
        public IProtoService ProtoService { get; private set; }
        public FakeNavigationService NavigationService { get; private set; }
        public readonly List<string> RaisedProperties = new List<string>();
        private bool _isLoading;
        public bool IsLoading { get { return _isLoading; } set { _isLoading = value; RaisePropertyChanged("IsLoading"); } }
        public TLViewModelBase(IProtoService protoService, ICacheService cacheService, ISettingsService settingsService, IEventAggregator aggregator)
        {
            ProtoService = protoService;
            NavigationService = new FakeNavigationService();
        }
        protected bool Set<T>(ref T storage, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(storage, value)) return false;
            storage = value;
            RaisePropertyChanged(propertyName);
            return true;
        }
        protected void RaisePropertyChanged(string propertyName) { RaisedProperties.Add(propertyName); }
        protected void BeginOnUIThread(Action action) { action(); }
        public virtual Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state) { return Task.CompletedTask; }
    }
}

namespace Amugram.Views.Settings
{
    public sealed class SettingsPhoneSentCodePage { }
}

namespace Amugram.Strings
{
    public static class Resources
    {
        public static string ErrorOccurred = "A localized error occurred.";
        public static string AppName = "Amugram";
        public static string OK = "OK";
    }
}

namespace Amugram
{
    using System.Collections.Generic;
    public sealed class App
    {
        public static App Current { get; } = new App();
        public IDictionary<string, object> SessionState { get; } = new Dictionary<string, object>();
    }
}

namespace Amugram.Controls
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    public sealed class PopupRecord
    {
        public string Message;
        public string Title;
        public string Primary;
        public string Code;
        public bool Queued;
    }
    public sealed class MessagePopup
    {
        public static readonly List<PopupRecord> Shown = new List<PopupRecord>();
        private readonly string _message;
        private readonly string _title;
        public MessagePopup(string message, string title) { _message = message; _title = title; }
        public static Task<int> ShowAsync(string message, string title, string primary)
        {
            Shown.Add(new PopupRecord { Message = message, Title = title, Primary = primary });
            return Task.FromResult(0);
        }
        public Task ShowQueuedAsync()
        {
            Shown.Add(new PopupRecord { Message = _message, Title = _title, Queued = true });
            return Task.CompletedTask;
        }
    }
}

namespace Amugram.ViewModels.Settings
{
    using Amugram.ViewModels;
    public class SettingsPhoneViewModel : TLViewModelBase
    {
        private Country _selectedCountry;
        private string _phoneNumber;
        private bool _isSending;
        __SEND_COMMAND_PROPERTY__
        __CONSTRUCTOR__
        __SELECTED_COUNTRY__
        __PHONE_NUMBER__
        __NAVIGATED_TO__
        __GOT_COUNTRY__
        __SEND_EXECUTE__
        __UNEXPECTED_ERROR__
    }
}

namespace PhoneSettingsLifecycleTests
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using System.Threading.Tasks;
    using Telegram.Td.Api;
    using Amugram;
    using Amugram.Controls;
    using Amugram.Entities;
    using Amugram.Services;
    using Amugram.ViewModels.Settings;
    using Amugram.Views.Settings;
    using Windows.UI.Xaml.Navigation;

    public static class Tests
    {
        private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        private static SettingsPhoneViewModel NewViewModel(FakeProtoService proto) { return new SettingsPhoneViewModel(proto, null, null, null); }
        private static async Task WaitFor(Func<bool> condition, string message)
        {
            for (var attempt = 0; attempt < 200; attempt++)
            {
                if (condition()) return;
                await Task.Delay(10);
            }
            throw new InvalidOperationException("Timed out waiting for: " + message);
        }

        public static void Run()
        {
            RunAsync().GetAwaiter().GetResult();
        }

        private static async Task RunAsync()
        {
            await TestEmptyNormalizedInput();
            TestStaleCountryLookupDoesNotOverrideUserInput();
            await TestSuccessfulSubmissionAndDuplicateGuard();
            await TestFloodError();
            await TestGenericError();
            await TestSetOptionFailureAndRecovery();
            await TestSendPhoneCodeFailureAndRecovery();
            await TestUnknownResponsesAndRecovery();
        }

        private static async Task TestEmptyNormalizedInput()
        {
            var proto = new FakeProtoService();
            var viewModel = NewViewModel(proto);
            viewModel.PhoneNumber = "+ +";
            viewModel.SendCommand.Execute(null);
            await Task.Delay(10);
            Check(viewModel.RaisedProperties.Contains("PHONE_NUMBER_INVALID"), "Empty normalized phone input did not raise the invalid-number signal.");
            Check(proto.Requests.Count == 0 && proto.Sent.Count == 0, "Empty normalized input initiated a TDLib request.");
            Check(!viewModel.IsLoading, "Invalid empty input left the page busy.");
        }

        private static void TestStaleCountryLookupDoesNotOverrideUserInput()
        {
            var manualCountryProto = new FakeProtoService();
            var manualCountryViewModel = NewViewModel(manualCountryProto);
            manualCountryViewModel.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
            var chosenCountry = Country.Countries[1];
            manualCountryViewModel.SelectedCountry = chosenCountry;
            manualCountryProto.CompleteCountry(0, new Text("US"));
            Check(object.ReferenceEquals(manualCountryViewModel.SelectedCountry, chosenCountry), "A late country lookup replaced an explicit country selection.");

            var typedProto = new FakeProtoService();
            var typedViewModel = NewViewModel(typedProto);
            typedViewModel.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
            typedViewModel.PhoneNumber = "5550100";
            typedProto.CompleteCountry(0, new Text("US"));
            Check(typedViewModel.SelectedCountry == null, "A late country lookup populated a default after phone editing started.");

            var freshProto = new FakeProtoService();
            var freshViewModel = NewViewModel(freshProto);
            freshViewModel.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
            freshProto.CompleteCountry(0, new Text("uS"));
            Check(object.ReferenceEquals(freshViewModel.SelectedCountry, Country.Countries[0]), "An initial country lookup did not select the case-insensitive country match.");
        }

        private static async Task TestSuccessfulSubmissionAndDuplicateGuard()
        {
            App.Current.SessionState.Clear();
            var proto = new FakeProtoService();
            var viewModel = NewViewModel(proto);
            viewModel.PhoneNumber = "++1 202 555 0100++";
            viewModel.SendCommand.Execute(null);
            await WaitFor(() => proto.Requests.Count == 1, "local phone-number option request");

            Check(viewModel.IsLoading, "The page did not enter its loading state before awaiting TDLib.");
            Check(viewModel.SendCommand.RaiseCount == 1, "SendCommand availability was not notified when sending began.");
            Check(!viewModel.SendCommand.CanExecute(null), "The send command remained executable while its first request was pending.");
            var option = proto.Requests[0].Function as SetOption;
            Check(option != null && option.Name == "x_phonenumber", "Expected SetOption(x_phonenumber) before phone-code request.");
            var optionValue = option.Value as OptionValueString;
            Check(optionValue != null && optionValue.Value == "12025550100", "The normalized phone number was not sent in the TDLib option.");

            viewModel.SendCommand.Execute(null);
            await Task.Delay(10);
            Check(proto.Requests.Count == 1, "A second tap duplicated the in-flight phone option request.");

            viewModel.IsLoading = false;
            Check(!viewModel.SendCommand.CanExecute(null), "The in-flight flag did not keep SendCommand disabled when loading presentation was cleared.");
            var sendExecuteMethod = typeof(SettingsPhoneViewModel).GetMethod("SendExecute", BindingFlags.Instance | BindingFlags.NonPublic);
            sendExecuteMethod.Invoke(viewModel, null);
            Check(proto.Requests.Count == 1, "Direct duplicate invocation bypassed the production in-flight guard.");
            viewModel.IsLoading = true;

            await viewModel.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>());
            Check(viewModel.IsLoading && !viewModel.SendCommand.CanExecute(null), "A repeated navigation reset loading or reopened SendCommand during an active request.");

            proto.CompleteRequest(0, new Ok());
            await WaitFor(() => proto.Requests.Count == 2, "phone-code request after the option response");
            var codeRequest = proto.Requests[1].Function as SendPhoneNumberCode;
            Check(codeRequest != null, "Expected TDLib SendPhoneNumberCode after setting the local phone option.");
            Check(codeRequest.PhoneNumber == "12025550100", "SendPhoneNumberCode received an unexpected number.");
            Check(codeRequest.Type is PhoneNumberCodeTypeChange, "SendPhoneNumberCode did not use PhoneNumberCodeTypeChange.");
            Check(codeRequest.Settings != null &&
                  !codeRequest.Settings.AllowFlashCall && !codeRequest.Settings.AllowMissedCall &&
                  !codeRequest.Settings.IsCurrentPhoneNumber && !codeRequest.Settings.HasUnknownPhoneNumber &&
                  !codeRequest.Settings.AllowSmsRetrieverApi && codeRequest.Settings.FirebaseAuthenticationSettings == null &&
                  codeRequest.Settings.AuthenticationTokens.Length == 0,
                  "PhoneNumberAuthenticationSettings changed from the Windows client's explicit safe defaults.");

            viewModel.SendCommand.Execute(null);
            await Task.Delay(10);
            Check(proto.Requests.Count == 2, "A second tap duplicated the in-flight SendPhoneNumberCode request.");

            var info = new AuthenticationCodeInfo();
            proto.CompleteRequest(1, info);
            await WaitFor(() => App.Current.SessionState.ContainsKey("x_codeinfo") && viewModel.NavigationService.Navigated.Count == 1 && !viewModel.IsLoading, "successful authentication-code navigation and loading recovery");
            Check(object.ReferenceEquals(App.Current.SessionState["x_codeinfo"], info), "AuthenticationCodeInfo was not saved to the expected session state key.");
            Check(viewModel.NavigationService.Navigated[0] == typeof(SettingsPhoneSentCodePage), "Successful submission navigated to the wrong page.");
            Check(viewModel.SendCommand.CanExecute(null) && viewModel.SendCommand.RaiseCount == 2, "SendCommand availability was not restored after successful completion.");
        }

        private static async Task TestFloodError()
        {
            MessagePopup.Shown.Clear();
            var proto = new FakeProtoService();
            var viewModel = NewViewModel(proto);
            viewModel.PhoneNumber = "+12025550101";
            viewModel.SendCommand.Execute(null);
            await WaitFor(() => proto.Requests.Count == 1, "flood-test option request");
            proto.CompleteRequest(0, new Ok());
            await WaitFor(() => proto.Requests.Count == 2, "flood-test phone-code request");
            proto.CompleteRequest(1, new Error(400, "PHONE_NUMBER_FLOOD"));
            await WaitFor(() => MessagePopup.Shown.Count == 1 && !viewModel.IsLoading, "phone-number flood error handling");
            var popup = MessagePopup.Shown[0];
            Check(!popup.Queued && popup.Title == "Telegram" && popup.Primary == "OK", "PHONE_NUMBER_FLOOD did not use the dedicated warning path.");
            Check(popup.Message.Contains("too many times recently"), "PHONE_NUMBER_FLOOD warning text changed unexpectedly.");
            Check(viewModel.SendCommand.CanExecute(null) && viewModel.SendCommand.RaiseCount == 2, "SendCommand availability was not restored after PHONE_NUMBER_FLOOD.");
        }

        private static async Task TestGenericError()
        {
            MessagePopup.Shown.Clear();
            var proto = new FakeProtoService();
            var viewModel = NewViewModel(proto);
            viewModel.PhoneNumber = "+12025550102";
            viewModel.SendCommand.Execute(null);
            await WaitFor(() => proto.Requests.Count == 1, "generic-error option request");
            proto.CompleteRequest(0, new Ok());
            await WaitFor(() => proto.Requests.Count == 2, "generic-error phone-code request");
            proto.CompleteRequest(1, new Error(406, "PHONE_NUMBER_INVALID: invalid test number"));
            await WaitFor(() => MessagePopup.Shown.Count == 1 && !viewModel.IsLoading, "generic TDLib error handling");
            var popup = MessagePopup.Shown[0];
            Check(popup.Queued && popup.Title == "406" && popup.Message == "PHONE_NUMBER_INVALID: invalid test number", "A non-flood TDLib Error was not passed to the queued error popup with its code.");
            Check(viewModel.SendCommand.CanExecute(null) && viewModel.SendCommand.RaiseCount == 2, "SendCommand availability was not restored after a generic TDLib Error.");
        }

        private static async Task TestSetOptionFailureAndRecovery()
        {
            MessagePopup.Shown.Clear();
            var proto = new FakeProtoService();
            var viewModel = NewViewModel(proto);
            viewModel.PhoneNumber = "+12025550103";
            viewModel.SendCommand.Execute(null);
            await WaitFor(() => proto.Requests.Count == 1, "SetOption transport-fault request");
            proto.FailRequest(0, new InvalidOperationException("mock SetOption transport detail"));
            await WaitFor(() => MessagePopup.Shown.Count == 1 && !viewModel.IsLoading, "SetOption transport-fault recovery");
            var popup = MessagePopup.Shown[0];
            Check(!popup.Queued && popup.Message == Amugram.Strings.Resources.ErrorOccurred && popup.Title == Amugram.Strings.Resources.AppName && popup.Primary == Amugram.Strings.Resources.OK, "SetOption failure did not show the safe localized error.");
            Check(popup.Message.IndexOf("transport detail", StringComparison.OrdinalIgnoreCase) < 0, "SetOption exception details leaked into the user-facing message.");
            Check(proto.Requests.Count == 1 && viewModel.SendCommand.CanExecute(null), "SetOption failure still sent a phone code or left SendCommand disabled.");
            Check(viewModel.SendCommand.RaiseCount == 2, "SendCommand availability was not notified on SetOption failure recovery.");

            var retryProto = new FakeProtoService();
            var retryViewModel = NewViewModel(retryProto);
            retryViewModel.PhoneNumber = "+12025550104";
            retryViewModel.SendCommand.Execute(null);
            await WaitFor(() => retryProto.Requests.Count == 1, "SetOption error-response request");
            retryProto.CompleteRequest(0, new Error(500, "OPTION_WRITE_FAILED"));
            await WaitFor(() => MessagePopup.Shown.Count == 2 && !retryViewModel.IsLoading, "SetOption Error response recovery");
            Check(retryProto.Requests.Count == 1 && retryViewModel.SendCommand.CanExecute(null), "A non-Ok SetOption response was ignored instead of stopping the send and restoring the command.");
            Check(retryViewModel.SendCommand.RaiseCount == 2, "SendCommand availability was not notified after a SetOption Error response.");
            Check(MessagePopup.Shown[1].Message == Amugram.Strings.Resources.ErrorOccurred, "SetOption Error response did not use the safe localized error.");
        }

        private static async Task TestSendPhoneCodeFailureAndRecovery()
        {
            MessagePopup.Shown.Clear();
            var proto = new FakeProtoService();
            var viewModel = NewViewModel(proto);
            viewModel.PhoneNumber = "+12025550105";
            viewModel.SendCommand.Execute(null);
            await WaitFor(() => proto.Requests.Count == 1, "SendPhoneNumberCode fault option request");
            proto.CompleteRequest(0, new Ok());
            await WaitFor(() => proto.Requests.Count == 2, "SendPhoneNumberCode fault request");
            proto.FailRequest(1, new InvalidOperationException("mock send transport detail"));
            await WaitFor(() => MessagePopup.Shown.Count == 1 && !viewModel.IsLoading, "SendPhoneNumberCode transport-fault recovery");
            var popup = MessagePopup.Shown[0];
            Check(popup.Message == Amugram.Strings.Resources.ErrorOccurred && popup.Title == Amugram.Strings.Resources.AppName, "SendPhoneNumberCode failure did not show the safe localized error.");
            Check(popup.Message.IndexOf("transport detail", StringComparison.OrdinalIgnoreCase) < 0, "SendPhoneNumberCode exception details leaked into the user-facing message.");
            Check(viewModel.SendCommand.CanExecute(null) && viewModel.SendCommand.RaiseCount == 2, "SendCommand availability was not restored after a phone-code transport failure.");
            Check(viewModel.NavigationService.Navigated.Count == 0, "A phone-code transport failure navigated to the success page.");
        }

        private static async Task TestUnknownResponsesAndRecovery()
        {
            MessagePopup.Shown.Clear();
            var optionProto = new FakeProtoService();
            var optionViewModel = NewViewModel(optionProto);
            optionViewModel.PhoneNumber = "+12025550106";
            optionViewModel.SendCommand.Execute(null);
            await WaitFor(() => optionProto.Requests.Count == 1, "unknown SetOption response request");
            optionProto.CompleteRequest(0, new OtherObject());
            await WaitFor(() => MessagePopup.Shown.Count == 1 && !optionViewModel.IsLoading, "unknown SetOption response recovery");
            Check(optionProto.Requests.Count == 1 && optionViewModel.SendCommand.CanExecute(null), "An unknown SetOption response sent a code or left the command disabled.");
            Check(MessagePopup.Shown[0].Message == Amugram.Strings.Resources.ErrorOccurred, "An unknown SetOption response did not show the safe localized error.");

            var sendProto = new FakeProtoService();
            var sendViewModel = NewViewModel(sendProto);
            sendViewModel.PhoneNumber = "+12025550107";
            sendViewModel.SendCommand.Execute(null);
            await WaitFor(() => sendProto.Requests.Count == 1, "unknown send response option request");
            sendProto.CompleteRequest(0, new Ok());
            await WaitFor(() => sendProto.Requests.Count == 2, "unknown send response code request");
            sendProto.CompleteRequest(1, new OtherObject());
            await WaitFor(() => MessagePopup.Shown.Count == 2 && !sendViewModel.IsLoading, "unknown SendPhoneNumberCode response recovery");
            Check(MessagePopup.Shown[1].Message == Amugram.Strings.Resources.ErrorOccurred, "An unknown phone-code response did not show the safe localized error.");
            Check(sendViewModel.SendCommand.CanExecute(null) && sendViewModel.SendCommand.RaiseCount == 2, "SendCommand availability was not restored after an unknown response.");
        }
    }
}
'@

$generated = $prefix.Replace('__TYPE_EQUALS__', $typeEquals)
$generated = $generated.Replace('__SEND_COMMAND_PROPERTY__', $sendCommand)
$generated = $generated.Replace('__CONSTRUCTOR__', $constructor)
$generated = $generated.Replace('__SELECTED_COUNTRY__', $selectedCountry)
$generated = $generated.Replace('__PHONE_NUMBER__', $phoneNumber)
$generated = $generated.Replace('__NAVIGATED_TO__', $navigatedTo)
$generated = $generated.Replace('__GOT_COUNTRY__', $gotCountry)
$generated = $generated.Replace('__SEND_EXECUTE__', $sendExecute)
$generated = $generated.Replace('__UNEXPECTED_ERROR__', $unexpectedError)

Add-Type -TypeDefinition $generated -Language CSharp
[PhoneSettingsLifecycleTests.Tests]::Run()
'PASS: production phone normalization, TDLib request schema/routes, legacy phone errors, duplicate guard, stale country lookup, safe localized fault/unknown-response handling, loading recovery, and command availability (mock-only).'
