$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/QuickReplyEditorPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Get-MethodSource([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature)
    if ($start -lt 0) { throw "Production method not found: $signature" }
    $open = $text.IndexOf('{', $start)
    $end = $open + 1
    $depth = 1
    while ($depth -gt 0 -and $end -lt $text.Length) {
        if ($text[$end] -eq '{') { $depth++ }
        if ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unbalanced method body: $signature" }
    return $text.Substring($start, $end - $start)
}

$createContent = Get-MethodSource $source '        private async Task<InputMessageContent> CreateTemplateContentAsync('
$addMessage = Get-MethodSource $source '        private async Task AddShortcutMessageAsync('
$editMessage = Get-MethodSource $source '        private async Task EditTextMessageAsync('
$removeMessage = Get-MethodSource $source '        private async Task RemoveMessageAsync('
$pickAttachment = Get-MethodSource $source '        private async Task PickAttachmentAsync('
$previewAttachment = Get-MethodSource $source '        private async Task RefreshAttachmentPreviewAsync('
$clearAttachment = Get-MethodSource $source '        private void ClearAttachment('

$stub = @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.UI.Xaml.Controls;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Pickers;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;
namespace Windows.Storage { public class StorageFile { public string Name; public string FileType; public static Task<Stream> PendingRead; public static Task<StorageItemThumbnail> PendingThumbnail; public Task<Stream> OpenReadAsync() { return PendingRead ?? Task.FromResult<Stream>(new TrackingStream()); } public Task<StorageItemThumbnail> GetThumbnailAsync(Windows.Storage.FileProperties.ThumbnailMode m, uint s, Windows.Storage.FileProperties.ThumbnailOptions o) { return PendingThumbnail ?? Task.FromResult<StorageItemThumbnail>(new StorageItemThumbnail()); } } public class StorageItemThumbnail : IDisposable { public bool WasDisposed; public void Dispose() { WasDisposed = true; } } }
namespace Windows.Storage.FileProperties { public enum ThumbnailMode { VideosView, SingleItem } public enum ThumbnailOptions { UseCurrentScale } }
namespace Windows.Storage.Pickers { public enum PickerViewMode { Thumbnail } public enum PickerLocationId { PicturesLibrary, VideosLibrary } public class FileTypeFilter : List<string> { } public class FileOpenPicker { public Windows.Storage.Pickers.PickerViewMode ViewMode; public Windows.Storage.Pickers.PickerLocationId SuggestedStartLocation; public FileTypeFilter FileTypeFilter = new FileTypeFilter(); public static Windows.Storage.StorageFile Selected; public static Task<Windows.Storage.StorageFile> PendingSelection; public Task<Windows.Storage.StorageFile> PickSingleFileAsync() { return PendingSelection ?? Task.FromResult(Selected); } } }
namespace Windows.UI.Xaml { public enum Visibility { Visible, Collapsed } public class RoutedEventArgs : EventArgs { } }
namespace Windows.UI.Xaml.Controls { public enum Orientation { Horizontal, Vertical } public enum Symbol { Attach, Delete, Save } public enum TextWrapping { Wrap } public class StackPanel { public Orientation Orientation; public int ItemSpacing; public Windows.UI.Xaml.Visibility Visibility; public List<object> Children = new List<object>(); } public class TextBlock { public string Text; public TextWrapping TextWrapping; public object VerticalAlignment; } public class Image { public double Width, Height; public object Stretch; public Windows.UI.Xaml.Visibility Visibility; public object Source; } public class Button { public object Content; public int MinHeight; public bool IsEnabled = true; public object Glyph, Style; public event EventHandler<Windows.UI.Xaml.RoutedEventArgs> Click; public void Invoke() { if (Click != null) Click(this, new Windows.UI.Xaml.RoutedEventArgs()); } } public class TextBox { public string Text; public bool IsReadOnly, AcceptsReturn; public TextWrapping TextWrapping; } public class Application { public static Application Current = new Application(); public Dictionary<string, object> Resources = new Dictionary<string, object>(); } public class Style { } }
namespace Windows.UI.Xaml.Media { public enum Stretch { UniformToFill } }
namespace Windows.UI.Xaml.Media.Imaging { public class BitmapImage { public static int SetSourceCallCount; public int DecodePixelWidth; public Task SetSourceAsync(object stream) { SetSourceCallCount++; return Task.CompletedTask; } public BitmapImage(Uri uri) { } public BitmapImage() { } } }
class File { public LocalFile Local = new LocalFile(); }
class LocalFile { public bool IsDownloadingCompleted=false; public string Path=string.Empty; }
class FormattedText { public string Text; public FormattedText(string text) { Text = text; } }
abstract class InputMessageContent { public FormattedText Caption; public InputMessageContent(FormattedText caption) { Caption = caption; } }
class InputMessageText : InputMessageContent { public InputMessageText(FormattedText t) : base(t) { } }
class InputMessagePhoto : InputMessageContent { public InputFile File; public InputMessagePhoto(InputFile f, FormattedText c) : base(c) { File = f; } }
class InputMessageVideo : InputMessageContent { public InputFile File; public InputMessageVideo(InputFile f, FormattedText c) : base(c) { File = f; } }
class InputMessageDocument : InputMessageContent { public InputFile File; public InputMessageDocument(InputFile f, FormattedText c) : base(c) { File = f; } }
class InputFile { public string Path; public InputFile(string path) { Path = path; } }
class InputMessageFactory { public InputFile InputFile; public Func<InputFile, FormattedText, InputMessageContent> Delegate; }
interface IMessageFactory { Task<InputMessageFactory> CreatePhotoAsync(Windows.Storage.StorageFile f, bool asFile); Task<InputMessageFactory> CreateVideoAsync(Windows.Storage.StorageFile f, bool animated, bool asFile); Task<InputMessageFactory> CreateDocumentAsync(Windows.Storage.StorageFile f, bool asFile); }
class MockMessageFactory : IMessageFactory {
 public string LastKind; public Windows.Storage.StorageFile LastFile; public bool LastFlag1, LastFlag2;
 public TaskCompletionSource<InputMessageFactory> PendingPhoto;
 public Task<InputMessageFactory> CreatePhotoAsync(Windows.Storage.StorageFile f, bool asFile) { LastKind="photo"; LastFile=f; LastFlag1=asFile; return PendingPhoto == null ? Task.FromResult(Build(x => new InputMessagePhoto(x, null))) : PendingPhoto.Task; }
 public Task<InputMessageFactory> CreateVideoAsync(Windows.Storage.StorageFile f, bool animated, bool asFile) { LastKind="video"; LastFile=f; LastFlag1=animated; LastFlag2=asFile; return Task.FromResult(Build(x => new InputMessageVideo(x, null))); }
 public Task<InputMessageFactory> CreateDocumentAsync(Windows.Storage.StorageFile f, bool asFile) { LastKind="document"; LastFile=f; LastFlag1=asFile; return Task.FromResult(Build(x => new InputMessageDocument(x, null))); }
 private InputMessageFactory Build(Func<InputFile, InputMessageContent> create) { return new InputMessageFactory { InputFile=new InputFile("mock-upload"), Delegate=(file,caption)=> { var content=create(file); content.Caption=caption; return content; } }; }
}
class Service { public int SessionId=7; }
class TLContainer { public static TLContainer Current=new TLContainer(); public IMessageFactory Factory; public T Resolve<T>(int session) { return (T)Factory; } }
static class ModernMessageHelper { public static FormattedText Text(string text) { return new FormattedText(text); } public static string Summary(MessageContent c) { return "media"; } }
static class TdExtensions { public static InputMessageContent CreateLegacyInputMessageText(FormattedText t,bool a,bool b) { return new InputMessageText(t); } }
class MessageContent { public FormattedText Caption=null; public FormattedText GetCaption() { return Caption; } }
class QuickReplyShortcut { public int Id; }
class QuickReplyMessage { public long Id; }
class Function { }
class AddQuickReplyShortcutMessage : Function { public string Name; public long ReplyTo; public InputMessageContent Content; public AddQuickReplyShortcutMessage(string n,long r,InputMessageContent c) { Name=n; ReplyTo=r; Content=c; } }
class EditQuickReplyMessage : Function { public int ShortcutId; public long MessageId; public InputMessageContent Content; public EditQuickReplyMessage(int s,long m,InputMessageContent c) { ShortcutId=s; MessageId=m; Content=c; } }
class DeleteQuickReplyShortcutMessages : Function { public int ShortcutId; public long[] MessageIds; public DeleteQuickReplyShortcutMessages(int id,long[] messages) { ShortcutId=id; MessageIds=messages; } }
class BaseObject { }
class Ok : BaseObject { }
class Error : BaseObject { public string Message="mock error"; }
public enum ContentDialogResult { None, Primary }
namespace Amugram.Controls { public static class MessagePopup { public static ContentDialogResult Answer=ContentDialogResult.Primary; public static Action OnShow; public static Task<ContentDialogResult> ShowAsync(string m,string t,string p,string s=null) { if(OnShow!=null) OnShow(); return Task.FromResult(Answer); } } }
static class Strings { public static class Resources { public static string Delete="Delete",Cancel="Cancel",AttachPhoto="Photo",AttachVideo="Video",AttachDocument="File"; } }
namespace Amugram.Services { public class LocaleService { public static LocaleService Current=new LocaleService(); public string GetString(string key) { return key; } } }
class ProbeButton { public bool IsEnabled=true; }
class TrackingStream : MemoryStream { public bool WasDisposed; protected override void Dispose(bool disposing) { if (disposing) WasDisposed=true; base.Dispose(disposing); } }
'@

$classPrefix = @'
class QuickReplyMediaProbe {
    private enum QuickReplyAttachmentKind { Photo, Video, Document }
    private Windows.Storage.StorageFile _attachment;
    private QuickReplyAttachmentKind _attachmentKind;
    private bool _busy;
    private bool _savingMessage;
    private int _attachmentPreviewGeneration;
    private bool _messageBusy;
    private bool IsClosed=false;
    private readonly Windows.UI.Xaml.Controls.StackPanel _attachmentPreview=new Windows.UI.Xaml.Controls.StackPanel();
    private readonly Windows.UI.Xaml.Controls.Image _attachmentImage=new Windows.UI.Xaml.Controls.Image();
    private readonly Windows.UI.Xaml.Controls.TextBlock _attachmentLabel=new Windows.UI.Xaml.Controls.TextBlock();
    private string Title="Quick replies";
    private readonly Service Service=new Service();
    public readonly MockMessageFactory Factory=new MockMessageFactory();
    public readonly List<Function> Calls=new List<Function>();
    public BaseObject Response=new Ok();
    public int Reloads;
    public Windows.UI.Xaml.Controls.TextBlock Status=new Windows.UI.Xaml.Controls.TextBlock();
    public bool Closed { get { return IsClosed; } set { IsClosed=value; if(value) ClearAttachment(true); } }
    public bool Saving { get { return _savingMessage; } set { _savingMessage=value; } }
    public bool CloseAfterDelete;
    public bool CloseAfterEdit;
    public QuickReplyMediaProbe() { TLContainer.Current.Factory=Factory; }
    protected Task<BaseObject> Request(Function request) { Calls.Add(request); if(Response is Error error) throw new InvalidOperationException(error.Message); if(CloseAfterDelete && request is DeleteQuickReplyShortcutMessages) IsClosed=true; if(CloseAfterEdit && request is EditQuickReplyMessage) IsClosed=true; return Task.FromResult(Response); }
    private Task LoadMessages(QuickReplyShortcut shortcut) { Reloads++; return Task.CompletedTask; }
    public Task<InputMessageContent> Create(Windows.Storage.StorageFile file, int kind, string text) { _attachment=file; _attachmentKind=(QuickReplyAttachmentKind)kind; return CreateTemplateContentAsync(text); }
    public Task Add(string name, string text) { return AddShortcutMessageAsync(name,text); }
    public Task EditText(QuickReplyShortcut shortcut, QuickReplyMessage message, string text) { return EditTextMessageAsync(shortcut,message,text); }
    public Task Remove(QuickReplyShortcut shortcut, QuickReplyMessage message, Windows.UI.Xaml.Controls.Button button) { return RemoveMessageAsync(shortcut,message,button); }
    public void SetAttachment(Windows.Storage.StorageFile file, int kind) { _attachment=file; _attachmentKind=(QuickReplyAttachmentKind)kind; }
    public Task Pick(int kind) { _attachmentKind=(QuickReplyAttachmentKind)kind; return PickAttachmentAsync(_attachmentKind); }
    public Task Preview() { return RefreshAttachmentPreviewAsync(); }
    public void Clear() { ClearAttachment(); }
    public string PickedName { get { return _attachment == null ? null : _attachment.Name; } }
    public bool PreviewVisible { get { return _attachmentPreview.Visibility==Windows.UI.Xaml.Visibility.Visible; } }
    public bool ImageVisible { get { return _attachmentImage.Visibility==Windows.UI.Xaml.Visibility.Visible; } }
    public object ImageSource { get { return _attachmentImage.Source; } }
'@

$code = $stub + $classPrefix + $createContent + $addMessage + $editMessage + $removeMessage + $pickAttachment + $previewAttachment + $clearAttachment + @'
    public static void Run() { new QuickReplyMediaProbe().RunAsync().GetAwaiter().GetResult(); }
    private static void Assert(bool value,string message) { if(!value) throw new Exception(message); }
    private async Task RunAsync() {
        var photo = new Windows.Storage.StorageFile { Name="photo.jpg", FileType=".jpg" };
        var photoContent = await Create(photo,0," photo caption ");
        Assert(Factory.LastKind=="photo" && object.ReferenceEquals(Factory.LastFile,photo) && !Factory.LastFlag1,"Photo did not use CreatePhotoAsync as a photo.");
        Assert(photoContent is InputMessagePhoto && photoContent.Caption.Text==" photo caption ","Photo content/caption did not flow through the factory.");
        var video = new Windows.Storage.StorageFile { Name="clip.mp4", FileType=".mp4" };
        var videoContent = await Create(video,1,"video caption");
        Assert(Factory.LastKind=="video" && !Factory.LastFlag1 && !Factory.LastFlag2 && videoContent is InputMessageVideo,"Video did not use the normal video upload factory.");
        var document = new Windows.Storage.StorageFile { Name="notes.pdf", FileType=".pdf" };
        var documentContent = await Create(document,2,"document caption");
        Assert(Factory.LastKind=="document" && Factory.LastFlag1 && documentContent is InputMessageDocument,"Document did not use the file upload factory.");
        _attachment=null;
        var textContent=await CreateTemplateContentAsync(" text only ");
        Assert(textContent is InputMessageText && textContent.Caption.Text==" text only ","Existing text-only template content changed.");

        await Add("hello","media");
        var add=Calls.Last() as AddQuickReplyShortcutMessage;
        Assert(add!=null && add.Name=="hello" && add.ReplyTo==0 && add.Content is InputMessageText,"Template creation did not use AddQuickReplyShortcutMessage with reply_to_message_id 0.");

        var shortcut=new QuickReplyShortcut { Id=4 };
        var textMessage=new QuickReplyMessage { Id=80 };
        Closed=false; Status.Text="before edit"; CloseAfterEdit=true;
        await EditText(shortcut,textMessage,"updated template");
        Assert(Calls.Last() is EditQuickReplyMessage && Closed && Status.Text=="before edit","Closing during text edit still updated the closed popup status.");
        Closed=false; CloseAfterEdit=false; Status.Text="before edit";
        await EditText(shortcut,textMessage,"updated template");
        Assert(Status.Text=="Additional.BackportText018","Successful text edit no longer updates status while the popup is open.");

        var closedDuringPreparation=new QuickReplyMediaProbe();
        var delayedFactory=new TaskCompletionSource<InputMessageFactory>();
        closedDuringPreparation.Factory.PendingPhoto=delayedFactory;
        closedDuringPreparation.SetAttachment(photo,0);
        var pendingAdd=closedDuringPreparation.Add("closed","photo");
        closedDuringPreparation.Closed=true;
        delayedFactory.SetResult(new InputMessageFactory { InputFile=new InputFile("mock-upload"), Delegate=(file,caption)=>new InputMessagePhoto(file,caption) });
        await pendingAdd;
        Assert(!closedDuringPreparation.Calls.OfType<AddQuickReplyShortcutMessage>().Any(),"Closing during media preparation still submitted AddQuickReplyShortcutMessage.");

        var pickerCompletion=new TaskCompletionSource<Windows.Storage.StorageFile>();
        Windows.Storage.Pickers.FileOpenPicker.PendingSelection=pickerCompletion.Task;
        var closedDuringPicker=new QuickReplyMediaProbe();
        var pendingPick=closedDuringPicker.Pick(0);
        closedDuringPicker.Closed=true;
        pickerCompletion.SetResult(photo);
        await pendingPick;
        Windows.Storage.Pickers.FileOpenPicker.PendingSelection=null;
        Assert(closedDuringPicker.PickedName==null,"A picker result arriving after popup close remained attached.");

        var readCompletion=new TaskCompletionSource<Stream>();
        Windows.Storage.StorageFile.PendingRead=readCompletion.Task;
        Windows.Storage.Pickers.FileOpenPicker.Selected=photo;
        Windows.UI.Xaml.Media.Imaging.BitmapImage.SetSourceCallCount=0;
        var clearedDuringPreview=new QuickReplyMediaProbe();
        var pendingPreview=clearedDuringPreview.Pick(0);
        Assert(clearedDuringPreview.PreviewVisible && !clearedDuringPreview.ImageVisible,"Photo preview did not expose its pending state.");
        clearedDuringPreview.Clear();
        Assert(clearedDuringPreview.PickedName==null && !clearedDuringPreview.PreviewVisible,"Clear was ignored while the preview was loading.");
        var photoStream=new TrackingStream();
        readCompletion.SetResult(photoStream);
        await pendingPreview;
        Windows.Storage.StorageFile.PendingRead=null;
        Assert(photoStream.WasDisposed && Windows.UI.Xaml.Media.Imaging.BitmapImage.SetSourceCallCount==0 && !clearedDuringPreview.ImageVisible && clearedDuringPreview.ImageSource==null,"Stale photo preview decoded or survived clear, or its stream was not disposed.");

        var thumbnailCompletion=new TaskCompletionSource<Windows.Storage.StorageItemThumbnail>();
        Windows.Storage.StorageFile.PendingThumbnail=thumbnailCompletion.Task;
        Windows.Storage.Pickers.FileOpenPicker.Selected=video;
        Windows.UI.Xaml.Media.Imaging.BitmapImage.SetSourceCallCount=0;
        var closedDuringThumbnail=new QuickReplyMediaProbe();
        var pendingThumbnail=closedDuringThumbnail.Pick(1);
        closedDuringThumbnail.Closed=true;
        var videoThumbnail=new Windows.Storage.StorageItemThumbnail();
        thumbnailCompletion.SetResult(videoThumbnail);
        await pendingThumbnail;
        Windows.Storage.StorageFile.PendingThumbnail=null;
        Assert(videoThumbnail.WasDisposed && Windows.UI.Xaml.Media.Imaging.BitmapImage.SetSourceCallCount==0 && !closedDuringThumbnail.ImageVisible && closedDuringThumbnail.ImageSource==null,"Stale thumbnail was decoded/applied or was not disposed after popup close.");

        var saveGuard=new QuickReplyMediaProbe();
        saveGuard.SetAttachment(photo,0);
        saveGuard.Saving=true;
        saveGuard.Clear();
        Assert(saveGuard.PickedName==photo.Name,"Clear discarded an attachment while its save was in progress.");
        saveGuard.Saving=false;
        saveGuard.Clear();
        Assert(saveGuard.PickedName==null,"Clear did not release an idle attachment.");

        var message=new QuickReplyMessage { Id=123 };
        var removeButton=new Windows.UI.Xaml.Controls.Button();
        Amugram.Controls.MessagePopup.Answer=ContentDialogResult.None;
        var callCount=Calls.Count;
        await Remove(shortcut,message,removeButton);
        Assert(Calls.Count==callCount && Reloads==0,"Cancelled template-message removal sent a request.");
        Amugram.Controls.MessagePopup.Answer=ContentDialogResult.Primary;
        await Remove(shortcut,message,removeButton);
        var delete=Calls.Last() as DeleteQuickReplyShortcutMessages;
        Assert(delete!=null && delete.ShortcutId==4 && delete.MessageIds.Length==1 && delete.MessageIds[0]==123 && Reloads==1,"Template removal did not use DeleteQuickReplyShortcutMessages or reload after Ok.");
        Amugram.Controls.MessagePopup.OnShow=()=>Closed=true;
        var callsBeforeClosedConfirmation=Calls.Count;
        await Remove(shortcut,message,removeButton);
        Assert(Calls.Count==callsBeforeClosedConfirmation && Reloads==1 && Closed,"Closing during removal confirmation still sent a delete request.");
        Amugram.Controls.MessagePopup.OnShow=null;
        Closed=false;
        Response=new Error();
        callCount=Calls.Count;
        await Remove(shortcut,message,removeButton);
        Assert(Calls.Count==callCount+1 && Reloads==1,"Failed delete response incorrectly refreshed template state.");

        Response=new Ok();
        Closed=false;
        var callsBeforeClosedRemove=Calls.Count;
        CloseAfterDelete=true;
        await Remove(shortcut,message,removeButton);
        Assert(Calls.Count==callsBeforeClosedRemove+1 && Reloads==1 && Closed,"Closing during removal still triggered a follow-up fetch or mutated the closed popup.");
    }
}
public static class QuickReplyMediaTestEntry { public static void Run() { QuickReplyMediaProbe.Run(); } }
'@

Add-Type -TypeDefinition $code -PassThru -CompilerOptions '/langversion:7.3' | Out-Null
[QuickReplyMediaTestEntry]::Run()

foreach ($language in @('en','ru')) {
    $resourcePath = Join-Path $PSScriptRoot "../../Amugram/Strings/$language/Additional.resw"
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath))
    foreach ($key in @('QuickReplyAttachmentRemove','QuickReplyMediaPrepareFailed','QuickReplyMessageRemoveConfirm','QuickReplyMessageRemoveFailed')) {
        if (@($resources.root.data | Where-Object { $_.name -eq $key }).Count -ne 1) { throw "$language resource $key is missing or duplicated." }
    }
}

if ($pickAttachment -notmatch 'FileTypeFilter\.Add\("\.mp4"\)' -or $pickAttachment -notmatch 'FileTypeFilter\.Add\("\*"\)' -or $pickAttachment -notmatch '"\.jpg", "\.jpeg", "\.png"') { throw 'Photo, video and document picker filters are incomplete.' }
if ($previewAttachment -notmatch 'SetSourceAsync' -or $previewAttachment -notmatch 'Visibility\.Visible' -or $clearAttachment -notmatch '_attachment = null' -or $clearAttachment -notmatch 'Visibility\.Collapsed') { throw 'Attachment preview or clear action is incomplete.' }
if ($source -notmatch 'Closed\s*\+=\s*\(s,\s*e\)\s*=>\s*ClearAttachment\(true\)' -or $previewAttachment -notmatch 'generation == _attachmentPreviewGeneration' -or [regex]::Matches($previewAttachment,'ReferenceEquals\(_attachment, attachment\)').Count -lt 3 -or $clearAttachment -notmatch 'if \(_savingMessage && !force\) return;' -or $clearAttachment -notmatch '_attachmentPreviewGeneration\+\+') { throw 'Close/clear does not invalidate stale attachment previews and release the selected file.' }
if ($source -notmatch '_busy = true;\s*_savingMessage = true;\s*try' -or $source -notmatch 'finally \{ _savingMessage = false; _busy = false; \}') { throw 'Attachment clear is not protected for the save operation lifecycle.' }
if ($pickAttachment + $previewAttachment + $clearAttachment -match 'TemporaryFolder|CreateFileAsync|CopyAsync|DeleteAsync') { throw 'Picker and preview paths unexpectedly create or own temporary files.' }
$generationExtensions = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Common/Extensions.cs')))
$generatedFileMethod = Get-MethodSource $generationExtensions '        public static async Task<InputFileGenerated> ToGeneratedAsync('
if ($generatedFileMethod -notmatch 'new InputFileGenerated' -or $generatedFileMethod -match 'CreateFileAsync|TemporaryFolder|CopyAsync|DeleteAsync') { throw 'InputFileGenerated preparation unexpectedly creates a temporary file before TDLib receives the request.' }
$addMethod = $addMessage
if ($addMethod -notmatch 'AddQuickReplyShortcutMessage' -or $addMethod -match 'SendMessage|SendQuickReplyShortcutMessages') { throw 'Media creation must add to the shortcut template without sending to a chat.' }
if ($addMethod -notmatch 'await CreateTemplateContentAsync\(text\);\s*if \(IsClosed\) return;\s*await Request\(new AddQuickReplyShortcutMessage') { throw 'Create must recheck the closed popup after media preparation and before adding the template message.' }
if ($source -notmatch 'await AddShortcutMessageAsync\([^;]+;\s*if \(IsClosed\) return;\s*text\.Text = string\.Empty;\s*ClearAttachment\(true\);' -or $source -notmatch 'if \(shortcut != null && !IsClosed\) await LoadMessages\(shortcut\);') { throw 'Closed create flow can still clear the draft or reload the message list.' }
if ($source -notmatch 'await Request\(new LoadQuickReplyShortcutMessages\(shortcut\.Id\)\);\s*if \(IsClosed\) return;\s*_messages\.Children\.Clear\(\);' -or $removeMessage -notmatch 'await Request\(new DeleteQuickReplyShortcutMessages[^;]+;\s*if \(IsClosed\) return;[^}]+if \(!IsClosed\) await LoadMessages\(shortcut\);') { throw 'Closed load/delete flow can still mutate UI or issue a follow-up fetch.' }
if (-not $source.Contains('PaidMessageHelper.Price(Service, Service.GetChat(destinationChatId))') -or -not $source.Contains('new SendQuickReplyShortcutMessages(destinationChatId, shortcut.Id, 0)')) { throw 'Existing paid-send guard or explicit send flow changed.' }

'PASS: production quick-reply methods pass media and text mocks, close/clear generation guards, picker/preview cancellation checks, stream/thumbnail disposal, Ok/Error removal cases, localization and paid-send guards.'
