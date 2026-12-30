$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$start=$source.IndexOf('private void ReconnectChatList(');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$stub=@'
using System;using System.Collections.Generic;
public class ChatList {public int Id;}
public class Items {public ChatList ChatList;public int Count;}
public class Chats {public Items Items;public Dictionary<int,Items> Cache=new Dictionary<int,Items>();public Items GetFolderItems(ChatList l)=>Cache[l.Id];}
public class Model {public Chats Chats=new Chats();}
public class Page {public object DataContext,ItemsSource;public ChatList DisplayedChatList;}
public class Pager {public int SelectedIndex=0;}
public static class StartupDiagnostics {public static void Trace(string s){}}
public class Probe {
 Model ViewModel=new Model();Page ChatsList=new Page();Pager FolderPager=new Pager();
'@
$checks=@'
 public static void Run(){
  var p=new Probe();var home=new ChatList{Id=0};var folder=new ChatList{Id=2};
  var a=new Items{ChatList=home,Count=40};var b=new Items{ChatList=folder,Count=8};
  p.ViewModel.Chats.Cache[0]=a;p.ViewModel.Chats.Cache[2]=b;
  p.ViewModel.Chats.Items=a;p.ChatsList.DisplayedChatList=folder;p.ReconnectChatList();
  if(p.ChatsList.ItemsSource!=b)throw new Exception("Folder page overwritten by active/home model items");
  p.ViewModel.Chats.Items=b;p.ChatsList.DisplayedChatList=home;p.ReconnectChatList();
  if(p.ChatsList.ItemsSource!=a)throw new Exception("Home page overwritten by another folder during delayed refresh");
  p.ReconnectChatList();if(p.ChatsList.ItemsSource!=a)throw new Exception("Repeated refresh changed collection identity");
  p.ChatsList=null;p.ReconnectChatList();
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$checks)
[Probe]::Run()
$xaml=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))
if($xaml -notmatch 'ChatsPage x:Name="HomeChatsList"' -or $xaml -match 'ChatsPage x:Name="ChatsList"'){throw 'Generated XAML connector owns mutable active page'}
$locks=[regex]::Match($source,'(?s)private void DisableRootPivotSwipe\(\).*?private void RebuildFolderPager').Value
if($locks -match 'FolderPager.IsLocked = true;'){throw 'Folder navigation transiently locks native transition'}
$archive=[regex]::Match($source,'(?s)private async void ShowHideArchive\(.*?private void BackButton_Click').Value
if($archive -match 'ChatsList.Margin|GetChild\(ChatsList'){throw 'Archive animation mutates a different active folder'}
'PASS: actual page attachment retains its own collection across delayed model updates; separate XAML/home ownership, no transient pager lock, archive scoped to home.'
