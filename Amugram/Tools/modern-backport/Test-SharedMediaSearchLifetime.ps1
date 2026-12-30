$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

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

$start = Get-CSharpMember $source 'private void StartSearchSubscriptions()'
$stop = Get-CSharpMember $source 'private void StopSearchSubscriptions()'
$initialize = Get-CSharpMember $source 'private IDisposable InitializeSearch('
$run = Get-CSharpMember $source 'private void RunSearch('
$navigatedTo = Get-CSharpMember $source 'public void OnNavigatedTo(NavigationEventArgs e)'
$navigatedFrom = Get-CSharpMember $source 'public void OnNavigatedFrom(NavigationEventArgs e)'
$loaded = Get-CSharpMember $source 'private void View_Loaded('
$unloaded = Get-CSharpMember $source 'private void View_Unloaded('

if ([regex]::Matches($start, '_searchSubscriptions\.Add\(InitializeSearch\(').Count -ne 4) {
    throw 'All four media search subscriptions must share the page lifetime.'
}
if ($initialize -notmatch 'RunSearch\(lifetime,\s*field,\s*filter\)') {
    throw 'Debounced search callbacks must pass through the lifetime guard.'
}
if ($navigatedTo -notmatch 'StartSearchSubscriptions\(\)' -or $loaded -notmatch 'StartSearchSubscriptions\(\)') {
    throw 'Search subscriptions must restart when navigation or visual loading reactivates the view.'
}
if ($navigatedFrom -notmatch 'StopSearchSubscriptions\(\)' -or $unloaded -notmatch 'StopSearchSubscriptions\(\)') {
    throw 'Search subscriptions must stop when navigation or visual loading leaves the view.'
}

$fixture = @'
using System;
using System.Collections.Generic;
public enum FocusState { Programmatic }
public class SearchMessagesFilter { }
public class Chat { }
public class ChatSharedMediaViewModel {
 public Chat Chat;public int SearchCount;public string LastQuery;
 public void Find(SearchMessagesFilter filter,string query){SearchCount++;LastQuery=query;}
}
public class TextBox {
 public string Text;public int FocusCount;
 public void Focus(FocusState state){FocusCount++;}
}
public class SharedMediaSearchLifetimeFixture {
 private bool _viewLoaded;private int _searchLifetime;
 private readonly List<IDisposable> _searchSubscriptions = new List<IDisposable>();
 private readonly ChatSharedMediaViewModel _viewModel = new ChatSharedMediaViewModel();
 private ChatSharedMediaViewModel ViewModel {get{return _viewModel;}}
 private sealed class ProbeDisposable : IDisposable {public bool Disposed;public void Dispose(){Disposed=true;}}
'@ + $run + $stop + @'
 public static void Verify(){
  var page=new SharedMediaSearchLifetimeFixture();
  var box=new TextBox{Text="recent"};var filter=new SearchMessagesFilter();
  page._viewLoaded=true;page._searchLifetime=7;page._viewModel.Chat=new Chat();
  page.RunSearch(7,box,()=>filter);
  if(page._viewModel.SearchCount!=1||page._viewModel.LastQuery!="recent"||box.FocusCount!=1)
   throw new Exception("Current visible search did not run normally");
  page.RunSearch(6,box,()=>filter);
  if(page._viewModel.SearchCount!=1)throw new Exception("Stale queued search ran in a newer view lifetime");
  page._viewLoaded=false;page.RunSearch(7,box,()=>filter);
  if(page._viewModel.SearchCount!=1)throw new Exception("Search ran after the view unloaded");
  page._viewLoaded=true;page._viewModel.Chat=null;page.RunSearch(7,box,()=>filter);
  if(page._viewModel.SearchCount!=1)throw new Exception("Search ran without a scoped chat");
  var first=new ProbeDisposable();var second=new ProbeDisposable();
  page._searchSubscriptions.Add(first);page._searchSubscriptions.Add(second);
  page.StopSearchSubscriptions();
  if(!first.Disposed||!second.Disposed||page._searchSubscriptions.Count!=0||page._searchLifetime!=8)
   throw new Exception("Navigation did not dispose subscriptions and invalidate queued callbacks");
  page.RunSearch(7,box,()=>filter);
  if(page._viewModel.SearchCount!=1)throw new Exception("Callback queued before navigation ran after disposal");
 }
}
'@
Add-Type -TypeDefinition $fixture -Language CSharp
[SharedMediaSearchLifetimeFixture]::Verify()
Write-Output 'PASS: shared-media search subscriptions stop on unload/navigation and stale callbacks cannot search outside the active chat/view lifetime.'
