$ErrorActionPreference = 'Stop'

$sharedMediaPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSharedMediaViewModel.cs'
$dialogDelegatePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Delegate.cs'
$chatSearchPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSearchViewModel.cs'
$sharedMediaSource = [IO.File]::ReadAllText((Resolve-Path $sharedMediaPath))
$dialogDelegateSource = [IO.File]::ReadAllText((Resolve-Path $dialogDelegatePath))
$chatSearchSource = [IO.File]::ReadAllText((Resolve-Path $chatSearchPath))

function Get-CSharpMember([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# member: $signature" }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for C# member: $signature" }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed C# member: $signature"
}

$sharedOpenHashtag = Get-CSharpMember $sharedMediaSource 'public void OpenHashtag(string hashtag)'
$sharedSearchHelper = Get-CSharpMember $sharedMediaSource 'private async void SearchHashtagWhenReadyAsync('
$dialogOpenHashtag = Get-CSharpMember $dialogDelegateSource 'public void OpenHashtag(string hashtag)'
$chatSearchMethod = Get-CSharpMember $chatSearchSource 'public async void Search(string query, MessageSender from, SearchMessagesFilter filter)'

if ($chatSearchMethod -notmatch 'new\s+SearchChatMessagesCollection\(ProtoService,\s*chat\.Id,\s*_dialog\.ThreadId,\s*query,') {
    throw 'Existing search no longer scopes the hashtag query to the live chat and thread.'
}
if ($chatSearchMethod -match '\b(SendMessage|SendMessageAlbum|SendBotCommand|MessageSend)\b') {
    throw 'Existing hashtag search path contains a message-sending operation.'
}

$stubs = @'
using System;
using System.Threading;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Navigation.Services;

public class Chat { public long Id; }
public class SearchProbe {
    public static int SearchLaunches;
    public static string LastQuery;
    public static int MessageSends;
    public static void Reset() { SearchLaunches = 0; LastQuery = null; MessageSends = 0; }
}
public class ChatSearchViewModel {
    public ChatSearchViewModel(object proto, object cache, object settings, object aggregator, DialogProbe dialog) { }
    public void Search(string query, object from, object filter) {
        Interlocked.Increment(ref SearchProbe.SearchLaunches);
        SearchProbe.LastQuery = query;
    }
}
public class DialogProbe {
    public object ProtoService, CacheService, Settings, Aggregator;
    public Chat Chat;
    public ChatSearchViewModel Search;
'@
$stubs += $dialogOpenHashtag
$stubs += @'
}
public class ChatPage { public DialogProbe ViewModel; }
public class SourcePage { }
public class ClosedPage { }

namespace Amugram.Navigation.Services {
    public interface INavigationService {
        object Content { get; }
        Type CurrentPageType { get; }
        object CurrentPageParam { get; }
        void NavigateToChat(Chat chat);
    }
}
namespace Amugram.Common {
    public static class NavigationExtensions {
        public static void NavigateToChat(this Amugram.Navigation.Services.INavigationService navigation, Chat chat) {
            navigation.NavigateToChat(chat);
        }
    }
}
public class FakeNavigation : Amugram.Navigation.Services.INavigationService {
    public object Content { get; set; }
    public Type CurrentPageType { get; set; }
    public object CurrentPageParam { get; set; }
    public Action<Chat> OnNavigate;
    public void NavigateToChat(Chat chat) { if (OnNavigate != null) OnNavigate(chat); }
}
public class SharedMediaHashtagProbe {
    private Chat _chat;
    private int _hashtagSearchRequestId;
    public INavigationService NavigationService;
    public SharedMediaHashtagProbe(Chat chat, INavigationService navigation) { _chat = chat; NavigationService = navigation; }
'@
$stubs += $sharedOpenHashtag
$stubs += $sharedSearchHelper
$stubs += @'
}
public static class SharedMediaHashtagTestRunner {
    private static void WaitForSearch(int expected, int timeoutMilliseconds = 1500) {
        var stopAt = DateTime.UtcNow.AddMilliseconds(timeoutMilliseconds);
        while (SearchProbe.SearchLaunches < expected && DateTime.UtcNow < stopAt) Thread.Sleep(10);
        if (SearchProbe.SearchLaunches != expected) throw new Exception("Expected " + expected + " search launch(es), got " + SearchProbe.SearchLaunches);
    }

    public static void Run() {
        const long chatId = 7304;
        var requestedChat = new Chat { Id = chatId };
        SearchProbe.Reset();
        var dialog = new DialogProbe();
        var nav = new FakeNavigation { Content = new SourcePage(), CurrentPageType = typeof(SourcePage), CurrentPageParam = chatId };
        nav.OnNavigate = chat => {
            nav.Content = new ChatPage { ViewModel = dialog };
            nav.CurrentPageType = typeof(ChatPage);
            nav.CurrentPageParam = chat.Id;
            Task.Run(async () => { await Task.Delay(80); dialog.Chat = chat; });
        };
        var probe = new SharedMediaHashtagProbe(requestedChat, nav);
        var query = "#topic+/%[]?ключ";
        probe.OpenHashtag(query);
        WaitForSearch(1);
        if (SearchProbe.LastQuery != query) throw new Exception("Hashtag query was changed or escaped before search");
        if (SearchProbe.MessageSends != 0) throw new Exception("Hashtag search sent a message");

        SearchProbe.Reset();
        var latestDialog = new DialogProbe();
        var latestNav = new FakeNavigation { Content = new SourcePage(), CurrentPageType = typeof(SourcePage), CurrentPageParam = chatId };
        latestNav.OnNavigate = chat => {
            latestNav.Content = new ChatPage { ViewModel = latestDialog };
            latestNav.CurrentPageType = typeof(ChatPage);
            latestNav.CurrentPageParam = chat.Id;
            Task.Run(async () => { await Task.Delay(100); latestDialog.Chat = chat; });
        };
        var latestProbe = new SharedMediaHashtagProbe(requestedChat, latestNav);
        latestProbe.OpenHashtag("old query");
        latestProbe.OpenHashtag("latest+%query");
        WaitForSearch(1);
        Thread.Sleep(150);
        if (SearchProbe.SearchLaunches != 1 || SearchProbe.LastQuery != "latest+%query")
            throw new Exception("A stale in-flight hashtag request overrode or duplicated the latest query");

        SearchProbe.Reset();
        var emptyNav = new FakeNavigation { Content = new SourcePage(), CurrentPageType = typeof(SourcePage) };
        var emptyProbe = new SharedMediaHashtagProbe(requestedChat, emptyNav);
        emptyProbe.OpenHashtag("  \t\r\n");
        Thread.Sleep(80);
        if (SearchProbe.SearchLaunches != 0) throw new Exception("Empty hashtag started a search");
        if (emptyNav.CurrentPageType != typeof(SourcePage)) throw new Exception("Empty hashtag navigated away");

        SearchProbe.Reset();
        var closedDialog = new DialogProbe();
        var closedNav = new FakeNavigation { Content = new SourcePage(), CurrentPageType = typeof(SourcePage), CurrentPageParam = chatId };
        closedNav.OnNavigate = chat => {
            closedNav.Content = new ChatPage { ViewModel = closedDialog };
            closedNav.CurrentPageType = typeof(ChatPage);
            closedNav.CurrentPageParam = chat.Id;
            Task.Run(async () => {
                await Task.Delay(80);
                closedNav.Content = new ClosedPage();
                closedNav.CurrentPageType = typeof(ClosedPage);
                closedNav.CurrentPageParam = null;
            });
        };
        new SharedMediaHashtagProbe(requestedChat, closedNav).OpenHashtag("topic");
        Thread.Sleep(200);
        if (SearchProbe.SearchLaunches != 0) throw new Exception("Search started after the source route was closed");

        SearchProbe.Reset();
        var wrongDialog = new DialogProbe { Chat = new Chat { Id = chatId + 1 } };
        var scopeNav = new FakeNavigation { Content = new SourcePage(), CurrentPageType = typeof(SourcePage), CurrentPageParam = chatId };
        scopeNav.OnNavigate = chat => {
            scopeNav.Content = new ChatPage { ViewModel = wrongDialog };
            scopeNav.CurrentPageType = typeof(ChatPage);
            scopeNav.CurrentPageParam = chat.Id;
            Task.Run(async () => {
                await Task.Delay(80);
                scopeNav.Content = new ClosedPage();
                scopeNav.CurrentPageType = typeof(ClosedPage);
            });
        };
        new SharedMediaHashtagProbe(requestedChat, scopeNav).OpenHashtag("topic");
        Thread.Sleep(200);
        if (SearchProbe.SearchLaunches != 0) throw new Exception("Search escaped the requested chat scope");
        if (SearchProbe.MessageSends != 0) throw new Exception("Hashtag handling sent a message");
    }
}
'@

Add-Type -TypeDefinition $stubs
[SharedMediaHashtagTestRunner]::Run()
'PASS: shared-media hashtag opens the existing chat search with the exact query; empty, closed and mismatched-chat states are ignored, and no message is sent.'
