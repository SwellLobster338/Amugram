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
    return $source.Substring($start, $end - $start)
}
$brief = Read-Method (Join-Path $sourceRoot 'Controls/Cells/ChatCell.xaml.cs') 'private string UpdateBriefLabel(Chat chat, Message value, bool showContent, bool draft)'
$summary = Read-Method (Join-Path $sourceRoot 'Common/ModernMessageHelper.cs') 'public static string Summary(MessageContent content)'
$types = [regex]::Matches(($brief + $summary), 'case (Message\w+) ') | ForEach-Object { $_.Groups[1].Value } | Where-Object { $_ -ne 'MessageRichMessage' } | Sort-Object -Unique
$classes = ($types | ForEach-Object { "public class $_ : MessageContent {}" }) -join "`n"
$stubs = @'
using System;
using System.Collections.Generic;
using Telegram.Td.Api;
namespace Amugram.Services {public class LocaleService {public static LocaleService Current=new LocaleService();public string GetString(string key){return key=="Additional.BackportText244"?"Подарок · ":key;}}}
namespace Telegram.Td.Api {
 public class FormattedText {public string Text="";public override string ToString(){throw new Exception("TDLib object serialized into user-facing text");}}
 public class PollData {public FormattedText Question=new FormattedText();}
 public class ChecklistData {public FormattedText Title;}
 public class GiftData {public string Title;public long Number,StarCount;}
 public class MessageContent {
  public FormattedText Caption=new FormattedText(), Text=new FormattedText();
  public PollData Poll=new PollData();
  public string Emoji="🎲"; public ChecklistData List; public GiftData Gift;
  public IList<int> MarkedAsDoneTaskIds,MarkedAsNotDoneTaskIds;
  public IList<object> Tasks; public long StarCount;
 }
 public class Message {public MessageContent Content;}
 public class DraftMessageContentText {public FormattedText Text;}
 public class RichMessage {public string PreviewText;}
 public class MessageRichMessage : MessageContent {public RichMessage Message;}
 public class DraftMessageContentRichMessage {public RichMessage Message;}
 public class DraftData {public object Content;}
 public class Chat {public DraftData DraftMessage;}
'@
$probe = @'
static class Strings {public static class Resources {public const string Message="Message";}}
static class CustomEmojiInlineHelper {public static string HideCustomEmojiFallbacks(FormattedText text) {return text?.Text??"";}}
static class RichMessageText {public static FormattedText PreviewForChatList(RichMessage message,int limit=150) {return new FormattedText {Text=message?.PreviewText??""};}}
static class Automation {public static string GetSummary(object service,Message message) {return "";}}
public class PreviewProbe {
 private object _protoService = null;
 private string GetRichMessagePreview(MessageRichMessage message) {return "";}
'@
$checks = @'
 public static void Run() {
  var probe=new PreviewProbe();
  foreach(var content in new MessageContent[]{new MessageSticker(),new MessageAnimatedEmoji(),new MessageVideoNote(),
    new MessageGift(),new MessageUpgradedGift(),new MessageChecklist(),new MessageChecklistTasksAdded(),new MessageChecklistTasksDone(),new MessagePaidMedia()}) {
   var text=probe.UpdateBriefLabel(new Chat(),new Message{Content=content},true,false);
   // W10M Run.put_Text rejects null, as shown by the supplied crash stack.
   if(text==null) throw new ArgumentNullException(content.GetType().Name);
  }
  if(probe.UpdateBriefLabel(new Chat(),new Message{Content=new MessageSticker()},true,false)!="") throw new Exception("Sticker preview must remain empty");
  var poll=new MessagePoll();poll.Poll.Question.Text="В каком обновлении делаем это?";
  if(probe.UpdateBriefLabel(new Chat(),new Message{Content=poll},true,false)!=poll.Poll.Question.Text)throw new Exception("Poll question preview");
  var gift=new MessageGift {Gift=new GiftData{StarCount=25}};
  if(probe.UpdateBriefLabel(new Chat(),new Message{Content=gift},true,false)!="Подарок · 25 Stars") throw new Exception("Gift preview");
  var richDraftChat=new Chat {DraftMessage=new DraftData {Content=new DraftMessageContentRichMessage {Message=new RichMessage {PreviewText="Rich draft preview"}}}};
  if(probe.UpdateBriefLabel(richDraftChat,new Message{Content=new MessageSticker()},true,true)!="Rich draft preview") throw new Exception("Rich-message draft preview");
 }
}
'@
Add-Type -TypeDefinition ($stubs + $classes + "`n}`nstatic class ModernMessageHelper {" + $summary + "}`n" + $probe + $brief + $checks)
[PreviewProbe]::Run()
'PASS: actual ChatCell.UpdateBriefLabel and ModernMessageHelper.Summary: legacy media never return null; complete/incomplete gifts and checklists render safely.'
