$ErrorActionPreference='Stop'
$common=Join-Path $PSScriptRoot '../../Amugram/Common'
$stub=@'
using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Globalization; using System.Reflection; using System.Text; using Telegram.Td.Api; using Amugram.Common; using Amugram.Services; using Newtonsoft.Json.Linq;
namespace Telegram.Td.Api {
public class BaseObject {}
public class DateTimeFormattingType {}
public class DateTimeFormattingTypeRelative:DateTimeFormattingType {}
public class DateTimePartPrecisionShort:DateTimePartPrecision {}
public class DateTimePartPrecision {}
public class PageBlock {}
public class RichText {}
public class TextEntityType {}
public class DateTimeFormattingTypeAbsolute:DateTimeFormattingType {public DateTimePartPrecision TimePrecision {get;set;} public DateTimePartPrecision DatePrecision {get;set;} public bool ShowDayOfWeek {get;set;} public DateTimeFormattingTypeAbsolute(){} public DateTimeFormattingTypeAbsolute(DateTimePartPrecision time_precision,DateTimePartPrecision date_precision,bool show_day_of_week){TimePrecision=time_precision;DatePrecision=date_precision;ShowDayOfWeek=show_day_of_week;}}
public class DateTimePartPrecisionLong:DateTimePartPrecision { public DateTimePartPrecisionLong(){} }
public class DateTimePartPrecisionNone:DateTimePartPrecision { public DateTimePartPrecisionNone(){} }
public class FormattedText:BaseObject {public string Text {get;set;} public IList<TextEntity> Entities {get;set;} public FormattedText(){} public FormattedText(string text,IList<TextEntity> entities){Text=text;Entities=entities;}}
public class PageBlockAnchor:PageBlock {public string Name {get;set;} public PageBlockAnchor(){} public PageBlockAnchor(string name){Name=name;}}
public class PageBlockBlockQuote:PageBlock {public IList<PageBlock> Blocks {get;set;} public RichText Credit {get;set;} public PageBlockBlockQuote(){} public PageBlockBlockQuote(IList<PageBlock> blocks,RichText credit){Blocks=blocks;Credit=credit;}}
public class PageBlockButtonRow:PageBlock {public IList<object> Buttons {get;set;} public object Align {get;set;} public PageBlockButtonRow(){} public PageBlockButtonRow(IList<object> buttons,object align){Buttons=buttons;Align=align;}}
public class PageBlockTitle:PageBlock {public RichText Title {get;set;}}
public class PageBlockHeader:PageBlock {public RichText Header {get;set;}}
public class PageBlockParagraph:PageBlock {public RichText Text {get;set;} public PageBlockParagraph(){} public PageBlockParagraph(RichText text){Text=text;}}
public class PageBlockList:PageBlock {public IList<PageBlockListItem> Items {get;set;}}
public class PageBlockListItem {public IList<PageBlock> Blocks {get;set;} public int Value {get;set;} public string Label {get;set;} public bool HasCheckbox {get;set;} public bool IsChecked {get;set;}}
public class PageBlockPhoto:PageBlock {}
public class PageBlockMap:PageBlock {public PageBlockCaption Caption {get;set;}}
public class PageBlockCaption:BaseObject {public RichText Text {get;set;} public RichText Credit {get;set;} public PageBlockCaption(){} public PageBlockCaption(RichText text,RichText credit){Text=text;Credit=credit;}}
public class PageBlockTable:PageBlock {public RichText Caption {get;set;} public IList<IList<PageBlockTableCell>> Cells {get;set;} public bool IsBordered {get;set;} public bool IsStriped {get;set;} public bool IsCompact {get;set;} public PageBlockTable(){} public PageBlockTable(RichText caption,IList<IList<PageBlockTableCell>> cells,bool is_bordered,bool is_striped,bool is_compact){Caption=caption;Cells=cells;IsBordered=is_bordered;IsStriped=is_striped;IsCompact=is_compact;}}
public class PageBlockTableCell:BaseObject {public RichText Text {get;set;} public bool IsHeader {get;set;} public int Colspan {get;set;} public int Rowspan {get;set;} public object Align {get;set;} public object Valign {get;set;} public PageBlockTableCell(){} public PageBlockTableCell(RichText text,bool is_header,int colspan,int rowspan,object align,object valign){Text=text;IsHeader=is_header;Colspan=colspan;Rowspan=rowspan;Align=align;Valign=valign;}}
public class RichMessage:BaseObject {public IList<PageBlock> Blocks {get;set;} public bool IsRtl {get;set;} public bool IsFull {get;set;} public RichMessage(){} public RichMessage(IList<PageBlock> blocks,bool is_rtl,bool is_full){Blocks=blocks;IsRtl=is_rtl;IsFull=is_full;}}
public class RichTextAnchorLink:RichText {public RichText Text {get;set;} public string AnchorName {get;set;} public string Url {get;set;} public RichTextAnchorLink(){} public RichTextAnchorLink(RichText text,string anchor_name,string url){Text=text;AnchorName=anchor_name;Url=url;}}
public class RichTextBankCardNumber:RichText {public RichText Text {get;set;} public string BankCardNumber {get;set;} public RichTextBankCardNumber(){} public RichTextBankCardNumber(RichText text,string bank_card_number){Text=text;BankCardNumber=bank_card_number;}}
public class RichTextBold:RichText {public RichText Text {get;set;} public RichTextBold(){} public RichTextBold(RichText text){Text=text;}}
public class RichTextBotCommand:RichText {public RichText Text {get;set;} public string BotCommand {get;set;} public RichTextBotCommand(){} public RichTextBotCommand(RichText text,string bot_command){Text=text;BotCommand=bot_command;}}
public class InlineButton {public RichText Text {get;set;} public object Style {get;set;} public object Type {get;set;} }
public class RichTextButton:RichText {public InlineButton Button {get;set;} public RichTextButton(){} public RichTextButton(InlineButton button){Button=button;}}
public class RichTextCashtag:RichText {public RichText Text {get;set;} public string Cashtag {get;set;} public RichTextCashtag(){} public RichTextCashtag(RichText text,string cashtag){Text=text;Cashtag=cashtag;}}
public class RichTextCustomEmoji:RichText {public long CustomEmojiId {get;set;} public string AlternativeText {get;set;} public RichTextCustomEmoji(){} public RichTextCustomEmoji(long custom_emoji_id,string alternative_text){CustomEmojiId=custom_emoji_id;AlternativeText=alternative_text;}}
public class RichTextDateTime:RichText {public RichText Text {get;set;} public int UnixTime {get;set;} public DateTimeFormattingType FormattingType {get;set;} public RichTextDateTime(){} public RichTextDateTime(RichText text,int unix_time,DateTimeFormattingType formatting_type){Text=text;UnixTime=unix_time;FormattingType=formatting_type;}}
public class RichTextDiff:RichText {public RichText Text {get;set;} public RichText OldText {get;set;} public RichTextDiff(){} public RichTextDiff(RichText text,RichText old_text){Text=text;OldText=old_text;}}
public class RichTextEmailAddress:RichText {public RichText Text {get;set;} public string EmailAddress {get;set;} public RichTextEmailAddress(){} public RichTextEmailAddress(RichText text,string email_address){Text=text;EmailAddress=email_address;}}
public class RichTextFixed:RichText {public RichText Text {get;set;} public RichTextFixed(){} public RichTextFixed(RichText text){Text=text;}}
public class RichTextHashtag:RichText {public RichText Text {get;set;} public string Hashtag {get;set;} public RichTextHashtag(){} public RichTextHashtag(RichText text,string hashtag){Text=text;Hashtag=hashtag;}}
public class RichTextItalic:RichText {public RichText Text {get;set;} public RichTextItalic(){} public RichTextItalic(RichText text){Text=text;}}
public class RichTextMarked:RichText {public RichText Text {get;set;} public RichTextMarked(){} public RichTextMarked(RichText text){Text=text;}}
public class RichTextMathematicalExpression:RichText {public string Expression {get;set;} public RichTextMathematicalExpression(){} public RichTextMathematicalExpression(string expression){Expression=expression;}}
public class RichTextMention:RichText {public RichText Text {get;set;} public string Username {get;set;} public RichTextMention(){} public RichTextMention(RichText text,string username){Text=text;Username=username;}}
public class RichTextMentionName:RichText {public RichText Text {get;set;} public long UserId {get;set;} public RichTextMentionName(){} public RichTextMentionName(RichText text,long user_id){Text=text;UserId=user_id;}}
public class RichTextPhoneNumber:RichText {public RichText Text {get;set;} public string PhoneNumber {get;set;} public RichTextPhoneNumber(){} public RichTextPhoneNumber(RichText text,string phone_number){Text=text;PhoneNumber=phone_number;}}
public class RichTextPlain:RichText {public string Text {get;set;} public RichTextPlain(){} public RichTextPlain(string text){Text=text;}}
public class RichTextReferenceLink:RichText {public RichText Text {get;set;} public string ReferenceName {get;set;} public string Url {get;set;} public RichTextReferenceLink(){} public RichTextReferenceLink(RichText text,string reference_name,string url){Text=text;ReferenceName=reference_name;Url=url;}}
public class RichTextSpoiler:RichText {public RichText Text {get;set;} public RichTextSpoiler(){} public RichTextSpoiler(RichText text){Text=text;}}
public class RichTextStrikethrough:RichText {public RichText Text {get;set;} public RichTextStrikethrough(){} public RichTextStrikethrough(RichText text){Text=text;}}
public class RichTextSubscript:RichText {public RichText Text {get;set;} public RichTextSubscript(){} public RichTextSubscript(RichText text){Text=text;}}
public class RichTextSuperscript:RichText {public RichText Text {get;set;} public RichTextSuperscript(){} public RichTextSuperscript(RichText text){Text=text;}}
public class RichTextUnderline:RichText {public RichText Text {get;set;} public RichTextUnderline(){} public RichTextUnderline(RichText text){Text=text;}}
public class RichTextUrl:RichText {public RichText Text {get;set;} public string Url {get;set;} public bool IsCached {get;set;} public RichTextUrl(){} public RichTextUrl(RichText text,string url,bool is_cached){Text=text;Url=url;IsCached=is_cached;}}
public class RichTexts:RichText {public IList<RichText> Texts {get;set;} public RichTexts(){} public RichTexts(IList<RichText> texts){Texts=texts;}}
public class TextEntity:BaseObject {public int Offset {get;set;} public int Length {get;set;} public TextEntityType Type {get;set;} public TextEntity(){} public TextEntity(int offset,int length,TextEntityType type){Offset=offset;Length=length;Type=type;}}
public class TextEntityTypeBankCardNumber:TextEntityType { public TextEntityTypeBankCardNumber(){} }
public class TextEntityTypeBlockQuote:TextEntityType { public TextEntityTypeBlockQuote(){} }
public class TextEntityTypeBold:TextEntityType { public TextEntityTypeBold(){} }
public class TextEntityTypeBotCommand:TextEntityType { public TextEntityTypeBotCommand(){} }
public class TextEntityTypeCashtag:TextEntityType { public TextEntityTypeCashtag(){} }
public class TextEntityTypeCode:TextEntityType { public TextEntityTypeCode(){} }
public class TextEntityTypeCustomEmoji:TextEntityType {public long CustomEmojiId {get;set;} public TextEntityTypeCustomEmoji(){} public TextEntityTypeCustomEmoji(long custom_emoji_id){CustomEmojiId=custom_emoji_id;}}
public class TextEntityTypeDateTime:TextEntityType {public int UnixTime {get;set;} public DateTimeFormattingType FormattingType {get;set;} public TextEntityTypeDateTime(){} public TextEntityTypeDateTime(int unix_time,DateTimeFormattingType formatting_type){UnixTime=unix_time;FormattingType=formatting_type;}}
public class TextEntityTypeEmailAddress:TextEntityType { public TextEntityTypeEmailAddress(){} }
public class TextEntityTypeExpandableBlockQuote:TextEntityType { public TextEntityTypeExpandableBlockQuote(){} }
public class TextEntityTypeHashtag:TextEntityType { public TextEntityTypeHashtag(){} }
public class TextEntityTypeItalic:TextEntityType { public TextEntityTypeItalic(){} }
public class TextEntityTypeMention:TextEntityType { public TextEntityTypeMention(){} }
public class TextEntityTypeMentionName:TextEntityType {public long UserId {get;set;} public TextEntityTypeMentionName(){} public TextEntityTypeMentionName(long user_id){UserId=user_id;}}
public class TextEntityTypePhoneNumber:TextEntityType { public TextEntityTypePhoneNumber(){} }
public class TextEntityTypePre:TextEntityType { public TextEntityTypePre(){} }
public class TextEntityTypePreCode:TextEntityType {public string Language {get;set;} public TextEntityTypePreCode(){} public TextEntityTypePreCode(string language){Language=language;}}
public class TextEntityTypeSpoiler:TextEntityType { public TextEntityTypeSpoiler(){} }
public class TextEntityTypeStrikethrough:TextEntityType { public TextEntityTypeStrikethrough(){} }
public class TextEntityTypeTextUrl:TextEntityType {public string Url {get;set;} public TextEntityTypeTextUrl(){} public TextEntityTypeTextUrl(string url){Url=url;}}
public class TextEntityTypeUnderline:TextEntityType { public TextEntityTypeUnderline(){} }
}
namespace Amugram.Converters { public class BindConvert { public static BindConvert Current=new BindConvert(); public string DateExtended(int time){return time.ToString();} }}
namespace Amugram.Common { public static class RichTestExtensions { public static string ToPlainText(this RichText value){return RichMessageText.Format(value).Text;} }}
static class Strings { public static class Resources { public static string Map="Map"; public static string AttachAudio="Audio"; public static string AttachDocument="File"; public static string AttachGif="GIF"; public static string AttachPhoto="Photo"; public static string AttachVideo="Video"; public static string UnsupportedAttachment="Attachment"; } }

namespace Amugram.Services { public class LocaleService { public static LocaleService Current=new LocaleService(); public string GetString(string key){return key.EndsWith("Future")?"in {0}":key.EndsWith("Past")?"{0} ago":key.EndsWith("ChatPreviewTable")?"Table":key.EndsWith("ChatPreviewCollage")?"Collage":key.EndsWith("ChatPreviewSlideshow")?"Slideshow":"now";} }}
namespace Amugram.Common {public static class Locale {public static string Declension(string key,int count){return count+" "+key;} }}
public static class RichTextProbe {
 static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
 static RichTextPlain Plain(string text){return new RichTextPlain(text);}
 public static void Run(){
  var emoji=new RichTextCustomEmoji(42,"✝️");
  var styled=new RichTextBold(new RichTextSpoiler(new RichTexts(new RichText[]{Plain("😀"),emoji})));
  var formatted=RichMessageText.Format(styled);
  var entity=formatted.Entities.Single(e=>e.Type is TextEntityTypeCustomEmoji);
  Check(entity.Offset==2 && entity.Length==2 && ((TextEntityTypeCustomEmoji)entity.Type).CustomEmojiId==42,"UTF16/custom identity");
  var runs=TextStyleRun.GetRuns(formatted);
  Check(runs.Last().Type is TextEntityTypeCustomEmoji && runs.Last().HasFlag(TextStyle.Bold) && runs.Last().HasFlag(TextStyle.Spoiler),"Overlapping styles destroyed emoji");
  var invalid=new TextEntity(1,int.MaxValue,new TextEntityTypeBold());
  Check(TextStyleRun.GetRuns("abc",new[]{invalid,null}).Last().End==3 && invalid.Length==int.MaxValue,"Clamping mutated TDLib entity");
  Check(TextStyleRun.GetRuns((FormattedText)null).Count==0 && TextStyleRun.GetRuns("a",null).Count==0,"Missing entities");
  var adjacent=TextStyleRun.GetEntities("ab",new[]{new TextStyleRun{Start=0,End=1,Type=new TextEntityTypeCustomEmoji(11),Flags=TextStyle.Url},new TextStyleRun{Start=1,End=2,Type=new TextEntityTypeCustomEmoji(12),Flags=TextStyle.Url}});
  Check(adjacent.Count==2 && ((TextEntityTypeCustomEmoji)adjacent[1].Type).CustomEmojiId==12,"Adjacent emoji merged");
  var code=TextStyleRun.GetEntities("code",TextStyleRun.GetRuns("code",new[]{new TextEntity(0,4,new TextEntityTypePreCode("cpp"))}));
  Check(code.Single().Type is TextEntityTypePreCode && ((TextEntityTypePreCode)code[0].Type).Language=="cpp","Code language round trip");
  var table=new PageBlockTable {Cells=new IList<PageBlockTableCell>[] {
    new[]{new PageBlockTableCell{Text=Plain("Место"),IsHeader=true},new PageBlockTableCell{Text=Plain("Имя"),IsHeader=true},new PageBlockTableCell{Text=Plain("Юзернейм"),IsHeader=true}},
    new[]{new PageBlockTableCell{Text=Plain("1")},new PageBlockTableCell{Text=emoji},new PageBlockTableCell{Text=new RichTextMention{Text=Plain("@winner"),Username="winner"}}}}};
  var post=new RichMessage {Blocks=new PageBlock[]{new PageBlockParagraph(new RichTextBold(Plain("Результаты розыгрыша:"))),table,new PageBlockButtonRow{Buttons=new[]{new InlineButton {Text=new RichTexts(new[]{(RichText)emoji,Plain("Проверить результаты")})}}}}};
  var preview=RichMessageText.Preview(post);
  Check(preview.Text.Contains("Место") && preview.Text.Contains("@winner") && preview.Text.Contains("Проверить результаты"),"Structured post lost content");
  Check(preview.Entities.Count(e=>e.Type is TextEntityTypeCustomEmoji)==2,"Table/button emoji missing from preview");
  foreach(var e in preview.Entities.Where(e=>e.Type is TextEntityTypeCustomEmoji)) Check(preview.Text.Substring(e.Offset,e.Length)=="✝️","Preview offset shifted");
  var chatListMessage=new RichMessage {Blocks=new PageBlock[]{
    new PageBlockTitle{Title=Plain("Giveaway")},
    new PageBlockParagraph{Text=new RichTexts(new RichText[]{Plain("Winner "),emoji})},
    new PageBlockList{Items=new[]{new PageBlockListItem{Value=1,Label="1",Blocks=new PageBlock[]{new PageBlockParagraph{Text=Plain("First")}}},new PageBlockListItem{Blocks=new PageBlock[]{new PageBlockParagraph{Text=Plain("Second")}}}}},
    new PageBlockPhoto()
  }};
  var chatPreview=RichMessageText.PreviewForChatList(chatListMessage,150);
  Check(chatPreview.Text.Contains("Giveaway") && chatPreview.Text.Contains("Winner ✝️") && chatPreview.Text.Contains("1. First") && chatPreview.Text.Contains("• Second") && chatPreview.Text.Contains("Photo"),"Unigram-style chat-list block summary");
  Check(chatPreview.Entities.Any(e=>e.Type is TextEntityTypeBold && e.Offset==0 && e.Length=="Giveaway".Length),"Chat-list heading lost bold entity");
  var chatEmoji=chatPreview.Entities.Single(e=>e.Type is TextEntityTypeCustomEmoji);
  Check(chatPreview.Text.Substring(chatEmoji.Offset,chatEmoji.Length)=="✝️" && ((TextEntityTypeCustomEmoji)chatEmoji.Type).CustomEmojiId==42,"Chat-list custom emoji offset/id");
  var emptyThenTitle=RichMessageText.PreviewForChatList(new RichMessage{Blocks=new PageBlock[]{new PageBlockParagraph{Text=null},new PageBlockTitle{Title=Plain("Hello")}}});
  Check(emptyThenTitle.Text=="Hello","Empty block introduced a leading separator");
  var clipped=RichMessageText.PreviewForChatList(new RichMessage{Blocks=new PageBlock[]{new PageBlockParagraph{Text=new RichTexts(new RichText[]{Plain("12345"),new RichTextCustomEmoji(42,"ABCD"),Plain("tail")})}}},8);
  Check(clipped.Text.EndsWith("…") && clipped.Text.Length<=8 && !clipped.Entities.Any(e=>e.Type is TextEntityTypeCustomEmoji),"Chat-list clipping split custom emoji");
  Check(RichTablePlacement.Layout(table.Cells).Count==6,"3-column giveaway table");
  var spans=new[]{new[]{new PageBlockTableCell{Colspan=1},new PageBlockTableCell{Rowspan=2}},new[]{new PageBlockTableCell{Colspan=2}}};
  var plan=RichTablePlacement.Layout(spans);
  Check(plan[2].Column==2,"Colspan overlaps preceding rowspan");
  var slots=new HashSet<string>();foreach(var p in plan)for(int y=p.Row;y<p.Row+p.RowSpan;y++)for(int x=p.Column;x<p.Column+p.ColumnSpan;x++)Check(slots.Add(y+":"+x),"Table cells overlap");
  Check(RichTablePlacement.Layout(new[]{new[]{new PageBlockTableCell{Colspan=int.MaxValue,Rowspan=int.MaxValue}}})[0].RowSpan==512,"Malformed table allocation bound");
  var clipboard=new FormattedText("😀abc",new[]{new TextEntity(0,2,new TextEntityTypeCustomEmoji(42)),new TextEntity(2,3,new TextEntityTypeSpoiler()),new TextEntity(2,3,new TextEntityTypeUnderline()),new TextEntity(2,3,new TextEntityTypePreCode("cpp")),new TextEntity(2,3,new TextEntityTypeMentionName(999999999999L)),new TextEntity(2,3,new TextEntityTypeDateTime(2000000000,new DateTimeFormattingTypeAbsolute(new DateTimePartPrecisionLong(),new DateTimePartPrecisionShort(),true)))});
  var copied=FormattedTextClipboard.Decode(clipboard.Text,FormattedTextClipboard.Encode(clipboard));
  Check(copied.Entities.Count==6 && copied.Text==clipboard.Text,"Clipboard styles/emoji/date lost");
  Check(((TextEntityTypeMentionName)copied.Entities[4].Type).UserId==999999999999L,"64-bit mention id truncated");
  Check(((TextEntityTypePreCode)copied.Entities[3].Type).Language=="cpp","Clipboard code language lost");
  Check(((DateTimeFormattingTypeAbsolute)((TextEntityTypeDateTime)copied.Entities[5].Type).FormattingType).ShowDayOfWeek,"Clipboard date mode lost");
  Check(FormattedTextClipboard.Decode("plain","bad json").Text=="plain" && FormattedTextClipboard.Decode("plain","bad json").Entities.Count==0,"Malformed clipboard loses text");
  var current=(int)DateTimeOffset.Now.ToUnixTimeSeconds();
  Check(RichMessageText.FormatDate(current+120,new DateTimeFormattingTypeRelative(),null).StartsWith("in "),"Relative future date");
  Check(RichMessageText.FormatDate(current-120,new DateTimeFormattingTypeRelative(),null).EndsWith(" ago"),"Relative past date");
  Check(RichMessageText.FormatDate(current,null,"original")=="original","Date with no format loses original");
  var link=RichMessageText.Format(new RichTextUrl(new RichTextBold(Plain("site")),"https://telegram.org",false));
  Check(link.Entities.Any(e=>e.Type is TextEntityTypeTextUrl) && link.Entities.Any(e=>e.Type is TextEntityTypeBold),"Nested hyperlink styles");
 }
}

'@
$rich=[IO.File]::ReadAllText((Join-Path $common 'RichMessageText.cs')); $rich=$rich.Substring($rich.IndexOf('namespace Amugram.Common'))
$styles=[IO.File]::ReadAllText((Join-Path $common 'TextStyleRun.cs')); $styles=$styles.Substring($styles.IndexOf('namespace Amugram.Common'))
$clipboard=[IO.File]::ReadAllText((Join-Path $common 'FormattedTextClipboard.cs')); $clipboard=$clipboard.Substring($clipboard.IndexOf('namespace Amugram.Common'))
$renderer=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.Rich.cs'))
foreach ($required in @('date.FormattingType == null', 'TrackRichRelativeDate(host, run, date)',
    'host.Loaded +=', 'host.Unloaded +=', 'RichRelativeDates.Count == 0', '_richRelativeDateTimer?.Stop()')) {
    if (-not $renderer.Contains($required)) { throw "Relative date lifecycle contract is missing: $required" }
}
$delayMethod = [regex]::Match($renderer, 'private static long RichRelativeDateDelay\(long timestamp, long now\)[\s\S]*?\r?\n        \}')
if (-not $delayMethod.Success) { throw 'Relative date scheduling method is missing.' }
$delayCode = $delayMethod.Value.Replace('private static long', 'public static long')
Add-Type -TypeDefinition "using System; public static class RichDateDelayProbe { $delayCode }"
foreach ($case in @(@(4,9), @(-4,1), @(61,2), @(-61,59), @(3600,1), @(-3599,1), @(-120,60))) {
    $actual = [RichDateDelayProbe]::RichRelativeDateDelay(100000, (100000 - $case[0]))
    if ($actual -ne $case[1]) { throw "Relative date delay $($case[0]) returned $actual instead of $($case[1])." }
}
$quoteStart = $renderer.IndexOf('if (block is PageBlockExpandableBlockQuote expandable)')
if ($quoteStart -lt 0) { throw 'Expandable quote renderer is missing.' }
$quoteEnd = $renderer.IndexOf('if (block is PageBlockPullQuote pull)', $quoteStart)
if ($quoteEnd -le $quoteStart) { throw 'Expandable quote renderer is incomplete.' }
$quote = $renderer.Substring($quoteStart, $quoteEnd - $quoteStart)
foreach ($required in @('text.HasOverflowContent', 'text.SizeChanged +=', 'text.LayoutUpdated -= afterLayout', 'text.MaxLines = expanded ? 0 : 3')) {
    if (-not $quote.Contains($required)) { throw "Expandable quote reflow contract is missing: $required" }
}
if ($renderer -notmatch 'RichTextAnchor anchor[\s\S]{0,500}InlineUIContainer \{ Child = marker \}' -or
    $renderer -notmatch 'RichTextReference reference[\s\S]{0,400}InlineUIContainer \{ Child = marker \}') {
    throw 'Rich-text anchors must map to inline marker elements, not the paragraph host.'
}
$rendererCode=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.xaml.cs'))
if (-not $renderer.Contains('text.TextWrapping = TextWrapping.NoWrap;') -or
    -not $rendererCode.Contains('block.TextWrapping = TextWrapping.NoWrap;') -or
    -not $rendererCode.Contains('HorizontalScrollBarVisibility = ScrollBarVisibility.Auto')) {
    throw 'Preformatted code must preserve long lines and expose horizontal scrolling.'
}
if ($renderer -notmatch 'if \(text is RichTextSpoiler spoiler\)[\s\S]{0,450}host\.IsTextSelectionEnabled = false;') {
    throw 'Rich-text spoiler hit targets must bypass W10M text-selection gestures.'
}
if (-not $renderer.Contains('text is RichTextIcon icon') -or
    -not $renderer.Contains('_richMedia.Add(inlineIcon);') -or
    -not $renderer.Contains('InlineUIContainer { Child = inlineIcon }') -or
    -not $renderer.Contains('class RichInlineIcon : ContentControl, IContentWithFile') -or
    -not $renderer.Contains('file?.Local?.IsDownloadingCompleted')) {
    throw 'RichTextIcon document media must render inline and refresh after its file download.'
}
if ($renderer -notmatch 'text is RichTextMathematicalExpression formula[\s\S]{0,340}MathExpressionView\.TryCreate\(formula\.Expression[\s\S]{0,180}InlineUIContainer \{ Child = math \}' -or
    $renderer -notmatch 'block is PageBlockMathematicalExpression formula[\s\S]{0,340}MathExpressionView\.TryCreate\(formula\.Expression[\s\S]{0,120}RichCard\(math, false\)' -or
    -not $renderer.Contains('Text = FormatRichMath(formula.Expression)')) {
    throw 'Inline and block math must use stacked XAML math rendering with a readable fallback for unsupported LaTeX.'
}
if ($renderer.Contains('"☑"') -or $renderer.Contains('"☐"') -or
    $renderer -notmatch 'private FrameworkElement RichCheckbox\(bool isChecked\)[\s\S]{0,700}Width = 18, Height = 18' -or
    -not $renderer.Contains('new PathGeometry()')) {
    throw 'Rich list checkboxes must use fixed-size cells and a drawn check mark.'
}
if ($renderer -notmatch 'var detailsHeader = RichTextView\(message, details\.Header\);[\s\S]{0,250}detailsHeader\.IsTextSelectionEnabled = false;[\s\S]{0,120}detailsHeader\.IsHitTestVisible = false;') {
    throw 'Expandable details headers must let the containing button receive taps.'
}
$references=@(Get-ChildItem (Join-Path $PSHOME 'ref/*.dll') | ForEach-Object FullName)+[Newtonsoft.Json.Linq.JObject].Assembly.Location
Add-Type -TypeDefinition ($stub+$rich+$styles+$clipboard) -ReferencedAssemblies $references -CompilerOptions @('/nowarn:1701','/langversion:7.3')
[RichTextProbe]::Run()
'PASS: rich text projection, inline math, fixed checkbox cells, inline document icons, custom emoji, UTF-16, nested styles, clipboard, code scrolling and inline anchors.'


