$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
function Member($name){$start=$source.IndexOf($name);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++};$source.Substring($start,$end-$start)}
$code=@'
using System;using System.Linq;using System.Collections.Generic;
class File {public int Id;public Local Local=new Local();}class Local{public bool IsDownloadingCompleted=true;}
class UpdateFile{public File File;}class Photo{public File Small;}class Chat{public Photo Photo;public bool UpdateFile(File f){Photo.Small=f;return false;}}
class User{public bool UpdateFile(File f)=>false;}class ProfilePicture{public object Source;}
class Grid{public List<object> Children=new List<object>();}class ListViewItem{public object Content,ContentTemplateRoot;}
class Panel{public List<ListViewItem> Children=new List<ListViewItem>();}class ListViewBase{public Panel ItemsPanelRoot=new Panel();public object ContainerFromItem(object o)=>null;}
class ChatCell{public int Refreshes;public void UpdateFile(Chat c,File f){Refreshes++;}}
class Proto{public void TryGetChatForFileId(int id,out Chat c){c=null;}public void TryGetUserForFileId(int id,out User u){u=null;}}
class Settings{public void UpdateFile(File f){}}class PlaceholderHelper{public static object GetUser(object p,User u,int n)=>null;}
public class Probe{
 Proto _fileProtoService=new Proto();ListViewBase ChatsList=new ListViewBase(),FolderList=new ListViewBase(),UsersListView=new ListViewBase();Settings SettingsView=new Settings();
 void BeginOnUIThread(Action a){a();}
'@
$checks=@'
 public static void Run(){var p=new Probe();var file=new File{Id=7};
  foreach(var list in new[]{p.ChatsList,p.FolderList})foreach(var id in new[]{7,7,9})list.ItemsPanelRoot.Children.Add(new ListViewItem{Content=new Chat{Photo=new Photo{Small=new File{Id=id}}},ContentTemplateRoot=new ChatCell()});
  p.Handle(new UpdateFile{File=file});
  foreach(var list in new[]{p.ChatsList,p.FolderList}){var cells=list.ItemsPanelRoot.Children.Select(x=>(ChatCell)x.ContentTemplateRoot).ToArray();if(cells[0].Refreshes!=1||cells[1].Refreshes!=1||cells[2].Refreshes!=0)throw new Exception("Cached/missing owner or shared-photo rows not refreshed");}
 }
}
'@
Add-Type -TypeDefinition ([regex]::Replace($code,'(?m)(?<!public )\bclass (File|Local|UpdateFile)\b','public class $1')+(Member 'public void Handle(UpdateFile update)')+(Member 'private static void RefreshVisibleAvatarRows(')+$checks)
[Probe]::Run()
'PASS: actual avatar handler refreshes both visible lists and shared photos without an owner mapping, even when Chat.UpdateFile returns false.'
