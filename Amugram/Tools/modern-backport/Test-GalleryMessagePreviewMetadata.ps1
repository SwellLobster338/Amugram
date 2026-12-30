$ErrorActionPreference = 'Stop'

function Read-Member([string]$path, [string]$signature) {
    $source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $path))
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production member: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing member body: $signature" }

    $depth = 0
    $end = $open
    while ($end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
        if ($depth -eq 0) { break }
    }
    if ($depth -ne 0) { throw "Unbalanced member body: $signature" }
    return $source.Substring($start, $end - $start)
}

$galleryPath = '../../Amugram/ViewModels/Gallery/GalleryMessage.cs'
$duration = Read-Member $galleryPath 'public override int Duration'
$mimeType = Read-Member $galleryPath 'public override string MimeType'

$fixture = @"
using System;

public class GalleryContent
{
    public virtual int Duration { get; }
    public virtual string MimeType { get; }
}
public sealed class File { }
public sealed class Message
{
    public object Content;
}
public sealed class MessageText
{
    public LinkPreview LinkPreview;
}
public sealed class LinkPreview
{
    public Video Video;
    public Animation Animation;
    public int VideoCalls;
    public int AnimationCalls;
    public Video GetVideo() { VideoCalls++; return Video; }
    public Animation GetAnimation() { AnimationCalls++; return Animation; }
}
public sealed class Video { public int Duration; public string MimeType; }
public sealed class Animation { public int Duration; public string MimeType; }
public sealed class MessageVideo { public Video Video; }
public sealed class MessageAnimation { public Animation Animation; }
public sealed class Game { public Animation Animation; }
public sealed class MessageGame { public Game Game; }

public sealed class GalleryMessageProbe : GalleryContent
{
    private readonly Message _message;
    public GalleryMessageProbe(Message message) { _message = message; }
    $duration
    $mimeType

    private static void AssertValues(GalleryMessageProbe message, int duration, string mimeType)
    {
        if (message.Duration != duration) throw new Exception("Wrong duration: " + message.Duration);
        if (message.MimeType != mimeType) throw new Exception("Wrong MIME type: " + message.MimeType);
    }

    public static void Run()
    {
        var videoPreview = new LinkPreview { Video = new Video { Duration = 47, MimeType = "video/mp4" } };
        AssertValues(new GalleryMessageProbe(new Message { Content = new MessageText { LinkPreview = videoPreview } }), 47, "video/mp4");
        if (videoPreview.VideoCalls != 2 || videoPreview.AnimationCalls != 0)
            throw new Exception("Video preview did not use only its video metadata");

        var animationPreview = new LinkPreview { Animation = new Animation { Duration = 9, MimeType = "video/mp4" } };
        AssertValues(new GalleryMessageProbe(new Message { Content = new MessageText { LinkPreview = animationPreview } }), 9, "video/mp4");
        if (animationPreview.VideoCalls != 2 || animationPreview.AnimationCalls != 2)
            throw new Exception("Animation preview metadata was not read from GetAnimation()");

        var emptyPreview = new LinkPreview();
        AssertValues(new GalleryMessageProbe(new Message { Content = new MessageText { LinkPreview = emptyPreview } }), 0, null);
        if (emptyPreview.VideoCalls != 2 || emptyPreview.AnimationCalls != 2)
            throw new Exception("Empty preview did not safely check both media kinds");

        AssertValues(new GalleryMessageProbe(new Message { Content = new MessageText { LinkPreview = null } }), 0, null);
        AssertValues(new GalleryMessageProbe(new Message { Content = new object() }), 0, null);
    }
}
"@

Add-Type -TypeDefinition $fixture -CompilerOptions '/langversion:7.3'
[GalleryMessageProbe]::Run()
Write-Output 'PASS: production Duration and MimeType getters handle video, animation, empty preview, null preview and ordinary messages under C# 7.3.'
