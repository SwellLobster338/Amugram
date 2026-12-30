$ErrorActionPreference = 'Stop'
$project = Join-Path $PSScriptRoot '../../Amugram'
$viewModel = [IO.File]::ReadAllText((Join-Path $project 'ViewModels/ShareViewModel.cs'))
$popup = [IO.File]::ReadAllText((Join-Path $project 'Views/Popups/SharePopup.xaml.cs'))
function Member($source, $signature) {
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing $signature" }
    $open = $source.IndexOf('{', $start); $end = $open + 1; $depth = 1
    while ($depth) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$clear = Member $viewModel 'public void Clear()'
$allow = Member $viewModel 'public bool AllowEmptySelection'
$pick = Member $popup 'public Task<ContentDialogResult> PickAsync('
$command = [regex]::Match($viewModel, 'SendCommand = new RelayCommand\(SendExecute, [^\r\n]+;').Value
if (!$command) { throw 'Missing actual send predicate' }
$probe = @'
using System; using System.Collections.Generic; using System.Threading.Tasks;
public enum ContentDialogResult {Primary} public enum SearchChatsType {Private,All} public enum ListViewSelectionMode {Multiple,Single}
public class RelayCommand {readonly Func<bool> _can;public RelayCommand(Action action,Func<bool> can){_can=can;}public bool CanExecute()=>_can();public void RaiseCanExecuteChanged(){} }
public class VM {
 public RelayCommand SendCommand; public VM(){COMMAND}
 public List<object> SelectedItems=new List<object>();public bool IsChatSelection,IsCommentEnabled,IsSendAsCopyEnabled;
 public SearchChatsType SearchType;public IList<long> PreSelectedItems;
 public object Package,SwitchInline,SwitchInlineBot,SendMessage,Comment,ShareLink,ShareTitle,Messages,InviteBot,InputMedia;
 public bool SendMessageUrl,IsWithMyScore;
 bool _allowEmptySelection;void SendExecute(){}void Set<T>(ref T field,T value){field=value;}
ALLOW
CLEAR
}
public class Picker {
 public VM ViewModel=new VM();public class List {public ListViewSelectionMode SelectionMode;}public List ChatsPanel=new List();public bool IsPrimaryButtonEnabled;
 Task<ContentDialogResult> ShowAsync()=>Task.FromResult(ContentDialogResult.Primary);
PICK
 public static void Run(){
  var p=new Picker();p.PickAsync(new long[0],SearchChatsType.Private,allowEmptySelection:true).GetAwaiter().GetResult();
  if(!p.IsPrimaryButtonEnabled||!p.ViewModel.SendCommand.CanExecute())throw new Exception("Cannot confirm categories-only or cleared selection");
  p.PickAsync(new long[0],SearchChatsType.Private).GetAwaiter().GetResult();
  if(p.IsPrimaryButtonEnabled||p.ViewModel.SendCommand.CanExecute()||p.ViewModel.AllowEmptySelection)throw new Exception("Optional empty selection leaked into the next picker");
  p.ViewModel.SelectedItems.Add(new object());if(!p.ViewModel.SendCommand.CanExecute())throw new Exception("Selected chat cannot confirm");
  p.ViewModel.SelectedItems.Clear();p.ViewModel.AllowEmptySelection=true;p.ViewModel.IsChatSelection=false;
  if(p.ViewModel.SendCommand.CanExecute())throw new Exception("Forwarding allowed an empty destination");
  p.ViewModel.Clear();if(p.ViewModel.AllowEmptySelection)throw new Exception("Clear retains empty-selection permission");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('COMMAND', $command).Replace('ALLOW', $allow).Replace('CLEAR', $clear).Replace('PICK', $pick)
[Picker]::Run()
'PASS: actual picker/command allow category-only confirmation, reset state between selectors and reject forwarding without recipients.'
