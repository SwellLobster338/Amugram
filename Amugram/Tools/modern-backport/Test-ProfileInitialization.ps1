$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
function Read-Method([string]$path, [string]$signature) {
    $source = [IO.File]::ReadAllText($path); $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $body = $source.IndexOf('{', $start); $depth = 0
    for ($i = $body; $i -lt $source.Length; ++$i) {
        if ($source[$i] -eq '{') { ++$depth }
        if ($source[$i] -eq '}' -and --$depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
    }
    throw 'Unbalanced source'
}
$find = Read-Method (Join-Path $root 'ViewModels/Chats/ChatSharedMediaViewModel.cs') 'public void Find(SearchMessagesFilter filter, string query)'
$selection = Read-Method (Join-Path $root 'Views/Chats/ChatSharedMediaView.xaml.cs') 'private void ScrollingHost_SelectionChanged'
$parent = [IO.File]::ReadAllText((Join-Path $root 'ViewModels/ProfileViewModel.cs'))
if ($parent.IndexOf('Chat = ProtoService.GetChat(chatId);') -gt $parent.IndexOf('IsMyProfile = chatId == ProtoService.Options.MyId || ProtoService.IsSavedMessages(Chat);')) {
    throw 'Self profile must be resolved from the private chat peer, not only by comparing chat and user IDs'
}
if ($parent.IndexOf('IsMyProfile = chatId == ProtoService.Options.MyId || ProtoService.IsSavedMessages(Chat);') -lt 0) {
    throw 'Self profile must recognize the Saved Messages chat as the account profile route'
}
if ($parent.IndexOf('ChatSharedMedia.Chat = chat;') -lt 0 -or $parent.IndexOf('ChatSharedMedia.Chat = chat;') -gt $parent.IndexOf('Delegate?.UpdateChat(chat);')) {
    throw 'Profile model must initialize shared media before its delegate changes tabs'
}
$modernProfile = [IO.File]::ReadAllText((Join-Path $root 'Views/ProfilePage.Modern.cs'))
if ($modernProfile.IndexOf('var own = chat != null && (ViewModel.IsMyProfile || ViewModel.ProtoService.IsSavedMessages(chat));') -lt 0) {
    throw 'Modern profile actions must classify the account profile as own, even when it is not the Saved Messages chat'
}
if ($modernProfile.IndexOf('ViewModel.IsMyProfile || ViewModel.ProtoService.IsSavedMessages(chat), _profileStoriesCanEdit') -lt 0) {
    throw 'Story albums must receive the self-profile flag for the account profile route'
}
$title = Read-Method (Join-Path $root 'Views/ProfilePage.xaml.cs') 'public void UpdateChatTitle(Chat chat)'
if ($title.IndexOf('GetUser(ViewModel.ProtoService.Options.MyId)') -lt 0 -or $title.IndexOf('user?.GetFullName()') -lt 0) {
    throw 'The account profile must resolve and display the account user, not the Saved Messages dialog title'
}
$photo = Read-Method (Join-Path $root 'Views/ProfilePage.xaml.cs') 'public void UpdateChatPhoto(Chat chat)'
if ($photo.IndexOf('GetUser(ViewModel.ProtoService.Options.MyId)') -lt 0 -or $photo.IndexOf('PlaceholderHelper.GetChat(ViewModel.ProtoService, chat, 64)') -lt 0) {
    throw 'The account profile must use the account avatar and reserve the chat placeholder for other profiles'
}
if ($photo.IndexOf('? user != null ? PlaceholderHelper.GetUser') -lt 0 -or $photo.IndexOf(': null') -lt 0) {
    throw 'A missing own-user cache entry must not show the Saved Messages star as the profile avatar'
}
$stubs = @'
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
public class Chat {public long Id;}
public class SearchMessagesFilter {}
public class SearchMessagesFilterPhotoAndVideo:SearchMessagesFilter {}
public class SearchMessagesFilterDocument:SearchMessagesFilter {}
public class SearchMessagesFilterUrl:SearchMessagesFilter {}
public class SearchMessagesFilterAudio:SearchMessagesFilter {}
public class SearchMessagesFilterVoiceNote:SearchMessagesFilter {}
public class SearchMessagesFilterPoll:SearchMessagesFilter {}
public class MediaCollection {
 public static List<long> Requests=new List<long>();public long ChatId;
 public MediaCollection(object service,long chat,SearchMessagesFilter filter,string query){ChatId=chat;Requests.Add(chat);}
}
public class FrameworkElement {public object DataContext;}
public class SelectionChangedEventArgs {}
public class Control {public int SelectedIndex;public object SelectedItem;}
namespace Services {
 public class SettingsService {public static SettingsService Current=new SettingsService();public Diagnostic Diagnostics=new Diagnostic();}
 public class Diagnostic {public bool LoadMediaImmediately;}
}
public class ChatSharedMediaViewModel {
 public Chat Chat;public object ProtoService=new object();
 public MediaCollection Media,Files,Links,Music,Voice,Polls;private string _pollQuery;
 public void RaisePropertyChanged<T>(Expression<Func<T>> expression){}
'@
$middle = @'
}
public class ProfileInitializationProbe {
 private bool _updatingTabs;private List<object> _tabs;
 private bool _changingSelection=false;
 private Control ScrollingHost=new Control();private Control Header=new Control();
 private ChatSharedMediaViewModel ViewModel=new ChatSharedMediaViewModel();
 private int Activations;private void ActivateModernTab(){Activations++;}
 private void LoadPollsIfSelected(){} private void AttachGestureToActiveScrollViewer(){}
 private object _selectedModernTab=null;private void SyncHeaderSelection(){Header.SelectedItem=_tabs[ScrollingHost.SelectedIndex];}
'@
$checks = @'
 static void Check(bool value,string name){if(!value)throw new Exception(name);}
 public static void Run(){
  var probe=new ProfileInitializationProbe();var sender=new FrameworkElement{DataContext=probe.ViewModel};
  probe.ViewModel.Find(new SearchMessagesFilterDocument(),null);
  Check(MediaCollection.Requests.Count==0,"Find issued request before chat initialization");
  probe.ScrollingHost_SelectionChanged(sender,new SelectionChangedEventArgs());
  Check(probe.Activations==0,"selection processed during XAML construction");
  probe._tabs=new List<object>{new object()};probe._updatingTabs=true;
  probe.ScrollingHost_SelectionChanged(sender,new SelectionChangedEventArgs());
  Check(probe.Activations==0&&MediaCollection.Requests.Count==0,"selection ran during tab mutation");
  probe._updatingTabs=false;
  probe.ScrollingHost_SelectionChanged(sender,new SelectionChangedEventArgs());
  Check(MediaCollection.Requests.Count==0,"selection dereferenced missing Chat");
  probe.ViewModel.Chat=new Chat{Id=42};
  probe.ScrollingHost_SelectionChanged(sender,new SelectionChangedEventArgs());
  Check(MediaCollection.Requests.Count==4&&MediaCollection.Requests.TrueForAll(x=>x==42),"ready profile loads wrong chat or skips filters");
  probe.ScrollingHost_SelectionChanged(sender,new SelectionChangedEventArgs());
  Check(MediaCollection.Requests.Count==4,"duplicate collections created");
  probe.ViewModel.Chat=new Chat{Id=99};probe.ViewModel.Find(new SearchMessagesFilterPhotoAndVideo(),"test");
  Check(probe.ViewModel.Media.ChatId==99,"Find retained previous chat");
 }
}
'@
$compiler = 'E:\amugram\VS2022Community\MSBuild\Current\Bin\Roslyn\csc.exe'
if (-not (Test-Path $compiler)) { throw 'Roslyn csc.exe is required for the C# 7 source probe' }
$sourceFile = Join-Path $env:TEMP "Test-ProfileInitialization-$PID.cs"
$assemblyFile = Join-Path $env:TEMP "Test-ProfileInitialization-$PID.dll"
try {
    [IO.File]::WriteAllText($sourceFile, $stubs + $find + $middle + $selection + $checks)
    & $compiler /nologo /langversion:7.3 /target:library "/out:$assemblyFile" $sourceFile
    if ($LASTEXITCODE -ne 0) { throw 'Profile initialization source probe compilation failed' }
    $probeAssembly = [Reflection.Assembly]::LoadFrom($assemblyFile)
    $probeAssembly.GetType('ProfileInitializationProbe').GetMethod('Run').Invoke($null, @())
}
finally {
    Remove-Item -LiteralPath $sourceFile, $assemblyFile -Force -ErrorAction SilentlyContinue
}
Write-Output 'PASS: profile initialization, self-profile identity/title/avatar, missing chat, XAML selection guards, ready filters, and correct chat routing'
