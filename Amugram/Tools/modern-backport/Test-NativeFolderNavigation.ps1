$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$start=$source.IndexOf('private int SelectedRootTab')
$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$member=$source.Substring($start,$end-$start)
$count=[regex]::Match($source,'private int FolderPageCount => [^;]+;').Value
$clickStart=$source.IndexOf('private void ChatFilter_ItemClick(')
$clickOpen=$source.IndexOf('{',$clickStart);$clickEnd=$clickOpen+1;$clickDepth=1
while($clickDepth -gt 0){if($source[$clickEnd] -eq '{'){$clickDepth++};if($source[$clickEnd] -eq '}'){$clickDepth--};$clickEnd++}
$click=$source.Substring($clickStart,$clickEnd-$clickStart)
$selectStart=$source.IndexOf('private void SelectFolderPage(')
$selectOpen=$source.IndexOf('{',$selectStart);$selectEnd=$selectOpen+1;$selectDepth=1
while($selectDepth -gt 0){if($source[$selectEnd] -eq '{'){$selectDepth++};if($source[$selectEnd] -eq '}'){$selectDepth--};$selectEnd++}
$select=$source.Substring($selectStart,$selectEnd-$selectStart)
$menuStart=$source.IndexOf('private void ChatFilter_SelectionChanged(')
$menuOpen=$source.IndexOf('{',$menuStart);$menuEnd=$menuOpen+1;$menuDepth=1
while($menuDepth -gt 0){if($source[$menuEnd] -eq '{'){$menuDepth++};if($source[$menuEnd] -eq '}'){$menuDepth--};$menuEnd++}
$menu=$source.Substring($menuStart,$menuEnd-$menuStart)
$stub=@'
using System;using System.Collections.Generic;using System.Linq;
public class NativePager {public int SelectedIndex;public List<object> Items=new List<object>();}
public class ChatFilterViewModel {public int ChatFilterId;}
public class Model {public List<ChatFilterViewModel> Filters=new List<ChatFilterViewModel>();public ChatFilterViewModel SelectedFilter;}
public class ItemClickEventArgs {public object ClickedItem;}
public class SelectionChangedEventArgs {}
public class TopNavView {public object SelectedItem;}
public enum MasterDetailState {Minimal,Expanded}
public class BlankPage {}
public class Nav {public Type CurrentPageType=typeof(BlankPage);public void GoBackAt(int i){}}
public class Detail {public MasterDetailState CurrentState;public Nav NavigationService=new Nav();}
public class Probe {
 private bool _folderPagerInitialized=true,_folderPagerUpdating=false;private List<int> _folderPageIds=new List<int>();
 private int synchronizations;
 private void FolderPager_SelectionChanged(object sender,object e){synchronizations++;}
 public Detail MasterDetail=new Detail();
 public Model ViewModel=new Model();public NativePager FolderPager=new NativePager();
'@
$checks=@'
 public static void Run(){
  foreach(var folders in new[]{1,3,10}){
   var p=new Probe();for(var i=0;i<folders;i++){p._folderPageIds.Add(i);p.ViewModel.Filters.Add(new ChatFilterViewModel{ChatFilterId=i});}
   for(var i=0;i<folders+3;i++)p.FolderPager.Items.Add(new object());
   p.ViewModel.SelectedFilter=p.ViewModel.Filters[0];
   for(var i=0;i<folders;i++){p.FolderPager.SelectedIndex=i;if(p.SelectedRootTab!=0)throw new Exception("Folder mapped to section");}
   for(var i=1;i<=3;i++){p.SelectedRootTab=i;if(p.FolderPager.SelectedIndex!=folders-1+i || p.SelectedRootTab!=i)throw new Exception("Section offset");}
   p.FolderPager.SelectedIndex=folders;p.FolderPager.SelectedIndex--;if(p.SelectedRootTab!=0 || p.FolderPager.SelectedIndex!=folders-1)throw new Exception("Contacts back to last folder");
   p.ViewModel.SelectedFilter=p.ViewModel.Filters[folders-1];p.SelectedRootTab=0;if(p.FolderPager.SelectedIndex!=folders-1)throw new Exception("Menu reset selected folder");
   p.FolderPager.SelectedIndex=folders+2;p.ChatFilter_ItemClick(null,new ItemClickEventArgs{ClickedItem=new ChatFilterViewModel{ChatFilterId=0}});
   if(p.FolderPager.SelectedIndex!=0 || p.SelectedRootTab!=0 || p.ViewModel.SelectedFilter.ChatFilterId!=0 || p.synchronizations!=1)throw new Exception("Folder tap failed to synchronize page/model after swipe");
   p.ViewModel.Filters.Reverse();p.FolderPager.SelectedIndex=folders+2;
   p.ChatFilter_ItemClick(null,new ItemClickEventArgs{ClickedItem=new ChatFilterViewModel{ChatFilterId=0}});
   if(p.FolderPager.SelectedIndex!=0)throw new Exception("Live filter reordering changed native page identity");
   p.ViewModel.SelectedFilter=new ChatFilterViewModel{ChatFilterId=folders-1};p.SelectedRootTab=0;
   if(p.FolderPager.SelectedIndex!=folders-1)throw new Exception("Menu used stale filter index");
   var menu=new TopNavView{SelectedItem=new ChatFilterViewModel{ChatFilterId=0}};
   p._folderPagerUpdating=true;p.ChatFilter_SelectionChanged(menu,new SelectionChangedEventArgs());
   if(p.FolderPager.SelectedIndex!=folders-1)throw new Exception("Programmatic menu synchronization navigated again");
   p._folderPagerUpdating=false;p.ChatFilter_SelectionChanged(menu,new SelectionChangedEventArgs());
   if(p.FolderPager.SelectedIndex!=0||p.ViewModel.SelectedFilter.ChatFilterId!=0)throw new Exception("Manual menu selection did not change folder");
   p.FolderPager.SelectedIndex=folders+2;p.ViewModel.Filters.Clear();if(p.SelectedRootTab!=3)throw new Exception("Folder update remapped section before pager rebuild");
  }
 }
}
'@
Add-Type -TypeDefinition ($stub+$count+$member+$click+$select+$menu+$checks)
[Probe]::Run()
$xaml=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))
if($xaml -notmatch 'x:Name="FolderPager"[^>]+HeaderlessPivotStyle' -or $source -match 'FolderSwipe_Manipulation|SettleFolderSwipe') {throw 'Custom animation still competes with native Pivot'}
$rows=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/ChatsListView.cs'))
if($rows -notmatch 'DisplayedChatList \?\? ViewModel.Items.ChatList') {throw 'Inactive folder uses active folder identity'}
'PASS: actual mapping for 1/3/10 folders, contacts/calls/settings, reverse boundary and folder changes; one legacy-style native Pivot, separate page identities. Device animation remains unverified.'

if($xaml -match 'BindBack=ConvertFilterBack' -or $xaml -match 'rpMasterTitlebar" SelectionChanged='){throw 'Reentrant selection binding remains'}
