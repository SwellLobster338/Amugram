$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/BasicGroups/BasicGroupCreateStep1ViewModel.cs'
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
$canAdd = ExtractMethod $source 'private bool CanAdd()'
$canEditPhoto = ExtractMethod $source 'private bool CanEditPhoto(StorageMedia media)'
$raiseStates = ExtractMethod $source 'private void RaiseCommandStates()'
$create = ExtractMethod $source 'private async Task CreateBasicGroupAsync()'
$selectPhoto = ExtractMethod $source 'private async Task SelectPhotoAsync(StorageMedia media)'
$sendWrapper = ExtractMethod $source 'private async void SendExecute()'
$photoWrapper = ExtractMethod $source 'private async void EditPhotoExecute(StorageMedia media)'

Require ($source.Contains('EditPhotoCommand = new RelayCommand<StorageMedia>(EditPhotoExecute, CanEditPhoto);')) 'Edited media is not passed through the photo command.'
Require ($source.Contains('SendCommand = new RelayCommand(SendExecute, CanCreate);')) 'Create command is not gated by the production predicate.'
Require ($sendWrapper.Contains('await CreateBasicGroupAsync();')) 'Create command does not invoke the tested production flow.'
Require ($photoWrapper.Contains('await SelectPhotoAsync(media);')) 'Photo command does not invoke the tested selection flow.'
Require ($canEditPhoto.Contains('media is StoragePhoto')) 'Only supported static photo media should be accepted.'
Require ($selectPhoto.Contains('DecodePixelWidth = 128') -and $selectPhoto.Contains('DecodePixelHeight = 128')) 'The photo preview is not decoded at a bounded size.'
Require ($selectPhoto.Contains('JsonConvert.SerializeObject(media.EditState)') -and $selectPhoto.Contains('new InputChatPhotoStatic')) 'Crop/rotation state is not serialized into the TDLib generated static photo.'
Require ($create.Contains('new CreateNewBasicGroupChat(peers, _title, 0)')) 'Basic group create request changed unexpectedly.'
Require ($create.Contains('response is CreatedBasicGroupChat createdChat')) 'The TDLib 1.8.67 CreatedBasicGroupChat response is not handled.'
Require ($create.Contains('new SetChatPhoto(createdChat.ChatId, _inputPhoto)')) 'Photo is not applied to the created group ID.'
Require ($create.Contains('NavigationService.NavigateToChat(createdChat.ChatId)')) 'Successful creation does not navigate by the returned chat ID.'
Require ($create.Contains('_isCreating') -and $create.Contains('_didCreate') -and $create.Contains('_photoApplicationStarted')) 'Create and photo requests lack duplicate guards.'

$schemaPath = Join-Path $PSScriptRoot 'upstream/td_api.tl'
$schema = [IO.File]::ReadAllText((Resolve-Path $schemaPath))
Require ($schema.Contains('createNewBasicGroupChat user_ids:vector<int53> title:string message_auto_delete_time:int32 = CreatedBasicGroupChat;')) 'TDLib schema does not match the basic group create request/response contract.'
Require ($schema.Contains('createdBasicGroupChat chat_id:int53 failed_to_add_members:failedToAddMembers = CreatedBasicGroupChat;')) 'TDLib schema has no CreatedBasicGroupChat with chat_id.'
Require ($schema.Contains('inputChatPhotoStatic photo:InputFile = InputChatPhoto;')) 'TDLib schema has no static chat-photo input.'
Require ($schema.Contains('Only inputFileLocal and inputFileGenerated are allowed')) 'TDLib no longer accepts the generated photo file contract.'
Require ($schema.Contains('setChatPhoto chat_id:int53 photo:InputChatPhoto = Ok;')) 'TDLib SetChatPhoto response contract changed.'

$fixture = @'
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Amugram.Collections;
using Amugram.Common;
using Amugram.Entities;
using Amugram.Services;
using Newtonsoft.Json;
using Telegram.Td.Api;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI.Xaml.Media.Imaging;

namespace Telegram.Td.Api {
 public class BaseObject {}
 public class Function : BaseObject {}
 public class Ok : BaseObject {}
 public class Error : BaseObject { public string Message; public Error(string message){Message=message;} }
 public class ChatTypePrivate { public long UserId; public ChatTypePrivate(long userId){UserId=userId;} }
 public class Chat : BaseObject { public long Id; public object Type; public Chat(long id,long userId){Id=id;Type=new ChatTypePrivate(userId);} }
 public class CreatedBasicGroupChat : BaseObject { public long ChatId; public CreatedBasicGroupChat(long id){ChatId=id;} }
 public class InputFile {}
 public class InputFileGenerated : InputFile { public string Path,Arguments; public ConversionType Conversion; public InputFileGenerated(string path,ConversionType conversion,string arguments){Path=path;Conversion=conversion;Arguments=arguments;} }
 public class InputChatPhoto {}
 public class InputChatPhotoStatic : InputChatPhoto { public InputFile Photo; public InputChatPhotoStatic(InputFile photo){Photo=photo;} }
 public class CreateNewBasicGroupChat : Function { public long[] UserIds; public string Title; public int AutoDelete; public CreateNewBasicGroupChat(long[] userIds,string title,int autoDelete){UserIds=userIds;Title=title;AutoDelete=autoDelete;} }
 public class SetChatPhoto : Function { public long ChatId; public InputChatPhoto Photo; public SetChatPhoto(long id,InputChatPhoto photo){ChatId=id;Photo=photo;} }
}
namespace Windows.Storage.Streams {
 public interface IRandomAccessStream : IDisposable { string Path {get;} Task Ready {get;} }
 public class FakeRandomAccessStream : IRandomAccessStream { public string Path {get;private set;} public Task Ready {get;private set;} public FakeRandomAccessStream(string path,Task ready){Path=path;Ready=ready;} public void Dispose(){} }
}
namespace Windows.Storage {
 using Windows.Storage.Streams;
 public class StorageFile { public string Path; public TaskCompletionSource<bool> Gate; public bool FailOpen; public StorageFile(string path){Path=path;} public async Task<IRandomAccessStream> OpenReadAsync(){if(FailOpen)throw new Exception("preview read failed");if(Gate!=null)await Gate.Task;return new FakeRandomAccessStream(Path,Task.CompletedTask);} }
}
namespace Windows.UI.Xaml.Media.Imaging {
 using Windows.Storage.Streams;
 public enum DecodePixelType { Logical }
 public class BitmapImage { public int DecodePixelWidth,DecodePixelHeight;public DecodePixelType DecodePixelType;public string SourcePath;public async Task SetSourceAsync(IRandomAccessStream stream){await stream.Ready;SourcePath=stream.Path;} }
}
namespace Amugram.Entities {
 using Windows.Storage;
 public class BitmapEditState { public string Marker; public BitmapEditState(string marker){Marker=marker;} }
 public class StorageMedia { public StorageFile File; public BitmapEditState EditState; public StorageMedia(StorageFile file,BitmapEditState state){File=file;EditState=state;} }
 public class StoragePhoto : StorageMedia { public StoragePhoto(StorageFile file,BitmapEditState state):base(file,state){} }
 public class StorageDocument : StorageMedia { public StorageDocument(StorageFile file,BitmapEditState state):base(file,state){} }
}
namespace Amugram.Collections { public class MvxObservableCollection<T> : List<T> {} }
namespace Amugram.Common {
 public class RelayCommand { public void RaiseCanExecuteChanged(){} }
 public class RelayCommand<T> { public void RaiseCanExecuteChanged(){} }
 public static class StartupDiagnostics { public static readonly List<string> Boundaries=new List<string>();public static void Failure(Exception ex,string boundary){Boundaries.Add(boundary+":"+ex.Message);} }
 public static class StorageFileExtensions { public static Task<InputFileGenerated> ToGeneratedAsync(this StorageFile file,ConversionType conversion,string arguments){return Task.FromResult(new InputFileGenerated(file.Path,conversion,arguments));} }
}
namespace Newtonsoft.Json { using Amugram.Entities; public static class JsonConvert { public static string SerializeObject(object state){return ((BitmapEditState)state).Marker;} } }
namespace Amugram.Services {
 using Telegram.Td.Api;
 public enum ConversionType { Copy, Compress }
 public class Options { public int BasicGroupSizeMax=200; }
 public class MockCacheService { public Options Options=new Options(); }
 public class MockProtoService {
  public readonly List<Function> Requests=new List<Function>(); public Func<Function,Task<BaseObject>> Respond;
  public int CreateCalls {get{int n=0;foreach(var r in Requests)if(r is CreateNewBasicGroupChat)n++;return n;}}
  public int PhotoCalls {get{int n=0;foreach(var r in Requests)if(r is SetChatPhoto)n++;return n;}}
  public Task<BaseObject> SendAsync(Function function){Requests.Add(function);return Respond(function);}
 }
 public static class AlertsService { public static readonly List<string> Errors=new List<string>();public static void ShowAddUserAlert(object dispatcher,string error,bool channel){Errors.Add(error+"|"+channel);} }
}
namespace Amugram.Views.Popups { public static class SharePopup { public static Task<List<Telegram.Td.Api.Chat>> PickChatsAsync(string title,long[] ids){return Task.FromResult<List<Telegram.Td.Api.Chat>>(null);} } }
public class MockNavigationService {
 public int NavigateCalls,BackCalls;public long ChatId;public bool Animate;
 public void NavigateToChat(long chatId){NavigateCalls++;ChatId=chatId;}
 public void GoBackAt(int index,bool animate){BackCalls++;Animate=animate;}
}
public class BasicGroupPhotoHarness {
 public MockProtoService ProtoService;public MockCacheService CacheService=new MockCacheService();public object Dispatcher;public MockNavigationService NavigationService=new MockNavigationService();
 public MvxObservableCollection<Chat> Items=new MvxObservableCollection<Chat>();
 public RelayCommand AddCommand,SendCommand;public RelayCommand<StorageMedia> EditPhotoCommand;
 private string _title="Test group";private InputChatPhoto _inputPhoto;private int _photoSelectionVersion;private bool _isPreparingPhoto,_isCreating,_didCreate,_photoApplicationStarted;private BitmapImage _preview;
 public string Title {get{return _title;}set{_title=value;}}
 public BitmapImage Preview {get{return _preview;}private set{_preview=value;}}
 public InputChatPhoto InputPhoto {get{return _inputPhoto;}}public bool IsPreparingPhoto {get{return _isPreparingPhoto;}}
 public bool DidCreate {get{return _didCreate;}}public bool CanCreateNow(){return CanCreate();}public bool CanEditNow(StorageMedia media){return CanEditPhoto(media);}
 public BasicGroupPhotoHarness(MockProtoService service){ProtoService=service;Items.Add(new Chat(0,77));}
 public Task SelectPhoto(StorageMedia media){return SelectPhotoAsync(media);}
 public Task Create(){return CreateBasicGroupAsync();}
'@ + $canCreate + $canAdd + $canEditPhoto + $raiseStates + $create + $selectPhoto + @'
}
public static class BasicGroupCreatePhotoRegression {
 private static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 private static StoragePhoto Photo(string name,string crop){return new StoragePhoto(new StorageFile(name),new BitmapEditState(crop));}
 public static async Task Run(){
  var service=new MockProtoService();var vm=new BasicGroupPhotoHarness(service);
  Check(vm.CanCreateNow(),"Valid group title/member list should enable Create");
  Check(!vm.CanEditNow(new StorageDocument(new StorageFile("file.txt"),new BitmapEditState("none"))),"Non-photo media was accepted as a group photo");

  var oldGate=new TaskCompletionSource<bool>();var oldPhoto=new StoragePhoto(new StorageFile("old.png"){Gate=oldGate},new BitmapEditState("old-crop"));var oldTask=vm.SelectPhoto(oldPhoto);
  Check(vm.IsPreparingPhoto && !vm.CanCreateNow(),"Create was available while photo preparation was pending");
  await vm.SelectPhoto(Photo("new.png","new-crop"));oldGate.SetResult(true);await oldTask;
  var selected=vm.InputPhoto as InputChatPhotoStatic;var generated=selected==null?null:selected.Photo as InputFileGenerated;
  Check(generated!=null&&generated.Path=="new.png"&&generated.Conversion==ConversionType.Compress&&generated.Arguments=="new-crop","Stale selection replaced the latest photo or crop serialization was lost");
  Check(vm.Preview!=null&&vm.Preview.SourcePath=="new.png"&&vm.Preview.DecodePixelWidth==128&&vm.Preview.DecodePixelHeight==128,"Preview did not come from the latest selected photo at the bounded decode size");
  Check(vm.CanCreateNow(),"Photo preparation did not restore Create");
  var failedPhoto=new StoragePhoto(new StorageFile("broken.png"){FailOpen=true},new BitmapEditState("bad"));await vm.SelectPhoto(failedPhoto);
  Check(vm.CanCreateNow()&&Object.ReferenceEquals(vm.InputPhoto,selected),"Failed preview left the group stuck or discarded the previous valid photo");

  var createWait=new TaskCompletionSource<BaseObject>();var photoWait=new TaskCompletionSource<BaseObject>();
  service.Respond=request=>request is CreateNewBasicGroupChat?createWait.Task:request is SetChatPhoto?photoWait.Task:Task.FromResult<BaseObject>(new Error("unexpected"));
  var createTask=vm.Create();await vm.Create();
  Check(service.CreateCalls==1,"Duplicate Create invocation sent multiple group-creation requests");
  createWait.SetResult(new CreatedBasicGroupChat(701));
  Check(System.Threading.SpinWait.SpinUntil(()=>service.PhotoCalls==1,5000),"Successful TDLib create did not apply the selected photo");
  await vm.Create();
  Check(service.CreateCalls==1&&service.PhotoCalls==1,"Repeated create callback duplicated create/photo operations");
  var photoRequest=service.Requests[1] as SetChatPhoto;
  Check(photoRequest!=null&&photoRequest.ChatId==701&&Object.ReferenceEquals(photoRequest.Photo,vm.InputPhoto),"SetChatPhoto did not use CreatedBasicGroupChat.ChatId and selected input");
  photoWait.SetResult(new Ok());await createTask;
  Check(vm.DidCreate&&vm.NavigationService.NavigateCalls==1&&vm.NavigationService.ChatId==701&&vm.NavigationService.BackCalls==1&&!vm.NavigationService.Animate,"Successful creation did not navigate/back exactly once by returned chat ID");

  var errorService=new MockProtoService{Respond=request=>Task.FromResult<BaseObject>(new Error("CREATE_REJECTED"))};
  var errorVm=new BasicGroupPhotoHarness(errorService);await errorVm.Create();
  Check(errorService.CreateCalls==1&&errorVm.NavigationService.NavigateCalls==0&&!errorVm.DidCreate&&errorVm.CanCreateNow(),"Create Error navigated or left retries disabled");
  Check(AlertsService.Errors.Count>0&&AlertsService.Errors[AlertsService.Errors.Count-1]=="CREATE_REJECTED|False","Existing add-user error alert was not preserved");

  var exceptionService=new MockProtoService{Respond=request=>Task.FromException<BaseObject>(new Exception("transport"))};
  var exceptionVm=new BasicGroupPhotoHarness(exceptionService);await exceptionVm.Create();
  Check(exceptionVm.NavigationService.NavigateCalls==0&&!exceptionVm.DidCreate&&exceptionVm.CanCreateNow(),"Create exception navigated or left duplicate guard stuck");

  var staleResponseService=new MockProtoService{Respond=request=>Task.FromResult<BaseObject>(new Chat(702,77))};
  var staleResponseVm=new BasicGroupPhotoHarness(staleResponseService);await staleResponseVm.Create();
  Check(staleResponseVm.NavigationService.NavigateCalls==0&&!staleResponseVm.DidCreate,"A stale/wrong Chat response was accepted instead of TDLib CreatedBasicGroupChat");

  var photoErrorService=new MockProtoService{Respond=request=>request is CreateNewBasicGroupChat?Task.FromResult<BaseObject>(new CreatedBasicGroupChat(703)):Task.FromResult<BaseObject>(new Error("PHOTO_REJECTED"))};
  var photoErrorVm=new BasicGroupPhotoHarness(photoErrorService);await photoErrorVm.SelectPhoto(Photo("photo.png","crop"));await photoErrorVm.Create();
  Check(photoErrorService.CreateCalls==1&&photoErrorService.PhotoCalls==1&&photoErrorVm.NavigationService.NavigateCalls==1,"Photo rejection incorrectly blocked navigation to the created group");

  var photoExceptionService=new MockProtoService{Respond=request=>request is CreateNewBasicGroupChat?Task.FromResult<BaseObject>(new CreatedBasicGroupChat(704)):Task.FromException<BaseObject>(new Exception("photo upload"))};
  var photoExceptionVm=new BasicGroupPhotoHarness(photoExceptionService);await photoExceptionVm.SelectPhoto(Photo("photo.png","crop"));await photoExceptionVm.Create();
  Check(photoExceptionService.CreateCalls==1&&photoExceptionService.PhotoCalls==1&&photoExceptionVm.NavigationService.NavigateCalls==1,"Photo transport failure duplicated group creation or blocked navigation to the created group");
 }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp
$null = [BasicGroupCreatePhotoRegression]::Run().GetAwaiter().GetResult()

Write-Output 'PASS: TDLib 1.8.67 CreatedBasicGroupChat contract, bounded preview, edited static-photo crop serialization, stale selection, duplicate guards, failure recovery, and navigation were verified with mocks only.'
