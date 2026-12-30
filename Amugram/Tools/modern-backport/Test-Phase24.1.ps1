$ErrorActionPreference = 'Stop'
$sourceRoot = Join-Path $PSScriptRoot '../../Amugram'
function Read-Method([string]$Path, [string]$Signature) {
    $source = [IO.File]::ReadAllText($Path)
    $start = $source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Method not found: $Signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 1; $end = $open + 1
    while ($depth -gt 0 -and $end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        if ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw 'Unbalanced method' }
    return $source.Substring($start, $end - $start)
}
$helper = Join-Path $sourceRoot 'Common/ModernMessageHelper.cs'
$business = Join-Path $sourceRoot 'Views/Popups/BusinessSettingsPopup.cs'
$tasks = Read-Method $helper 'public static InputChecklistTask[] ParseTasks'
$hours = Read-Method $business 'internal static BusinessOpeningHoursInterval[] ParseHours'
$format = Read-Method $business 'private static string FormatInterval'
$text = [regex]::Match([IO.File]::ReadAllText($helper), 'public static FormattedText Text\([^\r\n]+').Value
if (!$text) { throw 'Text method missing' }
$store = [IO.File]::ReadAllText((Join-Path $sourceRoot 'Services/ModernFeaturesStore.cs'))
$stubs = @'
using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Globalization;
using Telegram.Td.Api;
namespace Telegram.Td.Api {
 public class BaseObject {}
 public class TextEntity {}
 public class FormattedText { public string Text; public FormattedText(string t, TextEntity[] e) {Text=t;} }
 public class ChecklistTask { public int Id; public FormattedText Text; }
 public class Checklist { public List<ChecklistTask> Tasks; }
 public class InputChecklistTask { public int Id; public FormattedText Text; public InputChecklistTask(int i,FormattedText t){Id=i;Text=t;} }
 public class BusinessOpeningHoursInterval { public int StartMinute,EndMinute; public BusinessOpeningHoursInterval(int s,int e){StartMinute=s;EndMinute=e;} }
 public class SavedMessagesTopic {public long Id,Order;}
 public class ChatActiveStories {public long ChatId;}
 public class DirectMessagesChatTopic {public long ChatId,Id;}
 public class QuickReplyShortcut {public int Id;}
 public class QuickReplyMessage {}
 public class UpdateSavedMessagesTopic:BaseObject {public SavedMessagesTopic Topic;}
 public class UpdateChatActiveStories:BaseObject {public ChatActiveStories ActiveStories;}
 public class UpdateDirectMessagesChatTopic:BaseObject {public DirectMessagesChatTopic Topic;}
 public class UpdateQuickReplyShortcut:BaseObject {public QuickReplyShortcut Shortcut;}
 public class UpdateQuickReplyShortcutDeleted:BaseObject {public int ShortcutId;}
 public class UpdateQuickReplyShortcutMessages:BaseObject {public int ShortcutId;public IList<QuickReplyMessage> Messages;}
 public class AuthorizationState {}
 public class AuthorizationStateClosed:AuthorizationState {}
 public class AuthorizationStateLoggingOut:AuthorizationState {}
 public class UpdateAuthorizationState:BaseObject {public AuthorizationState AuthorizationState;}
}
'@
$tests = @'
 static void Check(bool condition,string name){if(!condition)throw new Exception(name);}
 static void Reject(string hours){try{ParseHours(hours);}catch(InvalidOperationException){return;}throw new Exception("Accepted invalid hours: "+hours);}
 public static string Run(){
  var tasks=ParseTasks("  first \r\n\n second\nfirst  ");
  Check(tasks.Length==3 && tasks[0].Text.Text=="first","blank tasks and trimming");
  Check(tasks.Select(x=>x.Id).Distinct().Count()==3,"duplicate labels have distinct IDs");
  var original=new Checklist{Tasks=new List<ChecklistTask>{new ChecklistTask{Id=5,Text=Text("one")},new ChecklistTask{Id=20,Text=Text("two")}}};
  var reordered=ParseTasks("two\none\nnew",original);
  Check(reordered[0].Id==20 && reordered[1].Id==5 && reordered[2].Id==21,"reorder and new task IDs");
  Check(original.Tasks.Count==2,"original tasks not mutated");
  Check(ParseTasks(" \r\n").Length==0,"empty tasks");
  var interval=ParseHours("2 10:00-18:00\n1 09:00-12:00");
  Check(interval[0].StartMinute==540 && interval[1].StartMinute==2040,"hours sorted with day offsets");
  Check(ParseHours("7 22:00-02:00")[0].EndMinute==10200,"overnight Sunday");
  foreach(var item in new[]{new BusinessOpeningHoursInterval(0,10080),new BusinessOpeningHoursInterval(9900,10200),new BusinessOpeningHoursInterval(540,1080)}) {
   var parsed=ParseHours(FormatInterval(item))[0];Check(parsed.StartMinute==item.StartMinute && parsed.EndMinute==item.EndMinute,"hours roundtrip incl whole week");
  }
  Reject("0 09:00-18:00"); Reject("1 25:00-18:00"); Reject("1 09:00-12:00\n1 11:00-13:00");
  Reject("1 00:00-02:00\n7 23:00-01:00"); Reject("1 09:00 - 1 08:00");
  var a=new Amugram.Services.ModernFeaturesStore(); var b=new Amugram.Services.ModernFeaturesStore();
  a.Update(new UpdateChatActiveStories{ActiveStories=new ChatActiveStories{ChatId=1}});
  Check(b.Stories.IsEmpty && a.Stories.Count==1,"account isolation");
  System.Threading.Tasks.Parallel.For(2,100,i=>a.Update(new UpdateChatActiveStories{ActiveStories=new ChatActiveStories{ChatId=i}}));
  Check(a.Stories.Count==99,"concurrent TDLib updates");
  a.Update(new UpdateQuickReplyShortcut{Shortcut=new QuickReplyShortcut{Id=2}});
  a.Update(new UpdateQuickReplyShortcutMessages{ShortcutId=2,Messages=new List<QuickReplyMessage>{new QuickReplyMessage()}});
  a.Update(new UpdateQuickReplyShortcutDeleted{ShortcutId=2});
  Check(a.QuickReplies.IsEmpty && a.QuickReplyMessages.IsEmpty,"deleted reply cleanup");
  a.Update(new UpdateChatActiveStories{ActiveStories=new ChatActiveStories{ChatId=8}});
  a.Update(new UpdateDirectMessagesChatTopic{Topic=new DirectMessagesChatTopic{ChatId=8,Id=1}});
  a.Update(new UpdateDirectMessagesChatTopic{Topic=new DirectMessagesChatTopic{ChatId=9,Id=1}});
  Check(a.DirectTopics.Count==2,"topic IDs scoped to channel");
  a.Update(new UpdateAuthorizationState{AuthorizationState=new AuthorizationStateLoggingOut()});
  Check(a.Stories.IsEmpty && a.DirectTopics.IsEmpty,"logout clears all caches");
  return "PASS: task IDs, duplicate labels, immutable original, hours/week roundtrip, overlap validation, concurrent updates, account/topic isolation, reply deletion, logout.";
 }
'@
# Compile the actual pure methods/store with small TDLib-shaped data stubs.
$storeBody = $store.Substring($store.IndexOf('namespace Amugram.Services'))
$code = $stubs + "`npublic static class Phase24Rules {`n" + $text + "`n" + $tasks + "`n" + $hours + "`n" + $format + "`n" + $tests + "`n}`n" + $storeBody
Add-Type -TypeDefinition $code
[Phase24Rules]::Run()
