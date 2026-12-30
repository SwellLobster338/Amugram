$ErrorActionPreference = 'Stop'
$sourceRoot = Join-Path $PSScriptRoot '../../Amugram'
$source = [IO.File]::ReadAllText((Join-Path $sourceRoot 'ViewModels/DialogViewModel.Paid.cs'))
# Compile the actual payment preparation method; composer/UI services are stubbed.
$start = $source.IndexOf('        public Task<MessageSendOptions> PrepareComposerSendAsync')
$end = $source.IndexOf('        private async Task<MessageSendOptions> PreparePaidSendAsync', $start)
$source = $source.Remove($start, $end-$start)
$helper = [IO.File]::ReadAllText((Join-Path $sourceRoot 'Common/PaidMessageHelper.cs'))
$source = $source -replace '(?m)^using [^;]+;\r?\n',''
$helper = $helper -replace '(?m)^using [^;]+;\r?\n',''
$stubs = @'
using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Services;
using Windows.UI.Xaml.Controls;
namespace Windows.UI.Xaml.Controls {public enum ContentDialogResult {None, Primary, Secondary}}
namespace Telegram.Td.Api {
 public class BaseObject {}
 public class Error:BaseObject {public string Message;}
 public class GetUserFullInfo {public GetUserFullInfo(long id){}}
 public class ChatTypePrivate {public long UserId;}
 public class ChatTypeSupergroup {public long SupergroupId;}
 public class Chat {public long Id;public string Title="test";public object Type;}
 public class User {public long PaidMessageStarCount;}
 public class UserFullInfo:BaseObject {public long OutgoingPaidMessageStarCount;}
 public class Supergroup {public long PaidMessageStarCount;public bool IsAdministeredDirectMessagesGroup;public object Status;}
 public class ChatMemberStatusCreator {}
 public class ChatMemberStatusAdministrator {}
 public class MessageSendOptions {public long PaidMessageStarCount;public object SchedulingState;}
}
namespace Amugram.Services {
 public interface IProtoService {UserFullInfo GetUserFull(Chat chat); User GetUser(Chat chat); Supergroup GetSupergroup(long id);Task<BaseObject> SendAsync(GetUserFullInfo request);}
 public class FakeProto:IProtoService {
  public UserFullInfo Full=new UserFullInfo{OutgoingPaidMessageStarCount=5};
  public User User=new User{PaidMessageStarCount=5};public Supergroup Group;
  public bool Fail;public int Requests;
  public UserFullInfo GetUserFull(Chat chat){return Full;}
  public User GetUser(Chat chat){return User;}
  public Supergroup GetSupergroup(long id){return Group;}
  public Task<BaseObject> SendAsync(GetUserFullInfo request){Requests++;return Task.FromResult<BaseObject>(Fail?(BaseObject)new Error{Message="offline"}:Full);}
 }
}
namespace Amugram.Common {public static class TdExtensions {public static MessageSendOptions CreateLegacyMessageSendOptions(bool a,bool b,object c){return new MessageSendOptions();}}}
namespace Amugram.Controls {
 public static class MessagePopup {
  public static ContentDialogResult Result=ContentDialogResult.Primary;public static int Calls;public static string Last;public static Action OnShow;
  public static Task<ContentDialogResult> ShowAsync(string message,string title,string primary,string secondary=null){Calls++;Last=message;OnShow?.Invoke();return Task.FromResult(Result);}
 }
}
namespace Amugram.ViewModels {
 static class Strings {public static class Resources {public const string OK="OK",Cancel="Cancel";}}
 public partial class DialogViewModel {public Chat Chat;public IProtoService ProtoService;
  public Task<MessageSendOptions> Prepare(Chat chat,MessageSendOptions options,int count=1,bool consume=true){return PreparePaidSendAsync(chat,options,count,consume);}
 }
}
'@
$checks = @'
public static class PaidChecks {
 static void Check(bool value,string name){if(!value)throw new Exception(name);}
 public static async Task Run(){
  var chat=new Chat{Id=1,Type=new ChatTypePrivate{UserId=2}};
  var service=new FakeProto();var vm=new Amugram.ViewModels.DialogViewModel{Chat=chat,ProtoService=service};
  var options=new MessageSendOptions();MessagePopup.Result=ContentDialogResult.Secondary;
  Check(await vm.Prepare(chat,options)==null && options.PaidMessageStarCount==0,"Cancellation permits paid send");
  MessagePopup.Result=ContentDialogResult.Primary;MessagePopup.Calls=0;service.Requests=0;
  options=new MessageSendOptions();Check(await vm.Prepare(chat,options,3,false)!=null,"Preflight");
  Check(MessagePopup.Last.Contains("Всего: 15 Stars"),"Multi-message confirmation total");
  Check(await vm.Prepare(chat,options,1)!=null && options.PaidMessageStarCount==5,"Single message amount");
  Check(await vm.Prepare(chat,options,2)!=null && options.PaidMessageStarCount==10,"Album total");
  Check(MessagePopup.Calls==1 && service.Requests==1,"Duplicate confirmation/network requests for approved batch");
  MessagePopup.Result=ContentDialogResult.Secondary;service.Full.OutgoingPaidMessageStarCount=7;
  Check(await vm.Prepare(chat,options)==null,"Changed price reuses old approval");
  service.Full.OutgoingPaidMessageStarCount=0;options=new MessageSendOptions();
  Check(await vm.Prepare(chat,options)!=null && options.PaidMessageStarCount==0,"Exempt recipient charged");
  service.Full.OutgoingPaidMessageStarCount=5;service.Fail=true;
  Check(await vm.Prepare(chat,new MessageSendOptions())==null,"Unknown price on error permits paid send");service.Fail=false;
  MessagePopup.Result=ContentDialogResult.Primary;MessagePopup.OnShow=()=>vm.Chat=new Chat{Id=9};
  Check(await vm.Prepare(chat,new MessageSendOptions())==null,"Navigation changed during confirmation");
  MessagePopup.OnShow=null;vm.Chat=chat;
  Check(await vm.Prepare(chat,new MessageSendOptions{SchedulingState=new object()})==null,"Paid scheduled message accepted");
  var groupChat=new Chat{Id=3,Type=new ChatTypeSupergroup{SupergroupId=4}};
  service.Group=new Supergroup{PaidMessageStarCount=12,Status=new ChatMemberStatusAdministrator()};
  Check(PaidMessageHelper.Price(service,groupChat)==0,"Administrator charged");
  service.Group.Status=null;Check(PaidMessageHelper.Price(service,groupChat)==12,"Group price");
  service.Group.IsAdministeredDirectMessagesGroup=true;Check(PaidMessageHelper.Price(service,groupChat)==0,"Channel inbox administrator charged");
  try{PaidMessageHelper.Total(long.MaxValue,2);throw new Exception("Overflow ignored");}catch(OverflowException){}
 }
}
'@
Add-Type -TypeDefinition ($stubs + $helper + $source + $checks + [IO.File]::ReadAllText("$PSScriptRoot/LocaleTestStub.cs.txt"))
& "$PSScriptRoot/Initialize-TestLocale.ps1"
[PaidChecks]::Run().GetAwaiter().GetResult()
'PASS: actual paid preparation: cancel, explicit consent, album total, bounded batch approval, price change, exemptions, network error, navigation, scheduling, admin exemption, overflow.'
