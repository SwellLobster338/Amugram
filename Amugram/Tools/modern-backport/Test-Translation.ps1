$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TranslateMessagePopup.cs'))
if ($source -notmatch '_result\s*=\s*new TranslationTextView\s*\{[^}]*IsTextSelectionEnabled\s*=\s*!contentProtected') { throw 'Protected message translations must disable text selection.' }
function Read-Method([string]$signature) {
    $start=$source.IndexOf($signature); $open=$source.IndexOf('{',$start); $depth=1;$end=$open+1
    while($depth -gt 0){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
    $source.Substring($start,$end-$start)
}
$translate=Read-Method 'private async Task TranslateAsync()'
$errorMethod=Read-Method 'private void ShowError(bool rateLimited, string detail)'
$render=Read-Method 'private void RenderTranslation(FormattedText formatted, bool revealSpoilers)'
$styles=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Common/TextStyleRun.cs'))
$styles=$styles.Substring($styles.IndexOf('namespace Amugram.Common'))
$stubs=@'
using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using Telegram.Td.Api;
using System.Linq;
using Amugram.Common;
using Windows.UI.Xaml.Documents;
using Windows.UI.Xaml.Media;
using Windows.UI.Text;
namespace Telegram.Td.Api {
 public class BaseObject {}
 public class FormattedText:BaseObject {public string Text; public IList<TextEntity> Entities;}
 public class TextEntity {public int Offset,Length;public TextEntityType Type; public TextEntity(int offset,int length,TextEntityType type){Offset=offset;Length=length;Type=type;}}
 public class TextEntityType {}
 public class TextEntityTypeTextUrl:TextEntityType {public string Url;}
 public class TextEntityTypeMentionName:TextEntityType {public long UserId;}
 public class TextEntityTypeBold:TextEntityType {}
 public class TextEntityTypeItalic:TextEntityType {}
 public class TextEntityTypeCode:TextEntityType {}
 public class TextEntityTypePre:TextEntityType {}
 public class TextEntityTypePreCode:TextEntityType {public string Language; public TextEntityTypePreCode(){} public TextEntityTypePreCode(string value){Language=value;}}
 public class TextEntityTypeUnderline:TextEntityType {}
 public class TextEntityTypeStrikethrough:TextEntityType {}
 public class TextEntityTypeSpoiler:TextEntityType {}
 public class TextEntityTypeBlockQuote:TextEntityType {}
 public class TextEntityTypeExpandableBlockQuote:TextEntityType {}
 public class TextEntityTypeDateTime:TextEntityType {public int UnixTime; public DateTimeFormattingType FormattingType;}
 public class DateTimeFormattingType {}
 public class DateTimePartPrecision {}
 public class DateTimeFormattingTypeAbsolute:DateTimeFormattingType {public bool ShowDayOfWeek; public DateTimePartPrecision TimePrecision,DatePrecision;}
 public class TextEntityTypeUrl:TextEntityType {}
 public class TextEntityTypeCustomEmoji:TextEntityType {public long CustomEmojiId;}
 public class Error:BaseObject {public int Code;public string Message;}
 public class TranslateMessageText {
  public string Tone,Language;
  public TranslateMessageText(long chat,long message,string code,string tone){if(tone==null)throw new ArgumentNullException("tone");Tone=tone;Language=code;}
 }
}
namespace Amugram.Services {public class LocaleService {public static LocaleService Current=new LocaleService(); public string GetString(string key){return key;} }}
enum Visibility {Visible,Collapsed}
class ComboBoxItem {public object Tag;}
class ComboBox {public object SelectedItem;}
namespace Windows.UI.Text {public enum FontStyle {Normal,Italic} public enum TextDecorations {None,Strikethrough} public static class FontWeights {public static int SemiBold=600;}}
namespace Windows.UI.Xaml.Media {public class FontFamily {public FontFamily(string name){}}}
namespace Windows.Foundation.Metadata {public static class ApiInformation {public static bool Available;public static bool IsPropertyPresent(string type,string property){return Available;}}}
namespace Windows.UI.Xaml.Documents {
 public class Inline {}
 public class InlineUIContainer:Inline {public ContentControl Child;}
 public class Run:Inline {public string Text;public int FontWeight;public FontStyle FontStyle;public FontFamily FontFamily;public TextDecorations TextDecorations;}
 public class Span:Inline {public List<Inline> Inlines=new List<Inline>();}
 public class Underline:Span {}
 public class Hyperlink:Span {public Uri NavigateUri;public event EventHandler Click;public void Tap(){Click?.Invoke(this,EventArgs.Empty);}}
}
class TextBlock {
 public List<Inline> Inlines=new List<Inline>();
 public string Text {get{return string.Concat(Inlines.Select(Read));}set{Inlines.Clear();Inlines.Add(new Run{Text=value});}}
 static string Read(Inline inline){return inline is Run ? ((Run)inline).Text : inline is Span ? string.Concat(((Span)inline).Inlines.Select(Read)) : "";}
}
public class ContentControl {}
static class CustomEmojiInlineHelper {
 public static int Loads;
 public static ContentControl CreateInlinePlaceholder(int size){return new ContentControl();}
 public static void LoadAsync(FakeService service,Dictionary<long,List<ContentControl>> targets,int size){Loads+=targets.Count;}
}
class Button {public Visibility Visibility;}
class ProgressRing {public Visibility Visibility;public bool IsActive;}
class ApplicationData {
 public static ApplicationData Current=new ApplicationData();
 public Settings LocalSettings=new Settings();public class Settings {public Dictionary<string,object> Values=new Dictionary<string,object>();}
}
class FakeService {
 public Func<TranslateMessageText,Task<BaseObject>> Reply;
 public TranslateMessageText Last;
 public Task<BaseObject> SendAsync(TranslateMessageText request){Last=request;return Reply(request);}
}
public class TranslationProbe {
 private readonly FakeService _service=new FakeService();
 private long _chatId=1,_messageId=2;
 private ComboBox _language=new ComboBox{SelectedItem=new ComboBoxItem{Tag="en"}};
 private TextBlock _result=new TextBlock();private Button _retry=new Button();private ProgressRing _progress=new ProgressRing();
 private int _request;private bool _closed=false;private const string SettingKey="test";
 private static string Label(string key,string russian,string english){return russian;}
'@
$checks=@'
 static void Check(bool value,string name){if(!value)throw new Exception(name);}
 public static async Task Run(){
  var probe=new TranslationProbe();
  probe._service.Reply=request=>Task.FromResult<BaseObject>(new FormattedText{Text="translated"});
  await probe.TranslateAsync();
  Check(probe._service.Last.Tone=="" && probe._result.Text=="translated","Null tone / translation result");
  var formatted=new FormattedText{Text="bold link secret",Entities=new List<TextEntity>{
   new TextEntity(0,4,new TextEntityTypeBold()),new TextEntity(1,2,new TextEntityTypeItalic()),
   new TextEntity(5,4,new TextEntityTypeTextUrl{Url="https://example.com"}),new TextEntity(10,6,new TextEntityTypeSpoiler()),
   new TextEntity(2,int.MaxValue,new TextEntityTypeBold())}};
  probe.RenderTranslation(formatted,false);
  Check(probe._result.Text=="bold link ••••••","Spoiler leaked / invalid range");
  Check(probe._result.Inlines.OfType<Run>().Any(r=>r.FontWeight==600 && r.FontStyle==FontStyle.Italic),"Overlapping styles lost");
  Check(probe._result.Inlines.OfType<Hyperlink>().Any(h=>h.NavigateUri?.Host=="example.com"),"Link lost");
  probe._result.Inlines.OfType<Hyperlink>().First(h=>h.NavigateUri==null).Tap();
  Check(probe._result.Text==formatted.Text,"Spoiler reveal");
  Check(formatted.Entities.Last().Length==int.MaxValue,"Source entity mutated");
  probe.RenderTranslation(new FormattedText{Text="😀bad",Entities=new List<TextEntity>{new TextEntity(1,1,new TextEntityTypeBold()),new TextEntity(2,3,new TextEntityTypeTextUrl{Url="javascript:alert(1)"})}},false);
  Check(probe._result.Text=="😀bad" && !probe._result.Inlines.OfType<Hyperlink>().Any(),"UTF16 boundary / unsafe URL");
  probe.RenderTranslation(new FormattedText{Text="code",Entities=new List<TextEntity>{new TextEntity(0,4,new TextEntityTypeCode()),new TextEntity(0,4,new TextEntityTypeUnderline()),new TextEntity(0,4,new TextEntityTypeStrikethrough())}},false);
  Check(probe._result.Inlines[0] is Underline && ((Run)((Underline)probe._result.Inlines[0]).Inlines[0]).FontFamily!=null,"Code/underline lost");
  Windows.Foundation.Metadata.ApiInformation.Available=true;
  probe.RenderTranslation(new FormattedText{Text="strike",Entities=new List<TextEntity>{new TextEntity(0,6,new TextEntityTypeStrikethrough())}},false);
  Check(((Run)probe._result.Inlines[0]).TextDecorations==TextDecorations.Strikethrough,"Supported decoration lost");
  probe.RenderTranslation(new FormattedText{Text="quote",Entities=new List<TextEntity>{new TextEntity(0,5,new TextEntityTypeBlockQuote())}},false);
  Check(probe._result.Text=="│ quote","Quote marker lost");
  probe.RenderTranslation(new FormattedText{Text="😀",Entities=new List<TextEntity>{new TextEntity(0,2,new TextEntityTypeCustomEmoji{CustomEmojiId=42})}},false);
  Check(probe._result.Text=="" && probe._result.Inlines[0] is InlineUIContainer && CustomEmojiInlineHelper.Loads==1,"Custom emoji fallback/load");
  probe._service.Reply=request=>Task.FromResult<BaseObject>(new Error{Code=429,Message="FLOOD_WAIT"});await probe.TranslateAsync();
  Check(probe._result.Text.Contains("FLOOD_WAIT") && probe._retry.Visibility==Visibility.Visible,"Server error lost");
  probe._service.Reply=request=>throw new InvalidOperationException("specific failure");await probe.TranslateAsync();
  Check(probe._result.Text.Contains("specific failure") && !probe._progress.IsActive,"Exception detail/spinner");
  var pending=new TaskCompletionSource<BaseObject>();
  probe._service.Reply=request=>request.Language=="en"?pending.Task:Task.FromResult<BaseObject>(new FormattedText{Text="new language"});
  var old=probe.TranslateAsync();probe._language.SelectedItem=new ComboBoxItem{Tag="ru"};await probe.TranslateAsync();
  pending.SetResult(new FormattedText{Text="stale"});await old;
  Check(probe._result.Text=="new language","Language race");
  pending=new TaskCompletionSource<BaseObject>();probe._service.Reply=request=>pending.Task;
  old=probe.TranslateAsync();probe._closed=true;probe._request++;pending.SetResult(new FormattedText{Text="closed"});await old;
  Check(probe._result.Text!="closed","Closed popup received response");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$translate+$render+$errorMethod+$checks+$styles)
[TranslationProbe]::Run().GetAwaiter().GetResult() | Out-Null
'PASS: actual renderer/GetRuns: overlapping styles, links, spoilers, UTF16/invalid ranges, code/underline/API-gated strike; TranslateAsync: tone, errors, language race, close protection.'
