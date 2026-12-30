$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../../Amugram'
function Read-Method($file, $signature) {
    $source = [IO.File]::ReadAllText((Join-Path $project $file))
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$split = Read-Method 'Views/Desktop/DesktopBusinessHoursView.xaml.cs' 'internal static DesktopBusinessHoursRange[] SplitDay('
$build = Read-Method 'Views/Desktop/DesktopBusinessHoursView.xaml.cs' 'internal static BusinessOpeningHoursInterval[] BuildIntervals('
$location = [IO.File]::ReadAllText((Join-Path $project 'Views/Desktop/DesktopBusinessLocationView.xaml.cs'))
$changeStart = $location.IndexOf('internal static bool HasChanged(')
$changeEnd = $location.IndexOf(';', $changeStart) + 1
$change = $location.Substring($changeStart, $changeEnd - $changeStart)
function Read-Expression($file, $signature) {
    $source = [IO.File]::ReadAllText((Join-Path $project $file))
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method $signature" }
    $end = $source.IndexOf(';', $start) + 1
    $source.Substring($start, $end - $start)
}
$startPage = Read-Expression 'Views/Desktop/DesktopBusinessIntroView.xaml.cs' 'internal static InputBusinessStartPage BuildSettings('
$samePage = Read-Expression 'Views/Desktop/DesktopBusinessIntroView.xaml.cs' 'internal static bool SameSettings('
$cloneRecipients = Read-Expression 'Views/Desktop/DesktopBusinessMessagesView.xaml.cs' 'internal static BusinessRecipients CloneRecipients('
$setRecipientIds = Read-Method 'Views/Desktop/DesktopBusinessMessagesView.xaml.cs' 'internal static void SetRecipientChatIds('
$recipientModes = (Read-Method 'Views/Desktop/DesktopBusinessMessagesView.xaml.cs' 'internal sealed class DesktopBusinessRecipientModes').Replace('DesktopBusinessMessagesView.CloneRecipients', 'DesktopBusinessProbe.CloneRecipients')
$botRights = Read-Expression 'Views/Desktop/DesktopBusinessBotsView.xaml.cs' 'internal static BusinessBotRights BuildRights('
$probe = @'
using System; using System.Linq; using System.Collections.Generic;
public class Location { public double Latitude, Longitude; public Location(double a,double b) { Latitude=a;Longitude=b; } }
public class BusinessOpeningHoursInterval { public int StartMinute,EndMinute; public BusinessOpeningHoursInterval(int a,int b){StartMinute=a;EndMinute=b;} }
public class DesktopBusinessHoursRange { public TimeSpan Start,End; public DesktopBusinessHoursRange(TimeSpan a,TimeSpan b){Start=a;End=b;} }
public class InputFile {} public class InputFileId:InputFile {public int Id;public InputFileId(int id){Id=id;}}
public class Sticker {public StickerFile StickerValue=new StickerFile();} public class StickerFile {public int Id;}
public class InputBusinessStartPage {public string Title,Message;public InputFile Sticker;public InputBusinessStartPage(string title,string message,InputFile sticker){Title=title;Message=message;Sticker=sticker;}}
public class BusinessRecipients {
 public IList<long> ChatIds,ExcludedChatIds; public bool SelectExistingChats,SelectNewChats,SelectContacts,SelectNonContacts,ExcludeSelected;
 public BusinessRecipients(IList<long> ids,IList<long> except,bool existing,bool fresh,bool contacts,bool strangers,bool exclude){ChatIds=ids;ExcludedChatIds=except;SelectExistingChats=existing;SelectNewChats=fresh;SelectContacts=contacts;SelectNonContacts=strangers;ExcludeSelected=exclude;}
}
public class BusinessBotRights {
 public bool CanReply,CanReadMessages,CanDeleteSentMessages,CanDeleteAllMessages,CanEditName,CanEditBio,CanEditProfilePhoto,CanEditUsername,
 CanViewGiftsAndStars,CanSellGifts,CanChangeGiftSettings,CanTransferAndUpgradeGifts,CanTransferStars,CanManageStories;
}
public class DesktopBusinessProbe {
METHODS
 static bool[] Coverage(IEnumerable<BusinessOpeningHoursInterval> ranges) {
  var minutes=new bool[10080]; foreach(var range in ranges)for(int i=range.StartMinute;i<range.EndMinute;i++)minutes[i%10080]=true; return minutes;
 }
 public static void Run() {
  foreach(var input in new[]{
   new BusinessOpeningHoursInterval[0],
   new[]{new BusinessOpeningHoursInterval(0,10080)},
   new[]{new BusinessOpeningHoursInterval(1380,1560)},
   new[]{new BusinessOpeningHoursInterval(10020,10140)},
   new[]{new BusinessOpeningHoursInterval(540,720),new BusinessOpeningHoursInterval(660,1080),new BusinessOpeningHoursInterval(1440,2880)},
   new[]{new BusinessOpeningHoursInterval(0,1),new BusinessOpeningHoursInterval(10079,10080)}
  }) {
   IList<DesktopBusinessHoursRange>[] days=Enumerable.Range(0,7).Select(d=>(IList<DesktopBusinessHoursRange>)SplitDay(input,d)).ToArray();
   var result=BuildIntervals(days);
   if(!Coverage(input).SequenceEqual(Coverage(result)))throw new Exception("Opening hours changed during load/save");
   for(var i=1;i<result.Length;i++)if(result[i-1].EndMinute>=result[i].StartMinute)throw new Exception("Unmerged intervals");
   days=Enumerable.Range(0,7).Select(d=>(IList<DesktopBusinessHoursRange>)SplitDay(result,d)).ToArray();
   if(!Coverage(result).SequenceEqual(Coverage(BuildIntervals(days))))throw new Exception("Second round trip changed schedule");
  }
  if(HasChanged(" address ",new Location(55,37),"address",new Location(55,37)))throw new Exception("Unchanged location marked dirty");
  if(!HasChanged("address",null,"address",new Location(55,37)))throw new Exception("Removing map was ignored");
  if(!HasChanged("address",new Location(55,38),"address",new Location(55,37)))throw new Exception("Moving map was ignored");
  if(!HasChanged("",null,"address",null))throw new Exception("Clearing address was ignored");
  if(BuildSettings(null,"",null)!=null)throw new Exception("Reset did not remove start page");
  var sticker=new Sticker();sticker.StickerValue.Id=42;
  var startPage=BuildSettings("title","message",sticker);
  if(((InputFileId)startPage.Sticker).Id!=42)throw new Exception("Saving text lost the selected sticker");
  if(!SameSettings(startPage,BuildSettings("title","message",sticker)))throw new Exception("Unchanged start page marked dirty");
  if(SameSettings(startPage,BuildSettings("title","changed",sticker)))throw new Exception("Changed message ignored");
  var original=new BusinessRecipients(new long[]{1,2},new long[]{3},true,false,true,false,true);
  var draft=CloneRecipients(original);draft.ChatIds[0]=99;draft.ExcludedChatIds[0]=100;draft.SelectContacts=false;
  if(original.ChatIds[0]!=1||original.ExcludedChatIds[0]!=3||!original.SelectContacts)throw new Exception("Editing a draft modified the account cache before saving");
  draft=CloneRecipients(original);SetRecipientChatIds(draft,new long[]{2,3,3},false);
  if(!draft.ChatIds.SequenceEqual(new long[]{2,3})||draft.ExcludedChatIds.Count!=0||!draft.SelectContacts)throw new Exception("Included picker lost categories or retained chat overlap");
  SetRecipientChatIds(draft,new long[]{2,5,5},true);
  if(!draft.ChatIds.SequenceEqual(new long[]{3})||!draft.ExcludedChatIds.SequenceEqual(new long[]{2,5}))throw new Exception("Excluded picker retained chat overlap or duplicate IDs");
  SetRecipientChatIds(draft,new long[0],true);
  if(draft.ExcludedChatIds.Count!=0||!draft.ChatIds.SequenceEqual(new long[]{3})||!draft.SelectContacts)throw new Exception("Empty selection changed the other list or categories");
  var modes=new DesktopBusinessRecipientModes(false);var active=CloneRecipients(original);
  active=modes.Switch(active,false);if(active.ChatIds.Count!=0||active.SelectContacts||active.SelectExistingChats)throw new Exception("Mode switch moved excluded chats/categories into the included list");
  SetRecipientChatIds(active,new long[]{9},false);active.SelectNonContacts=true;
  active=modes.Switch(active,true);if(!active.ChatIds.SequenceEqual(new long[]{1,2})||!active.SelectContacts||active.SelectNonContacts)throw new Exception("Mode switch lost excluded draft");
  active=modes.Switch(active,false);if(!active.ChatIds.SequenceEqual(new long[]{9})||!active.SelectNonContacts)throw new Exception("Mode switch lost included draft");
  modes=new DesktopBusinessRecipientModes(true);active=modes.Switch(CloneRecipients(original),false);
  if(!active.ChatIds.SequenceEqual(new long[]{1,2})||!active.ExcludedChatIds.SequenceEqual(new long[]{3})||active.SelectContacts)throw new Exception("Bot mode failed to retain global chat lists or isolate category flags");
  SetRecipientChatIds(active,new long[]{5},true);active=modes.Switch(active,true);
  if(!active.ExcludedChatIds.SequenceEqual(new long[]{5})||!active.SelectContacts)throw new Exception("Bot mode lost edits to the inactive chat list");
  var rightNames=new[]{"CanReply","CanReadMessages","CanDeleteSentMessages","CanDeleteAllMessages","CanEditName","CanEditBio","CanEditProfilePhoto","CanEditUsername","CanViewGiftsAndStars","CanSellGifts","CanChangeGiftSettings","CanTransferAndUpgradeGifts","CanTransferStars","CanManageStories"};
  for(int bit=0;bit<14;bit++){
   var flags=new bool[14];flags[bit]=true;var rights=BuildRights(flags);
   for(int i=0;i<14;i++)if((bool)typeof(BusinessBotRights).GetField(rightNames[i]).GetValue(rights)!=(i==bit))throw new Exception("Bot permission changed unrelated rights");
  }
 }
}
'@
Add-Type -TypeDefinition (($probe.Replace('METHODS', "$split`n$build`n$change`n$startPage`n$samePage`n$cloneRecipients`n$setRecipientIds`n$botRights")) + $recipientModes)
[DesktopBusinessProbe]::Run()
'PASS: actual Business methods preserve weekly/overnight/Sunday hours, merge overlaps, track location/intro edits, retain selected stickers, isolate unsaved recipient drafts and map all 14 bot rights independently with mocks; no account or paid requests.'

