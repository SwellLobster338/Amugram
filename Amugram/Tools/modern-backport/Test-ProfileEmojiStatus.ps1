$ErrorActionPreference = 'Stop'

$app = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$popupPath = Join-Path $app 'Views/Popups/ProfileEmojiStatusPopup.cs'
$viewModelPath = Join-Path $app 'ViewModels/SettingsViewModel.cs'
$settingsPagePath = Join-Path $app 'Views/SettingsPage.xaml.cs'
$settingsXamlPath = Join-Path $app 'Views/SettingsPage.xaml'
$projectPath = Join-Path $app 'Amugram.csproj'
$popup = [IO.File]::ReadAllText($popupPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$settingsPage = [IO.File]::ReadAllText($settingsPagePath)
$settingsXaml = [IO.File]::ReadAllText($settingsXamlPath)

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Extract-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $body = $source.IndexOf('{', $start)
    $depth = 0
    for ($i = $body; $i -lt $source.Length; ++$i) {
        if ($source[$i] -eq '{') { ++$depth }
        if ($source[$i] -eq '}' -and --$depth -eq 0) {
            return $source.Substring($start, $i - $start + 1)
        }
    }
    throw "Unbalanced method: $signature"
}

$addStatuses = Extract-Method $popup 'private static void AddStatuses('
$applyStatus = Extract-Method $popup 'private async Task ApplyStatusAsync(EmojiStatus status)'
$selectionEnabled = Extract-Method $popup 'private void SetSelectionEnabled(bool enabled)'
$clearClick = Extract-Method $popup 'private async void Clear_Click('

Require ($popup.Contains('new GetDefaultEmojiStatuses()') -and $popup.Contains('new GetRecentEmojiStatuses()')) 'Picker must load server-provided default and recent statuses.'
Require ($popup.Contains('CustomEmojiInlineHelper.GetEmojiStatusCustomEmojiId') -and $popup.Contains('CustomEmojiInlineHelper.UpdateEmojiStatus')) 'Picker must retain custom-emoji identity and render using the existing custom emoji helper.'
Require ($clearClick -match 'ApplyStatusAsync\(null\)') 'Clear status must use the official SetEmojiStatus(null) path.'
Require ($applyStatus.Contains('response is Error error') -and $applyStatus.Contains('error.Message') -and $applyStatus.Contains('Strings.Resources.UnknownError')) 'Server errors and unexpected results must remain visible to the user.'
Require ($applyStatus.Contains('catch (Exception ex)') -and $applyStatus.Contains('ex.Message')) 'Transport exceptions must not close the picker silently.'
Require ($popup.Contains('Loaded += OnLoaded') -and $popup.Contains('Loaded -= OnLoaded')) 'Popup status loading must be attached once and detached when opened.'
Require ($popup.Contains('await LoadStatusesAsync()')) 'The one-shot load handler must start the status load.'
Require ($popup.Contains('new MobileStackPanel { ItemSpacing = 8 }') -and $popup -notmatch 'new StackPanel\s*\{\s*Spacing\s*=') 'Popup layout must avoid StackPanel.Spacing, which is unavailable on Windows 10 Mobile 15063.'
Require ($settingsPage.Contains('if (dialog.WasApplied)') -and $settingsPage.Contains('await ViewModel.RefreshAccountAsync()')) 'Account profile UI must refresh only after a successful status update.'
Require ($settingsXaml.Contains('Click="EmojiStatus_Click"')) 'Settings must expose the emoji status picker entry point.'
Require ($viewModel.Contains('return ProtoService.SendAsync(new SetEmojiStatus(emojiStatus));')) 'Status changes must use TDLib SetEmojiStatus.'

[xml]$project = Get-Content -LiteralPath $projectPath
$compile = @($project.Project.ItemGroup.Compile | Where-Object Include -eq 'Views\Popups\ProfileEmojiStatusPopup.cs')
Require ($compile.Count -eq 1) 'ProfileEmojiStatusPopup.cs must be compiled exactly once.'

foreach ($locale in @('en', 'ru')) {
    $resourcePath = Join-Path $app "Strings/$locale/Resources.resw"
    [xml]$resources = Get-Content -LiteralPath $resourcePath
    $names = @($resources.root.data | ForEach-Object { $_.name })
    foreach ($key in @('Emoji', 'Delete', 'Cancel', 'UnknownError', 'NoEmojiFound')) {
        Require ($names -contains $key) "Missing $key in $locale resources."
    }
}

$api = & (Join-Path $PSScriptRoot 'Inspect-TdApi.ps1') '^(GetDefaultEmojiStatuses|GetRecentEmojiStatuses|EmojiStatuses|EmojiStatus|EmojiStatusTypeCustomEmoji|SetEmojiStatus)$'
foreach ($signature in @(
    'GetDefaultEmojiStatuses properties:',
    'GetRecentEmojiStatuses properties:',
    'EmojiStatuses properties: EmojiStatusesValue',
    'EmojiStatus properties: ExpirationDate,Type ctor: type,expirationDate;',
    'EmojiStatusTypeCustomEmoji properties: CustomEmojiId',
    'SetEmojiStatus properties: EmojiStatus ctor: emojiStatus;'
)) {
    Require (($api -join "`n").Contains($signature)) "Installed ARM32 TDLib WinMD does not expose expected signature: $signature"
}

$stubs = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
public enum Visibility { Visible, Collapsed }
public class Button { public bool IsEnabled; }
public class TextBlock { public Visibility Visibility; public string Text; }
public class ProgressRing { public bool IsActive; public Visibility Visibility; }
public class BaseObject { }
public class Ok : BaseObject { }
public class Error : BaseObject { public string Message; public Error(string m){Message=m;} }
public class EmojiStatusType { }
public class EmojiStatusTypeCustomEmoji : EmojiStatusType { public long CustomEmojiId; public EmojiStatusTypeCustomEmoji(long id){CustomEmojiId=id;} }
public class EmojiStatusTypeUpgradedGift : EmojiStatusType { public long ModelCustomEmojiId; public EmojiStatusTypeUpgradedGift(long id){ModelCustomEmojiId=id;} }
public class EmojiStatus { public EmojiStatusType Type; public int ExpirationDate; public EmojiStatus(EmojiStatusType t,int e=0){Type=t;ExpirationDate=e;} }
public class SettingsViewModel {
 public List<EmojiStatus> Sent=new List<EmojiStatus>();
 public Func<EmojiStatus,Task<BaseObject>> Responder;
 public Task<BaseObject> SetEmojiStatusAsync(EmojiStatus status){Sent.Add(status);return Responder(status);}
}
public static class Strings { public static class Resources { public static string UnknownError=>"unknown"; } }
public sealed class StatusOwner { public EmojiStatus EmojiStatus; public StatusOwner(EmojiStatus status){EmojiStatus=status;} }
public static class CustomEmojiInlineHelper {
 public static long GetEmojiStatusCustomEmojiId(object owner){
  var status=(owner as StatusOwner)?.EmojiStatus;
  if(status?.Type is EmojiStatusTypeCustomEmoji custom)return custom.CustomEmojiId;
  if(status?.Type is EmojiStatusTypeUpgradedGift gift)return gift.ModelCustomEmojiId;
  return 0;
 }
}
'@
$probePrefix = @'
public class ProfileEmojiStatusProbe {
 private readonly SettingsViewModel _viewModel;
 private readonly ProgressRing _progress=new ProgressRing();
 private readonly TextBlock _error=new TextBlock();
 private readonly Button _clear=new Button();
 private readonly List<Button> _statusButtons=new List<Button>{new Button()};
 private bool _busy;
 public bool WasApplied { get; private set; }
 public bool IsHidden { get; private set; }
 public ProfileEmojiStatusProbe(SettingsViewModel viewModel){_viewModel=viewModel;}
 public Task ApplyAsync(EmojiStatus status)=>ApplyStatusAsync(status);
 public void Add(IList<EmojiStatus> source,IList<EmojiStatus> target,ISet<string> seen,long now)=>AddStatuses(source,target,seen,now);
 public string ErrorText=>_error.Text;
 public Visibility ErrorVisibility=>_error.Visibility;
 public Visibility ProgressVisibility=>_progress.Visibility;
 public bool Busy=>_busy;
 public bool ClearEnabled=>_clear.IsEnabled;
 public bool ItemEnabled=>_statusButtons[0].IsEnabled;
 public int HideCount;
 private void Hide(){IsHidden=true;HideCount++;}
'@
$probeSource = $stubs + $probePrefix + $addStatuses + "`n" + $selectionEnabled + "`n" + $applyStatus + "`n}"
$checks = @'
public static class ProfileEmojiStatusProbeTests {
 static void Check(bool value,string message){if(!value)throw new System.Exception(message);}
 static EmojiStatus Custom(long id,int expiration=0)=>new EmojiStatus(new EmojiStatusTypeCustomEmoji(id),expiration);
 public static void Run(){RunAsync().GetAwaiter().GetResult();}
 static async Task RunAsync(){
  long now=10000;
  var probe=new ProfileEmojiStatusProbe(new SettingsViewModel());
  var target=new List<EmojiStatus>();var seen=new HashSet<string>();
  probe.Add(new List<EmojiStatus>{Custom(11),Custom(12,(int)now-1),new EmojiStatus(null),Custom(0)},target,seen,now);
  probe.Add(new List<EmojiStatus>{Custom(11),Custom(13),new EmojiStatus(new EmojiStatusTypeUpgradedGift(14))},target,seen,now);
  Check(target.Count==3,"Default/recent statuses must filter expired, invalid, and duplicate custom emoji while keeping gift model emoji.");
  Check(CustomEmojiInlineHelper.GetEmojiStatusCustomEmojiId(new StatusOwner(target[2]))==14,"Upgraded gift status did not retain its custom emoji ID.");

  var selected=Custom(21);
  var successModel=new SettingsViewModel{Responder=s=>Task.FromResult<BaseObject>(new Ok())};
  var success=new ProfileEmojiStatusProbe(successModel);await success.ApplyAsync(selected);
  Check(successModel.Sent.Count==1&&Object.ReferenceEquals(successModel.Sent[0],selected),"Selected TDLib status was not sent unchanged.");
  Check(success.WasApplied&&success.IsHidden&&success.HideCount==1,"Successful status update must close the popup and mark applied.");
  Check(!success.Busy&&success.ProgressVisibility==Visibility.Collapsed&&success.ItemEnabled,"Successful request did not restore controls/lifecycle state.");

  var errorModel=new SettingsViewModel{Responder=s=>Task.FromResult<BaseObject>(new Error("SERVER_REJECTED"))};
  var error=new ProfileEmojiStatusProbe(errorModel);await error.ApplyAsync(selected);
  Check(!error.WasApplied&&!error.IsHidden&&error.ErrorVisibility==Visibility.Visible&&error.ErrorText=="SERVER_REJECTED","Server rejection must remain visible and keep the picker open.");
  Check(!error.Busy&&error.ProgressVisibility==Visibility.Collapsed&&error.ItemEnabled&&error.ClearEnabled,"Server error left controls disabled or busy.");

  var clearModel=new SettingsViewModel{Responder=s=>Task.FromResult<BaseObject>(new Ok())};
  var clear=new ProfileEmojiStatusProbe(clearModel);await clear.ApplyAsync(null);
  Check(clearModel.Sent.Count==1&&clearModel.Sent[0]==null&&clear.WasApplied,"Clear must send SetEmojiStatus(null) and apply only after Ok.");

  var exceptionModel=new SettingsViewModel{Responder=s=>Task.FromException<BaseObject>(new InvalidOperationException("NETWORK_DOWN"))};
  var exception=new ProfileEmojiStatusProbe(exceptionModel);await exception.ApplyAsync(selected);
  Check(!exception.WasApplied&&!exception.IsHidden&&exception.ErrorVisibility==Visibility.Visible&&exception.ErrorText=="NETWORK_DOWN","Transport exceptions must be shown without closing the picker.");
  Check(!exception.Busy&&exception.ProgressVisibility==Visibility.Collapsed&&exception.ItemEnabled,"Transport error left popup busy or disabled.");

  var pending=new TaskCompletionSource<BaseObject>();var calls=0;
  var pendingModel=new SettingsViewModel{Responder=s=>{calls++;return pending.Task;}};
  var guarded=new ProfileEmojiStatusProbe(pendingModel);var first=guarded.ApplyAsync(selected);var second=guarded.ApplyAsync(Custom(22));
  await second;Check(calls==1,"Concurrent taps issued duplicate status changes.");
  pending.SetResult(new Ok());await first;
  Check(guarded.WasApplied&&!guarded.Busy,"Pending status completion did not restore busy state.");
 }
}
'@
Add-Type -TypeDefinition ($probeSource + $checks)
[ProfileEmojiStatusProbeTests]::Run()

'PASS: emoji-status default/recent/custom-emoji handling, expiry/deduplication, SetEmojiStatus success/errors/clear, busy guard, lifecycle refresh, localization and ARM32 WinMD signatures.'
