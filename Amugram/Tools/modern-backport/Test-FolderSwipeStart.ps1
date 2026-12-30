$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$start=$source.IndexOf('private void DisableRootPivotSwipe(')
$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$stub=@'
using System;using System.Collections.Generic;
public enum Visibility {Collapsed,Visible}public enum ScrollMode {Enabled,Disabled}public enum ListViewSelectionMode {None,Single,Multiple}
public class Scroll {public ScrollMode HorizontalScrollMode;}
public class Element {public bool IsLocked;public Visibility Visibility;public Scroll Scroll=new Scroll();public Scroll GetScrollViewer(){return Scroll;}}
public class Chats {public ListViewSelectionMode SelectionMode;public List<object> SelectedItems=new List<object>();}
public class Model {public Chats Chats=new Chats();}
public class Probe {
 public Element rpMasterTitlebar=new Element(),FolderPager=new Element(),SearchField=new Element(),FolderPanel=new Element();public Model ViewModel=new Model();
'@
$checks=@'
 public static void Run(){
  var p=new Probe();p.DisableRootPivotSwipe();if(p.FolderPager.IsLocked || !p.rpMasterTitlebar.IsLocked || p.rpMasterTitlebar.Scroll.HorizontalScrollMode!=ScrollMode.Disabled)throw new Exception("Multiple native gesture owners");
  p.SearchField.Visibility=Visibility.Visible;p.DisableRootPivotSwipe();if(!p.FolderPager.IsLocked)throw new Exception("Search not locked");
  p.SearchField.Visibility=Visibility.Collapsed;p.FolderPanel.Visibility=Visibility.Visible;p.DisableRootPivotSwipe();if(!p.FolderPager.IsLocked)throw new Exception("Archive not locked");
  p.FolderPanel.Visibility=Visibility.Collapsed;p.DisableRootPivotSwipe();if(p.FolderPager.IsLocked)throw new Exception("Archive close failed to unlock");
  p.ViewModel.Chats.SelectionMode=ListViewSelectionMode.Multiple;p.DisableRootPivotSwipe();if(!p.FolderPager.IsLocked)throw new Exception("Empty multi-selection not locked");
  p.ViewModel.Chats.SelectionMode=ListViewSelectionMode.None;p.DisableRootPivotSwipe();if(p.FolderPager.IsLocked)throw new Exception("Selection exit failed to unlock");
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$checks)
[Probe]::Run()
'PASS: single native pager ownership; search/archive/multi-selection locks and unlocks.'
