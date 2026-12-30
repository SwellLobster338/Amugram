$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoContent.xaml.cs'
$source = [IO.File]::ReadAllText($sourcePath)

if ($source -notmatch 'AutomationProperties\.SetName\(Overlay, Subtitle\.Text\)') {
    throw 'The video overlay does not expose its current duration/transfer status to UI Automation.'
}

function Get-CSharpMethod([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method not found: $signature" }

    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Method body not found: $signature" }

    $depth = 0
    $state = 'Code'
    $index = $open
    while ($index -lt $text.Length) {
        $character = $text[$index]
        $next = if ($index + 1 -lt $text.Length) { $text[$index + 1] } else { [char]0 }

        if ($state -eq 'LineComment') {
            if ($character -eq "`n" -or $character -eq "`r") { $state = 'Code' }
            $index++
            continue
        }
        if ($state -eq 'BlockComment') {
            if ($character -eq '*' -and $next -eq '/') { $state = 'Code'; $index += 2; continue }
            $index++
            continue
        }
        if ($state -eq 'String') {
            if ($character -eq '\') { $index += 2; continue }
            if ($character -eq '"') { $state = 'Code' }
            $index++
            continue
        }
        if ($state -eq 'Character') {
            if ($character -eq '\') { $index += 2; continue }
            if ($character -eq "'") { $state = 'Code' }
            $index++
            continue
        }

        if ($character -eq '/' -and $next -eq '/') { $state = 'LineComment'; $index += 2; continue }
        if ($character -eq '/' -and $next -eq '*') { $state = 'BlockComment'; $index += 2; continue }
        if ($character -eq '"') { $state = 'String'; $index++; continue }
        if ($character -eq "'") { $state = 'Character'; $index++; continue }
        if ($character -eq '{') { $depth++ }
        elseif ($character -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $index - $start + 1) }
        }
        $index++
    }

    throw "Unclosed production method: $signature"
}

# Compile the real production methods into a small API-compatible fixture.
# This executes the same UpdateFile/Button_Click/Play_Click branches used by VideoContent.
$production = @(
    (Get-CSharpMethod $source 'private Video GetContent(MessageContent content)'),
    (Get-CSharpMethod $source 'public void UpdateMessage(MessageViewModel message)'),
    (Get-CSharpMethod $source 'public void UpdateFile(MessageViewModel message, File file)'),
    (Get-CSharpMethod $source 'private void UpdateThumbnail(MessageViewModel message, Thumbnail thumbnail, File file)'),
    (Get-CSharpMethod $source 'private void SetTextureSource(ImageSource source)'),
    (Get-CSharpMethod $source 'private static double SafeProgress(long transferred, long total)'),
    (Get-CSharpMethod $source 'private void Button_Click(object sender, RoutedEventArgs e)'),
    (Get-CSharpMethod $source 'private void Play_Click(object sender, RoutedEventArgs e)')
) -join "`n"

$harness = @'
using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Converters;
using Amugram.ViewModels;
using Amugram.Controls;
using Amugram.Controls.Messages.Content;
using Windows.UI.Xaml;

namespace Windows.UI.Xaml
{
    public enum Visibility { Visible, Collapsed }
    public class RoutedEventArgs { }
}

namespace Windows.UI.Xaml.Automation
{
    public static class AutomationProperties
    {
        public static void SetName(object element, string name)
        {
            var button = element as Amugram.Controls.FileButton;
            if (button != null) button.AutomationName = name;
        }
    }
}

namespace Telegram.Td.Api
{
    public class MessageContent { }
    public class MessageVideo : MessageContent { public Video Video; }
    public class MessageText : MessageContent { public LinkPreview LinkPreview; }
    public class LinkPreview { public Video Video; public Video GetVideo() { return Video; } }
    public class MessageSendingStateFailed { }
    public class MessageSendingStatePending { }
    public class File
    {
        public int Id;
        public long Size;
        public long ExpectedSize;
        public FileLocal Local = new FileLocal();
        public FileRemote Remote = new FileRemote();
    }
    public class FileLocal
    {
        public long DownloadedSize;
        public string Path;
        public bool IsDownloadingActive;
        public bool IsDownloadingCompleted;
        public bool CanBeDownloaded;
    }
    public class FileRemote { public long UploadedSize; public bool IsUploadingActive; }
    public class Video
    {
        public File VideoValue;
        public Thumbnail Thumbnail;
        public int Duration = 17;
        public string GetDuration() { return "00:17"; }
    }
    public class Thumbnail { public File File; public object Format; }
    public class ThumbnailFormatJpeg { }
    public class DeleteMessages
    {
        public long ChatId;
        public long[] MessageIds;
        public bool Revoke;
        public DeleteMessages(long chatId, long[] messageIds, bool revoke)
        { ChatId = chatId; MessageIds = messageIds; Revoke = revoke; }
    }
}

namespace Amugram.Controls.Messages.Content
{
    public enum MessageContentState { None, Download, Downloading, Uploading, Confirm, Ttl, Play, Pause }
}

namespace Amugram.Controls
{
    using Amugram.Controls.Messages.Content;
    public class FileButton
    {
        public double Progress;
        public Visibility ProgressVisibility = Visibility.Visible;
        public MessageContentState State;
        public int FileId;
        public string AutomationName;
        public void SetGlyph(int fileId, MessageContentState state) { FileId = fileId; State = state; }
    }
}

namespace Windows.UI.Xaml.Controls
{
    public class TextBlock { public string Text; }
    public class Image { public Windows.UI.Xaml.Media.ImageSource Source; }
    public class Border { public Windows.UI.Xaml.Media.ImageBrush Background; }
}

namespace Windows.UI.Xaml.Media
{
    public class ImageSource { public int Identity; }
    public class ImageBrush : ImageSource
    {
        public ImageSource ImageSource;
        public Stretch Stretch;
        public AlignmentX AlignmentX;
        public AlignmentY AlignmentY;
    }
    public enum Stretch { UniformToFill }
    public enum AlignmentX { Center }
    public enum AlignmentY { Center }
}

namespace Windows.UI.Xaml.Media.Imaging
{
    public class BitmapImage : Windows.UI.Xaml.Media.ImageSource
    {
        private static int _identity;
        public BitmapImage(System.Uri uri) { Identity = ++_identity; }
    }
}

namespace Amugram.Converters
{
    public static class FileSizeConverter
    {
        public static string Convert(long size) { return size.ToString(); }
        public static string Convert(long downloaded, long total) { return downloaded + " / " + total; }
    }
}

namespace Amugram.Common
{
    public static class Locale { public static string FormatTtl(int ttl, bool includeSeconds) { return "ttl"; } }
    public static class UriEx { public static System.Uri GetLocal(string path) { return new System.Uri("file:///" + path); } }
    public static class PlaceholderHelper
    {
        public static int DecodeCalls;
        private static int _identity;
        public static Windows.UI.Xaml.Media.ImageSource GetBlurred(string path)
        {
            DecodeCalls++;
            return new Windows.UI.Xaml.Media.ImageSource { Identity = ++_identity };
        }
    }
}

namespace Amugram.ViewModels
{
    using Telegram.Td.Api;
    public class MessageViewModel
    {
        public MessageContent Content;
        public int Ttl;
        public object SendingState;
        public long ChatId = 44;
        public long Id = 55;
        public long MediaAlbumId;
        public bool Secret;
        public ProtoService ProtoService = new ProtoService();
        public MessageDelegate Delegate = new MessageDelegate();
        public bool IsSecret() { return Secret; }
    }
    public class ProtoService
    {
        public int DownloadCalls;
        public int CancelCalls;
        public int SendCalls;
        public int LastFileId;
        public int LastPriority;
        public object LastRequest;
        public void DownloadFile(int fileId, int priority) { DownloadCalls++; LastFileId = fileId; LastPriority = priority; }
        public void CancelDownloadFile(int fileId) { CancelCalls++; LastFileId = fileId; }
        public object Send(object request) { SendCalls++; LastRequest = request; return null; }
    }
    public class MessageDelegate
    {
        public bool AllowDownload = true;
        public int OpenCalls;
        public MessageViewModel OpenedMessage;
        public bool CanBeDownloaded(MessageViewModel message) { return AllowDownload; }
        public void OpenMedia(MessageViewModel message, object source) { OpenCalls++; OpenedMessage = message; }
    }
}

namespace Amugram.Controls.Messages.Content
{
    using Amugram.Controls;
    using Amugram.ViewModels;
    using Telegram.Td.Api;
    using Windows.UI.Xaml;
    using Windows.UI.Xaml.Controls;
    using Windows.UI.Xaml.Media;

    public sealed class VideoContentProbe
    {
        public MessageViewModel _message;
        private int _thumbnailFileId;
        private string _thumbnailPath;
        private Windows.UI.Xaml.Media.ImageSource _thumbnailSource;
        public FileButton Button = new FileButton();
        public FileButton Overlay = new FileButton();
        public TextBlock Subtitle = new TextBlock();
        public Windows.UI.Xaml.Controls.Border Texture = new Windows.UI.Xaml.Controls.Border();
        public object Constraint;
        public VideoContentProbe(MessageViewModel message) { _message = message; }
        public void ClickOverlay() { Button_Click(null, new RoutedEventArgs()); }
        public void ClickPlay() { Play_Click(null, new RoutedEventArgs()); }

        PRODUCTION_METHODS
    }
}

public static class VideoContentProgressProbe
{
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); }

    private static void Near(double actual, double expected, string message)
    {
        Check(!double.IsNaN(actual) && !double.IsInfinity(actual), message + " is not finite");
        Check(Math.Abs(actual - expected) < 0.000001, message + " expected " + expected + " but got " + actual);
        Check(actual >= 0 && actual <= 1, message + " is outside 0..1");
    }

    private static MessageViewModel Message(File file, bool secret = false)
    {
        return new MessageViewModel
        {
            Secret = secret,
            Content = new MessageVideo { Video = new Video { VideoValue = file } }
        };
    }

    private static VideoContentProbe Control(MessageViewModel message, File file)
    {
        var control = new VideoContentProbe(message);
        control.UpdateFile(message, file);
        return control;
    }

    public static void Run()
    {
        // Unknown/zero file size with no transferred bytes must remain a finite zero.
        var zeroSize = new File { Id = 10, Size = 0, ExpectedSize = 0 };
        zeroSize.Local.IsDownloadingActive = true;
        zeroSize.Local.DownloadedSize = 0;
        var zeroControl = Control(Message(zeroSize), zeroSize);
        Near(zeroControl.Overlay.Progress, 0, "unknown-size download progress");
        Check(zeroControl.Button.State == MessageContentState.Play, "normal video stopped exposing its viewer action");
        Check(zeroControl.Overlay.State == MessageContentState.Downloading, "active transfer lost its cancel state");
        Check(zeroControl.Overlay.ProgressVisibility == Visibility.Visible, "active transfer progress became hidden");
        Check(zeroControl.Overlay.AutomationName == zeroControl.Subtitle.Text, "active video transfer status is missing from the overlay accessible name");

        // A known partial transfer reports the actual fraction through the real UpdateFile method.
        var partial = new File { Id = 11, Size = 1000, ExpectedSize = 0 };
        partial.Local.IsDownloadingActive = true;
        partial.Local.DownloadedSize = 250;
        var partialControl = Control(Message(partial), partial);
        Near(partialControl.Overlay.Progress, 0.25, "partial download progress");
        Check(partialControl.Overlay.AutomationName == partialControl.Subtitle.Text, "video progress update did not refresh the overlay accessible name");

        // When Size is still zero, ExpectedSize is the denominator used by the real transfer update.
        var expectedSize = new File { Id = 21, Size = 0, ExpectedSize = 200 };
        expectedSize.Local.IsDownloadingActive = true;
        expectedSize.Local.DownloadedSize = 50;
        var expectedSizeControl = Control(Message(expectedSize), expectedSize);
        Near(expectedSizeControl.Overlay.Progress, 0.25, "expected-size fallback progress");

        // Secret media keeps its separate protected-transfer path and never shows the normal badge ring.
        var secret = new File { Id = 12, Size = 1000 };
        secret.Local.IsDownloadingActive = true;
        secret.Local.DownloadedSize = 500;
        var secretControl = Control(Message(secret, true), secret);
        Near(secretControl.Button.Progress, 0.5, "secret transfer progress");
        Check(secretControl.Button.State == MessageContentState.Downloading, "secret transfer state changed");
        Check(secretControl.Overlay.ProgressVisibility == Visibility.Collapsed, "secret media exposed normal download ring");

        // Upload progress uses the same protected denominator, including the zero-progress case.
        var upload = new File { Id = 13, Size = 1000 };
        upload.Local.DownloadedSize = 1000;
        upload.Remote.IsUploadingActive = true;
        upload.Remote.UploadedSize = 0;
        var uploadMessage = Message(upload);
        var uploadControl = Control(uploadMessage, upload);
        Near(uploadControl.Button.Progress, 0, "zero upload progress");
        upload.Remote.UploadedSize = 400;
        uploadControl.UpdateFile(uploadMessage, upload);
        Near(uploadControl.Button.Progress, 0.4, "partial upload progress");
        Check(uploadControl.Overlay.ProgressVisibility == Visibility.Collapsed, "upload showed a download progress ring");

        // Transfer events can race the current expected size; progress must stay in the control's 0..1 range.
        var overDownload = new File { Id = 24, Size = 100 };
        overDownload.Local.IsDownloadingActive = true;
        overDownload.Local.DownloadedSize = 150;
        var overDownloadControl = Control(Message(overDownload), overDownload);
        Near(overDownloadControl.Overlay.Progress, 1, "clamped over-complete download progress");

        var negativeDownload = new File { Id = 25, Size = 100 };
        negativeDownload.Local.IsDownloadingActive = true;
        negativeDownload.Local.DownloadedSize = -10;
        var negativeDownloadControl = Control(Message(negativeDownload), negativeDownload);
        Near(negativeDownloadControl.Overlay.Progress, 0, "clamped negative download progress");

        var overUpload = new File { Id = 26, Size = 100 };
        overUpload.Local.DownloadedSize = 100;
        overUpload.Remote.IsUploadingActive = true;
        overUpload.Remote.UploadedSize = 150;
        var overUploadControl = Control(Message(overUpload), overUpload);
        Near(overUploadControl.Button.Progress, 1, "clamped over-complete upload progress");

        var negativeUpload = new File { Id = 27, Size = 100 };
        negativeUpload.Local.DownloadedSize = 100;
        negativeUpload.Remote.IsUploadingActive = true;
        negativeUpload.Remote.UploadedSize = -10;
        var negativeUploadControl = Control(Message(negativeUpload), negativeUpload);
        Near(negativeUploadControl.Button.Progress, 0, "clamped negative upload progress");

        // A late file update for a different recycled message must not repaint the new row.
        var currentFile = new File { Id = 28, Size = 1000 };
        currentFile.Local.IsDownloadingActive = true;
        currentFile.Local.DownloadedSize = 200;
        var currentMessage = Message(currentFile);
        currentMessage.Id = 100;
        var currentControl = Control(currentMessage, currentFile);
        var currentSubtitle = currentControl.Subtitle.Text;
        var staleFile = new File { Id = 28, Size = 1000 };
        staleFile.Local.IsDownloadingActive = true;
        staleFile.Local.DownloadedSize = 900;
        var staleMessage = Message(staleFile);
        staleMessage.Id = 99;
        currentControl.UpdateFile(staleMessage, staleFile);
        Near(currentControl.Overlay.Progress, 0.2, "stale callback changed current progress");
        Check(currentControl.Subtitle.Text == currentSubtitle, "stale callback changed current subtitle");

        // A replaced wrapper with the same logical identity must not restore stale secret-media policy.
        var reboundFile = new File { Id = 32, Size = 1000 };
        reboundFile.Local.IsDownloadingActive = true;
        reboundFile.Local.DownloadedSize = 200;
        var reboundMessage = Message(reboundFile);
        reboundMessage.Id = 101;
        var reboundControl = Control(reboundMessage, reboundFile);
        var lateWrapperFile = new File { Id = 32, Size = 1000 };
        lateWrapperFile.Local.IsDownloadingActive = true;
        lateWrapperFile.Local.DownloadedSize = 900;
        var lateWrapper = Message(lateWrapperFile, true);
        lateWrapper.Id = reboundMessage.Id;
        lateWrapper.ChatId = reboundMessage.ChatId;
        reboundControl.UpdateFile(lateWrapper, lateWrapperFile);
        Near(reboundControl.Overlay.Progress, 0.9, "same-id callback ignored current normal-media policy");
        Check(reboundControl.Overlay.ProgressVisibility == Visibility.Visible, "same-id stale wrapper restored secret-media layout");
        Near(reboundControl.Button.Progress, 0, "same-id stale wrapper changed current normal-media action progress");

        // Rebinding the same completed thumbnail should decode once; changing/removing it releases the old source.
        var thumbnailFile = new File { Id = 29, Size = 400 };
        thumbnailFile.Local.IsDownloadingCompleted = true;
        thumbnailFile.Local.Path = "thumb-a.jpg";
        var thumbnail = new Thumbnail { File = thumbnailFile, Format = new ThumbnailFormatJpeg() };
        var thumbnailVideoFile = new File { Id = 30, Size = 900 };
        thumbnailVideoFile.Local.IsDownloadingCompleted = true;
        var thumbnailMessage = Message(thumbnailVideoFile);
        thumbnailMessage.Content = new MessageVideo { Video = new Video { VideoValue = thumbnailVideoFile, Thumbnail = thumbnail } };
        var thumbnailControl = new VideoContentProbe(thumbnailMessage);
        Amugram.Common.PlaceholderHelper.DecodeCalls = 0;
        thumbnailControl.UpdateMessage(thumbnailMessage);
        var firstThumbnail = thumbnailControl.Texture.Background.ImageSource;
        Check(firstThumbnail != null && firstThumbnail.Identity != 0, "completed thumbnail was not decoded once");
        thumbnailControl.UpdateMessage(thumbnailMessage);
        Check(thumbnailControl.Texture.Background.ImageSource == firstThumbnail, "same thumbnail was decoded again on message rebinding");

        var replacementThumbnailFile = new File { Id = 31, Size = 500 };
        replacementThumbnailFile.Local.IsDownloadingCompleted = true;
        replacementThumbnailFile.Local.Path = "thumb-b.jpg";
        var replacementMessage = Message(thumbnailVideoFile);
        replacementMessage.Content = new MessageVideo { Video = new Video { VideoValue = thumbnailVideoFile, Thumbnail = new Thumbnail { File = replacementThumbnailFile, Format = new ThumbnailFormatJpeg() } } };
        thumbnailControl.UpdateMessage(replacementMessage);
        Check(thumbnailControl.Texture.Background.ImageSource != firstThumbnail, "changed thumbnail did not replace the per-control cache");
        var noThumbnailMessage = Message(thumbnailVideoFile);
        noThumbnailMessage.Content = new MessageVideo { Video = new Video { VideoValue = thumbnailVideoFile } };
        thumbnailControl.UpdateMessage(noThumbnailMessage);
        Check(thumbnailControl.Texture.Background == null, "recycled video without a thumbnail retained the prior source");

        // The real state update still kicks off the existing automatic download path.
        var queued = new File { Id = 14, Size = 900 };
        queued.Local.CanBeDownloaded = true;
        var queuedMessage = Message(queued);
        var queuedControl = Control(queuedMessage, queued);
        Check(queuedMessage.ProtoService.DownloadCalls == 1, "eligible video did not start its existing background download");
        Check(queuedMessage.ProtoService.LastFileId == 14 && queuedMessage.ProtoService.LastPriority == 32, "background download request changed");
        Check(queuedControl.Overlay.State == MessageContentState.Download, "download affordance missing");
        Near(queuedControl.Overlay.Progress, 0, "queued download progress");

        // Click handlers are the production handlers, so cancel, download, and viewer actions are executed too.
        var cancelFile = new File { Id = 15, Size = 1000 };
        cancelFile.Local.IsDownloadingActive = true;
        var cancelMessage = Message(cancelFile);
        var cancelControl = new VideoContentProbe(cancelMessage);
        cancelControl.ClickOverlay();
        Check(cancelMessage.ProtoService.CancelCalls == 1 && cancelMessage.ProtoService.LastFileId == 15, "overlay cancel path did not cancel the active transfer");

        var downloadFile = new File { Id = 16, Size = 1000 };
        downloadFile.Local.CanBeDownloaded = true;
        var downloadMessage = Message(downloadFile);
        downloadMessage.Delegate.AllowDownload = false;
        var downloadControl = new VideoContentProbe(downloadMessage);
        downloadControl.ClickOverlay();
        Check(downloadMessage.ProtoService.DownloadCalls == 1 && downloadMessage.ProtoService.LastPriority == 32, "overlay download action changed");

        var readyFile = new File { Id = 17, Size = 1000 };
        readyFile.Local.IsDownloadingCompleted = true;
        var readyMessage = Message(readyFile);
        var readyControl = new VideoContentProbe(readyMessage);
        readyControl.ClickPlay();
        Check(readyMessage.Delegate.OpenCalls == 1 && readyMessage.Delegate.OpenedMessage == readyMessage, "play action no longer opens the media viewer");
        readyControl.ClickOverlay();
        Check(readyMessage.Delegate.OpenCalls == 2, "status action no longer opens an available video");

        var pendingFile = new File { Id = 18, Size = 1000 };
        var pendingMessage = Message(pendingFile);
        pendingMessage.SendingState = new MessageSendingStatePending();
        var pendingControl = new VideoContentProbe(pendingMessage);
        pendingControl.ClickPlay();
        Check(pendingMessage.Delegate.OpenCalls == 0 && pendingMessage.ProtoService.SendCalls == 0, "pending outgoing video became playable/deletable early");

        var failedFile = new File { Id = 19, Size = 1000 };
        var failedMessage = Message(failedFile);
        failedMessage.SendingState = new MessageSendingStateFailed();
        var failedControl = new VideoContentProbe(failedMessage);
        failedControl.ClickPlay();
        Check(failedMessage.ProtoService.SendCalls == 1 && failedMessage.ProtoService.LastRequest is DeleteMessages, "failed upload no longer follows its message-removal path");

        var secretActiveFile = new File { Id = 20, Size = 1000 };
        secretActiveFile.Local.IsDownloadingActive = true;
        var secretActiveMessage = Message(secretActiveFile, true);
        var secretActiveControl = new VideoContentProbe(secretActiveMessage);
        secretActiveControl.ClickPlay();
        Check(secretActiveMessage.ProtoService.CancelCalls == 1, "secret-video cancel branch changed");
    }
}
'@

$harness = $harness.Replace('PRODUCTION_METHODS', $production)
Add-Type -TypeDefinition $harness -CompilerOptions '/nowarn:0169,0414'
[VideoContentProgressProbe]::Run()

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoContent.xaml'
[xml]$xaml = [IO.File]::ReadAllText($xamlPath)
$videoNoteSource = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content/VideoNoteContent.xaml.cs'))
$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($name in @('Texture', 'Button', 'Overlay', 'Subtitle')) {
    if ($null -eq $xaml.SelectSingleNode("//*[@x:Name='$name']", $ns)) { throw "VideoContent.xaml lost x:Name '$name'." }
}
if ($null -eq $xaml.SelectSingleNode("//*[local-name()='Border' and @*[local-name()='Name']='Texture' and @CornerRadius='8']")) {
    throw 'Video pixels must use the same rounded Border texture layer as photos.'
}
if ($source -match 'PlaceholderHelper\.GetBlurred') { throw 'Video first-frame thumbnails must not be blurred.' }
if ($source -notmatch 'new Windows\.UI\.Xaml\.Media\.Imaging\.BitmapImage\(UriEx\.GetLocal\(file\.Local\.Path\)\)') {
    throw 'Completed video thumbnails must decode the supplied frame directly.'
}
if ($videoNoteSource -match 'PlaceholderHelper\.GetBlurred' -or
    $videoNoteSource -notmatch 'Texture\.ImageSource\s*=\s*new Windows\.UI\.Xaml\.Media\.Imaging\.BitmapImage\(UriEx\.GetLocal\(file\.Local\.Path\)\)') {
    throw 'Video-note thumbnails must use the sharp supplied frame rather than the blurred placeholder filter.'
}
foreach ($event in @('Play_Click', 'Button_Click')) {
    if ($source -notmatch "private void $event\(") { throw "VideoContent.xaml.cs lost handler '$event'." }
}

'PASS: production VideoContent message/file/thumbnail/click methods executed in the fixture; zero/unknown size, ExpectedSize fallback, bounded download/upload progress, stale recycled-message callback rejection, one-image thumbnail decode cache/replacement/release, secret/upload states, auto-download, cancel, download, pending, failed-upload, and viewer-open branches passed; XAML names/events retained.'
