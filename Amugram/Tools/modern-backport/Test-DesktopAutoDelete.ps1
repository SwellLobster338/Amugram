$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopAutoDeleteView.xaml.cs'))
function Method([string]$signature) {
    $start = $source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $source.IndexOf('{', $start)
    $depth = 1; $end = $open + 1
    while ($depth -gt 0) { if ($source[$end] -eq '{') { $depth++ }; if ($source[$end] -eq '}') { $depth-- }; $end++ }
    $source.Substring($start, $end - $start)
}
$methods = (Method 'private void Select(') + (Method 'private async Task ApplyAsync(') + (Method 'private async Task LoadAsync(')
$probe = @'
using System;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
enum Visibility{Visible,Collapsed} enum ContentDialogResult{Primary,Secondary}
class Element{public bool IsEnabled;public Visibility Visibility;}
class Ok{} class Error{public string Message="mock network error";}
class MessageAutoDeleteTime{public int Time;public MessageAutoDeleteTime(int value){Time=value;}}
class GetDefaultMessageAutoDeleteTime{}
class SetDefaultMessageAutoDeleteTime{public MessageAutoDeleteTime Value;public SetDefaultMessageAutoDeleteTime(MessageAutoDeleteTime value){Value=value;}}
static class Locale{public static string FormatTtl(int value)=>value.ToString();}
static class Strings{public static class Resources{public static string Cancel="Cancel";}}
static class MessagePopup{
 public static int Calls; public static TaskCompletionSource<ContentDialogResult> Pending;
 public static Task<ContentDialogResult> ShowAsync(params string[] text){Calls++;return Pending==null?Task.FromResult(ContentDialogResult.Primary):Pending.Task;}
}
class Service{
 public object Result=new Ok();public int Writes;public int Reads;public TaskCompletionSource<object> Pending;
 public Task<object> SendAsync(object request){if(request is SetDefaultMessageAutoDeleteTime)Writes++;else Reads++;return Pending==null?Task.FromResult(Result):Pending.Task;}
}
public class Probe{
 class Item{public int Value;public bool IsChecked;public Item(int value){Value=value;}}
 List<Item> _items=new List<Item>{new Item(0),new Item(86400),new Item(604800),new Item(2678400)};
 Service _service=new Service();Element Options=new Element(),CustomTime=new Element(),Error=new Element();
 int _selected;bool _loaded,_busy,_active=true;string LastError;
 static string Label(string key)=>key=="AutoDeleteConfirmMessage"?"Confirm {0}":key;
 void ShowError(string value){LastError=value;}
 METHODS
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static async Task Run(){
  var view=new Probe();view._service.Result=new MessageAutoDeleteTime(123456);
  await view.LoadAsync();Check(view._selected==123456&&view._items.Single(i=>i.IsChecked).Value==123456,"Server custom period was replaced");
  Check(view._service.Writes==0&&MessagePopup.Calls==0,"Loading privacy settings caused a write or confirmation");
  view._service.Result=new Error();await view.ApplyAsync(86400);
  Check(view._selected==123456&&view.LastError!=null&&view.Options.IsEnabled,"Failed write changed selection or locked UI");
  view.Select(0);view._service.Result=new Ok();MessagePopup.Pending=new TaskCompletionSource<ContentDialogResult>();
  int before=view._service.Writes;var first=view.ApplyAsync(86400);await view.ApplyAsync(604800);
  Check(!first.IsCompleted&&view._service.Writes==before&&!view.Options.IsEnabled,"Concurrent confirmation/write allowed");
  MessagePopup.Pending.SetResult(ContentDialogResult.Secondary);await first;MessagePopup.Pending=null;
  Check(view._service.Writes==before&&view._selected==0&&view.Options.IsEnabled,"Cancel enabled auto-delete");
  await view.ApplyAsync(86400);Check(view._selected==86400,"Successful write did not update selected value");
  view._service.Pending=new TaskCompletionSource<object>();first=view.ApplyAsync(604800);view._active=false;
  view._service.Pending.SetResult(new Ok());await first;Check(!view._loaded,"Navigation during write retained stale loaded state");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHODS', $methods)
[void]([Probe]::Run().GetAwaiter().GetResult())
'PASS: production auto-delete methods perform no writes on load/cancel, retain server custom periods, serialize confirmation/saving, preserve selection on failure and reload after navigation.'
