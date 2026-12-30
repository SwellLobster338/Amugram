$ErrorActionPreference = 'Stop'

$root = Join-Path $PSScriptRoot '../../Amugram'
$sourcePath = Join-Path $root 'ViewModels/Channels/ChannelCreateStep1ViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function ExtractMethod([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Missing method body: $signature" }
    $depth = 1
    $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced method body: $signature" }
    return $text.Substring($start, $index - $start)
}

$canCreate = ExtractMethod $source 'private bool CanCreate()'
$canEditPhoto = ExtractMethod $source 'private bool CanEditPhoto(StorageMedia media)'
$raiseStates = ExtractMethod $source 'private void RaiseCommandStates()'
$create = ExtractMethod $source 'private async Task CreateChannelAsync()'
$selectPhoto = ExtractMethod $source 'private async Task SelectPhotoAsync(StorageMedia media)'
$sendWrapper = ExtractMethod $source 'private async void SendExecute()'
$photoWrapper = ExtractMethod $source 'private async void EditPhotoExecute(StorageMedia media)'

Require ($source.Contains('SendCommand = new RelayCommand(SendExecute, CanCreate);')) 'Create command is not guarded by the production CanCreate predicate.'
Require ($source.Contains('EditPhotoCommand = new RelayCommand<StorageMedia>(EditPhotoExecute, CanEditPhoto);')) 'Photo command does not accept the selected edited media or lacks operation guards.'
Require ($sendWrapper.Contains('await CreateChannelAsync();')) 'The UI create command does not call the tested production flow.'
Require ($photoWrapper.Contains('await SelectPhotoAsync(media);')) 'The UI photo command does not call the tested production selection flow.'
Require ($source.Contains('private bool CanEditPhoto(StorageMedia media)') -and $canEditPhoto.Contains('media is StoragePhoto')) 'The command does not restrict input to supported static photo media.'
Require ($selectPhoto.Contains('ImageHelper.CropAndPreviewAsync(file, media.EditState)')) 'The bounded preview does not reflect the edited crop/rotation state.'
Require ($selectPhoto.Contains('file.ToGeneratedAsync(') -and $selectPhoto.Contains('JsonConvert.SerializeObject(media.EditState)') -and $selectPhoto.Contains('new InputChatPhotoStatic')) 'The selected crop state is not serialized into the generated TDLib photo input.'
Require ($create.Contains('new CreateNewSupergroupChat(') -and $create.Contains('new SetChatPhoto(chat.Id, _inputPhoto)')) 'Photo application is not sequenced after successful channel creation.'
Require ($create.Contains('if (response is Error error)') -and $create.Contains('if (!(response is Chat chat))')) 'Create errors or unexpected responses may reach navigation.'
Require ($create.Contains('_isCreating') -and $create.Contains('_didCreate') -and $create.Contains('_photoApplicationStarted')) 'Create and photo callbacks are missing duplicate-operation guards.'
Require ($create.IndexOf('NavigationService.Navigate(', [StringComparison]::Ordinal) -gt
    $create.IndexOf('if (!(response is Chat chat))', [StringComparison]::Ordinal)) 'Navigation is not gated on a real Chat response.'

$schemaPath = Join-Path $PSScriptRoot '../../../../TDLib-1.8.67/td/generate/scheme/td_api.tl'
if (-not (Test-Path $schemaPath)) { throw "Pinned TDLib 1.8.67 schema not found: $schemaPath" }
$schema = [IO.File]::ReadAllText((Resolve-Path $schemaPath))
Require ($schema.Contains('inputChatPhotoStatic photo:InputFile = InputChatPhoto;')) 'Pinned TDLib schema has no InputChatPhotoStatic contract.'
Require ($schema.Contains('Only inputFileLocal and inputFileGenerated are allowed')) 'Pinned TDLib static photo no longer accepts local/generated files.'
Require ($schema.Contains('createNewSupergroupChat title:string is_forum:Bool is_channel:Bool description:string location:chatLocation message_auto_delete_time:int32 for_import:Bool = Chat;')) 'Pinned TDLib create-channel response is not Chat.'
Require ($schema.Contains('setChatPhoto chat_id:int53 photo:InputChatPhoto = Ok;')) 'Pinned TDLib SetChatPhoto contract changed.'

$fixture = @'
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Amugram.Common;
using Amugram.Entities;
using Amugram.Services;
using Newtonsoft.Json;
using Telegram.Td.Api;
using Windows.Storage;
using Windows.UI.Xaml.Media;
using Amugram.Views.Channels;

namespace Telegram.Td.Api {
 public class BaseObject {}
 public class Function : BaseObject {}
 public class Ok : BaseObject {}
 public class Error : BaseObject { public string Message; public Error(string message){Message=message;} }
 public class Chat : BaseObject { public long Id; public Chat(long id){Id=id;} }
 public class InputFile {}
  public class InputFileGenerated : InputFile { public string Path,Arguments; public ConversionType Conversion; public InputFileGenerated(string path,ConversionType conversion,string arguments){Path=path;Conversion=conversion;Arguments=arguments;} }
 public class InputChatPhoto {}
 public class InputChatPhotoStatic : InputChatPhoto { public InputFile Photo; public InputChatPhotoStatic(InputFile photo){Photo=photo;} }
 public class CreateNewSupergroupChat : Function { public string Title,Description; public CreateNewSupergroupChat(string title,bool forum,bool channel,string description,object location,int autoDelete,bool import){Title=title;Description=description;} }
 public class SetChatPhoto : Function { public long ChatId; public InputChatPhoto Photo; public SetChatPhoto(long id,InputChatPhoto photo){ChatId=id;Photo=photo;} }
}
namespace Windows.Storage {
 public class StorageFile {
  public string Path; public TaskCompletionSource<bool> Gate; public bool FailPreview;
  public StorageFile(string path){Path=path;}
 }
}
namespace Windows.UI.Xaml.Media {
 public class ImageSource { public string SourcePath,StateMarker; }
}
namespace Amugram.Entities {
 using Windows.Storage;
 public class BitmapEditState { public string Marker; public BitmapEditState(string marker){Marker=marker;} }
 public class StorageMedia { public StorageFile File; public BitmapEditState EditState; public StorageMedia(StorageFile file,BitmapEditState state){File=file;EditState=state;} }
 public class StoragePhoto : StorageMedia { public StoragePhoto(StorageFile file,BitmapEditState state):base(file,state){} }
}
namespace Amugram.Common {
 using System.Threading.Tasks;using Amugram.Entities;using Windows.Storage;using Windows.UI.Xaml.Media;
 public static class ImageHelper {
  public static async Task<ImageSource> CropAndPreviewAsync(StorageFile file,BitmapEditState state){if(file.FailPreview)throw new Exception("preview failed");if(file.Gate!=null)await file.Gate.Task;return new ImageSource{SourcePath=file.Path,StateMarker=state.Marker};}
 }
}
namespace Amugram.Services {
 using Telegram.Td.Api;
 public enum ConversionType { Copy, Compress }
 public class MockProtoService {
  public readonly List<Function> Requests=new List<Function>(); public Func<Function,Task<BaseObject>> Respond;
  public int CreateCalls {get{int n=0;foreach(var r in Requests)if(r is CreateNewSupergroupChat)n++;return n;}}
  public int PhotoCalls {get{int n=0;foreach(var r in Requests)if(r is SetChatPhoto)n++;return n;}}
  public Task<BaseObject> SendAsync(Function function){Requests.Add(function);return Respond(function);}
 }
 public static class AlertsService { public static readonly List<string> Errors=new List<string>();public static void ShowAddUserAlert(object dispatcher,string error,bool channel){Errors.Add(error+"|"+channel);} }
}
namespace Amugram.Common {
 using System.Threading.Tasks;using Telegram.Td.Api;using Windows.Storage;using Amugram.Services;
 public class RelayCommand { public void RaiseCanExecuteChanged(){} }
 public class RelayCommand<T> { public void RaiseCanExecuteChanged(){} }
 public static class StartupDiagnostics { public static readonly List<string> Boundaries=new List<string>();public static void Failure(Exception ex,string boundary){Boundaries.Add(boundary+":"+ex.Message);} }
 public static class StorageFileExtensions { public static Task<InputFileGenerated> ToGeneratedAsync(this StorageFile file,ConversionType conversion,string arguments){return Task.FromResult(new InputFileGenerated(file.Path,conversion,arguments));} }
}
namespace Newtonsoft.Json {
 using Amugram.Entities;
 public static class JsonConvert { public static string SerializeObject(object state){return ((BitmapEditState)state).Marker;} }
}
namespace Amugram.Views.Channels { public class ChannelCreateStep2Page {} }
public class MockNavigationService {
 public int NavigateCalls,RemoveCalls;public Type Target;public long Parameter;
 public void Navigate(Type type,long parameter){NavigateCalls++;Target=type;Parameter=parameter;}
 public void RemoveLast(){RemoveCalls++;}
}
public class ChannelCreatePhotoHarness {
 public MockProtoService ProtoService;public object Dispatcher;public MockNavigationService NavigationService=new MockNavigationService();
  public RelayCommand SendCommand;public RelayCommand<StorageMedia> EditPhotoCommand;
  private string _title="Test channel",_about="about";private InputChatPhoto _inputPhoto;private int _photoSelectionVersion;
  private bool _isPreparingPhoto,_isCreating,_didCreate,_photoApplicationStarted;private ImageSource _preview;
 public string Title {get{return _title;}set{_title=value;}}
  public ImageSource Preview {get{return _preview;}private set{_preview=value;}}
 public InputChatPhoto InputPhoto {get{return _inputPhoto;}}public bool IsPreparingPhoto {get{return _isPreparingPhoto;}}
  public bool DidCreate {get{return _didCreate;}}public bool CanCreateNow(){return CanCreate();}public bool CanEditPhotoNow(StorageMedia media){return CanEditPhoto(media);}
 public ChannelCreatePhotoHarness(MockProtoService service){ProtoService=service;}
  public Task SelectPhoto(StorageMedia media){return SelectPhotoAsync(media);}
 public Task Create(){return CreateChannelAsync();}
'@ + $canCreate + $canEditPhoto + $raiseStates + $create + $selectPhoto + @'
}
public static class ChannelCreatePhotoRegression {
 private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 public static async Task Run(){
  var oldGate=new TaskCompletionSource<bool>();var service=new MockProtoService();var vm=new ChannelCreatePhotoHarness(service);
  var oldPhoto=new StoragePhoto(new StorageFile("old.png"){Gate=oldGate},new BitmapEditState("old-crop"));var oldTask=vm.SelectPhoto(oldPhoto);
  Check(vm.IsPreparingPhoto && !vm.CanCreateNow(),"Create was available while photo preparation was pending");
  await vm.SelectPhoto(new StoragePhoto(new StorageFile("new.png"),new BitmapEditState("new-crop")));oldGate.SetResult(true);await oldTask;
  var selected=vm.InputPhoto as InputChatPhotoStatic;var generated=selected==null?null:selected.Photo as InputFileGenerated;
  Check(generated!=null && generated.Path=="new.png" && generated.Conversion==ConversionType.Compress && generated.Arguments=="new-crop","Stale photo callback replaced the latest TDLib photo input or its crop state was dropped");
  Check(vm.Preview!=null && vm.Preview.SourcePath=="new.png" && vm.Preview.StateMarker=="new-crop","Preview did not reflect the latest selected photo and edited crop");
  Check(!vm.CanEditPhotoNow(new StorageMedia(new StorageFile("document.txt"),new BitmapEditState("unsupported"))),"Non-photo media was accepted as a channel avatar");
  var currentPhoto=vm.InputPhoto;var failedSelection=new StoragePhoto(new StorageFile("bad.png"){FailPreview=true},new BitmapEditState("failed-crop"));await vm.SelectPhoto(failedSelection);
  Check(Object.ReferenceEquals(vm.InputPhoto,currentPhoto) && vm.CanCreateNow(),"Failed photo preview replaced the last valid avatar or left creation disabled");
  Check(vm.CanCreateNow(),"Photo completion did not restore create availability");

  var createWait=new TaskCompletionSource<BaseObject>();var photoWait=new TaskCompletionSource<BaseObject>();
  service.Respond = request => request is CreateNewSupergroupChat ? createWait.Task : request is SetChatPhoto ? photoWait.Task : Task.FromResult<BaseObject>(new Error("unexpected request"));
  var createTask=vm.Create();await vm.Create();
  Check(service.CreateCalls==1,"Duplicate Create callback sent more than one create request");
  createWait.SetResult(new Chat(501));
  Check(System.Threading.SpinWait.SpinUntil(()=>service.PhotoCalls==1,5000),"Successful create did not apply the prepared photo");
  await vm.Create();
  Check(service.CreateCalls==1 && service.PhotoCalls==1,"Repeated create/photo callback duplicated a server request");
  var photoRequest=service.Requests[1] as SetChatPhoto;
  Check(photoRequest!=null && photoRequest.ChatId==501 && Object.ReferenceEquals(photoRequest.Photo,vm.InputPhoto),"SetChatPhoto did not receive the selected TDLib photo for the created chat");
  photoWait.SetResult(new Ok());await createTask;
  Check(vm.DidCreate && vm.NavigationService.NavigateCalls==1 && vm.NavigationService.Target==typeof(ChannelCreateStep2Page) && vm.NavigationService.Parameter==501 && vm.NavigationService.RemoveCalls==2,"Successful creation did not navigate exactly once after photo completion");

  var errorService=new MockProtoService{Respond=request=>Task.FromResult<BaseObject>(new Error("CHANNELS_TOO_MUCH"))};
  var errorVm=new ChannelCreatePhotoHarness(errorService);await errorVm.Create();
  Check(errorService.CreateCalls==1 && errorService.PhotoCalls==0 && errorVm.NavigationService.NavigateCalls==0 && !errorVm.DidCreate,"Create Error navigated, applied a photo, or marked a channel created");
  Check(AlertsService.Errors.Count>0 && AlertsService.Errors[AlertsService.Errors.Count-1]=="CHANNELS_TOO_MUCH|True" && errorVm.CanCreateNow(),"Create Error was not surfaced or retry state was not restored");

  var exceptionService=new MockProtoService{Respond=request=>Task.FromException<BaseObject>(new Exception("transport failure"))};
  var exceptionVm=new ChannelCreatePhotoHarness(exceptionService);await exceptionVm.Create();
  Check(exceptionVm.NavigationService.NavigateCalls==0 && !exceptionVm.DidCreate && exceptionVm.CanCreateNow(),"Create exception navigated or left duplicate guard stuck");

  var photoErrorService=new MockProtoService{Respond=request=>request is CreateNewSupergroupChat ? Task.FromResult<BaseObject>(new Chat(502)) : Task.FromResult<BaseObject>(new Error("PHOTO_REJECTED"))};
  var photoErrorVm=new ChannelCreatePhotoHarness(photoErrorService);await photoErrorVm.SelectPhoto(new StoragePhoto(new StorageFile("valid.jpg"),new BitmapEditState("crop")));await photoErrorVm.Create();
  Check(photoErrorService.CreateCalls==1 && photoErrorService.PhotoCalls==1 && photoErrorVm.NavigationService.NavigateCalls==1,"Photo Error falsely erased a successfully created channel or retried photo application");

  var photoExceptionService=new MockProtoService{Respond=request=>request is CreateNewSupergroupChat ? Task.FromResult<BaseObject>(new Chat(503)) : Task.FromException<BaseObject>(new Exception("photo upload failure"))};
  var photoExceptionVm=new ChannelCreatePhotoHarness(photoExceptionService);await photoExceptionVm.SelectPhoto(new StoragePhoto(new StorageFile("valid.jpg"),new BitmapEditState("crop")));await photoExceptionVm.Create();
  Check(photoExceptionService.CreateCalls==1 && photoExceptionService.PhotoCalls==1 && photoExceptionVm.NavigationService.NavigateCalls==1,"Photo exception navigated away from a nonexistent channel or retried creation");
 }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp
$null = [ChannelCreatePhotoRegression]::Run().GetAwaiter().GetResult()

Write-Output 'PASS: TDLib 1.8.67 static photo contract, edited crop state in preview/input, latest-selection guard, duplicate create/photo guards, create Error/exception routing, and post-create photo failure behavior verified with mocks only.'
