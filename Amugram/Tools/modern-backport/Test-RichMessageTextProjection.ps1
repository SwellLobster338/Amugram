$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Common/RichMessageText.cs'
$source = [IO.File]::ReadAllText($sourcePath)
if ($source -match 'new\s+TextEntityTypeMarked\s*\(') {
    throw 'The bundled TDLib does not expose TextEntityTypeMarked; do not construct an unsupported entity type.'
}
if ($source -notmatch 'if \(type != null && text\.Length > start\)\s*entities\.Add\(new TextEntity\(start, text\.Length - start, type\)\);') {
    throw 'Rich text wrappers must preserve the UTF-16 offset and length of their projected entity.'
}
$rendererPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageBubble.Rich.cs'
$renderer = [IO.File]::ReadAllText($rendererPath)
if ($renderer -notmatch 'if \(text is RichTextMarked marked\)[\s\S]{0,400}Background = new SolidColorBrush[\s\S]{0,250}RichTextView\(message, marked\.Text, host\.FontSize\)') {
    throw 'RichTextMarked must keep its direct XAML highlight renderer.'
}
'PASS: marked rich text preserves its child in projection and uses the direct XAML highlight without unsupported TDLib entities.'

# Compile the production Append implementation against minimal TDLib-shaped
# types, then exercise nested UTF-16 ranges and bounded previews.
$start = $source.IndexOf('        private static void Append(RichText value')
$end = $source.IndexOf('        public static object Read(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Projection implementation not found.' }
$implementation = $source.Substring($start, $end - $start)
$stub = @"
using System;
using System.Collections.Generic;
using System.Text;
public class RichText { }
public class Wrapper : RichText { public RichText Text {get;set;} }
public class RichTextPlain : RichText { public string Text {get;set;} }
public class RichTexts : RichText { public RichText[] Texts {get;set;} }
public class RichTextBold : Wrapper { }
public class RichTextItalic : Wrapper { }
public class RichTextUnderline : Wrapper { }
public class RichTextStrikethrough : Wrapper { }
public class RichTextSpoiler : Wrapper { }
public class RichTextFixed : Wrapper { }
public class RichTextUrl : Wrapper { public string Url {get;set;} }
public class RichTextMentionName : Wrapper { public long UserId {get;set;} }
public class RichTextMention : Wrapper { }
public class RichTextHashtag : Wrapper { }
public class RichTextCashtag : Wrapper { }
public class RichTextBankCardNumber : Wrapper { }
public class RichTextBotCommand : Wrapper { }
public class RichTextEmailAddress : Wrapper { public string EmailAddress {get;set;} }
public class RichTextPhoneNumber : Wrapper { public string PhoneNumber {get;set;} }
public class RichTextAnchorLink : Wrapper { public string Url {get;set;} }
public class RichTextReferenceLink : Wrapper { public string Url {get;set;} }
public class RichTextButton : RichText { public ButtonValue Button {get;set;} }
public class ButtonValue { public RichText Text {get;set;} }
public class RichTextCustomEmoji : RichText { public string AlternativeText {get;set;} public long CustomEmojiId {get;set;} }
public class RichTextMathematicalExpression : RichText { public string Expression {get;set;} }
public class DateTimeFormattingType { }
public class RichTextDateTime : Wrapper { public int UnixTime {get;set;} public DateTimeFormattingType FormattingType {get;set;} }
public static class RichExtensions { public static string ToPlainText(this RichText text) => (text as RichTextPlain)?.Text; }
public class TextEntityType { }
public class TextEntityTypeBold : TextEntityType { }
public class TextEntityTypeItalic : TextEntityType { }
public class TextEntityTypeUnderline : TextEntityType { }
public class TextEntityTypeStrikethrough : TextEntityType { }
public class TextEntityTypeSpoiler : TextEntityType { }
public class TextEntityTypeCode : TextEntityType { }
public class TextEntityTypeTextUrl : TextEntityType { public TextEntityTypeTextUrl(string x){} }
public class TextEntityTypeMentionName : TextEntityType { public TextEntityTypeMentionName(long x){} }
public class TextEntityTypeMention : TextEntityType { }
public class TextEntityTypeHashtag : TextEntityType { }
public class TextEntityTypeCashtag : TextEntityType { }
public class TextEntityTypeBankCardNumber : TextEntityType { }
public class TextEntityTypeBotCommand : TextEntityType { }
public class TextEntityTypeEmailAddress : TextEntityType { }
public class TextEntityTypePhoneNumber : TextEntityType { }
public class TextEntityTypeCustomEmoji : TextEntityType { public long Id; public TextEntityTypeCustomEmoji(long id){Id=id;} }
public class TextEntityTypeDateTime : TextEntityType { public int UnixTime; public DateTimeFormattingType Formatting; public TextEntityTypeDateTime(int time, DateTimeFormattingType formatting){UnixTime=time;Formatting=formatting;} }
public class TextEntity { public int Offset, Length; public TextEntityType Type; public TextEntity(int offset,int length,TextEntityType type){Offset=offset;Length=length;Type=type;} }
public static class ProjectionProbe {
    public static object Read(object value,string name) => value?.GetType().GetProperty(name)?.GetValue(value);
    public static string FormatDate(int time,DateTimeFormattingType formatting,string fallback) => formatting == null ? fallback ?? "" : "date:" + time;
    public static string Project(RichText value,int max,out List<TextEntity> entities) {
        var text=new StringBuilder(); entities=new List<TextEntity>(); Append(value,text,entities,0,max); return text.ToString();
    }
    $implementation
}
"@
Add-Type -TypeDefinition $stub
$sample = [RichTexts]::new()
$sample.Texts = @(
    [RichTextPlain]@{Text='A😀'},
    [RichTextSpoiler]@{Text=[RichTextEmailAddress]@{Text=[RichTextPlain]@{Text='a@b.test'};EmailAddress='a@b.test'}},
    [RichTextPhoneNumber]@{Text=[RichTextPlain]@{Text='+123'};PhoneNumber='+123'},
    [RichTextCustomEmoji]@{AlternativeText='👩‍💻';CustomEmojiId=42},
    [RichTextDateTime]@{UnixTime=123;FormattingType=[DateTimeFormattingType]::new()}
)
$entities = $null
$value = [ProjectionProbe]::Project($sample, [int]::MaxValue, [ref]$entities)
if ($value -ne 'A😀a@b.test+123👩‍💻date:123' -or
    -not ($entities | Where-Object { $_.Type -is [TextEntityTypeEmailAddress] -and $_.Offset -eq 3 -and $_.Length -eq 8 }) -or
    -not ($entities | Where-Object { $_.Type -is [TextEntityTypeSpoiler] -and $_.Offset -eq 3 -and $_.Length -eq 8 }) -or
    -not ($entities | Where-Object { $_.Type -is [TextEntityTypePhoneNumber] -and $_.Offset -eq 11 }) -or
    -not ($entities | Where-Object { $_.Type -is [TextEntityTypeCustomEmoji] -and $_.Type.Id -eq 42 }) -or
    -not ($entities | Where-Object { $_.Type -is [TextEntityTypeDateTime] -and $_.Type.UnixTime -eq 123 })) {
    throw 'Projection lost native entity types, payload, or UTF-16 offsets.'
}
$bounded = [ProjectionProbe]::Project([RichTextCustomEmoji]@{AlternativeText='👩‍💻';CustomEmojiId=42}, 1, [ref]$entities)
if ($bounded.Length -ne 1 -or $bounded[0] -ne [char]0xfffc -or $entities[0].Type.Id -ne 42) {
    throw 'Bounded preview split a custom emoji sequence or lost its id.'
}
$bounded = [ProjectionProbe]::Project([RichTextDateTime]@{UnixTime=123;FormattingType=[DateTimeFormattingType]::new()}, 3, [ref]$entities)
if ($bounded.Length -gt 3 -or $entities.Count -ne 0) { throw 'Clipped date must remain plain text.' }
$originalDate = [RichTextDateTime]@{UnixTime=123; Text=[RichTextBold]@{Text=[RichTexts]@{Texts=@(
    [RichTextPlain]@{Text='A'}, [RichTextCustomEmoji]@{AlternativeText='😀';CustomEmojiId=42}
)}}}
$value = [ProjectionProbe]::Project($originalDate, [int]::MaxValue, [ref]$entities)
if ($value -ne 'A😀' -or
    -not ($entities | Where-Object { $_.Type -is [TextEntityTypeBold] -and $_.Offset -eq 0 -and $_.Length -eq 3 }) -or
    -not ($entities | Where-Object { $_.Type -is [TextEntityTypeCustomEmoji] -and $_.Offset -eq 1 -and $_.Length -eq 2 })) {
    throw 'A date without formatting must preserve the original nested rich text.'
}
'PASS: compiled projection preserves native links, spoiler/date payload and UTF-16 offsets in bounded previews.'

# Run the production clipping method against exact-boundary and surrogate
# cases. An excerpt of exactly N UTF-16 units must not acquire an ellipsis.
$clip = [regex]::Match($source, 'private void ClipIfNeeded\(\)[\s\S]*?\r?\n            \}')
if (!$clip.Success) { throw 'Preview clipping method missing.' }
$clipCode = $clip.Value.Replace('private void ClipIfNeeded()', 'public void ClipIfNeeded()')
Add-Type -TypeDefinition @"
using System;
using System.Collections.Generic;
using System.Text;
public class ClipProbe {
    public class TextEntity { public int Offset, Length; public object Type; }
    public class TextEntityTypeCustomEmoji { }
    public StringBuilder _text = new StringBuilder();
    public List<TextEntity> _entities = new List<TextEntity>();
    public int _maxCharacters;
    public bool _truncated;
    $clipCode
}
"@
foreach ($case in @(
    @('abc', 3, 'abc'),
    @('abcd', 3, 'ab…'),
    @('a😀b', 3, 'a…'),
    @('a😀', 3, 'a😀')
)) {
    $probe = [ClipProbe]::new()
    $probe._maxCharacters = $case[1]
    [void]$probe._text.Append([string]$case[0])
    $probe.ClipIfNeeded()
    if ($probe._text.ToString() -cne $case[2]) { throw "Preview clipping failed for $($case[0])." }
}
'PASS: exact-length previews and surrogate boundaries remain intact.'
