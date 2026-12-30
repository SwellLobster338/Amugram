$ErrorActionPreference = 'Stop'
function Read-Method($path, $signature) {
    $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $path))
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    return $source.Substring($start, $end - $start)
}
$selector = Read-Method '../../Amugram/Views/ChatView.Bubbles.xaml.cs' 'private string SelectTemplateCore(object item)'
$suspend = Read-Method '../../Amugram/Navigation/BootStrapper.cs' 'public async Task AutoSuspendAllFramesAsync('
$pixels = Read-Method '../../Amugram/Controls/CustomEmojiInlineHelper.cs' 'internal static bool HasVisiblePixels('
$bounds = Read-Method '../../Amugram/Controls/Cells/ChatCell.xaml.cs' 'private static bool IsPreviewEmojiVisible('
$emojiBlock = Read-Method '../../Amugram/Controls/Messages/MessageBubble.xaml.cs' 'else if (content is MessageBigEmoji bigEmoji)'
$emojiBlock = $emojiBlock.Substring(5) # actual media branch, without the leading else
$stub = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
class Chat { public object Type; }
class ChatTypeBasicGroup {}
class ChatTypeSupergroup {}
class MessageChatChangePhoto {}
class MessageHeaderUnread {}
class MessageViewModel {
 public bool IsOutgoing,IsChannelPost,Service,Saved;
 public object Content;
 public bool IsService(){return Service;}
 public bool IsSaved(){return Saved;}
 public Chat GetChat(){return new Chat();}
}
public class SuspendingEventArgs {}
class ExtendedExecutionSession { public ExtendedExecutionSession(){throw new Exception("Do not create an extension during suspension");} }
class MessageBigEmoji { public FormattedText Text; }
class FormattedText { public string Text; public IList<TextEntity> Entities; }
class TextEntity { public int Offset,Length; public object Type; }
class TextEntityTypeCustomEmoji { public long CustomEmojiId; }
enum Orientation {Horizontal}
class StackPanel { public Orientation Orientation; public List<object> Children=new List<object>(); }
class TextBlock {public string Text;public double FontSize;public object FontFamily;}
class ContentControl { public double Size; public string Fallback; }
class MediaHost {public object Child;}
class CustomEmojiInlineHelper {
 public static Dictionary<long,List<ContentControl>> Targets;
 public static ContentControl CreatePlaceholder(string fallback,double size){return new ContentControl {Fallback=fallback,Size=size};}
 public static void LoadAsync(MessageViewModel message,Dictionary<long,List<ContentControl>> targets,double size,bool animate){Targets=targets;if(animate)throw new Exception("Inline Canvas reintroduced");}
}
public class PresentationProbe {
 int Saves;
 MediaHost Media=new MediaHost();
 TextBlock Message=new TextBlock();
 void DebugWrite(string text){}
 Task SuspendAllFramesAsync(){Saves++;return Task.CompletedTask;}
'@
$checks = @'
 public static void Run(){
  var p=new PresentationProbe();
  if(p.SelectTemplateCore(new MessageViewModel {IsOutgoing=true,IsChannelPost=true})!="FriendMessageTemplate")throw new Exception("Own channel post moved right");
  if(p.SelectTemplateCore(new MessageViewModel {IsOutgoing=true})!="UserMessageTemplate")throw new Exception("Private outgoing changed");
  if(p.SelectTemplateCore(new MessageViewModel {IsOutgoing=true,Saved=true})!="ChatFriendMessageTemplate")throw new Exception("Saved Messages changed");
  p.AutoSuspendAllFramesAsync(null,new SuspendingEventArgs(),true).GetAwaiter().GetResult();
  p.AutoSuspendAllFramesAsync(null,new SuspendingEventArgs(),false).GetAwaiter().GetResult();
  if(p.Saves!=2)throw new Exception("Suspension must save once in both modes");
  if(HasVisiblePixels(new byte[]{255,255,255,0}) || HasVisiblePixels(null))throw new Exception("Transparent preview accepted");
  if(!HasVisiblePixels(new byte[]{0,0,0,1}))throw new Exception("Black opaque emoji discarded");
  if(!IsPreviewEmojiVisible(0,20,100) || IsPreviewEmojiVisible(75,20,100) || IsPreviewEmojiVisible(-1,20,100) || IsPreviewEmojiVisible(double.NaN,20,100))throw new Exception("Emoji clipping ignores the ellipsis/bounds");
  var emoji=new MessageBigEmoji {Text=new FormattedText {Text="xy",Entities=new[]{new TextEntity {Offset=0,Length=1,Type=new TextEntityTypeCustomEmoji {CustomEmojiId=42}},new TextEntity {Offset=1,Length=1,Type=new TextEntityTypeCustomEmoji {CustomEmojiId=99}}}}};
  p.Paint(emoji,new MessageViewModel());
  var row=p.Media.Child as StackPanel;
  if(row==null || row.Children.Count!=2 || CustomEmojiInlineHelper.Targets.Count!=2)throw new Exception("Emoji-only message lost its media or identity");
  foreach(ContentControl slot in row.Children)if(slot.Size!=40 || string.IsNullOrEmpty(slot.Fallback))throw new Exception("Unmeasured empty emoji slot");
  p.Paint(new MessageBigEmoji {Text=new FormattedText {Text="x",Entities=new TextEntity[0]}},new MessageViewModel());
  if(!(((StackPanel)p.Media.Child).Children[0] is TextBlock))throw new Exception("Ordinary big emoji lost its glyph");
 }
}
'@
Add-Type -TypeDefinition ($stub + $selector + $suspend + $pixels + $bounds + 'void Paint(object content, MessageViewModel message){' + $emojiBlock + '}' + $checks) -CompilerOptions '/nowarn:0649'
[PresentationProbe]::Run()
'PASS: actual channel/private/saved template selection, suspension with an unavailable extension, transparent/opaque pixels, and emoji-only media with multiple custom IDs and ordinary fallback.'
