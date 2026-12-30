$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs'))
$start = $source.IndexOf('private void ProcessEmoji(Chat chat, IList<MessageViewModel> messages)')
$open = $source.IndexOf('{', $start); $depth = 1; $end = $open + 1
while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
$method = $source.Substring($start, $end - $start)
$stub = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
class Chat {}
class TextEntity {public object Type;public int Offset,Length; public TextEntity(){} public TextEntity(int o,int l,object t){Offset=o;Length=l;Type=t;}}
class TextEntityTypeCustomEmoji {public long Id; public TextEntityTypeCustomEmoji(){} public TextEntityTypeCustomEmoji(long id){Id=id;}}
class StickerFullTypeCustomEmoji {public long CustomEmojiId;}
class TextEntityTypeBold {}
class FormattedText {public string Text; public IList<TextEntity> Entities;public FormattedText(){} public FormattedText(string text,IList<TextEntity> entities){Text=text;Entities=entities;}}
class MessageText {public FormattedText Text;}
class Sticker {public string Emoji;public object FullType;}
class StickerSet {public IList<Sticker> Stickers;}
class AnimatedEmoji {public Sticker Sticker {get;set;}}
class MessageAnimatedEmoji {public AnimatedEmoji AnimatedEmoji {get;set;}public string Emoji;}
class MessageSticker {public Sticker Sticker;public MessageSticker(Sticker sticker,bool unused){Sticker=sticker;}}
class MessageBigEmoji {public FormattedText Text; public MessageBigEmoji(FormattedText text,int count){Text=text;}}
class MessageViewModel {public object Content,GeneratedContent;}
enum AnimatedSetType {Emoji}
static class Emoji {public static bool TryCountEmojis(string value,out int count,int max){count=value.Split(' ').Length;return value!="y";}public static string RemoveModifiers(string value,bool unused){return value;}}
class FakeService {
 public StickerSet Set=new StickerSet {Stickers=new[]{new Sticker {Emoji="✝️"}}};
 public bool TryGetAnimatedSet(AnimatedSetType unused,out StickerSet set){set=Set;return true;}
 public Task GetAnimatedSetAsync(AnimatedSetType unused){return Task.CompletedTask;}
}
public class EmojiIdentityProbe {
 private FakeService ProtoService=new FakeService();
'@
$checks = @'
 public static void Run(){
  var probe=new EmojiIdentityProbe();
  var original=new FormattedText {Text="✝️",Entities=new[]{new TextEntity {Type=new TextEntityTypeCustomEmoji {Id=42}}}};
  var custom=new MessageViewModel {Content=new MessageText {Text=original}};
  var ordinary=new MessageViewModel {Content=new MessageText {Text=new FormattedText {Text="✝️",Entities=new TextEntity[0]}}};
  var bold=new MessageViewModel {Content=new MessageText {Text=new FormattedText {Text="✝️",Entities=new[]{new TextEntity {Type=new TextEntityTypeBold()}}}}};
  probe.ProcessEmoji(new Chat(),new[]{custom,ordinary,bold});
  if(!(custom.GeneratedContent is MessageBigEmoji) || !Object.ReferenceEquals(((MessageBigEmoji)custom.GeneratedContent).Text,original))throw new Exception("Custom emoji was substituted by the fallback's regular sticker");
  if(!(ordinary.GeneratedContent is MessageSticker))throw new Exception("Ordinary animated emoji regression");
  if(bold.GeneratedContent!=null)throw new Exception("Formatted emoji lost its styling");
  var letterText=new FormattedText("y",new[]{new TextEntity(0,1,new TextEntityTypeCustomEmoji(77))});
  var letter=new MessageViewModel {Content=new MessageText {Text=letterText}};
  var animated=new MessageViewModel {Content=new MessageAnimatedEmoji {Emoji="y",AnimatedEmoji=new AnimatedEmoji {Sticker=new Sticker {FullType=new StickerFullTypeCustomEmoji {CustomEmojiId=78}}}}};
  var missing=new MessageViewModel {Content=new MessageAnimatedEmoji {Emoji="🙂"}};
  probe.ProcessEmoji(new Chat(),new[]{letter,animated,missing});
  if(!(letter.GeneratedContent is MessageBigEmoji) || !Object.ReferenceEquals(((MessageBigEmoji)letter.GeneratedContent).Text,letterText))throw new Exception("Single custom letter was not measured as emoji media");
  if(!(animated.GeneratedContent is MessageBigEmoji) || ((TextEntityTypeCustomEmoji)((MessageBigEmoji)animated.GeneratedContent).Text.Entities[0].Type).Id!=78)throw new Exception("Animated custom ID lost");
  if(!(missing.GeneratedContent is MessageBigEmoji))throw new Exception("Missing animated sticker produced empty content");
 }
}
'@
Add-Type -TypeDefinition ($stub + $method + $checks)
[EmojiIdentityProbe]::Run()
'PASS: actual ProcessEmoji preserves custom IDs even with a matching cached standard sticker; preserves formatting; regular animated emoji still works.'

