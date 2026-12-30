$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Messages.cs'))
function Member($name){$start=$source.IndexOf($name);$open=$source.IndexOf('{',$start);$end=$open+1;$depth=1;while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++};$source.Substring($start,$end-$start)}
$stub=@'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
class Message{public long ChatId,Id;}class MessageViewModel{public bool CanBeForwarded=true;public object Content;public Message Message;public Message Get()=>Message;public long Id=>Message.Id;}class MessageAlbum{public List<MessageViewModel> Messages=new List<MessageViewModel>();}
enum ListViewSelectionMode{None,Multiple}enum FocusState{Programmatic}class Field{public void Focus(FocusState f){}}
class SharePopup{public static SharePopup Instance=new SharePopup();public static SharePopup GetForCurrentView()=>Instance;public List<Message> Received;public Task ShowAsync(IList<Message> messages){Received=messages.ToList();return Task.CompletedTask;}public Task ShowAsync(Message message)=>ShowAsync(new[]{message});}
public class Probe{List<MessageViewModel> SelectedItems=new List<MessageViewModel>();ListViewSelectionMode SelectionMode=ListViewSelectionMode.Multiple;Field TextField=new Field();void DisposeSearch(){}
'@
$test=@'
 public static void Run(){var p=new Probe();var first=new MessageViewModel{Message=new Message{ChatId=1,Id=10}};var second=new MessageViewModel{Message=new Message{ChatId=1,Id=11}};var album=new MessageAlbum();album.Messages.AddRange(new[]{first,second});var row=new MessageViewModel{Message=first.Message,Content=album};p.SelectedItems.AddRange(new[]{row,second});p.MessagesForwardExecute();if(p.SelectionMode!=ListViewSelectionMode.None||!SharePopup.Instance.Received.Select(m=>m.Id).SequenceEqual(new long[]{10,11}))throw new Exception("Selected album not expanded/deduplicated");p.MessageForwardExecute(row);if(SharePopup.Instance.Received.Count!=2)throw new Exception("Single album forwarded as one synthetic message");}
}
'@
Add-Type -TypeDefinition ($stub+(Member 'private async void MessagesForwardExecute()')+(Member 'private async void MessageForwardExecute(')+$test)
[Probe]::Run()
'PASS: actual single/multiple forward actions expand album members and remove duplicate selected messages.'
