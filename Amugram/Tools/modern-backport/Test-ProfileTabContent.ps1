$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs'))
function Read-Method([string]$signature) {
    $start=$source.IndexOf($signature); if($start -lt 0){throw "Missing $signature"}
    $body=$source.IndexOf('{',$start);$depth=0
    for($i=$body;$i -lt $source.Length;$i++){
        if($source[$i] -eq '{'){$depth++}
        if($source[$i] -eq '}' -and --$depth -eq 0){return $source.Substring($start,$i-$start+1)}
    }
    throw 'Unbalanced source'
}
$add=Read-Method 'private void AddModernTab'
$activate=Read-Method 'private void ActivateModernTab'
$select=Read-Method 'private void SelectModernTab'
$sync=Read-Method 'private void SyncHeaderSelection'
$choose=Read-Method 'private void SelectHeaderIndex'
$swipe=Read-Method 'private int GetSwipeTarget'
$header=Read-Method 'private void Header_SelectionChanged'
# Windows PowerShell Add-Type uses the legacy .NET Framework compiler; translate
# the C# 6/7 null/pattern syntax in these small extracted methods for test stubs.
$add=$add.Replace('if (chat?.Id == _modernChatId)', 'if (chat == null || chat.Id == _modernChatId)')
$add=$add.Replace('_activeModernTab?.Deactivate()', 'if (_activeModernTab != null) _activeModernTab.Deactivate()')
$add=$add.Replace('chat?.Id ?? 0', '(chat == null ? 0 : chat.Id)')
$add=$add.Replace('if (!(chat?.Type is ChatTypePrivate) && !(chat?.Type is ChatTypeSupergroup channel && channel.IsChannel))', 'if (!(chat != null && chat.Type is ChatTypePrivate) && !(chat != null && chat.Type is ChatTypeSupergroup && ((ChatTypeSupergroup)chat.Type).IsChannel))')
$select=$select.Replace('_activeModernTab?.Deactivate()', 'if (_activeModernTab != null) _activeModernTab.Deactivate()')
$select=$select.Replace('tab?.Content', '(tab == null ? null : tab.Content)')
$activate=$activate.Replace('ViewModel?.Chat == null', '(ViewModel == null || ViewModel.Chat == null)')
$activate=$activate.Replace('_selectedModernTab?.Content', '(_selectedModernTab == null ? null : _selectedModernTab.Content)')
$activate=$activate.Replace('_activeModernTab?.Deactivate()', 'if (_activeModernTab != null) _activeModernTab.Deactivate()')
$activate=$activate.Replace('_activeModernTab?.Activate()', 'if (_activeModernTab != null) _activeModernTab.Activate()')
$stubs=@'
using System;
using System.Collections.Generic;
namespace Amugram.Navigation.Services {public interface INavigationService {} }
public class ModernFeaturePopup {
 public bool NavigationReady;public int Activations,Deactivations; public event EventHandler Loaded;
 public void SetNavigation(Amugram.Navigation.Services.INavigationService nav){NavigationReady=true;}
 public void Activate(){Activations++;}public void Deactivate(){Deactivations++;}
 public void Load(){if(Loaded!=null)Loaded(this,EventArgs.Empty);}
}
public class PivotItem {public string Header;public object Content,Tag;}
public class ChatSharedMediaTab {public string Title;}
public class PivotItems:List<PivotItem> {
 public new void Insert(int index,PivotItem item){
  throw new Exception("Modern tab inserted into native Pivot");
 }
}
public enum Visibility {Visible,Collapsed}
public class Pivot {public PivotItems Items=new PivotItems();public object SelectedItem;public int SelectedIndex;public Visibility Visibility;}
public class SelectionChangedEventArgs {}
public class Host {
 public object Content;public Visibility Visibility;public List<ChatSharedMediaTab> Source;public Action Changed;
 public object ScrolledIntoView;public void ScrollIntoView(object item){ScrolledIntoView=item;}
 object selected;public object SelectedItem {get{return selected;}set{if(selected==value)return;selected=value;if(Changed!=null)Changed();}}
 public int SelectedIndex{get{return Source.IndexOf((ChatSharedMediaTab)selected);}}
}
public class Model {public object Chat=new object();}
public class TabProbe {
 private sealed class ModernProfileTab {public ModernFeaturePopup Content;}
 List<ModernProfileTab> _modernTabs=new List<ModernProfileTab>();List<ChatSharedMediaTab> _tabs=new List<ChatSharedMediaTab>();
 ModernProfileTab _selectedModernTab;Host ModernHost=new Host(),Header=new Host();bool _viewLoaded=true;
 bool _syncingHeader,_changingSelection;
 void ScrollingHost_SelectionChanged(object sender,SelectionChangedEventArgs e){}
 void AttachGestureToActiveScrollViewer(){}
 Pivot ScrollingHost=new Pivot();Model ViewModel=new Model();ModernFeaturePopup _activeModernTab;bool _updatingTabs;
 int Attached;
 void AttachModernScroll(ModernFeaturePopup view){Attached++;}
'@
$tests=@'
 public static void Run(){
  var probe=new TabProbe();var stories=new ModernFeaturePopup();var gifts=new ModernFeaturePopup();
  probe.AddModernTab("Stories",()=>stories,null);probe.AddModernTab("Gifts",()=>gifts,null);
  if(probe._tabs.Count!=2||stories.Activations!=0||gifts.Activations!=0)throw new Exception("Creation started loading data");
  if(probe.ScrollingHost.Items.Count!=0)throw new Exception("Pivot collection changed");
  probe._viewLoaded=false;probe.SelectModernTab(probe._modernTabs[0]);
  if(stories.Activations!=0)throw new Exception("Activation before Loaded");
  probe._viewLoaded=true;probe.ActivateModernTab();
  if(probe.ModernHost.Content!=stories||probe.ScrollingHost.Visibility!=Visibility.Collapsed)throw new Exception("Modern content not hosted separately");
  if(stories.Activations!=1||gifts.Activations!=0)throw new Exception("Wrong tab activated");
  probe.ActivateModernTab();if(stories.Activations!=1)throw new Exception("Repeated activation changed lifecycle");
  stories.Load();if(probe.Attached!=1)throw new Exception("Scroll setup lost");
  probe.SelectModernTab(probe._modernTabs[1]);
  if(stories.Deactivations!=1||gifts.Activations!=1)throw new Exception("Tab lifecycle lost");
  probe._updatingTabs=true;probe.ActivateModernTab();
  if(gifts.Activations!=1)throw new Exception("Mutation guard lost");
  probe._updatingTabs=false;probe.SelectModernTab(null);
  if(probe.ModernHost.Content!=null||probe.ScrollingHost.Visibility!=Visibility.Visible||gifts.Deactivations!=1)throw new Exception("Legacy tab return failed");
  for(int i=0;i<5;i++)probe._tabs.Add(new ChatSharedMediaTab{Title="legacy"+i});
  probe.ScrollingHost.SelectedIndex=4;probe.SyncHeaderSelection();
  if(probe.Header.SelectedItem!=probe._tabs[6]||probe.Header.ScrolledIntoView!=probe._tabs[6])throw new Exception("Legacy header offset or visibility sync wrong");
  probe.Header.Source=probe._tabs;probe.Header.Changed=()=>probe.Header_SelectionChanged(probe.Header,new SelectionChangedEventArgs());
  for(int i=0;i<5;i++){
   probe.Header.SelectedItem=probe._tabs[i+2];
   if(probe.ScrollingHost.SelectedIndex!=i||probe._selectedModernTab!=null||probe.Header.ScrolledIntoView!=probe._tabs[i+2])throw new Exception("Header click mapped to wrong media tab or visibility was not maintained");
  }
  probe.SelectHeaderIndex(2);
  if(probe.GetSwipeTarget(80,0)!=1)throw new Exception("Media swipe did not target Gifts");
  probe.SelectHeaderIndex(probe.GetSwipeTarget(80,0));
  if(probe._selectedModernTab!=probe._modernTabs[1])throw new Exception("Media swipe wrapped to Voice");
  probe.SelectHeaderIndex(probe.GetSwipeTarget(-80,0));
  if(probe.ScrollingHost.SelectedIndex!=0||probe._selectedModernTab!=null)throw new Exception("Gifts swipe skipped Media");
  if(probe.GetSwipeTarget(20,0)!=-1||probe.GetSwipeTarget(80,100)!=-1)throw new Exception("Tap/vertical scroll interpreted as swipe");
  probe.SelectHeaderIndex(0);if(probe.GetSwipeTarget(80,0)!=0)throw new Exception("First tab wrapped");
  probe.SelectHeaderIndex(6);if(probe.GetSwipeTarget(-80,0)!=6)throw new Exception("Last tab wrapped");
  probe._modernTabs.Clear();probe._tabs.RemoveRange(0,2);
  probe.SelectHeaderIndex(1);
  if(probe.ScrollingHost.SelectedIndex!=1||probe.Header.SelectedItem!=probe._tabs[1])throw new Exception("Group without modern tabs uses wrong offset");
 }
}
'@
Add-Type -TypeDefinition ($stubs+$add+$activate+$select+$sync+$choose+$swipe+$header+$tests)
[TabProbe]::Run()
'PASS: separate modern host; click mapping; Media/Gifts swipes; no wrap; vertical/tap guard; group mapping; lifecycle.'
