$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$optionXamlPath = Join-Path $app 'Controls/PollOptionControl.xaml'
$optionCodePath = Join-Path $app 'Controls/PollOptionControl.xaml.cs'
$messageBubblePath = Join-Path $app 'Controls/Messages/MessageBubble.xaml.cs'
$pollContentPath = Join-Path $app 'Controls/Messages/Content/PollContent.xaml.cs'
$optionXaml = [IO.File]::ReadAllText((Resolve-Path $optionXamlPath))
$optionCode = [IO.File]::ReadAllText((Resolve-Path $optionCodePath))
$messageBubbleCode = [IO.File]::ReadAllText((Resolve-Path $messageBubblePath))
$pollContentCode = [IO.File]::ReadAllText((Resolve-Path $pollContentPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Extract-Method([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find production method '$Signature'." }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for '$Signature'." }
    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed production method '$Signature'."
}

[xml]$parsedOptionXaml = Get-Content -LiteralPath (Resolve-Path $optionXamlPath)

Require ($optionXaml.Contains('x:Name="MediaPreviewHost"')) 'Poll options must expose a compact media preview host.'
Require ($optionXaml.Contains('x:Name="MediaThumbnail"')) 'The cached-media preview must have a dedicated image target.'
Require ($optionXaml.Contains('<SymbolIcon') -and $optionXaml.Contains('x:Name="MediaGlyph"') -and $optionXaml.Contains('Symbol="Pictures"')) 'Photo options need a truthful fallback glyph using the UWP SymbolIcon API.'
Require ($optionXaml.Contains('x:Name="VideoBadge"') -and $optionXaml.Contains('Glyph="&#xE714;"') -and $optionXaml.Contains('FontSize="11"')) 'Video options need a compact visible marker using supported UWP FontIcon properties.'
foreach ($symbolIcon in $parsedOptionXaml.SelectNodes("//*[local-name()='SymbolIcon']")) {
    Require (-not $symbolIcon.HasAttribute('FontSize')) 'SymbolIcon does not expose FontSize on the Windows 10 Mobile XAML compiler.'
}
Require ($optionXaml.Contains('x:Name="Text"') -and $optionXaml.Contains('Grid.Column="1"')) 'The media affordance must preserve the option text and its vote button.'

Require ($optionCode.Contains('option.Media is PollMediaPhoto photoMedia')) 'Response-side photo media must be recognized from PollOption.Media.'
Require ($optionCode.Contains('option.Media is PollMediaVideo videoMedia')) 'Response-side video media must be recognized from PollOption.Media.'
Require ($optionCode.Contains('MediaGlyph.Symbol = Symbol.Pictures;') -and $optionCode.Contains('MediaGlyph.Symbol = Symbol.Video;')) 'Photo and video type must update their corresponding fallback glyph at runtime.'
Require ($optionCode.Contains('photoMedia.Photo.GetSmall()?.Photo')) 'Photo previews must reuse the existing small-photo selector.'
Require ($optionCode.Contains('videoMedia.Video?.Thumbnail?.File')) 'Video previews must reuse TDLib video thumbnail files.'
Require ($optionCode.Contains('thumbnail.Local?.IsDownloadingCompleted == true')) 'Only an already downloaded local thumbnail may be opened.'
Require ($optionCode.Contains('System.IO.File.Exists(thumbnail.Local.Path)')) 'Missing local thumbnail paths must keep the fallback icon instead of raising a file error.'
Require ($optionCode.Contains('DecodePixelWidth = 72') -and $optionCode.Contains('DecodePixelHeight = 72')) 'Thumbnail decoding must stay bounded for low-memory Windows 10 Mobile devices.'
Require ($optionCode.Contains('ThumbnailFormatWebp') -and $optionCode.Contains('MediaGlyph.Visibility = Visibility.Visible')) 'Unsupported WebP thumbnail decoding must retain the truthful icon fallback.'
Require ($optionCode.Contains('bitmap.ImageFailed += _thumbnailImageFailedHandler') -and $optionCode.Contains('bitmap.ImageOpened += _thumbnailImageOpenedHandler')) 'Decode completion must be observed on the exact BitmapImage source.'
Require ($optionCode.Contains('var generation = ++_thumbnailGeneration;') -and $optionCode.Contains('generation == _thumbnailGeneration')) 'Rebinding must invalidate callbacks from an earlier poll option.'
Require ($optionCode.Contains('ReferenceEquals(_thumbnailSource, bitmap)') -and $optionCode.Contains('ReferenceEquals(MediaThumbnail.Source, bitmap)')) 'Image callbacks must match both the current generation and current image source.'
Require ($optionCode.Contains('Loaded += PollOptionControl_Loaded') -and $optionCode.Contains('Unloaded += PollOptionControl_Unloaded') -and $optionCode.Contains('if (Tag is PollOption option)')) 'Recycled poll options must reload the current option and release the image while unloaded.'
Require ($optionCode.Contains('_thumbnailSource.ImageFailed -= _thumbnailImageFailedHandler') -and $optionCode.Contains('_thumbnailSource.ImageOpened -= _thumbnailImageOpenedHandler') -and $optionCode.Contains('MediaThumbnail.Source = null;')) 'Rebind/unload must detach decode callbacks and release the old thumbnail source.'
Require (-not $optionCode.Contains('MediaThumbnail.ImageFailed +=') -and -not $optionXaml.Contains('ImageFailed=')) 'Image-level failure events cannot distinguish an old decode from the current recycled source.'
Require ($optionCode.Contains('Strings.Resources.AttachPhoto') -and $optionCode.Contains('Strings.Resources.AttachVideo')) 'The accessible media label must use localized RU/EN photo and video resources.'
foreach ($mediaType in @('Animation','Audio','Document','Link','Location','Sticker','Venue')) {
    Require ($optionCode.Contains("option.Media is PollMedia$mediaType")) "Response-side PollMedia$mediaType must be recognized."
}
Require ($optionCode.Contains('Strings.Resources.AttachGif') -and $optionCode.Contains('MediaGlyph.Symbol = Symbol.Play;')) 'Animations need the localized GIF label and play glyph.'
Require ($optionCode.Contains('Strings.Resources.AttachMusic') -and $optionCode.Contains('MediaGlyph.Symbol = Symbol.MusicInfo;')) 'Audio needs the localized music label and audio glyph.'
Require ($optionCode.Contains('Strings.Resources.AttachDocument') -and $optionCode.Contains('MediaGlyph.Symbol = Symbol.Document;')) 'Documents need the localized file label and document glyph.'
Require ($optionCode.Contains('Strings.Resources.LinkPreview') -and $optionCode.Contains('MediaGlyph.Symbol = Symbol.Link;')) 'Link media needs its available localized link-preview label and link glyph.'
Require ($optionCode.Contains('option.Media is PollMediaLocation || option.Media is PollMediaVenue') -and $optionCode.Contains('Strings.Resources.AttachLocation') -and $optionCode.Contains('MediaGlyph.Symbol = Symbol.MapPin;')) 'Location and venue media need the localized location label and map-pin glyph.'
Require ($optionCode.Contains('Strings.Resources.AttachSticker') -and $optionCode.Contains('MediaGlyph.Symbol = Symbol.Emoji;')) 'Sticker media needs the localized sticker label and emoji glyph.'

$resourceKeys = @('AttachPhoto','AttachVideo','AttachGif','AttachMusic','AttachDocument','LinkPreview','AttachLocation','AttachSticker')
foreach ($language in @('en','ru')) {
    $resourcesPath = Join-Path $app "Strings/$language/Resources.resw"
    [xml]$resources = Get-Content -LiteralPath (Resolve-Path $resourcesPath)
    $availableKeys = @($resources.root.data | ForEach-Object { $_.name })
    foreach ($key in $resourceKeys) {
        Require ($availableKeys -contains $key) "The $language resource key '$key' is required for accessible poll media labels."
    }
}
Require ($optionCode.Contains('AutomationProperties.SetName(this, results') -and $optionCode.Contains('{accessibleText}')) 'Screen readers must hear the media type alongside the option and poll result.'
Require (-not $optionCode.Contains('DownloadFile(')) 'Poll option presentation must not trigger media downloads.'
Require (-not $optionCode.Contains('MediaPlayer') -and -not $optionCode.Contains('AutoPlay')) 'Poll option media must never autoplay.'
Require ($optionCode.Contains('_allowToggle = poll.Type is PollTypeRegular && poll.AllowsMultipleAnswers && canVote;') -and $optionCode.Contains('base.OnToggle();')) 'Existing poll vote input behavior must remain intact.'
Require ($messageBubbleCode.Contains('if (Media.Child is IContent media && media.IsValid(content, true))') -and $messageBubbleCode.Contains('media.UpdateMessage(message);')) 'MessageBubble must keep using its existing compatible-content update path.'
Require ($messageBubbleCode.Contains('Media.Child = new PollContent(message);') -and $pollContentCode.Contains('(PollOptionControl)Options.Children[i]') -and $pollContentCode.Contains('button.UpdatePollOption(poll.Poll, orderedOptions[i]);')) 'The poll option image generation guard must cover MessageBubble and PollContent recycling.'

# Execute the production generation/source guards against old and current decode completions.
$currentCheck = Extract-Method $optionCode 'private bool IsCurrentThumbnail(BitmapImage bitmap, int generation)'
$imageOpened = Extract-Method $optionCode 'private void PollOptionThumbnail_ImageOpened(BitmapImage bitmap, int generation)'
$imageFailed = Extract-Method $optionCode 'private void PollOptionThumbnail_ImageFailed(BitmapImage bitmap, int generation)'
$clearThumbnail = Extract-Method $optionCode 'private void ClearMediaThumbnail()'
$fixturePrefix = @'
namespace Windows.UI.Xaml
{
    public enum Visibility { Visible, Collapsed }
    public class RoutedEventArgs { }
    public class ExceptionRoutedEventArgs : RoutedEventArgs { }
    public delegate void RoutedEventHandler(object sender, RoutedEventArgs args);
    public delegate void ExceptionRoutedEventHandler(object sender, ExceptionRoutedEventArgs args);
}
namespace Windows.UI.Xaml.Media.Imaging
{
    using Windows.UI.Xaml;
    public sealed class BitmapImage
    {
        public event RoutedEventHandler ImageOpened { add { } remove { } }
        public event ExceptionRoutedEventHandler ImageFailed { add { } remove { } }
    }
}
namespace Windows.UI.Xaml.Controls
{
    using Windows.UI.Xaml;
    using Windows.UI.Xaml.Media.Imaging;
    public sealed class Image { public BitmapImage Source; public Visibility Visibility; }
    public sealed class Glyph { public Visibility Visibility; }
}
namespace PollOptionThumbnailGuardProbe
{
    using Windows.UI.Xaml;
    using Windows.UI.Xaml.Controls;
    using Windows.UI.Xaml.Media.Imaging;
    public sealed class PollOptionControlProbe
    {
        private int _thumbnailGeneration;
        private BitmapImage _thumbnailSource;
        private RoutedEventHandler _thumbnailImageOpenedHandler;
        private ExceptionRoutedEventHandler _thumbnailImageFailedHandler;
        private readonly Image MediaThumbnail = new Image();
        private readonly Glyph MediaGlyph = new Glyph();

        private void SetCurrent(BitmapImage bitmap, int generation)
        {
            _thumbnailGeneration = generation;
            _thumbnailSource = bitmap;
            MediaThumbnail.Source = bitmap;
            MediaThumbnail.Visibility = Visibility.Visible;
            MediaGlyph.Visibility = Visibility.Collapsed;
        }
'@
$fixtureSuffix = @'
        public static void Run()
        {
            var control = new PollOptionControlProbe();
            var stale = new BitmapImage();
            var current = new BitmapImage();
            control.SetCurrent(current, 7);

            control.PollOptionThumbnail_ImageFailed(stale, 6);
            if (!object.ReferenceEquals(control.MediaThumbnail.Source, current) ||
                control.MediaThumbnail.Visibility != Visibility.Visible ||
                control.MediaGlyph.Visibility != Visibility.Collapsed)
                throw new System.InvalidOperationException("A stale image failure cleared the current option thumbnail.");

            control.PollOptionThumbnail_ImageOpened(stale, 6);
            if (!object.ReferenceEquals(control.MediaThumbnail.Source, current) ||
                control.MediaThumbnail.Visibility != Visibility.Visible ||
                control.MediaGlyph.Visibility != Visibility.Collapsed)
                throw new System.InvalidOperationException("A stale image-opened event replaced the current option thumbnail.");

            control.PollOptionThumbnail_ImageFailed(current, 7);
            if (control.MediaThumbnail.Source != null ||
                control.MediaThumbnail.Visibility != Visibility.Collapsed ||
                control.MediaGlyph.Visibility != Visibility.Visible)
                throw new System.InvalidOperationException("The current image failure did not clear its source and restore the media glyph.");

            var next = new BitmapImage();
            control.SetCurrent(next, 8);
            control.MediaThumbnail.Visibility = Visibility.Collapsed;
            control.MediaGlyph.Visibility = Visibility.Visible;
            control.PollOptionThumbnail_ImageOpened(next, 8);
            if (control.MediaThumbnail.Visibility != Visibility.Visible || control.MediaGlyph.Visibility != Visibility.Collapsed)
                throw new System.InvalidOperationException("The current image-opened event did not reveal its decoded thumbnail.");
        }
    }
}
'@
$guardMethods = @($currentCheck, $imageOpened, $imageFailed, $clearThumbnail) -join "`n"
Add-Type -TypeDefinition ($fixturePrefix + $guardMethods + "`n" + $fixtureSuffix) -WarningAction SilentlyContinue
[PollOptionThumbnailGuardProbe.PollOptionControlProbe]::Run()

'PASS: all ARM32 TDLib PollMedia variants have localized labels/glyphs; photo/video previews remain cached-only and size-bounded; stale decode completions are ignored, current failures clear only their own thumbnail, unload releases sources; no autoplay/download or voting behavior change.'
