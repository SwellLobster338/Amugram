$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ProfileStoriesGrid.cs'))
$start=$source.IndexOf('        protected override MenuFlyout CreateTileMenu(');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start).Replace('protected override','public')
$stub=@'
using System;using System.Collections.Generic;using System.Threading.Tasks;
class Story{public int Id=5;public bool CanToggleIsPostedToChatPage,CanBeDeleted,IsPostedToChatPage;}
class ProfileMediaTile{public object Item;}
class MenuFlyout{public List<MenuFlyoutItem> Items=new List<MenuFlyoutItem>();}
class MenuFlyoutItem{public string Text;public event EventHandler Click;public void Invoke(){Click?.Invoke(this,EventArgs.Empty);}}
class ToggleStoryIsPostedToChatPage{public bool Posted;public ToggleStoryIsPostedToChatPage(long c,int id,bool posted){Posted=posted;}}
class DeleteStory{public DeleteStory(long c,int id){}}
enum ContentDialogResult{None,Primary}
class MessagePopup{public static ContentDialogResult Answer=ContentDialogResult.Primary;public static Task<ContentDialogResult> ShowAsync(string a,string b,string c,string d=null)=>Task.FromResult(Answer);}
static class Strings{public static class Resources{public const string Delete="Delete",Cancel="Cancel",OK="OK";}public static class Additional{public static Loader Resource=new Loader();}public class Loader{public string GetString(string key)=>key;}}
class Harness{
 public bool _own,_archive;public bool IsClosed=false;bool _editing;long _chatId=7;string Title="Stories";
 public List<ProfileMediaTile> Tiles=new List<ProfileMediaTile>();public List<object> Requests=new List<object>();
 Task<object> Request(object r){Requests.Add(r);return Task.FromResult<object>(new object());}
'@
$tests=@'
}
public static class StoryTests{public static void Run(){
 var h=new Harness();var story=new Story{CanToggleIsPostedToChatPage=true,CanBeDeleted=true,IsPostedToChatPage=true};var tile=new ProfileMediaTile{Item=story};h.Tiles.Add(tile);
 if(h.CreateTileMenu(tile)!=null)throw new Exception("Other user's story management exposed");h._own=true;
 var menu=h.CreateTileMenu(tile);if(menu.Items.Count!=2)throw new Exception("Allowed actions missing");
 menu.Items[0].Invoke();if(story.IsPostedToChatPage||h.Tiles.Count!=0||!(h.Requests[0] is ToggleStoryIsPostedToChatPage t)||t.Posted)throw new Exception("Hide profile story failed");
 if(menu.Items[0].Text!="StoryShowProfile")throw new Exception("Action label stale");
 h._archive=true;h.Tiles.Add(tile);menu.Items[0].Invoke();if(!story.IsPostedToChatPage||h.Tiles.Count!=1)throw new Exception("Archive item unexpectedly removed");
 MessagePopup.Answer=ContentDialogResult.None;var count=h.Requests.Count;menu.Items[1].Invoke();if(h.Requests.Count!=count||h.Tiles.Count!=1)throw new Exception("Cancelled deletion applied");
 MessagePopup.Answer=ContentDialogResult.Primary;menu.Items[1].Invoke();if(h.Tiles.Count!=0||!(h.Requests[h.Requests.Count-1] is DeleteStory))throw new Exception("Confirmed deletion failed");
 story.CanBeDeleted=false;story.CanToggleIsPostedToChatPage=false;if(h.CreateTileMenu(tile)!=null)throw new Exception("Server permissions ignored");
}}
'@
Add-Type -TypeDefinition ($stub+$method+$tests)
[StoryTests]::Run()
'PASS: actual story management respects ownership/server rights, toggles profile visibility, preserves archive tiles, updates labels and requires confirmation for deletion.'

