$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$playbackPath = Join-Path $app 'Services/PlaybackService.cs'
$profilePath = Join-Path $app 'Views/ProfilePage.Modern.cs'
$playbackSource = [IO.File]::ReadAllText((Resolve-Path $playbackPath))
$profileSource = [IO.File]::ReadAllText((Resolve-Path $profilePath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Extract-Block([string]$source, [string]$marker) {
    $start = $source.IndexOf($marker)
    if ($start -lt 0) { throw "Missing source marker: $marker" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing block opener for: $marker" }
    $end = $open + 1
    $depth = 1
    while ($depth -gt 0 -and $end -lt $source.Length) {
        if ($source[$end] -eq '{') { $depth++ }
        elseif ($source[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unclosed source block: $marker" }
    return $source.Substring($start, $end - $start)
}

$pagingStart = $playbackSource.IndexOf('internal sealed class ProfileAudioQueuePaging')
if ($pagingStart -lt 0) { throw 'ProfileAudioQueuePaging helper is missing.' }
$pagingSource = Extract-Block $playbackSource 'internal sealed class ProfileAudioQueuePaging'
$appendMethod = Extract-Block $playbackSource 'public bool TryAppendProfileAudioPage('
$startMethod = Extract-Block $playbackSource 'public Guid EnqueueProfileAudio('
$chatListEnqueue = Extract-Block $playbackSource 'public void Enqueue(IList<Message> messages, Message selected)'
$singleEnqueue = Extract-Block $playbackSource 'public void Enqueue(Message message)'
$disposeMethod = Extract-Block $playbackSource 'private void Dispose()'

Require ($playbackSource.Contains('Guid EnqueueProfileAudio(IList<Message> messages, Message selected);')) 'The playback interface must expose profile queue start with a queue token.'
Require ($playbackSource.Contains('bool TryAppendProfileAudioPage(Guid queueToken, IList<Message> messages);')) 'The playback interface must expose guarded profile page append.'
Require ($startMethod.Contains('_profileAudioQueuePaging.Begin()') -and $startMethod.Contains('Dispose();')) 'Starting a new profile queue must invalidate the old owner and issue a fresh token.'
Require ($appendMethod.Contains('_profileAudioQueuePaging.TryCollectPage(queueToken, messages, currentMessages, out additions)')) 'Page append must validate its owner token against the actual active queue.'
Require ($appendMethod.Contains('_items.Add(GetPlaybackItem(message))')) 'Accepted profile pages must append playback items.'
Require (-not $appendMethod.Contains('_mediaPlayer.Source') -and -not $appendMethod.Contains('SetPosition(') -and -not $appendMethod.Contains('Dispose();')) 'Appending a page must preserve the active source, playback position and queue resources.'
Require ($disposeMethod.Contains('_profileAudioQueuePaging.Invalidate()')) 'Every queue replacement/clear path must invalidate stale profile-page tokens.'
Require ($chatListEnqueue.Contains('Dispose();') -and $singleEnqueue.Contains('Dispose();')) 'Existing chat audio, voice and video queue replacements must keep using their original queue reset path.'
Require ($profileSource.Contains('.EnqueueProfileAudio(_tracks, track)')) 'Selecting a profile track must start a token-owned profile audio queue.'
Require ($profileSource.Contains('.TryAppendProfileAudioPage(_playbackQueueToken, pageTracks)')) 'Newly loaded pages must append through the guarded playback API.'
Require ($profileSource.Contains('if (!IsClosed && result != null)')) 'Cancelled or closed profile list loads must not append stale results.'

$stub = @'
using System;
using System.Collections.Generic;
using System.Linq;
class File { public int Id; }
class Audio { public File AudioValue; }
class MessageAudio { public Audio Audio; }
public class Message { public long ChatId, Id; public object Content; }
class ApiInfo { public static bool IsMediaSupported = true; }
class PlaybackItem { public Message Message; public object Source; public PlaybackItem(Message message) { Message = message; Source = message; } }
class FakeMediaPlayer { private object _source; public TimeSpan Position; public int PlayCount; public object Source { get { return _source; } set { _source = value; Position = TimeSpan.Zero; } } public void Play() { PlayCount++; } }
'@

$serviceType = @'
public class QueuePlaybackService {
    private readonly ProfileAudioQueuePaging _profileAudioQueuePaging = new ProfileAudioQueuePaging();
    private List<PlaybackItem> _items;
    private bool _isReversed;
    private readonly FakeMediaPlayer _mediaPlayer = new FakeMediaPlayer();
    public event EventHandler PlaylistChanged;
    public object CurrentSource { get { return _mediaPlayer.Source; } }
    public bool IsReversed { get { return _isReversed; } }
    public TimeSpan Position { get { return _mediaPlayer.Position; } set { _mediaPlayer.Position = value; } }
    public IList<Message> Queue { get { return _items == null ? (IList<Message>)new List<Message>() : _items.Select(x => x.Message).ToList(); } }
    private void Dispose() { _profileAudioQueuePaging.Invalidate(); _items = null; _mediaPlayer.Source = null; }
    private PlaybackItem GetPlaybackItem(Message message) { return new PlaybackItem(message); }
    private void UpdateTransport() { }
'@ + $startMethod + $appendMethod + @'
    public void ReplaceWithForeignQueue(Message message) { Dispose(); _items = new List<PlaybackItem> { GetPlaybackItem(message) }; _mediaPlayer.Source = _items[0].Source; _mediaPlayer.Play(); }
    public void CancelPendingPage() { _profileAudioQueuePaging.Invalidate(); }
}
public static class ProfileAudioQueuePagingProbe {
    private static Message Track(int id) { return new Message { ChatId = 0, Id = -id, Content = new MessageAudio { Audio = new Audio { AudioValue = new File { Id = id } } } }; }
    public static void Run() {
        var player = new QueuePlaybackService();
        var first = Track(1);
        var second = Track(2);
        var third = Track(3);
        var token = player.EnqueueProfileAudio(new List<Message> { first, second }, first);
        if (token == Guid.Empty || player.Queue.Count != 2 || !object.ReferenceEquals(player.CurrentSource, first)) throw new Exception("First profile page did not start the selected queue.");
        player.Position = TimeSpan.FromSeconds(27);
        if (!player.TryAppendProfileAudioPage(token, new List<Message> { third, third })) throw new Exception("Second profile page was rejected while its queue remained active.");
        if (player.Queue.Count != 3 || !object.ReferenceEquals(player.Queue[2], third)) throw new Exception("Second page did not append exactly one unique track.");
        if (!player.TryAppendProfileAudioPage(token, new List<Message> { third }) || player.Queue.Count != 3) throw new Exception("Repeating a page duplicated an existing track.");
        if (!object.ReferenceEquals(player.CurrentSource, first) || player.Position != TimeSpan.FromSeconds(27)) throw new Exception("Appending reset the active track or its playback position.");

        var oldToken = token;
        var foreign = Track(99);
        player.ReplaceWithForeignQueue(foreign);
        if (player.TryAppendProfileAudioPage(oldToken, new List<Message> { Track(4) }) || player.Queue.Count != 1 || !object.ReferenceEquals(player.Queue[0], foreign)) throw new Exception("A stale profile page was appended to a replacement queue.");

        token = player.EnqueueProfileAudio(new List<Message> { first }, first);
        player.CancelPendingPage();
        if (player.TryAppendProfileAudioPage(token, new List<Message> { third }) || player.Queue.Count != 1) throw new Exception("A cancelled page appended to an invalidated queue.");
    }
}
'@

Add-Type -TypeDefinition ($stub + $pagingSource + $serviceType)
[ProfileAudioQueuePagingProbe]::Run()

'PASS: first profile page starts playback; later pages append once without changing current source/position; switched or cancelled queue tokens reject stale pages; duplicate tracks remain deduplicated.'
