$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
function Member($name) {
 $start=$source.IndexOf($name); if($start -lt 0){throw "Missing $name"}
 $open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
 while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$stub=@'
using System;using System.Linq;using System.Collections.Generic;
public class PivotItem {}
public class SelectionChangedEventArgs {public object OriginalSource;public List<object> AddedItems=new List<object>();}
public class Pager {public List<object> Items=new List<object>();}
public class Menu {public object SelectedItem;}
public class ChatFilterViewModel {}
public class Model {public ChatFilterViewModel SelectedFilter;}
public class Probe {
 Pager FolderPager=new Pager();Menu ChatFilters=new Menu(),ChatFiltersSide=new Menu();Model ViewModel=new Model();
 ChatFilterViewModel converted;
 void ConvertFilter(ChatFilterViewModel f){converted=f;}
'@
$checks=@'
 public static void Run(){
  var p=new Probe();var page=new PivotItem();p.FolderPager.Items.Add(page);
  var e=new SelectionChangedEventArgs{OriginalSource=new object()};e.AddedItems.Add(page);
  if(!p.IsFolderPageSelection(e))throw new Exception("Internal Pivot source ignored");
  e.AddedItems.Clear();e.AddedItems.Add(new object());
  if(p.IsFolderPageSelection(e))throw new Exception("Chat row event accepted");
  e.AddedItems.Clear();e.AddedItems.Add(new PivotItem());
  if(p.IsFolderPageSelection(e))throw new Exception("Foreign Pivot event accepted");
  if(!p.IsFolderPageSelection(null))throw new Exception("Explicit synchronization ignored");
  foreach(var layout in new[]{0,1,2,3}){
   p.ChatFilters=(layout==0||layout==2)?new Menu():null;
   p.ChatFiltersSide=(layout==1||layout==2)?new Menu():null;
   var f=new ChatFilterViewModel();
   p.SynchronizeFolderSelection(f);
   if(p.ViewModel.SelectedFilter!=f||(p.ChatFilters!=null&&p.ChatFilters.SelectedItem!=f)||(p.ChatFiltersSide!=null&&p.ChatFiltersSide.SelectedItem!=f)||p.converted!=f)
    throw new Exception("Folder/page/header selection diverged");
  }
 }
}
'@
Add-Type -TypeDefinition ($stub+(Member 'private bool IsFolderPageSelection(')+(Member 'private void SynchronizeFolderSelection(')+$checks)
[Probe]::Run()
'PASS: actual folder selection accepts internal Pivot source and synchronizes top-only/side-only/both/neither loaded panels without NullReferenceException.'
