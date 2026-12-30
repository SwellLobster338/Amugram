$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$rootPath = Join-Path $app 'Views/Host/RootPage.xaml.cs'
$navigationPath = Join-Path $app 'Common/TLRootNavigationService.cs'
$mainPath = Join-Path $app 'Views/MainPage.xaml.cs'
$root = [IO.File]::ReadAllText((Resolve-Path $rootPath))
$navigation = [IO.File]::ReadAllText((Resolve-Path $navigationPath))
$main = [IO.File]::ReadAllText((Resolve-Path $mainPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

Require ($root.Contains('mainPage.OnAuthorizationReady()') -and
    $root.Contains('if (!IsAuthorizationResolved(authorizationState)) return;') -and
    $root.IndexOf('if (!IsAuthorizationResolved(authorizationState)) return;') -lt $root.IndexOf('StartupOverlay.Visibility = Visibility.Collapsed')) `
    'Prewarmed content must remain covered until the current session reaches an explicit authorization result.'
Require ($root.Contains('return state is AuthorizationStateReady') -and
    $root.Contains('|| state is AuthorizationStateWaitPhoneNumber') -and
    $root.Contains('|| state is AuthorizationStateWaitCode') -and
    -not $root.Substring($root.IndexOf('private static bool IsAuthorizationResolved')).Split('}', 2)[0].Contains('AuthorizationStateWaitTdlibParameters')) `
    'The overlay must stay up while TDLib parameters are unresolved and clear for authorized or sign-in states.'
Require (-not $root.Contains('TryPrewarmMainPage') -and
    -not $navigation.Contains('TryPrewarmMainPage') -and
    $navigation.Contains('case AuthorizationStateReady ready:') -and
    $navigation.Contains('if (!(Frame.Content is MainPage)) Navigate(typeof(MainPage));') -and
    -not $navigation.Contains('case AuthorizationStateWaitTdlibParameters')) `
    'MainPage must not parse during unresolved TDLib setup; Ready must navigate to it after authorization.'
Require ($main.Contains('if (_unloaded || _authorizedStartupWorkInitialized') -and
    $main.Contains('ViewModel?.ProtoService?.GetAuthorizationState() is AuthorizationStateReady') -and
    $main.Contains('ScheduleAdjacentFolderPrefetch();') -and
    $main.Contains('QueuePlaybackInitialization();')) `
    'Network-backed first-load work must only run after authorization is Ready.'
Require ($main.Contains('StartupDiagnostics.Stage("Main.navigatedTo.listAttached");') -and
    $main.IndexOf('Initialize();' + [Environment]::NewLine + '            RebuildFolderPager();') -ge 0) `
    'The active folder and chat source must be attached during navigation so the first layout pass can realize rows.'
Require ($main.Contains('ActiveStories.Count == 0') -and
    $main.Contains('&& ViewModel?.ProtoService?.GetAuthorizationState() is AuthorizationStateReady')) `
    'The Stories request must not run while a prewarmed page is covered by the startup overlay.'

'PASS: the main page is deferred until TDLib authorization resolves; startup requests and account identity remain gated by Ready.'
