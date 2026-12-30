$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopArchivePopup.xaml.cs'))
$start = $source.IndexOf('private async void ContentDialog_PrimaryButtonClick(')
$end = $source.IndexOf('        private void ShowError(', $start)
$method = $source.Substring($start, $end - $start).Replace('private async void ContentDialog_PrimaryButtonClick(', 'private async Task Save(')
$probe = @'
using System;using System.Threading.Tasks;
class Element{public bool IsEnabled;public bool? IsChecked;}
class ContentDialog{} class Deferral{public bool CompleteCalled;public void Complete(){CompleteCalled=true;}}
class ContentDialogButtonClickEventArgs{public bool Cancel;public Deferral Deferred=new Deferral();public Deferral GetDeferral()=>Deferred;}
class ArchiveChatListSettings{public bool KeepUnmutedChatsArchived,KeepChatsFromFoldersArchived,ArchiveAndMuteNewChatsFromUnknownUsers;}
class SetArchiveChatListSettings{public ArchiveChatListSettings Settings;public SetArchiveChatListSettings(ArchiveChatListSettings value){Settings=value;}}
class Ok{} class Error{public string Message="mock denied";}
class Service{public int Writes;public object Result=new Ok();public TaskCompletionSource<object> Pending;public Task<object> SendAsync(SetArchiveChatListSettings request){Writes++;return Pending==null?Task.FromResult(Result):Pending.Task;}}
public class Probe{
 Service _service=new Service();ArchiveChatListSettings _settings;bool _canArchive;bool IsPrimaryButtonEnabled;string LastError;
 Element UnmutedChats=new Element(),ChatsFromFolders=new Element(),NewChats=new Element();
 void ShowError(string value){LastError=value;}
 METHOD
 static void Check(bool value,string message){if(!value)throw new Exception(message);}
 public static async Task Run(){
  var view=new Probe();var args=new ContentDialogButtonClickEventArgs();await view.Save(null,args);
  Check(args.Cancel&&view._service.Writes==0,"Unloaded model was saved");
  view._settings=new ArchiveChatListSettings{ArchiveAndMuteNewChatsFromUnknownUsers=true};
  view.UnmutedChats.IsChecked=true;view.ChatsFromFolders.IsChecked=true;view.NewChats.IsChecked=false;
  args=new ContentDialogButtonClickEventArgs();await view.Save(null,args);
  Check(!args.Cancel&&view._settings.ArchiveAndMuteNewChatsFromUnknownUsers,"Non-Premium save modified protected option");
  Check(view._settings.KeepUnmutedChatsArchived&&view._settings.KeepChatsFromFoldersArchived,"Free archive options not saved");
  view._canArchive=true;view._service.Result=new Error();args=new ContentDialogButtonClickEventArgs();await view.Save(null,args);
  Check(args.Cancel&&view.LastError!=null&&view.IsPrimaryButtonEnabled&&args.Deferred.CompleteCalled,"Error closed popup, lost deferral or locked UI");
  view._service.Pending=new TaskCompletionSource<object>();args=new ContentDialogButtonClickEventArgs();var saving=view.Save(null,args);
  Check(!saving.IsCompleted&&!view.IsPrimaryButtonEnabled&&!view.UnmutedChats.IsEnabled,"Save leaves controls active");
  view._service.Pending.SetException(new InvalidOperationException("mock offline"));await saving;
  Check(args.Cancel&&args.Deferred.CompleteCalled&&view.NewChats.IsEnabled,"Transport failure lost popup state");
 }
}
'@
Add-Type -TypeDefinition $probe.Replace('METHOD', $method)
[void]([Probe]::Run().GetAwaiter().GetResult())
'PASS: production archive save preserves protected options without Premium, saves free options, blocks unloaded models and keeps failures reviewable with completed dialog deferrals. No account requests or purchases.'
