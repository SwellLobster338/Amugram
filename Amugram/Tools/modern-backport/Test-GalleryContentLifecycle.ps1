$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Gallery/GalleryContentView.xaml.cs'
$source = [IO.File]::ReadAllText($sourcePath)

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

$production = @(
    (Get-CSharpMethod $source 'public void UpdateItem(IGalleryDelegate delegato, GalleryContent item)'),
    (Get-CSharpMethod $source 'public void UpdateFile(GalleryContent item, File file)'),
    (Get-CSharpMethod $source 'private void UpdateAccessibleActionName(GalleryContent item, File file)'),
    (Get-CSharpMethod $source 'private void UpdateThumbnail(GalleryContent item, File file)'),
    (Get-CSharpMethod $source 'private static double SafeProgress(long transferred, long total)'),
    (Get-CSharpMethod $source 'private void UpdateSpoiler(GalleryContent item)')
) -join "`n"

$harness = @'
using System;
using Telegram.Td.Api;
using Amugram.Common;
using Amugram.Controls;
using Amugram.Controls.Messages.Content;
using Amugram.Services;
using Amugram.ViewModels.Gallery;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Media;
using Windows.UI.Xaml.Media.Imaging;

namespace Windows.UI.Xaml
{
    public enum Visibility { Visible, Collapsed }
}

namespace Windows.UI.Xaml.Controls
{
    public class Grid
    {
        public object Background;
        public object Tag;
        public object Constraint;
        public void InvalidateMeasure() { }
    }
    public class ScrollViewer { public void ChangeView(double x, double y, float zoom, bool disableAnimation) { } }
    public class TextBlock { public string Text; }
}

namespace Windows.UI.Xaml.Automation
{
    public static class AutomationProperties
    {
        public static void SetName(object element, string name)
        {
            var button = element as Amugram.Controls.FileButton;
            if (button != null) button.AccessibleName = name;
        }
    }
}

namespace Windows.UI.Xaml.Media
{
    public enum Stretch { UniformToFill }
    public class ImageSource { public int Identity; }
    public class ImageBrush { public ImageSource ImageSource; public Stretch Stretch; }
    public class Image { public ImageSource Source; }
}

namespace Windows.UI.Xaml.Media.Imaging
{
    public class BitmapImage : ImageSource { public BitmapImage(Uri uri) { } }
}

namespace Telegram.Td.Api
{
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
        public string Path;
        public long DownloadedSize;
        public bool IsDownloadingActive;
        public bool IsDownloadingCompleted;
        public bool CanBeDownloaded;
    }
    public class FileRemote { public long UploadedSize; public bool IsUploadingActive; }
}

namespace Amugram.Controls.Messages.Content
{
    public enum MessageContentState { Download, Downloading, Uploading, Play, Photo }
}

namespace Amugram.Controls
{
    using Amugram.Controls.Messages.Content;
    public class FileButton
    {
        public double Progress;
        public double Opacity;
        public MessageContentState State;
        public int FileId;
        public string AccessibleName;
        public void SetGlyph(int fileId, MessageContentState state) { FileId = fileId; State = state; }
    }
}

namespace Amugram.Services
{
    public class ProtoService
    {
        public int DownloadCalls;
        public int LastFileId;
        public void DownloadFile(int fileId, int priority) { DownloadCalls++; LastFileId = fileId; }
    }
    public class SettingsService
    {
        public static SettingsService Current = new SettingsService();
        public string LanguagePackId = "en";
    }
}

namespace Amugram.ViewModels.Gallery
{
    using Telegram.Td.Api;
    using Amugram.Services;
    public class GalleryContent
    {
        public File Data;
        public File Thumbnail;
        public bool IsVideo;
        public bool IsPhoto { get { return !IsVideo; } }
        public object Constraint = new object();
        public ProtoService ProtoService = new ProtoService();
        public File GetFile() { return Data; }
        public File GetThumbnail() { return Thumbnail; }
    }
    public class GalleryMessage : GalleryContent { public bool HasSpoiler; }
    public interface IGalleryDelegate { }
}

namespace Amugram.Common
{
    using Windows.UI.Xaml.Media;
    public static class PlaceholderHelper
    {
        public static int DecodeCalls;
        private static int _identity;
        public static ImageSource GetBlurred(string path)
        {
            DecodeCalls++;
            return new ImageSource { Identity = ++_identity };
        }
    }
}

public sealed class GalleryContentViewProbe
{
    public IGalleryDelegate _delegate;
    public GalleryContent _item;
    public bool _spoilerRevealed;
    public int _thumbnailFileId;
    public string _thumbnailPath;
    public ImageSource _thumbnailSource;
    public FileButton Button = new FileButton();
    public Grid Panel = new Grid();
    public Image Texture = new Image();
    public ScrollViewer ScrollingHost = new ScrollViewer();
    public BorderProbe SpoilerOverlay = new BorderProbe();
    public TextBlock SpoilerText = new TextBlock();
    public object Tag;

    public void InvalidateItem() { UpdateItem(null, null); }

    METHODS
}

public class BorderProbe { public Visibility Visibility; }

public static class Strings
{
    public static class Resources
    {
        public static string AccActionCancelDownload = "Cancel download";
        public static string SendingFile = "Sending file";
        public static string TapToDownload = "Tap to download";
        public static string AccActionPlay = "Play media";
        public static string OpenFile = "Open media";
    }
}

public static class GalleryContentLifecycleProbe
{
    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); }

    private static void Near(double actual, double expected, string message)
    {
        Check(!double.IsNaN(actual) && !double.IsInfinity(actual), message + " is not finite");
        Check(Math.Abs(actual - expected) < 0.000001, message + " expected " + expected + " but got " + actual);
        Check(actual >= 0 && actual <= 1, message + " is outside 0..1");
    }

    private static GalleryContent Item(File data, File thumbnail = null, bool video = false)
    { return new GalleryContent { Data = data, Thumbnail = thumbnail, IsVideo = video }; }

    private static GalleryContentViewProbe Control(GalleryContent item)
    {
        var control = new GalleryContentViewProbe();
        control.UpdateItem(null, item);
        return control;
    }

    public static void Run()
    {
        var zero = new File { Id = 1, Size = 0, ExpectedSize = 0 };
        zero.Local.IsDownloadingActive = true;
        zero.Local.DownloadedSize = 0;
        var zeroControl = Control(Item(zero));
        Near(zeroControl.Button.Progress, 0, "unknown-size gallery download");
        Check(zeroControl.Button.AccessibleName == "Cancel download", "active download accessible action name");

        var partial = new File { Id = 2, Size = 1000 };
        partial.Local.IsDownloadingActive = true;
        partial.Local.DownloadedSize = 250;
        var partialControl = Control(Item(partial));
        Near(partialControl.Button.Progress, 0.25, "partial gallery download");
        Check(partialControl.Button.AccessibleName == "Cancel download", "partial download accessible action name");

        var pendingDownload = new File { Id = 22, Size = 100 };
        pendingDownload.Local.CanBeDownloaded = true;
        var pendingDownloadControl = Control(Item(pendingDownload));
        Check(pendingDownloadControl.Button.AccessibleName == "Tap to download", "pending download accessible action name");

        var over = new File { Id = 3, Size = 100 };
        over.Local.IsDownloadingActive = true;
        over.Local.DownloadedSize = 120;
        Near(Control(Item(over)).Button.Progress, 1, "over-complete gallery download clamp");

        var negative = new File { Id = 4, Size = 100 };
        negative.Local.IsDownloadingActive = true;
        negative.Local.DownloadedSize = -10;
        Near(Control(Item(negative)).Button.Progress, 0, "negative gallery download clamp");

        var upload = new File { Id = 5, Size = 100 };
        upload.Remote.IsUploadingActive = true;
        upload.Remote.UploadedSize = 150;
        var uploadControl = Control(Item(upload));
        Near(uploadControl.Button.Progress, 1, "over-complete gallery upload clamp");
        Check(uploadControl.Button.AccessibleName == "Sending file", "active upload status accessible name");

        // A recycled gallery cell must ignore callbacks from a different content instance.
        var current = new File { Id = 6, Size = 100 };
        current.Local.IsDownloadingActive = true;
        current.Local.DownloadedSize = 30;
        var currentItem = Item(current);
        var currentControl = Control(currentItem);
        var stale = new File { Id = 6, Size = 100 };
        stale.Local.IsDownloadingActive = true;
        stale.Local.DownloadedSize = 90;
        currentControl.UpdateFile(Item(stale), stale);
        Near(currentControl.Button.Progress, 0.3, "stale recycled-cell callback");

        // Completed video thumbnails are decoded once per cell and the single cached source is released on reset.
        var full = new File { Id = 7, Size = 100 };
        full.Local.IsDownloadingCompleted = true;
        var thumb = new File { Id = 8, Size = 20 };
        thumb.Local.IsDownloadingCompleted = true;
        thumb.Local.Path = "gallery-thumb.jpg";
        var video = Item(full, thumb, true);
        var thumbnailControl = new GalleryContentViewProbe();
        Amugram.Common.PlaceholderHelper.DecodeCalls = 0;
        thumbnailControl.UpdateItem(null, video);
        Check(thumbnailControl.Button.AccessibleName == "Play media", "ready video accessible action name");
        var firstBrush = thumbnailControl.Panel.Background as ImageBrush;
        Check(firstBrush != null && firstBrush.ImageSource != null, "completed thumbnail was not presented");
        Check(Amugram.Common.PlaceholderHelper.DecodeCalls == 1, "completed thumbnail decode count was not one");
        thumbnailControl.UpdateFile(video, thumb);
        Check(Amugram.Common.PlaceholderHelper.DecodeCalls == 1, "repeated completion callback decoded the same thumbnail again");
        Check(((ImageBrush)thumbnailControl.Panel.Background).ImageSource == firstBrush.ImageSource, "repeated callback replaced the cached thumbnail source");

        var replacementThumb = new File { Id = 9, Size = 20 };
        replacementThumb.Local.IsDownloadingCompleted = true;
        replacementThumb.Local.Path = "gallery-thumb-new.jpg";
        thumbnailControl.UpdateItem(null, Item(full, replacementThumb, true));
        Check(Amugram.Common.PlaceholderHelper.DecodeCalls == 2, "replacement thumbnail was not decoded exactly once");
        thumbnailControl.InvalidateItem();
        Check(thumbnailControl.Panel.Background == null && thumbnailControl.Texture.Source == null, "empty recycled cell retained displayed image references");
        Check(thumbnailControl._thumbnailSource == null && thumbnailControl._thumbnailFileId == 0 && thumbnailControl._thumbnailPath == null, "empty recycled cell retained thumbnail cache");
    }
}
'@

$harness = $harness.Replace('METHODS', $production)
Add-Type -TypeDefinition $harness -CompilerOptions '/nowarn:0169,0414'
[GalleryContentLifecycleProbe]::Run()

'PASS: production GalleryContentView item/file/thumbnail methods executed in the fixture; localized accessible labels follow download/cancel/play states; safe transfer progress, stale recycled-cell callback rejection, repeated-thumbnail decode caching, replacement, and cache/source release passed.'
