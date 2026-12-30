$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSharedMediaViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $sourcePath))

function Get-CSharpMember([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find C# member: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find body for C# member: $signature" }
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed C# member: $signature"
}

$navTo = Get-CSharpMember $source 'public override Task OnNavigatedToAsync('
$navFrom = Get-CSharpMember $source 'public override Task OnNavigatedFromAsync('
$handle = Get-CSharpMember $source 'public void Handle(UpdateDeleteMessages update)'
$remove = Get-CSharpMember $source 'private static void UpdateDeleteMessages(IList<Message> target'

if ($navTo.IndexOf('Aggregator.Subscribe(this)', [StringComparison]::Ordinal) -lt 0) {
    throw 'The Shared Media ViewModel must subscribe to its update handlers on navigation in.'
}
if ($navFrom.IndexOf('Aggregator.Unsubscribe(this)', [StringComparison]::Ordinal) -lt 0) {
    throw 'The Shared Media ViewModel must release update handlers on navigation out.'
}
foreach ($name in @('Media', 'Files', 'Links', 'Music', 'Voice')) {
    if ($handle -notmatch "UpdateDeleteMessages\($name, chatId, table\)") {
        throw "The deletion update no longer visits the loaded $name list."
    }
}

$fixture = @'
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading.Tasks;
using Telegram.Td.Api;
using Windows.UI.Xaml.Navigation;

namespace Windows.UI.Xaml.Navigation { public enum NavigationMode { New, Back, Forward, Refresh } }
namespace Telegram.Td.Api {
 public sealed class Chat { public long Id { get; set; } }
 public sealed class Message { public long ChatId { get; set; } public long Id { get; set; } }
 public sealed class UpdateDeleteMessages {
  public long ChatId { get; set; }
  public bool FromCache { get; set; }
  public IList<long> MessageIds { get; set; }
 }
}
namespace Fixture {
 using Telegram.Td.Api;
 public static class DictionaryExtensions {
  public static bool TryGet<T>(this IDictionary<string, object> values, string key, out T value) {
   object raw;
   if (values != null && values.TryGetValue(key, out raw) && raw is T) { value=(T)raw; return true; }
   value=default(T); return false;
  }
 }
 public sealed class FakeAggregator {
  private readonly HashSet<object> _subscribers = new HashSet<object>();
  public void Subscribe(object subscriber) { _subscribers.Add(subscriber); }
  public void Unsubscribe(object subscriber) { _subscribers.Remove(subscriber); }
  public bool Has(object subscriber) { return _subscribers.Contains(subscriber); }
 }
 public sealed class FakeProtoService { public Chat GetChat(long id) { return new Chat { Id=id }; } }
 public sealed class FakeDiagnostics { public bool LoadMediaImmediately; }
 public sealed class FakeSettings { public FakeDiagnostics Diagnostics = new FakeDiagnostics(); }
 public class HarnessBase {
  public virtual Task OnNavigatedToAsync(object parameter, NavigationMode mode, IDictionary<string, object> state) { return Task.CompletedTask; }
  public virtual Task OnNavigatedFromAsync(IDictionary<string, object> pageState, bool suspending) { return Task.CompletedTask; }
 }
 public sealed class Harness : HarnessBase {
  public readonly FakeAggregator Aggregator = new FakeAggregator();
  public readonly FakeProtoService ProtoService = new FakeProtoService();
  public readonly FakeSettings Settings = new FakeSettings();
  private Chat _chat;
  private Chat Chat { get { return _chat; } set { _chat=value; } }
  private int _selectedIndex;
  private int SelectedIndex { get { return _selectedIndex; } set { _selectedIndex=value; } }
  private IList<Message> Media;
  private IList<Message> Files;
  private IList<Message> Links;
  private IList<Message> Music;
  private IList<Message> Voice;
  private Action _pending;
  private void BeginOnUIThread(Action action) { _pending=action; }
  private void Drain() { var pending=_pending; _pending=null; pending?.Invoke(); }
  private Task LoadAllMediaAsync() { return Task.CompletedTask; }
'@ + $navTo + $navFrom + $handle + $remove + @'
  public static void Verify() {
   var page = new Harness();
   page.OnNavigatedToAsync(42L, NavigationMode.New, new Dictionary<string, object>()).GetAwaiter().GetResult();
   if (!page.Aggregator.Has(page)) throw new Exception("Update handlers were not subscribed on navigation in");
   page.OnNavigatedFromAsync(new Dictionary<string, object>(), false).GetAwaiter().GetResult();
   if (page.Aggregator.Has(page)) throw new Exception("Update handlers were not unsubscribed on navigation out");

   page._chat = new Chat { Id=42 };
   page.Media = new List<Message> { new Message { ChatId=42, Id=10 }, new Message { ChatId=42, Id=10 }, new Message { ChatId=42, Id=20 }, new Message { ChatId=99, Id=10 } };
   page.Files = new List<Message> { new Message { ChatId=42, Id=10 }, new Message { ChatId=42, Id=30 } };
   page.Links = null;
   page.Music = new List<Message> { new Message { ChatId=42, Id=20 } };
   page.Voice = new List<Message> { new Message { ChatId=42, Id=10 } };

   page.Handle(new UpdateDeleteMessages { ChatId=42, FromCache=true, MessageIds=new long[] { 10, 20 } });
   page.Drain();
   if (page.Media.Count != 4 || page.Files.Count != 2 || page.Music.Count != 1 || page.Voice.Count != 1)
    throw new Exception("Cached deletion update changed visible media lists");

   page.Handle(new UpdateDeleteMessages { ChatId=99, FromCache=false, MessageIds=new long[] { 10, 20 } });
   page.Drain();
   if (page.Media.Count != 4 || page.Files.Count != 2 || page.Music.Count != 1 || page.Voice.Count != 1)
    throw new Exception("Deletion update from another chat changed the current lists");

   page.Handle(new UpdateDeleteMessages { ChatId=42, FromCache=false, MessageIds=null });
   page.Handle(new UpdateDeleteMessages { ChatId=42, FromCache=false, MessageIds=new long[0] });
   page.Handle(null);
   page.Drain();
   if (page.Media.Count != 4) throw new Exception("Null or empty update IDs unexpectedly changed a list");

   page.Handle(new UpdateDeleteMessages { ChatId=42, FromCache=false, MessageIds=new long[] { 10, 10, 20 } });
   page._chat = new Chat { Id=77 };
   page.Drain();
   if (page.Media.Count != 4) throw new Exception("A queued deletion update changed lists after the active chat changed");
   page._chat = new Chat { Id=42 };
   page.Handle(new UpdateDeleteMessages { ChatId=42, FromCache=false, MessageIds=new long[] { 10, 10, 20 } });
   page.Drain();
   if (page.Media.Count != 1 || page.Media[0].ChatId != 99 || page.Media[0].Id != 10)
    throw new Exception("Matching deletion did not remove all duplicate IDs while preserving another chat's item");
   if (page.Files.Count != 1 || page.Files[0].Id != 30 || page.Music.Count != 0 || page.Voice.Count != 0)
    throw new Exception("Matching deletion did not remove the IDs from every initialized category");
  }
 }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp
[Fixture.Harness]::Verify()
Write-Output 'PASS: Shared Media subscribes/unsubscribes with navigation; deletion updates ignore cache, unrelated chats and empty input, tolerate null lists, and remove repeated matching IDs from all initialized categories.'
