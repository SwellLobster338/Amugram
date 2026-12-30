$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
function Read-Method([string]$path, [string]$signature) {
    $source = [IO.File]::ReadAllText($path)
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Method missing: $signature" }
    $body = $source.IndexOf('{', $start); $depth = 0
    for ($i = $body; $i -lt $source.Length; ++$i) {
        if ($source[$i] -eq '{') { ++$depth }
        if ($source[$i] -eq '}' -and --$depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
    }
    throw 'Unbalanced method'
}
$gift = [IO.File]::ReadAllText((Join-Path $root 'Common/ProfileGiftHelper.cs'))
$gift = $gift.Substring($gift.IndexOf('namespace Amugram.Common'))
$tabs = Read-Method (Join-Path $root 'Views/Chats/ChatSharedMediaView.xaml.cs') 'private int LegacyTabIndex()'
$story = Read-Method (Join-Path $root 'Views/MainPage.xaml.cs') 'public Task OpenProfileStoryAsync'
$stubs = @'
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using Telegram.Td.Api;
namespace Telegram.Td.Api {
 public class ReceivedGift {public string ReceivedGiftId;}
 public class StoryInfo {public int StoryId;public StoryInfo(int id,int date,bool close,bool live){StoryId=id;}}
 public class ChatActiveStories {public long ChatId;public IList<StoryInfo> Stories;}
}
namespace Amugram.Services {
 public sealed class LocaleService {
  public static readonly LocaleService Current=new LocaleService();
  public string Language=>"en";
  public string GetString(string key)=>key;
 }
}
public interface IProtoService {}
public class Service:IProtoService {}
public class PivotItem {public object Content=new object();}
public class Host {public List<object> Items=new List<object>();public int SelectedIndex;}
public class ProfileMediaProbe {
 private readonly Host ScrollingHost=new Host();private readonly List<PivotItem> _modernTabs=new List<PivotItem>();private object _tab;
 private class Model {public IProtoService ProtoService;}
 private readonly Model ViewModel=new Model{ProtoService=new Service()};
 private int Closed,Opened,Selected;private ChatActiveStories Active;
 private void CloseActiveStoryViewer(bool clear){Closed++;}
 private Task OpenActiveStorySequenceAsync(ChatActiveStories active,int selected){Opened++;Active=active;Selected=selected;return Task.CompletedTask;}
'@
$checks = @'
 static void Check(bool value,string name){if(!value)throw new Exception(name);}
 public static void Run(){
  var gifts=new List<ReceivedGift>();
  for(int page=0;page<3;page++)for(int i=0;i<40;i++)Check(Amugram.Common.ProfileGiftHelper.Add(gifts,new ReceivedGift{ReceivedGiftId=i%2==0?"":null}),"public gifts collapsed");
  Check(gifts.Count==120,"public pagination count");
  Check(Amugram.Common.ProfileGiftHelper.Add(gifts,new ReceivedGift{ReceivedGiftId="own-1"}),"owned gift missing");
  Check(!Amugram.Common.ProfileGiftHelper.Add(gifts,new ReceivedGift{ReceivedGiftId="own-1"}),"owned duplicate retained");
  Check(!Amugram.Common.ProfileGiftHelper.Add(gifts,null),"null gift accepted");
  var probe=new ProfileMediaProbe();var posts=new PivotItem();var giftTab=new PivotItem();
  probe._modernTabs.Add(posts);probe._modernTabs.Add(giftTab);
  probe._tab=new object();var member=new PivotItem{Content=probe._tab};
  probe.ScrollingHost.Items.AddRange(new object[]{member,new PivotItem(),new PivotItem(),new PivotItem(),new PivotItem(),new PivotItem()});
  for(int i=0;i<5;i++){probe.ScrollingHost.SelectedIndex=i+1;Check(probe.LegacyTabIndex()==i,"media mapping with members and separate modern host");}
  probe.ScrollingHost.Items.Remove(member);
  for(int i=0;i<5;i++){probe.ScrollingHost.SelectedIndex=i;Check(probe.LegacyTabIndex()==i,"media mapping without members");}
  var sequence=new[]{new StoryInfo(5,0,false,false),new StoryInfo(7,0,false,false),new StoryInfo(5,0,false,false),new StoryInfo(-1,0,false,false)};
  probe.OpenProfileStoryAsync(probe.ViewModel.ProtoService,42,7,sequence).GetAwaiter().GetResult();
  Check(probe.Closed==1&&probe.Opened==1&&probe.Selected==7&&probe.Active.ChatId==42,"existing viewer routing");
  Check(probe.Active.Stories.Count==2&&probe.Active.Stories.Any(x=>x.StoryId==5),"profile sequence lost or duplicated");
  probe.OpenProfileStoryAsync(probe.ViewModel.ProtoService,42,9,null).GetAwaiter().GetResult();
  Check(probe.Active.Stories.Count==1&&probe.Active.Stories[0].StoryId==9,"archived story absent from active stories");
  try{probe.OpenProfileStoryAsync(new Service(),42,7,sequence);throw new Exception("account switch accepted");}catch(InvalidOperationException){}
  Check(probe.Opened==2,"wrong account opened viewer");
 }
}
'@
Add-Type -TypeDefinition ($stubs + "`n" + $tabs + "`n" + $story + "`n" + $checks + "`n" + $gift)
[ProfileMediaProbe]::Run()
Write-Output 'PASS: public gifts with absent IDs, pagination, owned deduplication, legacy tabs, existing story viewer/sequence, account guard'
