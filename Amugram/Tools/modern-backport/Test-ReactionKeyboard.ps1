$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'))
$start=$source.IndexOf('private async Task AddQuickReactionMenuAsync(');$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1
while($depth -gt 0){if($source[$end] -eq '{'){$depth++};if($source[$end] -eq '}'){$depth--};$end++}
$method=$source.Substring($start,$end-$start)
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
public enum CoreDispatcherPriority {Low}public enum FocusState {Programmatic}
public class Rect {public double Height;}
public class InputPane {public static InputPane Current=new InputPane();public Rect OccludedRect=new Rect();public bool Visible;public int Hides;public static InputPane GetForCurrentView(){return Current;}public void TryHide(){Visible=false;Hides++;}}
public class ListControl {public int Focuses;public void Focus(FocusState state){Focuses++;}}
public class Dispatch {public List<Action> Queue=new List<Action>();public Task RunAsync(CoreDispatcherPriority p,Action a){Queue.Add(a);return Task.CompletedTask;}public void Drain(){foreach(var a in Queue)a();Queue.Clear();}}
public class ReactionType{}
public class AddMessageReaction {public AddMessageReaction(long c,long id,ReactionType r,bool b,bool d){}}
public class RemoveMessageReaction {public RemoveMessageReaction(long c,long id,ReactionType r){}}
public class Reaction {public bool IsChosen;public ReactionType Type;}
public class Reactions {public List<Reaction> ReactionsList=new List<Reaction>();public List<Reaction> ReactionsValue=>ReactionsList;}
public class ReactionContainer {public List<Reaction> Reactions=new List<Reaction>();}
public class Info {public ReactionContainer Reactions=new ReactionContainer();}
public class MessageViewModel {public long Id=10,ChatId=1;public Info InteractionInfo=new Info();}
public class MenuFlyoutSeparator{}
public class MenuFlyout {public List<object> Items=new List<object>();public event EventHandler<object> Closed;public void Hide(){Closed?.Invoke(this,null);InputPane.Current.Visible=true;}}
public class MenuFlyoutReactionsBar {public event EventHandler<ReactionType> ReactionSelected;public ReactionType Value;public void SetReactions(IList<ReactionType> r){Value=r[0];}public void Click(){ReactionSelected?.Invoke(this,Value);}}
public class Proto {public List<object> Sent=new List<object>();public void Send(object f){Sent.Add(f);}}
public class Model {public Proto ProtoService=new Proto();}
public class Probe {public Model ViewModel=new Model();public Dispatch Dispatcher=new Dispatch();public ListControl Messages=new ListControl();
 private Task<IList<ReactionType>> GetAvailableQuickReactionsAsync(MessageViewModel m){return Task.FromResult<IList<ReactionType>>(new[]{new ReactionType()});}
 private bool SameReaction(ReactionType a,ReactionType b){return ReferenceEquals(a,b);}
'@
$checks=@'
 public static void Run(){
  foreach(var typing in new[]{false,true}){
   InputPane.Current=new InputPane{Visible=typing,OccludedRect=new Rect{Height=typing?300:0}};
   var p=new Probe();var menu=new MenuFlyout();p.AddQuickReactionMenuAsync(menu,new MessageViewModel()).GetAwaiter().GetResult();
   ((MenuFlyoutReactionsBar)menu.Items[0]).Click();p.Dispatcher.Drain();
   if(p.ViewModel.ProtoService.Sent.Count!=1)throw new Exception("Reaction was not sent once");
   if(!typing && (InputPane.Current.Visible || p.Messages.Focuses!=1))throw new Exception("Flyout restored composer keyboard");
   if(typing && (InputPane.Current.Hides!=0 || !InputPane.Current.Visible))throw new Exception("Existing typing keyboard hidden");
  }
 }
}
'@
Add-Type -TypeDefinition ($stub+$method+$checks)
[Probe]::Run()
'PASS: actual reaction menu closes without restoring a hidden composer keyboard; an already open typing keyboard is preserved. Native focus still needs device verification.'
