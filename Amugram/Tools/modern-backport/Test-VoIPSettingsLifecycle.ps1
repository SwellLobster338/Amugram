$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$voipVm = [IO.File]::ReadAllText((Join-Path $appRoot 'ViewModels/Settings/SettingsVoIPViewModel.cs'))
$voipPage = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/SettingsVoIPPage.xaml.cs'))
$voipXaml = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/SettingsVoIPPage.xaml'))
$p2pVm = [IO.File]::ReadAllText((Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyAllowP2PCallsViewModel.cs'))
$privacyBase = [IO.File]::ReadAllText((Join-Path $appRoot 'ViewModels/Settings/Privacy/SettingsPrivacyViewModelBase.cs'))
$p2pPage = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowP2PCallsPage.xaml.cs'))
$p2pXaml = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowP2PCallsPage.xaml'))
$advancedPage = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/SettingsAdvancedPage.xaml.cs'))
$privacyPage = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'))
$callsPage = [IO.File]::ReadAllText((Join-Path $appRoot 'Views/Settings/Privacy/SettingsPrivacyAllowCallsPage.xaml.cs'))

function Get-ProductionMember([string]$source, [string]$marker) {
    $start = $source.IndexOf($marker, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production member not found: $marker" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production member has no body: $marker" }

    $depth = 1
    $end = $open + 1
    while ($depth -gt 0 -and $end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unbalanced production member: $marker" }
    return $source.Substring($start, $end - $start)
}

function Assert-Contains([string]$source, [string]$text, [string]$message) {
    if (-not $source.Contains($text)) { throw $message }
}

# Exercise the exact production property bodies and slider conversion methods
# with an isolated IVoIPService mock. Do not invoke navigation, device discovery,
# local settings storage, or any call method.
$voipMembers = (Get-ProductionMember $voipVm 'public DeviceInformation SelectedInput') +
    (Get-ProductionMember $voipVm 'public float InputVolume') +
    (Get-ProductionMember $voipVm 'public DeviceInformation SelectedOutput') +
    (Get-ProductionMember $voipVm 'public float OutputVolume')
$volumeMembers = (Get-ProductionMember $voipPage 'private double ConvertVolume(float value)') +
    (Get-ProductionMember $voipPage 'private void ConvertVolumeOutput(double value)') +
    (Get-ProductionMember $voipPage 'private void ConvertVolumeInput(double value)')

# Exercise the exact privacy request/rule-merging bodies with a mock ProtoService.
# No production service, account request, dialog or navigation object is created.
$p2pMembers = (Get-ProductionMember $privacyBase 'public virtual Task<BaseObject> SendAsync()') +
    (Get-ProductionMember $privacyBase 'internal static List<UserPrivacySettingRule> MergeUneditedRules(') +
    (Get-ProductionMember $privacyBase 'private static bool IsPrimaryRule(')
$p2pVisibilityMembers = (Get-ProductionMember $p2pPage 'private Visibility ConvertNever(PrivacyValue value)') +
    (Get-ProductionMember $p2pPage 'private Visibility ConvertAlways(PrivacyValue value)')

$harness = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI.Xaml;

namespace Windows.UI.Xaml
{
    public enum Visibility { Visible, Collapsed }
}

public enum PrivacyValue { AllowAll, AllowContacts, DisallowAll }

public class DeviceInformation
{
    public DeviceInformation(string id) { Id = id; }
    public string Id { get; set; }
}

public interface IVoIPService
{
    string CurrentAudioInput { get; set; }
    string CurrentAudioOutput { get; set; }
    float CurrentVolumeInput { get; set; }
    float CurrentVolumeOutput { get; set; }
}

public sealed class MockVoIPService : IVoIPService
{
    private string _input = "default";
    private string _output = "default";
    private float _inputVolume = 1.0f;
    private float _outputVolume = 1.0f;
    public int InputDeviceWrites;
    public int OutputDeviceWrites;
    public int InputVolumeWrites;
    public int OutputVolumeWrites;
    public string CurrentAudioInput { get { return _input; } set { InputDeviceWrites++; _input = value; } }
    public string CurrentAudioOutput { get { return _output; } set { OutputDeviceWrites++; _output = value; } }
    public float CurrentVolumeInput { get { return _inputVolume; } set { InputVolumeWrites++; _inputVolume = value; } }
    public float CurrentVolumeOutput { get { return _outputVolume; } set { OutputVolumeWrites++; _outputVolume = value; } }
}

public sealed class VoIPSettingsProbe
{
    private readonly IVoIPService _voipService;
    private DeviceInformation _selectedInput;
    private DeviceInformation _selectedOutput;
    private float _inputVolume;
    private float _outputVolume;
    public VoIPSettingsProbe(IVoIPService service) { _voipService = service; }
    private bool Set<T>(ref T storage, T value)
    {
        if (EqualityComparer<T>.Default.Equals(storage, value)) return false;
        storage = value;
        return true;
    }
'@ + $voipMembers + @'
}

public sealed class VoIPPageBindingProbe
{
    public VoIPSettingsProbe ViewModel;
    public VoIPPageBindingProbe(VoIPSettingsProbe viewModel) { ViewModel = viewModel; }
'@ + $volumeMembers + @'
    public double ToPercent(float value) { return ConvertVolume(value); }
    public void SetInputPercent(double value) { ConvertVolumeInput(value); }
    public void SetOutputPercent(double value) { ConvertVolumeOutput(value); }
}

public class BaseObject { }
public sealed class Ok : BaseObject { }
public sealed class Error : BaseObject
{
    public int Code;
    public string Message;
    public Error(int code, string message) { Code = code; Message = message; }
}

public abstract class UserPrivacySetting { }
public sealed class UserPrivacySettingAllowPeerToPeerCalls : UserPrivacySetting { }
public abstract class UserPrivacySettingRule { }
public sealed class UserPrivacySettingRuleAllowAll : UserPrivacySettingRule { }
public sealed class UserPrivacySettingRuleAllowContacts : UserPrivacySettingRule { }
public sealed class UserPrivacySettingRuleRestrictAll : UserPrivacySettingRule { }
public sealed class UserPrivacySettingRuleAllowUsers : UserPrivacySettingRule
{
    public IList<long> UserIds;
    public UserPrivacySettingRuleAllowUsers(IList<long> ids) { UserIds = ids; }
}
public sealed class UserPrivacySettingRuleRestrictUsers : UserPrivacySettingRule
{
    public IList<long> UserIds;
    public UserPrivacySettingRuleRestrictUsers(IList<long> ids) { UserIds = ids; }
}
public sealed class UserPrivacySettingRuleAllowChatMembers : UserPrivacySettingRule
{
    public IList<long> ChatIds;
    public UserPrivacySettingRuleAllowChatMembers(IList<long> ids) { ChatIds = ids; }
}
public sealed class UserPrivacySettingRuleRestrictChatMembers : UserPrivacySettingRule
{
    public IList<long> ChatIds;
    public UserPrivacySettingRuleRestrictChatMembers(IList<long> ids) { ChatIds = ids; }
}
public sealed class UnknownPrivacyRule : UserPrivacySettingRule { }
public sealed class UserPrivacySettingRules
{
    public IList<UserPrivacySettingRule> Rules;
    public UserPrivacySettingRules(IList<UserPrivacySettingRule> rules) { Rules = rules; }
}
public sealed class SetUserPrivacySettingRules
{
    public UserPrivacySetting Setting;
    public UserPrivacySettingRules Rules;
    public SetUserPrivacySettingRules(UserPrivacySetting setting, UserPrivacySettingRules rules)
    {
        Setting = setting;
        Rules = rules;
    }
}

public sealed class MockProtoService
{
    public int Writes;
    public SetUserPrivacySettingRules LastRequest;
    public Task<BaseObject> SendAsync(SetUserPrivacySettingRules request)
    {
        Writes++;
        LastRequest = request;
        return Task.FromResult<BaseObject>(new Ok());
    }
}

public class P2PSettingsProbe
{
    private UserPrivacySettingRules _rules;
    private bool _saving;
    private UserPrivacySetting _inputKey;
    private UserPrivacySettingRuleAllowUsers _allowedUsers;
    private UserPrivacySettingRuleAllowChatMembers _allowedChatMembers;
    private UserPrivacySettingRuleRestrictUsers _restrictedUsers;
    private UserPrivacySettingRuleRestrictChatMembers _restrictedChatMembers;
    private PrivacyValue _selectedItem;
    public MockProtoService ProtoService = new MockProtoService();
'@ + $p2pMembers + @'
    public bool IsSendCommandEnabled()
    {
        return _rules != null && !_saving;
    }
    public void SetSavingForTest(bool saving) { _saving = saving; }
    public static P2PSettingsProbe Create(PrivacyValue selected, IList<UserPrivacySettingRule> original)
    {
        var probe = new P2PSettingsProbe();
        probe._rules = new UserPrivacySettingRules(original);
        probe._inputKey = new UserPrivacySettingAllowPeerToPeerCalls();
        probe._selectedItem = selected;
        probe._allowedUsers = new UserPrivacySettingRuleAllowUsers(new long[] { 101 });
        probe._allowedChatMembers = new UserPrivacySettingRuleAllowChatMembers(new long[] { 303 });
        probe._restrictedUsers = new UserPrivacySettingRuleRestrictUsers(new long[] { 202 });
        probe._restrictedChatMembers = new UserPrivacySettingRuleRestrictChatMembers(new long[] { 404 });
        return probe;
    }
    public static P2PSettingsProbe CreateUnloaded()
    {
        var probe = new P2PSettingsProbe();
        probe._inputKey = new UserPrivacySettingAllowPeerToPeerCalls();
        probe._selectedItem = PrivacyValue.AllowContacts;
        return probe;
    }
    public static void Run()
    {
        var commandProbe = CreateUnloaded();
        if (commandProbe.IsSendCommandEnabled()) throw new Exception("Save enabled before privacy rules loaded");
        var loaded = Create(PrivacyValue.AllowContacts, new List<UserPrivacySettingRule>());
        if (!loaded.IsSendCommandEnabled()) throw new Exception("Save unavailable after privacy rules loaded");
        loaded.SetSavingForTest(true);
        if (loaded.IsSendCommandEnabled()) throw new Exception("Save remained enabled during an active save");

        var unloaded = CreateUnloaded();
        var rejected = unloaded.SendAsync().GetAwaiter().GetResult();
        if (!(rejected is Error) || unloaded.ProtoService.Writes != 0)
            throw new Exception("Unloaded P2P privacy state attempted a write");

        var original = new List<UserPrivacySettingRule>
        {
            new UserPrivacySettingRuleAllowAll(),
            new UnknownPrivacyRule(),
            new UserPrivacySettingRuleAllowUsers(new long[] { 8 }),
            new UserPrivacySettingRuleRestrictUsers(new long[] { 9 })
        };
        var contacts = Create(PrivacyValue.AllowContacts, original);
        var saved = contacts.SendAsync().GetAwaiter().GetResult();
        if (!(saved is Ok) || contacts.ProtoService.Writes != 1)
            throw new Exception("Mock P2P rules request did not complete");
        var request = contacts.ProtoService.LastRequest;
        if (!(request.Setting is UserPrivacySettingAllowPeerToPeerCalls))
            throw new Exception("P2P page sent the wrong typed privacy setting");
        if (!(request.Rules.Rules.FirstOrDefault(x => x is UserPrivacySettingRuleAllowContacts) is UserPrivacySettingRuleAllowContacts))
            throw new Exception("Selected My Contacts value was not preserved");
        var allowedUsers = request.Rules.Rules.OfType<UserPrivacySettingRuleAllowUsers>().FirstOrDefault();
        var restrictedUsers = request.Rules.Rules.OfType<UserPrivacySettingRuleRestrictUsers>().FirstOrDefault();
        var allowedChats = request.Rules.Rules.OfType<UserPrivacySettingRuleAllowChatMembers>().FirstOrDefault();
        var restrictedChats = request.Rules.Rules.OfType<UserPrivacySettingRuleRestrictChatMembers>().FirstOrDefault();
        if (allowedUsers == null || allowedUsers.UserIds[0] != 101 || restrictedUsers == null || restrictedUsers.UserIds[0] != 202)
            throw new Exception("Selected user exception ids were not preserved");
        if (allowedChats == null || allowedChats.ChatIds[0] != 303 || restrictedChats == null || restrictedChats.ChatIds[0] != 404)
            throw new Exception("Selected chat exception ids were not preserved");
        if (!request.Rules.Rules.Any(x => x is UnknownPrivacyRule))
            throw new Exception("Unedited privacy rule was discarded");
        var baseIndex = request.Rules.Rules.ToList().FindIndex(x => x is UserPrivacySettingRuleAllowContacts);
        var newExceptionIndex = request.Rules.Rules.ToList().FindIndex(x => x is UserPrivacySettingRuleRestrictChatMembers);
        if (newExceptionIndex < 0 || newExceptionIndex > baseIndex)
            throw new Exception("New exception precedence moved after catch-all rule");

        var everyone = Create(PrivacyValue.AllowAll, new List<UserPrivacySettingRule>());
        everyone.SendAsync().GetAwaiter().GetResult();
        if (!(everyone.ProtoService.LastRequest.Rules.Rules.FirstOrDefault() is UserPrivacySettingRuleRestrictUsers)
            || everyone.ProtoService.LastRequest.Rules.Rules.Any(x => x is UserPrivacySettingRuleAllowUsers || x is UserPrivacySettingRuleAllowChatMembers))
            throw new Exception("Everybody mode did not retain only meaningful deny exceptions");
        if (!(everyone.ProtoService.LastRequest.Rules.Rules.LastOrDefault() is UserPrivacySettingRuleAllowAll))
            throw new Exception("Everybody mode catch-all rule missing");

        var nobody = Create(PrivacyValue.DisallowAll, new List<UserPrivacySettingRule>());
        nobody.SendAsync().GetAwaiter().GetResult();
        if (!(nobody.ProtoService.LastRequest.Rules.Rules.FirstOrDefault() is UserPrivacySettingRuleAllowUsers)
            || nobody.ProtoService.LastRequest.Rules.Rules.Any(x => x is UserPrivacySettingRuleRestrictUsers || x is UserPrivacySettingRuleRestrictChatMembers))
            throw new Exception("Nobody mode did not retain only meaningful allow exceptions");
        if (!(nobody.ProtoService.LastRequest.Rules.Rules.LastOrDefault() is UserPrivacySettingRuleRestrictAll))
            throw new Exception("Nobody mode catch-all rule missing");
    }
}

public sealed class P2PPageBindingProbe
{
'@ + $p2pVisibilityMembers + @'
    public static void Run()
    {
        var page = new P2PPageBindingProbe();
        if (page.ConvertAlways(PrivacyValue.AllowAll) != Visibility.Collapsed) throw new Exception("Allow-all exposed redundant Always exception");
        if (page.ConvertNever(PrivacyValue.AllowAll) != Visibility.Visible) throw new Exception("Allow-all hid Never exception");
        if (page.ConvertAlways(PrivacyValue.AllowContacts) != Visibility.Visible || page.ConvertNever(PrivacyValue.AllowContacts) != Visibility.Visible)
            throw new Exception("Contacts mode must expose both exception lists");
        if (page.ConvertAlways(PrivacyValue.DisallowAll) != Visibility.Visible || page.ConvertNever(PrivacyValue.DisallowAll) != Visibility.Collapsed)
            throw new Exception("Nobody mode exposed a redundant Never exception");
    }
}

public static class VoIPSettingsLifecycleTests
{
    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    public static void Run()
    {
        var service = new MockVoIPService();
        var vm = new VoIPSettingsProbe(service);
        var mic = new DeviceInformation("mock-usb-mic");
        var speaker = new DeviceInformation("mock-usb-speaker");
        vm.SelectedInput = mic;
        vm.SelectedOutput = speaker;
        Check(vm.SelectedInput.Id == "mock-usb-mic" && service.CurrentAudioInput == "mock-usb-mic", "Input device id was not preserved");
        Check(vm.SelectedOutput.Id == "mock-usb-speaker" && service.CurrentAudioOutput == "mock-usb-speaker", "Output device id was not preserved");
        Check(service.InputDeviceWrites == 1 && service.OutputDeviceWrites == 1, "Device selection did not update its mock service exactly once");

        vm.SelectedInput = new DeviceInformation("mock-usb-mic");
        vm.SelectedOutput = new DeviceInformation("mock-usb-speaker");
        Check(service.InputDeviceWrites == 1 && service.OutputDeviceWrites == 1, "Equivalent device selection bypassed id guard");
        vm.SelectedInput = null;
        vm.SelectedOutput = null;
        Check(service.CurrentAudioInput == "default" && service.CurrentAudioOutput == "default", "Null device selection did not preserve default-device fallback");

        vm.InputVolume = 0.375f;
        vm.OutputVolume = 0.625f;
        Check(Math.Abs(service.CurrentVolumeInput - 0.375f) < 0.00001f, "Input volume type/value changed");
        Check(Math.Abs(service.CurrentVolumeOutput - 0.625f) < 0.00001f, "Output volume type/value changed");
        Check(service.InputVolumeWrites == 1 && service.OutputVolumeWrites == 1, "Volume setters did not update their mock service exactly once");
        vm.InputVolume = 0.375f;
        vm.OutputVolume = 0.625f;
        Check(service.InputVolumeWrites == 1 && service.OutputVolumeWrites == 1, "Equal volume assignment bypassed change guard");

        var page = new VoIPPageBindingProbe(vm);
        Check(Math.Abs(page.ToPercent(vm.InputVolume) - 37.5d) < 0.00001d, "Input slider percent conversion changed");
        Check(Math.Abs(page.ToPercent(vm.OutputVolume) - 62.5d) < 0.00001d, "Output slider percent conversion changed");
        page.SetInputPercent(42.5d);
        page.SetOutputPercent(57.5d);
        Check(Math.Abs(vm.InputVolume - 0.425f) < 0.00001f && Math.Abs(service.CurrentVolumeInput - 0.425f) < 0.00001f, "Input slider BindBack lost typed fraction");
        Check(Math.Abs(vm.OutputVolume - 0.575f) < 0.00001f && Math.Abs(service.CurrentVolumeOutput - 0.575f) < 0.00001f, "Output slider BindBack lost typed fraction");
    }
}
'@

Assert-Contains $voipVm 'if (_selectedInput?.Id != value?.Id)' 'VoIP input selection guard changed.'
Assert-Contains $voipVm 'if (_selectedOutput?.Id != value?.Id)' 'VoIP output selection guard changed.'
Assert-Contains $voipVm 'if (_inputVolume != value)' 'VoIP input volume change guard changed.'
Assert-Contains $voipVm 'if (_outputVolume != value)' 'VoIP output volume change guard changed.'
Assert-Contains $voipVm 'DeviceInformation.FindAllAsync(MediaDevice.GetAudioCaptureSelector())' 'VoIP capture enumeration source changed.'
Assert-Contains $voipVm 'DeviceInformation.FindAllAsync(MediaDevice.GetAudioRenderSelector())' 'VoIP render enumeration source changed.'
Assert-Contains $voipXaml 'SelectedItem="{x:Bind ViewModel.SelectedInput, Mode=TwoWay}"' 'Input device selection binding missing.'
Assert-Contains $voipXaml 'SelectedItem="{x:Bind ViewModel.SelectedOutput, Mode=TwoWay}"' 'Output device selection binding missing.'
Assert-Contains $voipXaml 'BindBack=ConvertVolumeInput' 'Input volume slider back-binding missing.'
Assert-Contains $voipXaml 'BindBack=ConvertVolumeOutput' 'Output volume slider back-binding missing.'

Assert-Contains $p2pVm 'new UserPrivacySettingAllowPeerToPeerCalls()' 'P2P viewmodel no longer selects the P2P-specific privacy key.'
Assert-Contains $privacyBase 'SendCommand = new RelayCommand(SendExecute, () => _rules != null && !_saving);' 'P2P save command loading/in-flight guard changed.'
Assert-Contains $privacyBase 'AlwaysCommand = new RelayCommand(AlwaysExecute);' 'P2P Always command is not created.'
Assert-Contains $privacyBase 'NeverCommand = new RelayCommand(NeverExecute);' 'P2P Never command is not created.'
Assert-Contains $privacyBase 'if (_rules == null || _saving) return;' 'P2P save execution guard changed.'
Assert-Contains $privacyBase 'if (_allowedUsers == null ||' 'Always exception loading guard changed.'
Assert-Contains $privacyBase 'if (_restrictedUsers == null ||' 'Never exception loading guard changed.'
Assert-Contains $p2pXaml 'Command="{x:Bind ViewModel.SendCommand}"' 'P2P page save command is not wired.'
Assert-Contains $p2pXaml 'Command="{x:Bind ViewModel.AlwaysCommand}"' 'P2P Always command is not wired.'
Assert-Contains $p2pXaml 'Command="{x:Bind ViewModel.NeverCommand}"' 'P2P Never command is not wired.'
Assert-Contains $p2pXaml 'Value="{x:Bind ViewModel.SelectedItem, Mode=TwoWay}"' 'P2P typed selection binding missing.'
Assert-Contains $advancedPage 'Frame.Navigate(typeof(SettingsVoIPPage));' 'Advanced settings VoIP route changed.'
Assert-Contains $privacyPage 'Frame.Navigate(typeof(SettingsPrivacyAllowCallsPage));' 'Privacy calls route changed.'
Assert-Contains $callsPage 'Frame.Navigate(typeof(SettingsPrivacyAllowP2PCallsPage));' 'Calls to P2P route changed.'
Assert-Contains $privacyBase 'if (response is Ok) NavigationService.GoBack();' 'P2P successful-save navigation changed.'

Add-Type -TypeDefinition $harness -Language CSharp
[VoIPSettingsLifecycleTests]::Run()
[P2PSettingsProbe]::Run()
[P2PPageBindingProbe]::Run()

'PASS: production VoIP property/slider methods preserve mock device ids and float values with change guards; P2P request methods preserve typed setting and exceptions, reject unloaded state, gate save/exception commands, and retain route/bindings. No device discovery, VoIP calls, local settings, dialogs, or account requests were executed.'
