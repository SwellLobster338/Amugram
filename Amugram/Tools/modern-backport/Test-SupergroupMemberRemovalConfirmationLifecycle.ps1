$ErrorActionPreference = 'Stop'

$appRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$viewPath = Join-Path $appRoot 'Views/Supergroups/SupergroupMembersView.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Supergroups/SupergroupMembersViewModel.cs'
$enResourcesPath = Join-Path $appRoot 'Strings/en/Additional.resw'
$ruResourcesPath = Join-Path $appRoot 'Strings/ru/Additional.resw'

$view = [IO.File]::ReadAllText($viewPath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$enResources = [xml][IO.File]::ReadAllText($enResourcesPath)
$ruResources = [xml][IO.File]::ReadAllText($ruResourcesPath)

function Require([bool]$condition, [string]$message) {
    if (!$condition) { throw $message }
}

function Extract-Method([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Production method has no body: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Production method body is unbalanced: $signature" }
    return $source.Substring($start, $index - $start)
}

$removeMethod = Extract-Method $viewModel 'private async void MemberRemoveExecute('
Require ($view.Contains('flyout.CreateFlyoutItem(MemberRemove_Loaded, ViewModel.MemberRemoveCommand')) 'The member context-menu route no longer invokes the view model command.'
Require ($viewModel.Contains('MemberRemoveCommand = new RelayCommand<ChatMember>(MemberRemoveExecute);')) 'The command is no longer wired to the production removal method.'
Require ($removeMethod.Contains('_memberRemovalPending || chat == null || members == null || member == null')) 'Removal lacks a null and duplicate-entry guard.'
Require ($removeMethod.IndexOf('_memberRemovalPending = true;', [StringComparison]::Ordinal) -lt $removeMethod.IndexOf('await MessagePopup.ShowAsync', [StringComparison]::Ordinal)) 'Pending state must be set before the confirmation prompt is opened.'
Require ($removeMethod.Contains('confirm != ContentDialogResult.Primary')) 'Only an explicit primary confirmation may continue to TDLib.'
Require ($removeMethod.Contains('!ReferenceEquals(chat, _chat)') -and $removeMethod.Contains('!ReferenceEquals(members, _members)')) 'The dialog must refuse stale chat/list navigation.'
Require ($removeMethod.Contains('members.IndexOf(member)') -and $removeMethod.Contains('if (index < 0)')) 'A member removed while the dialog is open must not be banned.'
Require ($removeMethod.Contains('finally') -and $removeMethod.Contains('_memberRemovalPending = false;')) 'Pending state must be cleared on every completion path.'
Require ($removeMethod.Contains('new SetChatMemberStatus(chat.Id, member.MemberId, new ChatMemberStatusBanned())')) 'The existing TDLib ban request changed.'
Require ($removeMethod.Contains('response is Error') -and $removeMethod.Contains('members.Insert(Math.Min(index, members.Count), member)')) 'TDLib errors must restore the optimistically removed row.'
Require ($removeMethod.Contains('catch') -and $removeMethod.Contains('if (removed && members.IndexOf(member) < 0)')) 'Thrown confirmation/transport failures must safely restore a removed row if needed.'
Require ($removeMethod.Contains('LocaleService.Current.GetString(confirmationKey)') -and $removeMethod.Contains('"Additional.MemberRemovalConfirmation"')) 'Confirmation must use the selected in-app locale and the local offline resource path.'
Require ($removeMethod.Contains('"Additional.ChannelMemberRemovalConfirmation"')) 'Channel confirmation must use its own accurate localized copy.'
Require ($removeMethod.Contains('Strings.Resources.Cancel') -and $removeMethod.Contains('Strings.Resources.AreYouSure')) 'The dialog must expose localized title and a safe cancel action.'
Require ($removeMethod.Contains('Strings.Resources.ChannelRemoveUser') -and $removeMethod.Contains('Strings.Resources.KickFromGroup')) 'The confirm button must use the localized group/channel action label.'

$enConfirmation = $enResources.SelectSingleNode("//data[@name='MemberRemovalConfirmation']/value")
$ruConfirmation = $ruResources.SelectSingleNode("//data[@name='MemberRemovalConfirmation']/value")
$enChannelConfirmation = $enResources.SelectSingleNode("//data[@name='ChannelMemberRemovalConfirmation']/value")
$ruChannelConfirmation = $ruResources.SelectSingleNode("//data[@name='ChannelMemberRemovalConfirmation']/value")
Require ($null -ne $enConfirmation -and $enConfirmation.InnerText -match 'rejoin until an admin unbans') 'English confirmation must explain that this removes and bans the member.'
Require ($null -ne $ruConfirmation -and $ruConfirmation.InnerText -match 'не сможет вернуться') 'Russian confirmation must explain that this removes and bans the member.'
Require ($null -ne $enChannelConfirmation -and $enChannelConfirmation.InnerText -match 'from the channel') 'English channel confirmation must describe channel removal.'
Require ($null -ne $ruChannelConfirmation -and $ruChannelConfirmation.InnerText -match 'из канала') 'Russian channel confirmation must describe channel removal.'

# Compile the exact production async method into a small harness. Dialog and
# TDLib services are mocks; no account or network service is constructed.
$fixture = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Controls;
using Amugram.Services;
using Amugram.ViewModels.Supergroups;
using Windows.UI.Xaml.Controls;
using Telegram.Td.Api;

namespace Windows.UI.Xaml.Controls {
 public enum ContentDialogResult { None, Primary, Secondary }
}
namespace Telegram.Td.Api {
 public class Error { public string Message; public Error(string message){Message=message;} }
 public class ChatMemberStatus {}
 public class ChatMemberStatusBanned : ChatMemberStatus {}
 public class ChatMember { public long MemberId; public ChatMember(long id){MemberId=id;} }
 public class ChatTypeSupergroup { public bool IsChannel; public ChatTypeSupergroup(bool isChannel){IsChannel=isChannel;} }
 public class Chat { public long Id; public object Type; public Chat(long id, object type){Id=id;Type=type;} }
 public class SetChatMemberStatus { public long ChatId, MemberId; public ChatMemberStatus Status; public SetChatMemberStatus(long chatId,long memberId,ChatMemberStatus status){ChatId=chatId;MemberId=memberId;Status=status;} }
}
namespace Amugram.Strings {
 public sealed class MockAdditionalResources { public string GetString(string key){return key=="MemberRemovalConfirmation"?"Remove member confirmation":key;} }
 public static class Additional { public static MockAdditionalResources Resource=new MockAdditionalResources(); }
 public static class Resources { public static string AreYouSure="Are you sure?";public static string Cancel="Cancel";public static string KickFromGroup="Remove from group";public static string ChannelRemoveUser="Remove from channel"; }
}
namespace Amugram.Services {
 public sealed class MockLocaleService { public string GetString(string key){return key=="Additional.MemberRemovalConfirmation"?"Remove member confirmation":key=="Additional.ChannelMemberRemovalConfirmation"?"Remove channel confirmation":key;} }
 public static class LocaleService { public static MockLocaleService Current=new MockLocaleService(); }
}
namespace Amugram.Controls {
 using Windows.UI.Xaml.Controls;
 public static class MessagePopup {
  public static int Calls;public static string Message,Title,Primary,Secondary;
  public static Func<string,string,string,string,Task<ContentDialogResult>> Respond;
  public static void Reset(Func<string,string,string,string,Task<ContentDialogResult>> respond){Calls=0;Message=Title=Primary=Secondary=null;Respond=respond;}
  public static Task<ContentDialogResult> ShowAsync(string message,string title=null,string primary=null,string secondary=null){Calls++;Message=message;Title=title;Primary=primary;Secondary=secondary;return Respond(message,title,primary,secondary);}
 }
}
namespace Amugram.ViewModels.Supergroups {
 using Amugram.Controls;
 using Telegram.Td.Api;
 using Windows.UI.Xaml.Controls;
 public sealed class ChatMemberGroupedCollection : List<ChatMember> {}
 public sealed class MockProtoService {
  public readonly List<SetChatMemberStatus> Requests=new List<SetChatMemberStatus>();
  public Func<SetChatMemberStatus,Task<object>> Respond;
  public Task<object> SendAsync(SetChatMemberStatus request){Requests.Add(request);return Respond(request);}
 }
 public sealed class MemberRemovalHarness {
  private Chat _chat;private ChatMemberGroupedCollection _members;private bool _memberRemovalPending;public MockProtoService ProtoService;
  public bool IsPending{get{return _memberRemovalPending;}}
  public MemberRemovalHarness(Chat chat,ChatMemberGroupedCollection members,MockProtoService proto){_chat=chat;_members=members;ProtoService=proto;}
  public void Invoke(ChatMember member){MemberRemoveExecute(member);}
  public void ReplaceChat(Chat chat){_chat=chat;}
  public void ReplaceMembers(ChatMemberGroupedCollection members){_members=members;}
'@ + $removeMethod + @'
 }
}
public static class MemberRemovalConfirmationLifecycleRegression {
 private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 private static ChatMember Member(long id){return new ChatMember(id);}
 private static ChatMemberGroupedCollection Seed(ChatMember before,ChatMember target,ChatMember after){var items=new ChatMemberGroupedCollection();items.Add(before);items.Add(target);items.Add(after);return items;}
 private static bool Wait(Func<bool> predicate){return System.Threading.SpinWait.SpinUntil(predicate,3000);}
 public static async Task Run(){
  var before=Member(1);var target=Member(2);var after=Member(3);var members=Seed(before,target,after);
  var service=new MockProtoService{Respond=request=>Task.FromResult<object>(new object())};
  var vm=new MemberRemovalHarness(new Chat(55,new ChatTypeSupergroup(false)),members,service);
  MessagePopup.Reset((message,title,primary,secondary)=>Task.FromResult(ContentDialogResult.Secondary));
  vm.Invoke(target);
  Check(!vm.IsPending&&MessagePopup.Calls==1&&service.Requests.Count==0&&members.Count==3,"Cancel must leave the member present and make no TDLib write");
  Check(MessagePopup.Title=="Are you sure?"&&MessagePopup.Primary=="Remove from group"&&MessagePopup.Secondary=="Cancel","Confirmation buttons or title are incorrect");

  var prompt=new TaskCompletionSource<ContentDialogResult>();var response=new TaskCompletionSource<object>();
  MessagePopup.Reset((message,title,primary,secondary)=>prompt.Task);
  service.Respond=request=>response.Task;
  vm.Invoke(target);
  Check(vm.IsPending&&MessagePopup.Calls==1&&service.Requests.Count==0,"Pending must start before showing confirmation and no TDLib write may happen before confirm");
  vm.Invoke(target);
  Check(MessagePopup.Calls==1&&service.Requests.Count==0,"Repeated invocation during confirmation must be ignored");
  prompt.SetResult(ContentDialogResult.Primary);
  Check(Wait(()=>service.Requests.Count==1),"Explicit confirm did not issue exactly one request");
  Check(service.Requests[0].ChatId==55&&service.Requests[0].MemberId==2&&service.Requests[0].Status is ChatMemberStatusBanned,"Confirmed action did not send the expected ban status and target");
  Check(!members.Contains(target)&&vm.IsPending,"Confirmed row should remain optimistically removed while TDLib is pending");
  vm.Invoke(target);
  Check(MessagePopup.Calls==1&&service.Requests.Count==1,"Repeated invocation during TDLib request must be ignored");
  response.SetResult(new Error("rejected"));
  Check(Wait(()=>!vm.IsPending),"Pending flag was not cleared after TDLib error");
  Check(members.Count==3&&Object.ReferenceEquals(members[1],target),"TDLib error must restore the member at its prior position");

  var successTarget=Member(4);var successRows=new ChatMemberGroupedCollection();successRows.Add(successTarget);
  var successService=new MockProtoService{Respond=request=>Task.FromResult<object>(new object())};
  var successVm=new MemberRemovalHarness(new Chat(56,new ChatTypeSupergroup(false)),successRows,successService);
  MessagePopup.Reset((message,title,primary,secondary)=>Task.FromResult(ContentDialogResult.Primary));
  successVm.Invoke(successTarget);
  Check(Wait(()=>!successVm.IsPending),"Successful request did not release pending state");
  Check(successService.Requests.Count==1&&!successRows.Contains(successTarget),"Successful TDLib response must leave the member removed");
  successVm.Invoke(successTarget);
  Check(MessagePopup.Calls==1&&successService.Requests.Count==1,"Stale callback after successful removal must not reopen confirmation or send again");

  var channelMember=Member(10);var channelRows=new ChatMemberGroupedCollection();channelRows.Add(channelMember);
  var channelService=new MockProtoService{Respond=request=>Task.FromResult<object>(new object())};
  var channelVm=new MemberRemovalHarness(new Chat(66,new ChatTypeSupergroup(true)),channelRows,channelService);
  MessagePopup.Reset((message,title,primary,secondary)=>Task.FromResult(ContentDialogResult.None));
  channelVm.Invoke(channelMember);
  Check(MessagePopup.Message=="Remove channel confirmation"&&MessagePopup.Primary=="Remove from channel"&&channelService.Requests.Count==0&&channelRows.Contains(channelMember),"Channel confirmation and action labels must match the target; dismissal must remain safe");

  var staleTarget=Member(20);var staleRows=new ChatMemberGroupedCollection();staleRows.Add(staleTarget);
  var staleService=new MockProtoService{Respond=request=>Task.FromResult<object>(new object())};
  var staleVm=new MemberRemovalHarness(new Chat(77,new ChatTypeSupergroup(false)),staleRows,staleService);
  var stalePrompt=new TaskCompletionSource<ContentDialogResult>();MessagePopup.Reset((message,title,primary,secondary)=>stalePrompt.Task);
  staleVm.Invoke(staleTarget);staleVm.ReplaceChat(new Chat(78,new ChatTypeSupergroup(false)));
  stalePrompt.SetResult(ContentDialogResult.Primary);
  Check(Wait(()=>!staleVm.IsPending),"Stale navigation did not release pending state");
  Check(staleService.Requests.Count==0&&staleRows.Contains(staleTarget),"A prompt completed after navigation must not ban the old target");

  var exceptionTarget=Member(30);var exceptionRows=new ChatMemberGroupedCollection();exceptionRows.Add(exceptionTarget);
  var exceptionService=new MockProtoService{Respond=request=>Task.FromException<object>(new Exception("transport"))};
  var exceptionVm=new MemberRemovalHarness(new Chat(88,new ChatTypeSupergroup(false)),exceptionRows,exceptionService);
  MessagePopup.Reset((message,title,primary,secondary)=>Task.FromResult(ContentDialogResult.Primary));
  exceptionVm.Invoke(exceptionTarget);
  Check(Wait(()=>!exceptionVm.IsPending),"Transport exception did not release pending state");
  Check(exceptionRows.Count==1&&Object.ReferenceEquals(exceptionRows[0],exceptionTarget),"Transport exception must restore the optimistically removed member");

  var popupTarget=Member(40);var popupRows=new ChatMemberGroupedCollection();popupRows.Add(popupTarget);
  var popupService=new MockProtoService{Respond=request=>Task.FromResult<object>(new object())};
  var popupVm=new MemberRemovalHarness(new Chat(99,new ChatTypeSupergroup(false)),popupRows,popupService);
  MessagePopup.Reset((message,title,primary,secondary)=>Task.FromException<ContentDialogResult>(new Exception("dialog")));
  popupVm.Invoke(popupTarget);
  Check(Wait(()=>!popupVm.IsPending)&&popupService.Requests.Count==0&&popupRows.Contains(popupTarget),"Dialog failure must fail closed without a TDLib request");
 }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp -ErrorAction Stop
$null = [MemberRemovalConfirmationLifecycleRegression]::Run().GetAwaiter().GetResult()

Write-Output 'PASS: actual MemberRemoveExecute source passed mocked cancel/dismiss, duplicate prompt/write gating, confirmed TDLib request, Error and exception rollback, stale navigation, channel-specific label, and fail-closed dialog exception scenarios.'
Write-Output 'SOURCE/MOCK-ONLY: TDLib write service and confirmation UI were substituted; no network, account change, build, install or Lumia verification occurred.'
