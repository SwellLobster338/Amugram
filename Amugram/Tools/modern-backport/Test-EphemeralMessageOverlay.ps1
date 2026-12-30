$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$messageViewModelPath = Join-Path $app 'ViewModels/MessageViewModel.cs'
$dialogHandlePath = Join-Path $app 'ViewModels/DialogViewModel.Handle.cs'
$messageSource = [IO.File]::ReadAllText((Resolve-Path $messageViewModelPath))
$dialogSource = [IO.File]::ReadAllText((Resolve-Path $dialogHandlePath))

function Get-CSharpBlock([string]$Source, [string]$Signature) {
    $start = $Source.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# member: $Signature" }
    $open = $Source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for C# member: $Signature" }

    $depth = 0
    for ($i = $open; $i -lt $Source.Length; $i++) {
        if ($Source[$i] -eq '{') { $depth++ }
        elseif ($Source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Source.Substring($start, $i - $start + 1) }
        }
    }

    throw "Unclosed C# block: $Signature"
}

function Require([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

$overlayClass = Get-CSharpBlock $messageSource 'private sealed class EphemeralOverlay'
$contentProperty = Get-CSharpBlock $messageSource "        public MessageContent Content`r`n        {"
$replyMarkupProperty = Get-CSharpBlock $messageSource "        public ReplyMarkup ReplyMarkup`r`n        {"
$ephemeralProperty = Get-CSharpBlock $messageSource 'public EphemeralMessageContent EphemeralContent'
$setEphemeral = Get-CSharpBlock $messageSource 'private void SetEphemeralContent(EphemeralMessageContent value)'
$replace = Get-CSharpBlock $messageSource 'public void Replace(Message message)'
$canBeSavedProperty = [regex]::Match($messageSource, '(?m)^\s*public bool CanBeSaved =>[^\r\n]+').Value.Trim()
$timestampedProperty = [regex]::Match($messageSource, '(?m)^\s*public bool HasTimestampedMedia =>[^\r\n]+').Value.Trim()
Require ($canBeSavedProperty.Length -gt 0) 'Could not extract the production CanBeSaved overlay property.'
Require ($timestampedProperty.Length -gt 0) 'Could not extract the production HasTimestampedMedia overlay property.'

$ephemeralHandler = Get-CSharpBlock $dialogSource 'public void Handle(UpdateMessageEphemeralContent update)'
Require ($ephemeralHandler.Contains('}, update.ChatId);')) 'Ephemeral history/reply updates do not pass ChatId into the chat-aware message matcher.'
Require ($ephemeralHandler.Contains('x.Id == update.MessageId && x.ChatId == update.ChatId')) 'Pinned ephemeral updates do not match both message ID and chat ID.'

$chatAwareHandle = Get-CSharpBlock $dialogSource 'private void Handle(long messageId, Action<MessageViewModel> update, Action<MessageBubble, MessageViewModel, bool> action, long? chatId = null)'
Require ($chatAwareHandle.Contains('child.ChatId == chatId.Value')) 'Album child matching does not include ChatId.'
Require ($chatAwareHandle.Contains('message.ChatId == chatId.Value')) 'Direct message matching does not include ChatId.'
Require ($chatAwareHandle.Contains('message.ReplyToMessage.ChatId == chatId.Value')) 'Reply target matching does not include the replied message ChatId.'

$overlayHarness = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
public class MessageContent { public string Name; public MessageContent(string name) { Name = name; } }
public class ReplyMarkup { public string Name; public ReplyMarkup(string name) { Name = name; } }
public class EphemeralMessageContent
{
    public MessageContent Content;
    public ReplyMarkup ReplyMarkup;
    public bool CanBeSaved;
    public bool HasTimestampedMedia;
}
public class Message
{
    public EphemeralMessageContent EphemeralContent;
    public MessageContent Content;
    public ReplyMarkup ReplyMarkup;
    public bool CanBeSaved;
    public bool HasTimestampedMedia;
}
public class MessageViewModel
{
    private Message _message;
    private MessageContent _content;
    private ReplyMarkup _replyMarkup;
    private bool _canBeSaved;
    private bool _hasTimestampedMedia;
'@ + "`r`n" + $overlayClass + @'
    private EphemeralOverlay _ephemeral;
    public MessageContent GeneratedContent { get; set; }
'@ + "`r`n" + $replyMarkupProperty + "`r`n" + $contentProperty + "`r`n" + $ephemeralProperty + "`r`n" + $canBeSavedProperty + "`r`n" + $timestampedProperty + @'
    public Message Underlying => _message;
    public MessageViewModel(Message message)
    {
        _message = message;
    }
'@ + "`r`n" + $setEphemeral + "`r`n" + $replace + @'
}
public static class EphemeralOverlayBehaviorTest
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        var originalContent = new MessageContent("original");
        var overlayContent = new MessageContent("overlay");
        var refreshedOriginalContent = new MessageContent("refreshed original");
        var refreshedOverlayContent = new MessageContent("refreshed overlay");
        var originalMarkup = new ReplyMarkup("original markup");
        var overlayMarkup = new ReplyMarkup("overlay markup");
        var refreshedMarkup = new ReplyMarkup("refreshed markup");
        var generated = new MessageContent("generated original");

        var message = new Message
        {
            Content = originalContent,
            ReplyMarkup = originalMarkup,
            CanBeSaved = true,
            HasTimestampedMedia = false
        };
        var vm = new MessageViewModel(message) { GeneratedContent = generated };
        vm.EphemeralContent = new EphemeralMessageContent
        {
            Content = overlayContent,
            ReplyMarkup = overlayMarkup,
            CanBeSaved = false,
            HasTimestampedMedia = true
        };

        Assert(object.ReferenceEquals(vm.Content, overlayContent), "Initial overlay content is not displayed.");
        Assert(object.ReferenceEquals(vm.ReplyMarkup, overlayMarkup), "Initial overlay reply markup is not displayed.");
        Assert(!vm.CanBeSaved && vm.HasTimestampedMedia, "Initial overlay flags are not displayed.");
        Assert(vm.GeneratedContent == null, "Base generated content leaked into the ephemeral overlay.");

        var refreshed = new Message
        {
            Content = refreshedOriginalContent,
            ReplyMarkup = refreshedMarkup,
            CanBeSaved = true,
            HasTimestampedMedia = false,
            EphemeralContent = new EphemeralMessageContent
            {
                Content = refreshedOverlayContent,
                ReplyMarkup = overlayMarkup,
                CanBeSaved = false,
                HasTimestampedMedia = true
            }
        };
        vm.Replace(refreshed);

        Assert(object.ReferenceEquals(vm.Content, refreshedOverlayContent), "Replace did not show the refreshed overlay.");
        Assert(vm.GeneratedContent == null, "Replace exposed base generated content while the overlay is active.");
        Assert(object.ReferenceEquals(vm.EphemeralContent, refreshed.EphemeralContent), "Replace did not retain the refreshed ephemeral payload.");

        vm.EphemeralContent = null;
        Assert(object.ReferenceEquals(vm.Content, refreshedOriginalContent), "Undo did not restore the refreshed underlying content.");
        Assert(object.ReferenceEquals(vm.ReplyMarkup, refreshedMarkup), "Undo did not restore underlying reply markup.");
        Assert(vm.CanBeSaved && !vm.HasTimestampedMedia, "Undo did not restore underlying message flags.");
        Assert(object.ReferenceEquals(vm.GeneratedContent, generated), "Undo lost the pre-overlay generated content snapshot after Replace.");
        Assert(refreshed.EphemeralContent == null, "Undo left ephemeral content attached to the refreshed TDLib message.");

        // A message whose overlay was absent must retain its ordinary generated content on refresh.
        vm.GeneratedContent = generated;
        vm.Replace(new Message { Content = originalContent, ReplyMarkup = originalMarkup, CanBeSaved = true });
        Assert(object.ReferenceEquals(vm.GeneratedContent, generated), "Replace without an overlay dropped generated content.");
    }
}
'@

$handleHarness = @'
public class HandleMessageViewModel
{
    public long Id;
    public long ChatId;
    public long ReplyToMessageId;
    public HandleMessageViewModel ReplyToMessage;
    public object Content;
    public bool Updated;
    public int UpdateWithCount;
    public void UpdateWith(HandleMessageViewModel source) { UpdateWithCount++; }
}
public class MessageAlbum
{
    public List<HandleMessageViewModel> Messages = new List<HandleMessageViewModel>();
    public int Invalidations;
    public void Invalidate() { Invalidations++; }
}
public class FrameworkElement
{
    public virtual FrameworkElement FindName(string name) { return null; }
}
public class MessageBubble : FrameworkElement
{
    public int ContentUpdates;
    public int ReplyUpdates;
    public void UpdateMessageContent(HandleMessageViewModel message) { ContentUpdates++; }
    public void UpdateMessageReply(HandleMessageViewModel message) { ReplyUpdates++; }
}
public class ListViewItem { public FrameworkElement ContentTemplateRoot; }
public class ListView
{
    private readonly Dictionary<object, ListViewItem> _containers = new Dictionary<object, ListViewItem>();
    public void Add(object item, MessageBubble bubble) { _containers[item] = new ListViewItem { ContentTemplateRoot = bubble }; }
    public object ContainerFromItem(object item) { return _containers.TryGetValue(item, out var value) ? value : null; }
}
public class ImmediateLock
{
    private sealed class Releaser : IDisposable { public void Dispose() { } }
    public Task<IDisposable> WaitAsync() { return Task.FromResult<IDisposable>(new Releaser()); }
}
public class DialogViewModelHarness
{
    public readonly List<HandleMessageViewModel> Items = new List<HandleMessageViewModel>();
    public readonly ListView ListField = new ListView();
    private readonly ImmediateLock _loadMoreLock = new ImmediateLock();
    public void BeginOnUIThread(Action action) { action(); }
'@ + "`r`n" + $chatAwareHandle.Replace('private void Handle(', 'public void Handle(').Replace('MessageViewModel', 'HandleMessageViewModel') + @'
}
public static class EphemeralChatMatchingTest
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    public static void Run()
    {
        var vm = new DialogViewModelHarness();

        // Duplicate IDs in current and migrated chats: only the requested chat updates.
        var current = new HandleMessageViewModel { Id = 41, ChatId = 100 };
        var migrated = new HandleMessageViewModel { Id = 41, ChatId = 200 };
        var currentBubble = new MessageBubble();
        var migratedBubble = new MessageBubble();
        vm.Items.Add(current);
        vm.Items.Add(migrated);
        vm.ListField.Add(current, currentBubble);
        vm.ListField.Add(migrated, migratedBubble);

        vm.Handle(41, message => message.Updated = true,
            (bubble, message, reply) => bubble.UpdateMessageContent(message), 200);
        Assert(!current.Updated && currentBubble.ContentUpdates == 0, "A duplicate ID in the other chat received the ephemeral update.");
        Assert(migrated.Updated && migratedBubble.ContentUpdates == 1, "The matching migrated-chat message was not updated.");

        // A replied-to message ID is also scoped by the target message ChatId.
        vm.Items.Clear();
        var wrongReplyTarget = new HandleMessageViewModel { Id = 52, ChatId = 100 };
        var rightReplyTarget = new HandleMessageViewModel { Id = 52, ChatId = 200 };
        var wrongReplyRow = new HandleMessageViewModel { Id = 61, ChatId = 100, ReplyToMessageId = 52, ReplyToMessage = wrongReplyTarget };
        var rightReplyRow = new HandleMessageViewModel { Id = 62, ChatId = 100, ReplyToMessageId = 52, ReplyToMessage = rightReplyTarget };
        var wrongReplyBubble = new MessageBubble();
        var rightReplyBubble = new MessageBubble();
        vm.Items.Add(wrongReplyRow);
        vm.Items.Add(rightReplyRow);
        vm.ListField.Add(wrongReplyRow, wrongReplyBubble);
        vm.ListField.Add(rightReplyRow, rightReplyBubble);

        vm.Handle(52, message => message.Updated = true,
            (bubble, message, reply) => { if (reply) bubble.UpdateMessageReply(message); }, 200);
        Assert(!wrongReplyTarget.Updated && wrongReplyBubble.ReplyUpdates == 0, "A reply to the duplicate ID in the other chat was updated.");
        Assert(rightReplyTarget.Updated && rightReplyBubble.ReplyUpdates == 1, "The matching cross-chat reply target was not updated.");

        // Album children must be filtered by chat ID before the aggregate bubble refreshes.
        vm.Items.Clear();
        var wrongAlbumChild = new HandleMessageViewModel { Id = 73, ChatId = 100 };
        var rightAlbumChild = new HandleMessageViewModel { Id = 73, ChatId = 200 };
        var wrongAlbumParent = new HandleMessageViewModel { Id = 80, ChatId = 100, Content = new MessageAlbum() };
        var rightAlbumParent = new HandleMessageViewModel { Id = 81, ChatId = 200, Content = new MessageAlbum() };
        ((MessageAlbum)wrongAlbumParent.Content).Messages.Add(wrongAlbumChild);
        ((MessageAlbum)rightAlbumParent.Content).Messages.Add(rightAlbumChild);
        var wrongAlbumBubble = new MessageBubble();
        var rightAlbumBubble = new MessageBubble();
        vm.Items.Add(wrongAlbumParent);
        vm.Items.Add(rightAlbumParent);
        vm.ListField.Add(wrongAlbumParent, wrongAlbumBubble);
        vm.ListField.Add(rightAlbumParent, rightAlbumBubble);

        vm.Handle(73, message => message.Updated = true,
            (bubble, message, reply) => bubble.UpdateMessageContent(message), 200);
        Assert(!wrongAlbumChild.Updated && wrongAlbumBubble.ContentUpdates == 0, "An album child with the duplicate ID in another chat was updated.");
        Assert(rightAlbumChild.Updated && rightAlbumBubble.ContentUpdates == 1, "The matching album child was not updated.");
    }
}
'@

Add-Type -TypeDefinition ($overlayHarness + "`r`n" + $handleHarness)
[EphemeralOverlayBehaviorTest]::Run()
[EphemeralChatMatchingTest]::Run()
'PASS: production overlay snapshot survives Replace and undo restores underlying content, reply markup, flags, and generated content; chat-aware update matching selects only the correct message, reply target, and album child when IDs collide.'
