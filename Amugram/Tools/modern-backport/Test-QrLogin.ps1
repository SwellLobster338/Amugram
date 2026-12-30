$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$vm = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\ViewModels\SignIn\SignInViewModel.cs")
$navStart = $vm.IndexOf('        public override Task OnNavigatedToAsync')
$navEnd = $vm.IndexOf('        private void GotUserCountry', $navStart)
$switchStart = $vm.IndexOf('        public bool PreferPhone')
$switchEnd = $vm.IndexOf('        public RelayCommand SendCommand', $switchStart)
$guardStart = $vm.IndexOf('        private static bool IsPhoneNumberAuthenticationState', $switchEnd)
$guardEnd = $vm.IndexOf('        private async void SendExecute', $guardStart)
$methods = $vm.Substring($navStart,$navEnd-$navStart) + $vm.Substring($switchStart,$switchEnd-$switchStart) + $vm.Substring($guardStart,$guardEnd-$guardStart)
$stubs = [IO.File]::ReadAllText("$PSScriptRoot\QrTestStubs.cs.txt")
$wrapper = 'public class QrVm:QrBase {public QrProto ProtoService=new QrProto();public QrDelegate Delegate=new QrDelegate();public QrCmd SendCommand=new QrCmd();public string Token;public bool IsLoading;public object SelectedCountry;public string PhoneNumber;private bool _countryCodeRequested;private int _signInViewGeneration { get { return 0; } } private void GotUserCountry(string s){}private void WatchTdlibInitializationFailure(int generation){}public void Switch(){SwitchExecute();}' + $methods + '}'
Add-Type -TypeDefinition ('using Telegram.Td.Api; using Windows.UI.Xaml.Navigation;' + $stubs + $wrapper) -CompilerOptions '/langversion:7.3'
[QrTests]::Run()
[xml]$xaml = Get-Content "$repoRoot\Amugram\Amugram\Views\SignIn\SignInPage.xaml" -Raw
$qr = $xaml.SelectSingleNode('//*[local-name()="QrCode"]')
if ($qr.Foreground -ne 'Black' -or $qr.Background -ne 'White') { throw 'QR contrast is not fixed across themes' }

