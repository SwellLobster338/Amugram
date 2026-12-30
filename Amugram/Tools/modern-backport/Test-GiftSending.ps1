$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/SendGiftPopup.cs'))
$start=$source.IndexOf('private async Task SendAsync()');$body=$source.IndexOf('{',$start);$depth=0
for($i=$body;$i -lt $source.Length;$i++){
 if($source[$i] -eq '{'){$depth++}
 if($source[$i] -eq '}' -and --$depth -eq 0){$method=$source.Substring($start,$i-$start+1);break}
}
$stubs=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
public class Function {}
public class Gift {public long Id=1,StarCount;public Limits OverallLimits,UserLimits;}
public class Limits {public int RemainingCount=1;}
public class AvailableGift {public Gift Gift;}
public class AvailableGifts {public IList<AvailableGift> Gifts;}
public class PremiumGiftPaymentOption {public long StarCount;public int MonthCount;}
public class PremiumGiftPaymentOptions {public List<PremiumGiftPaymentOption> Options;}
public class ReceivedGift {public string ReceivedGiftId="one";public bool CanBeTransferred;public long TransferStarCount;}
public class MessageSender {}public class MessageSenderUser:MessageSender{public long UserId=42;}
public class GetAvailableGifts:Function {}public class GetPremiumGiftPaymentOptions:Function {}
public class GetReceivedGift:Function {public GetReceivedGift(string id){}}
public class SendGift:Function {public SendGift(long id,MessageSender recipient,object text,bool anonymous,bool upgrade){}}
public class GiftPremiumWithStars:Function {public GiftPremiumWithStars(long id,long price,int months,object text){}}
public class TransferGift:Function {public TransferGift(string connection,string id,MessageSender recipient,long price){}}
public class Tile {public object Item;}
public class TextBox {public string Text="note";}public class Toggle {public bool IsOn;}
public class Button {public bool IsEnabled=true;}
public class Chat {public string Title="Daniel";}public class Service {public Chat GetChat(long id){return new Chat();}}
public static class ModernMessageHelper {public static object Text(string value){return value;}}
public enum ContentDialogResult {None,Primary}
public static class MessagePopup {
 public static ContentDialogResult Result=ContentDialogResult.Primary;public static Action Confirmed;
 public static Task<ContentDialogResult> ShowAsync(string text,string title,string ok,string cancel){Confirmed?.Invoke();return Task.FromResult(Result);}
}
namespace Strings {public static class Resources {public static string OK="OK",Cancel="Cancel";}}
public class GiftSendProbe {
 bool _sending,_sent,_details=true;public bool IsClosed=false;long _chatId=42;
 Tile _chosen;TextBox _note=new TextBox(),_sendStatus=new TextBox();Toggle _anonymous=new Toggle();Button _send=new Button();
 Service Service=new Service();MessageSender _recipient=new MessageSenderUser();IList<AvailableGift> _available;
 Queue<object> Replies=new Queue<object>();List<Function> Sent=new List<Function>();
 Task<object> Request(Function request){if(request is SendGift||request is GiftPremiumWithStars||request is TransferGift){Sent.Add(request);return Task.FromResult<object>(null);}return Task.FromResult(Replies.Dequeue());}
'@
$checks=@'
 static GiftSendProbe Regular(long oldPrice,long newPrice){var p=new GiftSendProbe();p._chosen=new Tile{Item=new AvailableGift{Gift=new Gift{StarCount=oldPrice}}};p.Replies.Enqueue(new AvailableGifts{Gifts=new List<AvailableGift>{new AvailableGift{Gift=new Gift{StarCount=newPrice}}}});return p;}
 public static void Run(){
  var success=Regular(15,15);success.SendAsync().GetAwaiter().GetResult();success.SendAsync().GetAwaiter().GetResult();
  if(success.Sent.Count!=1||!success._sent||success._send.IsEnabled)throw new Exception("Duplicate gift send allowed");
  var changed=Regular(15,25);changed.SendAsync().GetAwaiter().GetResult();if(changed.Sent.Count!=0||!changed._send.IsEnabled)throw new Exception("Changed price charged");
  MessagePopup.Result=ContentDialogResult.None;var cancel=Regular(15,15);cancel.SendAsync().GetAwaiter().GetResult();if(cancel.Sent.Count!=0)throw new Exception("Cancel charged");
  MessagePopup.Result=ContentDialogResult.Primary;var close=Regular(15,15);MessagePopup.Confirmed=()=>close.IsClosed=true;close.SendAsync().GetAwaiter().GetResult();if(close.Sent.Count!=0)throw new Exception("Closed page charged");MessagePopup.Confirmed=null;
  var premium=new GiftSendProbe();premium._chosen=new Tile{Item=new PremiumGiftPaymentOption{StarCount=500,MonthCount=3}};premium.Replies.Enqueue(new PremiumGiftPaymentOptions{Options=new List<PremiumGiftPaymentOption>{new PremiumGiftPaymentOption{StarCount=500,MonthCount=3}}});premium.SendAsync().GetAwaiter().GetResult();if(premium.Sent.Count!=1||!(premium.Sent[0] is GiftPremiumWithStars))throw new Exception("Wrong Premium request");
  var transfer=new GiftSendProbe();transfer._chosen=new Tile{Item=new ReceivedGift{CanBeTransferred=true,TransferStarCount=0}};transfer.Replies.Enqueue(new ReceivedGift{CanBeTransferred=true,TransferStarCount=0});transfer.SendAsync().GetAwaiter().GetResult();if(transfer.Sent.Count!=1||!(transfer.Sent[0] is TransferGift))throw new Exception("Wrong transfer request");
  var unavailable=Regular(15,15);((AvailableGifts)unavailable.Replies.Peek()).Gifts[0].Gift.OverallLimits=new Limits{RemainingCount=0};unavailable.SendAsync().GetAwaiter().GetResult();if(unavailable.Sent.Count!=0)throw new Exception("Unavailable gift sent");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$method+$checks+[IO.File]::ReadAllText("$PSScriptRoot/LocaleTestStub.cs.txt"))
& "$PSScriptRoot/Initialize-TestLocale.ps1"
[GiftSendProbe]::Run()
'PASS: actual gift send preflight: exact price, cancel/close, sold out, duplicate guard, Premium and transfer routes.'
