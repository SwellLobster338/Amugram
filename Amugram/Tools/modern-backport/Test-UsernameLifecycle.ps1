$ErrorActionPreference = 'Stop'

$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsUsernameViewModel.cs'
$schemaPath = Join-Path $PSScriptRoot 'upstream/td_api.tl'
$englishResourcesPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'
$russianResourcesPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'
$source = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$schema = [IO.File]::ReadAllText((Resolve-Path $schemaPath))

if ($schema -notmatch '(?m)^searchPublicChat username:string = Chat;$' -or
    $schema -notmatch '(?m)^setUsername username:string = Ok;$') {
    throw 'The checked-in TDLib schema does not expose the expected username lookup/save requests.'
}

foreach ($resourcePath in @($englishResourcesPath, $russianResourcesPath)) {
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    foreach ($key in @('UsernameInvalid', 'UsernameInUse', 'UsernameInvalidShort', 'UsernameInvalidLong', 'UsernameInvalidStartNumber', 'FloodWait', 'ErrorOccurred')) {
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
    public class GetMe : Function { }
    public class SearchPublicChat : Function
    {
        public readonly string Username;
        public SearchPublicChat(string username) { Username = username; }
    }
    public class SetUsername : Function
    {
        public readonly string Username;
        public SetUsername(string username) { Username = username; }
    }
    public class User : BaseObject
    {
        public string ActiveUsername;
        public User(string activeUsername) { ActiveUsername = activeUsername; }
    }
    public class Ok : BaseObject { }
    public class Chat : BaseObject { public ChatType Type; }
    public class ChatType { }
    public class ChatTypePrivate : ChatType { public long UserId; public ChatTypePrivate(long userId) { UserId = userId; } }
    public class Error : BaseObject
    {
        public readonly int Code;
        public readonly string Type;
        public Error(int code, string type) { Code = code; Type = type; }
        public bool TypeEquals(ErrorType type) { return Type == type.ToString(); }
        public bool CodeEquals(ErrorCode code) { return Code == (int)code; }
    }
    public enum ErrorType { USERNAME_INVALID, USERNAME_OCCUPIED, USERNAME_NOT_OCCUPIED, USERNAME_NOT_MODIFIED }
    public enum ErrorCode { BAD_REQUEST = 400, FLOOD = 420, INTERNAL = 500 }
}

namespace Amugram.Services
{
    using Telegram.Td.Api;
    public interface IProtoService { Task<BaseObject> SendAsync(Function function); }
    public interface ICacheService { Options Options { get; } }
    public interface ISettingsService { }
    public interface IEventAggregator { }
    public sealed class Options { public long MyId = 42; }
    public sealed class MockProtoService : IProtoService, ICacheService
    {
        public Options Options { get; } = new Options();
        public readonly List<Function> AllRequests = new List<Function>();
        public readonly List<SearchPublicChat> Searches = new List<SearchPublicChat>();
        public readonly List<SetUsername> AccountWrites = new List<SetUsername>();
        public readonly Queue<Task<Telegram.Td.Api.BaseObject>> GetMeResponses = new Queue<Task<Telegram.Td.Api.BaseObject>>();
        public readonly Queue<Task<Telegram.Td.Api.BaseObject>> SearchResponses = new Queue<Task<Telegram.Td.Api.BaseObject>>();
        public readonly Queue<Task<Telegram.Td.Api.BaseObject>> SaveResponses = new Queue<Task<Telegram.Td.Api.BaseObject>>();
        public Telegram.Td.Api.BaseObject DefaultGetMe = new User("originalName");
        public Task<Telegram.Td.Api.BaseObject> SendAsync(Function function)
        {
            AllRequests.Add(function);
            if (function is GetMe)
            {
                return GetMeResponses.Count == 0 ? Task.FromResult(DefaultGetMe) : GetMeResponses.Dequeue();
            }
            if (function is SearchPublicChat search)
            {
                Searches.Add(search);
                return SearchResponses.Count == 0
                    ? Task.FromResult<Telegram.Td.Api.BaseObject>(new Error(400, "USERNAME_NOT_OCCUPIED"))
                    : SearchResponses.Dequeue();
            }
            if (function is SetUsername save)
            {
                AccountWrites.Add(save);
                return SaveResponses.Count == 0
                    ? Task.FromResult<Telegram.Td.Api.BaseObject>(new Ok())
                    : SaveResponses.Dequeue();
            }
            throw new InvalidOperationException("Unexpected TDLib request in username test: " + function.GetType().Name);
        }
    }
}

namespace Amugram.Common
{
    using Telegram.Td.Api;
    public static class MessageHelper
    {
        public static bool IsValidUsernameSymbol(char symbol)
        {
            return (symbol >= 'a' && symbol <= 'z') || (symbol >= 'A' && symbol <= 'Z') ||
                (symbol >= '0' && symbol <= '9') || symbol == '_';
        }
    }
    public static class TdExtensions
    {
        public static string GetActiveUsername(this User user) { return user == null ? string.Empty : user.ActiveUsername; }
    }
    public sealed class RelayCommand
    {
        private readonly Action _execute;
        private readonly Func<bool> _canExecute;
        public int CanExecuteChangedCount;
        public RelayCommand(Action execute, Func<bool> canExecute = null) { _execute = execute; _canExecute = canExecute; }
        public bool CanExecute() { return _canExecute == null || _canExecute(); }
        public void Execute() { if (CanExecute()) _execute(); }
        public void RaiseCanExecuteChanged() { CanExecuteChangedCount++; }
    }
}

namespace Amugram.ViewModels
{
    using System.Collections.Generic;
    using System.Threading.Tasks;
    using Amugram.Services;
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Navigation;
    public class TLViewModelBase
    {
        private readonly IProtoService _proto;
        private readonly ICacheService _cache;
        public TLViewModelBase(IProtoService proto, ICacheService cache, ISettingsService settings, IEventAggregator aggregator)
        { _proto = proto; _cache = cache; NavigationService = new NavigationService(); }
        public IProtoService ProtoService { get { return _proto; } }
        public ICacheService CacheService { get { return _cache; } }
        public NavigationService NavigationService { get; private set; }
        public virtual bool IsLoading { get; set; }
        protected bool Set<T>(ref T storage, T value)
        {
            if (EqualityComparer<T>.Default.Equals(storage, value)) return false;
            storage = value;
            return true;
        }
        protected void RaisePropertyChanged<T>(Expression<Func<T>> property) { }
        public virtual Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state)
        { return Task.CompletedTask; }
    }
    public sealed class NavigationService { public int BackCount; public void GoBack() { BackCount++; } }
}

namespace Amugram.Converters
{
    using Amugram.Services;
    public static class MeUrlPrefixConverter { public static string Convert(IProtoService proto, string username) { return "https://t.me/" + username; } }
}

namespace Amugram.Entities { }

namespace Amugram.Controls
{
    using System.Threading.Tasks;
    public static class ClipboardEx { public static void TrySetContent(Windows.ApplicationModel.DataTransfer.DataPackage package) { } }
    public static class MessagePopup { public static Task ShowAsync(string message, string title, string ok) { return Task.CompletedTask; } }
}

namespace Windows.ApplicationModel.DataTransfer
{
    public sealed class DataPackage { public string Text; public void SetText(string text) { Text = text; } }
}

namespace Windows.UI.Xaml.Navigation
{
    public enum NavigationMode { New, Back, Forward, Refresh }
}

public static class Strings
{
    public static class Resources
    {
        public static string UsernameInvalid = "UsernameInvalid";
        public static string UsernameInUse = "UsernameInUse";
        public static string UsernameInvalidShort = "UsernameInvalidShort";
        public static string UsernameInvalidLong = "UsernameInvalidLong";
        public static string UsernameInvalidStartNumber = "UsernameInvalidStartNumber";
        public static string FloodWait = "FloodWait";
        public static string ErrorOccurred = "ErrorOccurred";
        public static string LinkCopied = "LinkCopied";
        public static string AppName = "Amugram";
        public static string OK = "OK";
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
    using Telegram.Td.Api;
    using Windows.UI.Xaml.Navigation;

    public static class UsernameLifecycleTests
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

        private static SettingsUsernameViewModel Create(MockProtoService service)
        {
            return new SettingsUsernameViewModel(service, service, null, null);
        }

        private static void Navigate(SettingsUsernameViewModel vm)
        {
            vm.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
        }

        public static void Run()
        {
            var service = new MockProtoService();
            var vm = Create(service);
            Check(!vm.SendCommand.CanExecute(), "Save was enabled before the self username had loaded.");
            Check(service.AccountWrites.Count == 0, "Constructing the view model performed an account write.");
            Navigate(vm);
            Check(vm.Username == "originalName", "The current username was not loaded from the mock GetMe response.");
            Check(service.AccountWrites.Count == 0, "Initial navigation wrote account settings.");
            Check(vm.SendCommand.CanExecute(), "An unchanged username should allow the user to leave the editor.");
            vm.SendCommand.Execute();
            Check(vm.NavigationService.BackCount == 1 && service.AccountWrites.Count == 0,
                "Saving an unchanged username should return without an unnecessary SetUsername call.");

            Check(!vm.IsValidUsername(null), "Null username passed validation.");
            Check(!vm.UpdateIsValid(null), "Null input passed UpdateIsValid.");
            Check(vm.ErrorMessage == null, "Empty username unexpectedly showed a validation error.");
            Check(!vm.IsValidUsername("abcd"), "Username shorter than five characters passed validation.");
            vm.UpdateIsValid("abcd");
            Check(vm.ErrorMessage == "UsernameInvalidShort", "Short username did not produce the short-name hint.");
            Check(!vm.IsValidUsername("1abcd"), "Username starting with a digit passed client validation.");
            vm.UpdateIsValid("1abcd");
            Check(vm.ErrorMessage == "UsernameInvalidStartNumber", "Leading digit did not produce the localized hint.");
            Check(!vm.IsValidUsername("bad-name"), "Username with a disallowed symbol passed validation.");
            Check(vm.IsValidUsername("a1234") && vm.IsValidUsername(new string('a', 32)),
                "Valid boundary usernames did not pass validation.");
            Check(!vm.IsValidUsername(new string('a', 33)), "Username longer than 32 characters passed validation.");

            vm.Username = "candidateName";
            Check(vm.IsValid && vm.IsLoading && !vm.SendCommand.CanExecute(),
                "Valid edited username did not show a pending check or block save before availability is known.");
            var availability = Pending();
            service.SearchResponses.Enqueue(availability.Task);
            vm.CheckAvailability(vm.Username);
            Check(service.Searches.Count == 1 && service.Searches[0].Username == "candidateName",
                "Availability did not use TDLib SearchPublicChat for the current text.");
            Check(!vm.SendCommand.CanExecute(), "Save remained enabled while availability was pending.");
            availability.SetResult(new Error(400, "USERNAME_NOT_OCCUPIED"));
            WaitFor(() => !vm.IsLoading, "Availability completion did not clear loading.");
            Check(vm.IsAvailable && vm.ErrorMessage == null && vm.SendCommand.CanExecute(),
                "USERNAME_NOT_OCCUPIED did not enable the save action.");
            Check(service.AccountWrites.Count == 0, "Availability checking issued SetUsername.");

            var oldCheck = Pending();
            var currentCheck = Pending();
            service.SearchResponses.Enqueue(oldCheck.Task);
            service.SearchResponses.Enqueue(currentCheck.Task);
            vm.CheckAvailability("candidateName");
            vm.CheckAvailability("candidateName");
            Check(service.Searches.Count == 3, "Repeated availability checks were not independently tracked.");
            currentCheck.SetResult(new Error(400, "USERNAME_NOT_OCCUPIED"));
            WaitFor(() => !vm.IsLoading && vm.IsAvailable, "Latest availability result was not applied.");
            oldCheck.SetResult(new Error(400, "USERNAME_OCCUPIED"));
            Thread.Sleep(100);
            Check(vm.IsAvailable && vm.ErrorMessage == null,
                "An older availability response overwrote the latest successful result.");

            var oldNameCheck = Pending();
            service.SearchResponses.Enqueue(oldNameCheck.Task);
            vm.CheckAvailability("candidateName");
            vm.Username = "anotherName";
            Check(vm.IsLoading && !vm.IsAvailable && !vm.SendCommand.CanExecute(),
                "Changing text did not invalidate prior availability and mark the new value pending.");
            oldNameCheck.SetResult(new Error(400, "USERNAME_NOT_OCCUPIED"));
            Thread.Sleep(100);
            Check(!vm.IsAvailable && vm.IsLoading && !vm.SendCommand.CanExecute(),
                "A response for the old text changed the new text's loading/availability state.");
            var currentNameCheck = Pending();
            service.SearchResponses.Enqueue(currentNameCheck.Task);
            vm.CheckAvailability("anotherName");
            currentNameCheck.SetResult(new Error(400, "USERNAME_NOT_OCCUPIED"));
            WaitFor(() => !vm.IsLoading && vm.IsAvailable, "Current text's availability response was not applied.");

            var pendingSave = Pending();
            service.SaveResponses.Enqueue(pendingSave.Task);
            vm.SendCommand.Execute();
            Check(service.AccountWrites.Count == 1 && service.AccountWrites[0].Username == "anotherName",
                "Explicit save did not issue exactly one SetUsername with the checked value.");
            Check(!vm.SendCommand.CanExecute(), "The command allowed a duplicate save while one was pending.");
            vm.SendCommand.Execute();
            Check(service.AccountWrites.Count == 1, "Repeated activation started a duplicate account write.");
            pendingSave.SetResult(new Ok());
            WaitFor(() => vm.NavigationService.BackCount == 2, "Successful save did not navigate back.");
            WaitFor(() => vm.SendCommand.CanExecute(), "Save finally path did not release command loading state.");

            var errorService = new MockProtoService();
            var errorVm = Create(errorService);
            Navigate(errorVm);
            errorVm.Username = "freshName";
            errorVm.CheckAvailability("freshName");
            WaitFor(() => !errorVm.IsLoading && errorVm.IsAvailable, "Default mock availability did not finish.");
            errorService.SaveResponses.Enqueue(Task.FromResult<BaseObject>(new Error(400, "USERNAME_OCCUPIED")));
            errorVm.SendCommand.Execute();
            WaitFor(() => errorVm.ErrorMessage == "UsernameInUse", "Save conflict did not surface the localized occupied error.");
            Check(errorVm.NavigationService.BackCount == 0 && !errorVm.IsAvailable,
                "Rejected username save unexpectedly navigated or retained stale availability.");
            Check(!errorVm.SendCommand.CanExecute(), "Rejected username remained enabled for an unsafe duplicate save.");
            Check(errorService.AccountWrites.Count == 1, "Error path issued an unexpected number of account writes.");
            errorVm.Username = "retryName";
            errorVm.CheckAvailability("retryName");
            WaitFor(() => !errorVm.IsLoading && errorVm.IsAvailable && errorVm.SendCommand.CanExecute(),
                "A corrected, available username did not restore the retry action.");
            errorService.SaveResponses.Enqueue(Task.FromResult<BaseObject>(new Error(420, "FLOOD_WAIT")));
            errorVm.SendCommand.Execute();
            WaitFor(() => errorVm.ErrorMessage == "FloodWait" && errorVm.SendCommand.CanExecute(),
                "Flood-limited save did not show the localized retry hint and release its command state.");
            Check(errorVm.NavigationService.BackCount == 0 && errorService.AccountWrites.Count == 2,
                "Flood-limited save navigated away or issued more than one write.");
            errorService.SaveResponses.Enqueue(Task.FromResult<BaseObject>(new Ok()));
            errorVm.SendCommand.Execute();
            WaitFor(() => errorVm.NavigationService.BackCount == 1, "Successful retry after a save error did not navigate back.");
            Check(errorService.AccountWrites.Count == 3 && errorService.AccountWrites[2].Username == "retryName",
                "Successful retry did not issue exactly one save for the corrected value.");

            var clearService = new MockProtoService();
            var clearVm = Create(clearService);
            Navigate(clearVm);
            clearVm.Username = string.Empty;
            Check(clearVm.SendCommand.CanExecute(), "Clearing an existing username was not offered as a supported removal.");
            clearVm.SendCommand.Execute();
            WaitFor(() => clearVm.NavigationService.BackCount == 1, "Removing the username did not complete successfully.");
            Check(clearService.AccountWrites.Count == 1 && clearService.AccountWrites[0].Username == string.Empty,
                "Explicit removal did not use SetUsername with the empty string.");

            var failureService = new MockProtoService();
            var failureVm = Create(failureService);
            Navigate(failureVm);
            failureVm.Username = "checkErrorName";
            failureService.SearchResponses.Enqueue(Task.FromException<BaseObject>(new InvalidOperationException("mock transport failure")));
            failureVm.CheckAvailability("checkErrorName");
            WaitFor(() => !failureVm.IsLoading && failureVm.ErrorMessage == "ErrorOccurred",
                "Thrown availability failure did not clear loading and show a retryable error.");
            Check(!failureVm.IsAvailable && !failureVm.SendCommand.CanExecute() && failureService.AccountWrites.Count == 0,
                "Failed availability incorrectly enabled or performed an account write.");

            var staleLoadService = new MockProtoService();
            var staleLoadVm = Create(staleLoadService);
            var firstLoad = Pending();
            staleLoadService.GetMeResponses.Enqueue(firstLoad.Task);
            var firstNavigation = staleLoadVm.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>());
            staleLoadService.GetMeResponses.Enqueue(Task.FromResult<BaseObject>(new User("newerUser")));
            var secondNavigation = staleLoadVm.OnNavigatedToAsync(null, NavigationMode.New, new Dictionary<string, object>());
            secondNavigation.GetAwaiter().GetResult();
            firstLoad.SetResult(new User("olderUser"));
            firstNavigation.GetAwaiter().GetResult();
            Check(staleLoadVm.Username == "newerUser", "An earlier GetMe response overwrote the later navigation state.");
            Check(staleLoadService.AccountWrites.Count == 0, "Navigation/load race caused an account write.");

        }
    }
}
'@

$productionUsings = ([regex]::Matches($source, '(?m)^using [^;]+;') | ForEach-Object { $_.Value }) -join "`r`n"
$productionBody = [regex]::Replace($source, '(?m)^using [^;]+;\s*', '')
$testUsings = "using System;`r`nusing System.Linq.Expressions;`r`n"
Add-Type -TypeDefinition ($productionUsings + "`r`n" + $testUsings + $stubs + $productionBody + $checks) -Language CSharp
[Amugram.ViewModels.Settings.UsernameLifecycleTests]::Run()
'PASS: production username validation, TDLib check/save lifecycle, stale response handling, command gating, errors, username removal, and read-only mock phases passed.'
