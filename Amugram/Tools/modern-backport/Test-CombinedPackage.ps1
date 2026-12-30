$ErrorActionPreference = 'Stop'
function Method([string]$file,[string]$signature) {
    $source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot $file)); $start=$source.IndexOf($signature)
    if($start -lt 0){throw "Missing method: $signature"}
    $open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
    while($depth -gt 0){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
    $source.Substring($start,$end-$start)
}
$location=Method '../../Amugram/Views/Popups/BusinessSettingsPopup.cs' 'internal static Location ParseLocation'
$areas=Method '../../Amugram/Views/Popups/CreateStoryPopup.cs' 'internal static InputStoryArea[] MakeAreas'
$buy=Method '../../Amugram/Views/Popups/GiftMarketPopup.cs' 'private async Task BuyAsync()'
$bid=Method '../../Amugram/Views/Popups/GiftMarketPopup.cs' 'private async Task BidAsync()'
$craft=Method '../../Amugram/Views/Popups/GiftMarketPopup.cs' 'private async Task CraftAsync()'
$belongs=Method '../../Amugram/Views/Popups/TopicHistoryPopup.cs' 'private bool BelongsToChat(Message message)'
$stubs=@'
using System;
using System.Linq;
using System.Globalization;
using System.Threading.Tasks;
using Telegram.Td.Api;
namespace Telegram.Td.Api {
 public class BaseObject {}
 public class Function {}
 public class Location {public double Latitude,Longitude;public Location(double lat,double lon,double accuracy){Latitude=lat;Longitude=lon;}}
 public class InputStoryArea {public StoryAreaPosition Position;public object Type;public InputStoryArea(StoryAreaPosition p,object t){Position=p;Type=t;}}
 public class StoryAreaPosition {public double X,Y;public StoryAreaPosition(double x,double y,double w,double h,double a,double r){X=x;Y=y;}}
 public class InputStoryAreaTypeLink {public string Url;public InputStoryAreaTypeLink(string url){Url=url;}}
 public class InputStoryAreaTypeSuggestedReaction {public InputStoryAreaTypeSuggestedReaction(object r,bool dark,bool flipped){}}
 public class ReactionTypeEmoji {public ReactionTypeEmoji(string emoji){}}
 public class UpgradedGift:BaseObject {public string Name,Title,GiftAddress;public int Number;public long Id,RegularGiftId;public GiftAuction AuctionInfo=new GiftAuction();public GiftResaleParameters ResaleParameters;}
 public class GiftAuction {public string Id="auction";}
 public class AuctionStateActive {public long MinBid=100;public UserAuctionBid UserBid;}
 public class UserAuctionBid {public long NextBidStarCount=150;public MessageSender OwnerId;}
 public class GiftAuctionState:BaseObject {public AuctionStateActive State;}
 public class GetGiftAuctionState:Function {public GetGiftAuctionState(string id){}}
 public class PlaceGiftAuctionBid:Function {public long Amount;public PlaceGiftAuctionBid(long gift,long amount,long user,object text,bool anon){Amount=amount;}}
 public class IncreaseGiftAuctionBid:Function {public long Amount;public IncreaseGiftAuctionBid(long gift,long amount){Amount=amount;}}
 public class ReceivedGift:BaseObject {public string ReceivedGiftId;public SentGiftUpgraded Gift;public int CraftDate=1;public bool WasRefunded;}
 public class SentGiftUpgraded {public UpgradedGift Gift;}
 public class GetReceivedGift:Function {public string Id;public GetReceivedGift(string id){Id=id;}}
 public class CraftGift:Function {public string[] Ids;public CraftGift(string[] ids){Ids=ids;}}
 public class CraftGiftResultSuccess:BaseObject {}
 public class CraftGiftResultFail:BaseObject {}
 public class CraftGiftResultTooEarly:BaseObject {}
 public class CraftGiftResultInvalidGift:BaseObject {}
 public class GiftResaleParameters {public bool GramOnly;public long StarCount;}
 public class MessageSender {}
 public class MessageSenderUser:MessageSender {public long UserId;}
 public class MessageSenderChat:MessageSender {public long ChatId;}
 public class GetUpgradedGift:Function {public GetUpgradedGift(string name){}}
 public class Message:BaseObject {public long ChatId;public MessageTopicDirectMessages TopicId;}
 public class MessageTopicDirectMessages {public long DirectMessagesChatTopicId;}
 public class DirectMessagesChatTopic {public long Id,ChatId;}
 public class GiftResalePriceStar {public long StarCount;public GiftResalePriceStar(long price){StarCount=price;}}
 public class SendResoldGift:Function {public GiftResalePriceStar Price; public SendResoldGift(string name,MessageSender owner,GiftResalePriceStar price,object text,bool anon){Price=price;}}
 public class GiftResaleResultPriceIncreased:BaseObject {}
 public class GiftResaleResultOk:BaseObject {}
}
enum ContentDialogResult {None,Primary}
static class Strings {public static class Resources {public static string OK="OK",Cancel="Cancel";}}
static class ModernMessageHelper {public static object Text(string value){return value;}}
static class MessagePopup {public static ContentDialogResult Result;public static Action Before;public static int Confirms;public static Task<ContentDialogResult> ShowAsync(string body,string title,string ok,string cancel){Confirms++;Before?.Invoke();return Task.FromResult(Result);}}
class User {public string GetFullName(){return "Recipient";}}
class Chat {public string Title="Chat";public long Id=7;}
class FakeService {public User GetUser(long id){return new User();} public Chat GetChat(long id){return new Chat();}}
class TextBox {public string Text="note";}
class CheckBox {public bool? IsChecked=false;}
class TextBlock {public string Text;}
public class CombinedProbe {
 private UpgradedGift _gift=new UpgradedGift{Name="Gift-1"};
 private DirectMessagesChatTopic _direct;private Chat _subscriberChat=new Chat();
 private MessageSender _recipient=new MessageSenderUser{UserId=1};
 private TextBox _note=new TextBox();private CheckBox _private=new CheckBox();private bool _sent,IsClosed;
 private TextBlock Status=new TextBlock();private FakeService Service=new FakeService();
 private TextBox _bid=new TextBox{Text="100"};private long _regularId=1;
 private System.Collections.Generic.List<ReceivedGift> _selected=new System.Collections.Generic.List<ReceivedGift>();
 private System.Collections.Generic.Dictionary<string,ReceivedGift> Receipts=new System.Collections.Generic.Dictionary<string,ReceivedGift>();
 private AuctionStateActive Auction=new AuctionStateActive();private string[] Crafted;private Function Last;
 private UpgradedGift Fresh=new UpgradedGift{Name="Gift-1",Title="Gift",Number=1,ResaleParameters=new GiftResaleParameters{StarCount=100}};
 private int Sends;private long Paid;private BaseObject SendResult=new GiftResaleResultOk();private Action Preflight;
 private Task RefreshAsync(){return Task.CompletedTask;}
 private Task<BaseObject> Request(Function request){
  if(request is GetUpgradedGift){Preflight?.Invoke();return Task.FromResult<BaseObject>(Fresh);}
  if(request is GetGiftAuctionState)return Task.FromResult<BaseObject>(new GiftAuctionState{State=Auction});
  if(request is GetReceivedGift)return Task.FromResult<BaseObject>(Receipts[((GetReceivedGift)request).Id]);
  Sends++;Last=request;
  if(request is SendResoldGift)Paid=((SendResoldGift)request).Price.StarCount;
  if(request is CraftGift)Crafted=((CraftGift)request).Ids;
  return Task.FromResult(SendResult);
 }
 private void AddCraft(string id){var gift=new ReceivedGift{ReceivedGiftId=id,Gift=new SentGiftUpgraded{Gift=new UpgradedGift{RegularGiftId=1,Title="Gift",Number=1}}};_selected.Add(gift);Receipts[id]=gift;}
 static void Check(bool value,string name){if(!value)throw new Exception(name);}
'@
$checks=@'
 public static async Task Run(){
  Check(ParseLocation("","")==null,"Empty coordinates");
  var topic=new CombinedProbe();Check(topic.BelongsToChat(new Message{ChatId=7}),"Subscriber chat routing");
  topic._direct=new DirectMessagesChatTopic{ChatId=7,Id=5};
  Check(topic.BelongsToChat(new Message{ChatId=7,TopicId=new MessageTopicDirectMessages{DirectMessagesChatTopicId=5}}),"Admin topic routing");
  Check(!topic.BelongsToChat(new Message{ChatId=7,TopicId=new MessageTopicDirectMessages{DirectMessagesChatTopicId=6}}) && !topic.BelongsToChat(new Message{ChatId=8,TopicId=new MessageTopicDirectMessages{DirectMessagesChatTopicId=5}}),"Messages crossed chat/topic boundary");
  Check(ParseLocation("55,75","37.6").Latitude==55.75,"Coordinate culture");
  foreach(var lat in new[]{"91","NaN","Infinity"}){bool failed=false;try{ParseLocation(lat,"0");}catch(InvalidOperationException){failed=true;}Check(failed,"Invalid coordinates");}
  Check(MakeAreas("https://example.com",true).Length==2,"Link and reaction areas");
  bool bad=false;try{MakeAreas("javascript:alert(1)",false);}catch(InvalidOperationException){bad=true;}Check(bad,"Invalid story URL");
  var p=new CombinedProbe();MessagePopup.Result=ContentDialogResult.None;await p.BuyAsync();Check(p.Sends==0,"Cancel purchased");
  MessagePopup.Result=ContentDialogResult.Primary;p.Fresh.ResaleParameters.StarCount=123;await p.BuyAsync();Check(p.Sends==1 && p.Paid==123,"Fresh price");await p.BuyAsync();Check(p.Sends==1,"Duplicate purchase");
  p=new CombinedProbe();p.Preflight=()=>p.IsClosed=true;await p.BuyAsync();Check(p.Sends==0,"Closed preflight purchased");
  p=new CombinedProbe();MessagePopup.Before=()=>p.IsClosed=true;await p.BuyAsync();Check(p.Sends==0,"Closed confirmation purchased");MessagePopup.Before=null;
  p=new CombinedProbe();p.Fresh.ResaleParameters.GramOnly=true;bad=false;try{await p.BuyAsync();}catch(InvalidOperationException){bad=true;}Check(bad && p.Sends==0,"Unsupported currency purchased");
  p=new CombinedProbe();p.SendResult=new GiftResaleResultPriceIncreased();bad=false;try{await p.BuyAsync();}catch(InvalidOperationException){bad=true;}Check(bad && p.Sends==1 && !p._sent,"Price increase auto-retry/success");
  p=new CombinedProbe();MessagePopup.Result=ContentDialogResult.None;await p.BidAsync();Check(p.Sends==0,"Cancelled bid sent");
  MessagePopup.Result=ContentDialogResult.Primary;p._bid.Text="99";bad=false;try{await p.BidAsync();}catch(InvalidOperationException){bad=true;}Check(bad && p.Sends==0,"Below-minimum bid");
  p._bid.Text="100";await p.BidAsync();Check(p.Last is PlaceGiftAuctionBid,"Initial bid route");
  p=new CombinedProbe();p.Auction.UserBid=new UserAuctionBid{OwnerId=new MessageSenderUser{UserId=3}};p._bid.Text="150";await p.BidAsync();Check(p.Last is IncreaseGiftAuctionBid,"Existing receiver/bid route");
  p=new CombinedProbe();p.AddCraft("A");MessagePopup.Result=ContentDialogResult.None;await p.CraftAsync();Check(p.Sends==0,"Cancelled craft consumed gifts");
  MessagePopup.Result=ContentDialogResult.Primary;p.Receipts["A"].CraftDate=int.MaxValue;bad=false;try{await p.CraftAsync();}catch(InvalidOperationException){bad=true;}Check(bad && p.Sends==0,"Craft date guard");
  p=new CombinedProbe();p.AddCraft("A");p.Receipts["A"].Gift.Gift.GiftAddress="blockchain";bad=false;try{await p.CraftAsync();}catch(InvalidOperationException){bad=true;}Check(bad && p.Sends==0,"First NFT gift guard");
  p=new CombinedProbe();p.AddCraft("A");p.SendResult=new CraftGiftResultFail();MessagePopup.Before=()=>{p._selected.Clear();p.AddCraft("unconfirmed");};await p.CraftAsync();MessagePopup.Before=null;
  Check(p.Sends==1 && p.Crafted.SequenceEqual(new[]{"A"}) && p._sent,"Craft snapshot / consumed failure retry guard");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$location+$areas+$buy+$bid+$craft+$belongs+$checks)
[CombinedProbe]::Run().GetAwaiter().GetResult() | Out-Null
'PASS: actual Business/story methods; resale guards; auction minimum/cancel/initial/increase routes; craft cancel/date/NFT/snapshot/failure guards. No live transactions.'

$root=Join-Path $PSScriptRoot '../../'
$profile=[IO.File]::ReadAllText((Join-Path $root 'Amugram/Views/ProfilePage.Modern.cs'))
$viewer=[IO.File]::ReadAllText((Join-Path $root 'Amugram/Views/Popups/StoryPreviewWindow.cs'))
if($profile.Contains('Stories.ShowOnMainPage') -or $viewer.Contains('Stories.ShowOnMainPage')){throw 'Main-feed preference incorrectly gates profile/viewing'}
'PASS: main-feed stories preference does not gate profile/publishing or forwarded story viewer.'
