$ErrorActionPreference = 'Stop'

$appRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$pagePath = Join-Path $appRoot 'Views/Channels/ChannelCreateStep2Page.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Channels/ChannelCreateStep2Page.xaml.cs'
$step1ViewModelPath = Join-Path $appRoot 'ViewModels/Channels/ChannelCreateStep1ViewModel.cs'
$step2ViewModelPath = Join-Path $appRoot 'ViewModels/Channels/ChannelCreateStep2ViewModel.cs'
$baseViewModelPath = Join-Path $appRoot 'ViewModels/Supergroups/SupergroupEditViewModelBase.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

$pageText = [IO.File]::ReadAllText($pagePath)
$page = [xml]$pageText
$pageCode = [IO.File]::ReadAllText($pageCodePath)
$step1ViewModel = [IO.File]::ReadAllText($step1ViewModelPath)
$step2ViewModel = [IO.File]::ReadAllText($step2ViewModelPath)
$baseViewModel = [IO.File]::ReadAllText($baseViewModelPath)
$tokensText = [IO.File]::ReadAllText($tokensPath)
$appXamlText = [IO.File]::ReadAllText($appXamlPath)
$projectText = [IO.File]::ReadAllText($projectPath)

function Require([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
}

function Require-Contains([string]$source, [string]$needle, [string]$message) {
    Require $source.Contains($needle) $message
}

function Read-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Method body is missing: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Method body is unbalanced: $signature" }
    return $source.Substring($start, $index - $start)
}

Require ($page.DocumentElement.LocalName -eq 'HostedPage') 'ChannelCreateStep2 must retain HostedPage navigation and system Back integration.'
Require ($page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Channels.ChannelCreateStep2Page') 'Channel step two XAML class changed.'
Require (!$pageText.Contains('Microsoft.UI.Xaml') -and !$pageText.Contains('muxc:')) 'Step two introduced a WinUI-only dependency.'

# The first step reaches this runtime page with the newly created chat ID. The
# shared edit base consumes the long parameter and dispatches actual state to
# this page's delegate.
$createChannel = Read-Method $step1ViewModel 'private async Task CreateChannelAsync()'
Require-Contains $createChannel 'response is Chat chat' 'Step one must only route after receiving the created Chat.'
Require-Contains $createChannel 'NavigationService.Navigate(typeof(ChannelCreateStep2Page), chat.Id)' 'Successful step one no longer opens step two with the created chat ID.'
$navigate = $createChannel.IndexOf('NavigationService.Navigate(typeof(ChannelCreateStep2Page), chat.Id)', [StringComparison]::Ordinal)
$created = $createChannel.IndexOf('_didCreate = true;', [StringComparison]::Ordinal)
Require ($created -ge 0 -and $created -lt $navigate) 'Step two route must follow the successful create response.'
Require-Contains $pageCode 'TLContainer.Current.Resolve<ChannelCreateStep2ViewModel, ISupergroupEditDelegate>(this)' 'Step two must resolve its edit delegate at runtime.'
Require-Contains $pageCode 'class ChannelCreateStep2Page : HostedPage' 'Step two must preserve its native hosted page and system Back route.'
Require (!$pageCode.Contains('OnBackRequested(')) 'Step two must not replace the host system Back behavior with a custom route.'
Require-Contains $baseViewModel 'var chatId = (long)parameter;' 'Step two base route must continue consuming the first step chat ID.'
Require-Contains $baseViewModel 'Chat = ProtoService.GetChat(chatId);' 'Step two base route must resolve the chat passed by step one.'
Require-Contains $baseViewModel 'Delegate?.UpdateSupergroup(chat, item);' 'Resolved supergroup state must update the visible channel type and link descriptions.'
Require-Contains $pageCode 'observable.Throttle(TimeSpan.FromMilliseconds(Constants.TypingTimeout))' 'Username availability checks must remain throttled while typing.'
Require-Contains $pageCode 'ViewModel.UpdateIsValid(Username.Value)' 'Username validation must remain in the input lifecycle.'
Require-Contains $pageCode 'ViewModel.CheckAvailability(Username.Value)' 'Username availability must remain connected to the existing view model.'
Require-Contains $pageCode 'ViewModel.RevokeLinkCommand.Execute(e.ClickedItem)' 'The public-limit recovery list must retain its revoke command route.'
$revoke = Read-Method $baseViewModel 'private async void RevokeLinkExecute('
Require-Contains $revoke 'dialog.ShowQueuedAsync()' 'Revoking an existing public link must retain its confirmation dialog.'
Require-Contains $revoke 'confirm == ContentDialogResult.Primary' 'Revoking an existing public link must still require explicit confirmation.'
Require-Contains $revoke 'new SetSupergroupUsername(supergroup.Id, string.Empty)' 'The recovery action must keep its existing username-release request.'

# Preserve the workflow header, option state, public link checks, private link,
# and limit-recovery list contracts while verifying mobile composition.
$requiredBindings = @(
    'Command="{x:Bind ViewModel.SendCommand}"',
    'Footer="{x:Bind ConvertFooter(ViewModel.IsPublic), Mode=OneWay}"',
    'IsChecked="{x:Bind ViewModel.IsPublic, Mode=TwoWay}"',
    'IsChecked="{x:Bind ViewModel.IsPublic, Mode=OneWay, Converter={StaticResource BooleanNegationConverter}}"',
    'Visibility="{x:Bind ViewModel.IsPublic, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}}"',
    'Visibility="{x:Bind ViewModel.IsPublic, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}, ConverterParameter=invert}"',
    'Visibility="{x:Bind ViewModel.HasTooMuchUsernames, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}, ConverterParameter=invert}"',
    'Visibility="{x:Bind ViewModel.HasTooMuchUsernames, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter}}"',
    'Value="{x:Bind ViewModel.Username, Mode=TwoWay}"',
    'Text="{x:Bind ConvertAvailable(ViewModel.Username), Mode=OneWay}"',
    'Visibility="{x:Bind ViewModel.IsAvailable, Mode=OneWay}"',
    'Visibility="{x:Bind ViewModel.IsLoading, Mode=OneWay}"',
    'Visibility="{x:Bind ViewModel.ErrorMessage, Converter={StaticResource NullToVisibilityConverter}, Mode=OneWay}"',
    'Text="{x:Bind ViewModel.ErrorMessage, Mode=OneWay}"',
    'ItemsSource="{x:Bind ViewModel.AdminedPublicChannels}"',
    'Text="{x:Bind ViewModel.InviteLink, Mode=OneWay}"',
    'IsReadOnly="True"'
)
foreach ($binding in $requiredBindings) {
    Require-Contains $pageText $binding "Step two lost a binding or state contract: $binding"
}
foreach ($name in @('Header','Subheader','Public','Private','PageScrollViewer','UsernameHelp','Username','AdminedPublicChannels','PrivateLinkHelp')) {
    $ns = [System.Xml.XmlNamespaceManager]::new($page.NameTable)
    $ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
    Require ($null -ne $page.SelectSingleNode("//*[@x:Name='$name']", $ns)) "Expected step two XAML element '$name' is missing."
}
Require-Contains $pageText 'ItemClick="ListView_ItemClick"' 'Admined public-channel revocation route disappeared.'
Require-Contains $pageText 'ContainerContentChanging="OnContainerContentChanging"' 'Admined public-channel row recycling callback disappeared.'
Require-Contains $pageText 'SelectionMode="None"' 'Admined public-channel list interaction changed.'
Require-Contains $pageCode 'ChannelCreateStep2ViewModel' 'Step two VM is no longer resolved by the runtime page.'
Require-Contains $pageText 'Command="{x:Bind ViewModel.SendCommand}"' 'Continue action is no longer wired to the existing send command.'

$list = $page.SelectSingleNode("//*[local-name()='TableListView' and @*[local-name()='Name']='AdminedPublicChannels']")
Require ($null -ne $list) 'The public-limit recovery list is missing.'
Require ($list.ParentNode.LocalName -eq 'Grid') 'The public channel list must remain outside the form ScrollViewer to retain its own virtualized viewport.'
Require ($pageText.Contains('VerticalScrollMode="Auto"') -and $pageText.Contains('HorizontalScrollMode="Disabled"')) 'The public link form must scroll vertically on a phone without horizontal drift.'
Require ($pageText.Contains('BringIntoViewOnFocusChange="True"')) 'Focused username input must remain visible while the soft keyboard is open.'
Require ($pageText.Contains('MinHeight="{StaticResource AmugramMobileRowMinimum}"')) 'Visibility choices and channel rows must keep mobile-sized targets.'
Require ($pageText.Contains('MinHeight="{StaticResource AmugramMobileTouchPreferred}"')) 'Username input must keep a touch-sized height.'
Require ($pageText.Contains('TextWrapping="Wrap"')) 'Long localized channel/type/link text must not be clipped to a single line.'
Require ($pageText.Contains('ItemsPanelCornerRadius="{StaticResource AmugramMobileRadiusCard}"')) 'The admined channel list must retain the mobile card surface.'
Require (!$pageText.Contains('<ItemsPanelTemplate>')) 'The public-channel list must keep its default virtualizing panel.'

# The recycled row has three child slots used by code-behind: avatar, title,
# subtitle. Verify the added separator stays after them.
$rowTemplate = $null
foreach ($template in $page.SelectNodes("//*[local-name()='DataTemplate']")) {
    $candidate = $template.SelectSingleNode("./*[local-name()='Grid']")
    if ($null -ne $candidate -and $null -ne $candidate.SelectSingleNode("./*[local-name()='ProfilePicture']")) {
        $rowTemplate = $candidate
        break
    }
}
Require ($null -ne $rowTemplate) 'Admined channel row template is missing.'
$rowChildren = @($rowTemplate.ChildNodes | Where-Object { $_.NodeType -eq [System.Xml.XmlNodeType]::Element -and $_.LocalName -notin @('Grid.RowDefinitions','Grid.ColumnDefinitions') })
$expected = @('ProfilePicture','TextBlock','TextBlock','Rectangle')
Require ($rowChildren.Count -eq $expected.Count) 'Recycled row child count changed; inspect code-behind indexes.'
for ($i = 0; $i -lt $expected.Count; $i++) {
    Require ($rowChildren[$i].LocalName -eq $expected[$i]) "Recycled row child $i must remain $($expected[$i])."
}
$recycle = Read-Method $pageCode 'private void OnContainerContentChanging('
Require-Contains $recycle 'content.Children[0] as ProfilePicture' 'Recycled avatar binding changed.'
Require-Contains $recycle 'content.Children[1] as TextBlock' 'Recycled channel title binding changed.'
Require-Contains $recycle 'content.Children[2] as TextBlock' 'Recycled username subtitle binding changed.'
Require-Contains $recycle 'args.RegisterUpdateCallback(OnContainerContentChanging)' 'Phased row binding no longer resumes after recycling.'

# Verify current localized custom resource references and shared design token
# closure. Do not generate or alter new resources in this page-only scope.
$tokenNames = [regex]::Matches($pageText, '\{(?:StaticResource|ThemeResource) (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $tokenNames) {
    Require ($tokensText.Contains("x:Key=`"$token`"")) "Mobile token '$token' is not defined in the shared dictionary."
}
Require-Contains $appXamlText 'Themes/AmugramMobileTokens.xaml' 'The shared mobile token dictionary must be merged into runtime application resources.'
$languages = @(
    @{ Name = 'RU'; Path = Join-Path $appRoot 'Strings/ru/Resources.resw' },
    @{ Name = 'EN'; Path = Join-Path $appRoot 'Strings/en/Resources.resw' }
)
foreach ($language in $languages) {
    $resources = [xml][IO.File]::ReadAllText($language.Path)
    foreach ($resource in [regex]::Matches($pageText, '\{CustomResource ([A-Za-z0-9_.]+)\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique) {
        Require ($null -ne $resources.SelectSingleNode("/root/data[@name='$resource']")) "$($language.Name) resource '$resource' is missing."
    }
}
$project = [xml]$projectText
$minVersion = $project.SelectSingleNode("//*[local-name()='TargetPlatformMinVersion']")
Require ($null -ne $minVersion -and [version]$minVersion.InnerText -ge [version]'10.0.15063.0') 'Application API floor must remain compatible with Windows 10 Mobile 15063.'
Require-Contains $projectText '<Page Include="Views\Channels\ChannelCreateStep2Page.xaml">' 'Step two XAML must remain included in the application.'
Require-Contains $projectText '<Compile Include="Views\Channels\ChannelCreateStep2Page.xaml.cs">' 'Step two code-behind must remain included in the application.'

# Compile the exact production SendExecute method with a mocked TDLib and
# navigation service. This checks Continue/state/return behavior without any
# real service or account operation.
$sendExecute = Read-Method $step2ViewModel 'protected override async void SendExecute()'
$fixture = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Windows.UI.Xaml.Navigation;
namespace Windows.UI.Xaml.Navigation { public enum NavigationMode { New } }
namespace Telegram.Td.Api {
 public enum ErrorType { CHANNELS_ADMIN_PUBLIC_TOO_MUCH, OTHER }
 public class Error { public ErrorType Type;public Error(ErrorType type){Type=type;}public bool TypeEquals(ErrorType type){return Type==type;} }
 public class ChatTypeSupergroup { public long SupergroupId;public bool IsChannel;public ChatTypeSupergroup(long id,bool channel){SupergroupId=id;IsChannel=channel;} }
 public class Chat { public long Id;public object Type;public Chat(long id,object type){Id=id;Type=type;} }
 public class Supergroup { public long Id;private string _username;public Supergroup(long id,string username){Id=id;_username=username;}public string GetActiveUsername(){return _username;} }
 public class SetSupergroupUsername { public long SupergroupId;public string Username;public SetSupergroupUsername(long id,string username){SupergroupId=id;Username=username;} }
}
public sealed class MockNavigationService {
 public int NavigateCalls,BackCalls,BackIndex;public bool BackAnimate;public Telegram.Td.Api.Chat NavigatedChat;
 public void NavigateToChat(Telegram.Td.Api.Chat chat){NavigateCalls++;NavigatedChat=chat;}
 public void GoBackAt(int index,bool animate){BackCalls++;BackIndex=index;BackAnimate=animate;}
}
public sealed class MockProtoService {
 public readonly List<Telegram.Td.Api.SetSupergroupUsername> Requests=new List<Telegram.Td.Api.SetSupergroupUsername>();
 public Telegram.Td.Api.Supergroup Item;public object FullInfo=new object();public Func<Telegram.Td.Api.SetSupergroupUsername,Task<object>> Respond;
 public Telegram.Td.Api.Supergroup GetSupergroup(long id){return Item;}
 public object GetSupergroupFull(long id){return FullInfo;}
 public Task<object> SendAsync(Telegram.Td.Api.SetSupergroupUsername request){Requests.Add(request);return Respond(request);}
}
public abstract class MockSupergroupEditViewModelBase { protected abstract void SendExecute(); }
public sealed class ChannelCreateStep2SendHarness : MockSupergroupEditViewModelBase {
 public Telegram.Td.Api.Chat _chat;private bool _isPublic;private string _username;public bool HasTooMuchUsernames;public int LoadAdminedPublicChannelsCalls;
 public MockProtoService ProtoService;public MockNavigationService NavigationService=new MockNavigationService();
 public ChannelCreateStep2SendHarness(MockProtoService service,Telegram.Td.Api.Chat chat,bool isPublic,string username){ProtoService=service;_chat=chat;_isPublic=isPublic;_username=username;}
 public void Invoke(){SendExecute();}
 public void LoadAdminedPublicChannels(){LoadAdminedPublicChannelsCalls++;}
'@ + $sendExecute + @'
}
public static class ChannelCreateStep2SendRegression {
 private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 private static bool Wait(Func<bool> predicate){return System.Threading.SpinWait.SpinUntil(predicate,3000);}
 private static Telegram.Td.Api.Chat Chat(long id){return new Telegram.Td.Api.Chat(id,new Telegram.Td.Api.ChatTypeSupergroup(id+100,false));}
 public static async Task Run(){
  var chat=Chat(10);var proto=new MockProtoService{Item=new Telegram.Td.Api.Supergroup(110,""),Respond=request=>Task.FromResult<object>(new object())};
  var vm=new ChannelCreateStep2SendHarness(proto,chat,true,"  news_room  ");vm.Invoke();
  Check(Wait(()=>vm.NavigationService.NavigateCalls==1),"Public Continue did not return to the created chat");
  Check(proto.Requests.Count==1&&proto.Requests[0].SupergroupId==110&&proto.Requests[0].Username=="news_room","Public Continue did not trim and update the username");
  Check(vm.NavigationService.BackCalls==1&&vm.NavigationService.BackIndex==0&&!vm.NavigationService.BackAnimate&&Object.ReferenceEquals(vm.NavigationService.NavigatedChat,chat),"Public Continue did not restore the expected chat/back route");

  var privateChat=Chat(20);var privateProto=new MockProtoService{Item=new Telegram.Td.Api.Supergroup(120,"old_name"),Respond=request=>Task.FromResult<object>(new object())};
  var privateVm=new ChannelCreateStep2SendHarness(privateProto,privateChat,false,"old_name");privateVm.Invoke();
  Check(Wait(()=>privateVm.NavigationService.NavigateCalls==1),"Private Continue did not return to the created chat");
  Check(privateProto.Requests.Count==1&&privateProto.Requests[0].Username==string.Empty,"Private channel did not clear its public username");

  var sameChat=Chat(30);var sameProto=new MockProtoService{Item=new Telegram.Td.Api.Supergroup(130,"same_name"),Respond=request=>Task.FromResult<object>(new object())};
  var sameVm=new ChannelCreateStep2SendHarness(sameProto,sameChat,true," same_name ");sameVm.Invoke();
  Check(Wait(()=>sameVm.NavigationService.NavigateCalls==1)&&sameProto.Requests.Count==0,"Unchanged normalized username should skip TDLib update and continue");

  var limitChat=Chat(40);var limitProto=new MockProtoService{Item=new Telegram.Td.Api.Supergroup(140,""),Respond=request=>Task.FromResult<object>(new Telegram.Td.Api.Error(Telegram.Td.Api.ErrorType.CHANNELS_ADMIN_PUBLIC_TOO_MUCH))};
  var limitVm=new ChannelCreateStep2SendHarness(limitProto,limitChat,true,"new_name");limitVm.Invoke();
  Check(Wait(()=>limitVm.LoadAdminedPublicChannelsCalls==1),"Public username limit must load eligible channels for recovery");
  Check(limitVm.HasTooMuchUsernames&&limitVm.NavigationService.NavigateCalls==0&&limitVm.NavigationService.BackCalls==0,"Limit error must remain on step two and expose recovery state");

  var errorChat=Chat(50);var errorProto=new MockProtoService{Item=new Telegram.Td.Api.Supergroup(150,""),Respond=request=>Task.FromResult<object>(new Telegram.Td.Api.Error(Telegram.Td.Api.ErrorType.OTHER))};
  var errorVm=new ChannelCreateStep2SendHarness(errorProto,errorChat,true,"new_name");errorVm.Invoke();
  Check(errorProto.Requests.Count==1&&errorVm.NavigationService.NavigateCalls==0&&!errorVm.HasTooMuchUsernames,"Other TDLib errors must not navigate or show the public-limit state");

  var noChatProto=new MockProtoService{Item=new Telegram.Td.Api.Supergroup(160,""),Respond=request=>Task.FromResult<object>(new object())};
  var noChatVm=new ChannelCreateStep2SendHarness(noChatProto,null,true,"new_name");noChatVm.Invoke();
  Check(noChatProto.Requests.Count==0&&noChatVm.NavigationService.NavigateCalls==0,"Missing route chat must fail without a TDLib write");

  var noCacheProto=new MockProtoService{Item=new Telegram.Td.Api.Supergroup(170,""),FullInfo=null,Respond=request=>Task.FromResult<object>(new object())};
  var noCacheVm=new ChannelCreateStep2SendHarness(noCacheProto,Chat(70),true,"new_name");noCacheVm.Invoke();
  Check(noCacheProto.Requests.Count==0&&noCacheVm.NavigationService.NavigateCalls==0,"Missing full-info state must keep Continue safely inert");
 }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp -ErrorAction Stop
$null = [ChannelCreateStep2SendRegression]::Run().GetAwaiter().GetResult()

Write-Output 'PASS: step-two phone layout bindings, shared tokens, RU/EN resources, keyboard scroll, default virtualized recovery list, code-behind recycled-row indexes, first-to-second-step route, API 15063, and mocked Continue/state/error/back lifecycle.'
Write-Output 'SOURCE/MOCK-ONLY: route and TDLib were checked with a mock harness; no real channel creation, TDLib write, build, install or Lumia verification occurred.'
