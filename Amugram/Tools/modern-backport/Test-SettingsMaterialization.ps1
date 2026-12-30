$ErrorActionPreference='Stop'
function Extract([string]$file,[string]$signature){
 $source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot $file));$start=$source.IndexOf($signature);if($start-lt 0){throw $signature}
 $open=$source.IndexOf('{',$start);$depth=1;$end=$open+1
 while($depth){if($source[$end]-eq'{'){$depth++};if($source[$end]-eq'}'){$depth--};$end++}
 $source.Substring($start,$end-$start)
}
$ensure=Extract '../../Amugram/Views/MainPage.xaml.cs' 'private SettingsPage EnsureSettingsView()'
$attach=Extract '../../Amugram/Views/SettingsPage.xaml.cs' 'public void Attach(SettingsViewModel model)'
$navigation=Extract '../../Amugram/Views/SettingsPage.xaml.cs' 'private void ApplyNavigationService()'
$property=Extract '../../Amugram/Views/SettingsPage.xaml.cs' 'public MasterDetailView MasterDetail'
$ensure=$ensure -replace 'nameof\([^)]*\)','"IsSettingsTabLoaded"'
$ensure=$ensure.Replace('_ = ViewModel.Settings.RefreshAccountAsync();','ViewModel.Settings.RefreshAccountAsync();')
# PowerShell's legacy Add-Type compiler lacks the null-conditional syntax used by
# the production members. Keep the behavioral probe compatible with that compiler.
$attach=$attach.Replace('Bindings?.Update();','if (Bindings != null) Bindings.Update();')
$navigation=$navigation.Replace('_masterDetail?.NavigationService','(_masterDetail == null ? null : _masterDetail.NavigationService)')
$attach=$attach -replace 'nameof\([^)]*\)','"model"'
$navigation=$navigation -replace 'nameof\([^)]*\)','"navigation"'
$stub=@'
using System;using System.Threading.Tasks;using System.ComponentModel;
class BindingsStub{public int Updates;public void Update(){Updates++;}}
class SettingsViewModel{public object Delegate,NavigationService;public int Reads;public event PropertyChangedEventHandler PropertyChanged{add{}remove{}}public Task RefreshAccountAsync(){Reads++;return Task.CompletedTask;}}
class MasterDetailView{public object NavigationService=new object();}
class MainModel{public SettingsViewModel Settings=new SettingsViewModel();}
class Host{public object Content;}
static class StartupDiagnostics{public static void Stage(string stage){}public static void Failure(Exception ex,string boundary){}}
class SettingsPage{
 public static Action DuringConstruction;public static bool FailNext;public static int Created;
 public object DataContext;public SettingsViewModel ViewModel{get{return DataContext as SettingsViewModel;}}private MasterDetailView _masterDetail;
 public BindingsStub Bindings=new BindingsStub();public bool Constructed;
 public SettingsPage(){Created++;MasterDetail=null;if(DuringConstruction!=null)DuringConstruction.Invoke();if(FailNext){FailNext=false;throw new InvalidOperationException("mock initialization failure");}DataContext=new SettingsViewModel();Constructed=true;}
 private void ViewModel_PropertyChanged(object sender,PropertyChangedEventArgs e){}private void SyncProfileAccentColorButton(){}
 __ATTACH__ __NAVIGATION__ __PROPERTY__
}
public class Probe{
 private SettingsPage SettingsView;private bool _settingsMaterializing;private Host SettingsHost=new Host();private MainModel ViewModel=new MainModel();private MasterDetailView MasterDetail=new MasterDetailView();
 private bool _settingsTabLoaded;public void NotifyPropertyChanged(string name){}
 __ENSURE__
 static void Check(bool ok,string text){if(!ok)throw new Exception(text);}
 public static string Run(){
  var h=new Probe();SettingsPage.DuringConstruction=()=>Check(h.EnsureSettingsView()==null,"reentrant construction returned an unfinished page");
  var page=h.EnsureSettingsView();Check(SettingsPage.Created==1&&page.Constructed,"duplicate/incomplete construction");Check(h._settingsTabLoaded,"settings tab was not enabled before materializing its host");
  Check(ReferenceEquals(page.ViewModel,h.ViewModel.Settings)&&ReferenceEquals(page.ViewModel.Delegate,page),"account not attached");
  Check(ReferenceEquals(page.ViewModel.NavigationService,h.MasterDetail.NavigationService)&&ReferenceEquals(h.SettingsHost.Content,page),"navigation/host not attached");
  Check(ReferenceEquals(h.EnsureSettingsView(),page)&&h.ViewModel.Settings.Reads==1,"second open rebuilt or refreshed page");
  SettingsPage.DuringConstruction=null;var retry=new Probe();SettingsPage.FailNext=true;try{retry.EnsureSettingsView();throw new Exception("expected failure");}catch(InvalidOperationException){}
  Check(!retry._settingsMaterializing&&retry.SettingsView==null,"failed construction poisoned retry");Check(retry.EnsureSettingsView()!=null,"retry failed");
  page.MasterDetail=null;Check(page.ViewModel!=null,"null host removed model");
  return "PASS: actual settings materializer constructs once, attaches account/navigation after initialization, survives reentrancy and retries after failure. Early/null navigation assignments do not dereference a missing model.";
 }
}
'@
$code=$stub.Replace('__ATTACH__',$attach).Replace('__NAVIGATION__',$navigation).Replace('__PROPERTY__',$property).Replace('__ENSURE__',$ensure)
Add-Type -TypeDefinition $code
[Probe]::Run()
$xaml=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))
if($xaml -match '<local:SettingsPage\b' -or $xaml -notmatch 'x:Name="SettingsHost"'){throw 'Settings still created through the deferred XAML loader'}
if($xaml -notmatch '<Grid x:Name="SettingsTabContent" x:Load="\{x:Bind IsSettingsTabLoaded, Mode=OneWay\}"'){throw 'Settings tab subtree is no longer deferred until the tab is selected'}
if($xaml -notmatch '<ListView x:Name="SettingsResults"[\s\S]*?ItemsSource="\{x:Bind ViewModel\.Settings\.Results\}"'){throw 'Deferred Settings results list binding was removed'}
