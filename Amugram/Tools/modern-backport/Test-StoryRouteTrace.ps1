$ErrorActionPreference = 'Stop'
$repo = Resolve-Path (Join-Path $PSScriptRoot '../..')
$diagnostics = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Common/StartupDiagnostics.cs'))
$profile = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Views/ProfilePage.Modern.cs'))
$popup = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Views/Popups/ModernFeaturePopup.cs'))
$page = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Views/ModernFeaturePage.cs'))
$navigation = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Navigation/Services/NavigationService.cs'))
$frame = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Navigation/Services/FrameFacade.cs'))
$project = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Amugram.csproj'))
$pageXaml = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Views/ModernFeaturePage.xaml'))
$albums = [IO.File]::ReadAllText((Join-Path $repo 'Amugram/Views/Popups/StoryProfilePopup.cs'))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

Require ($diagnostics.Contains('public static void WriteImmediate(') -and $diagnostics.Contains('File.AppendAllText(_path')) 'Critical route trace must persist synchronously.'
foreach ($marker in @('profile.stories.construct.begin','profile.stories.construct.complete','profile.stories.show.begin','profile.stories.show.complete')) {
    Require ($profile.Contains('WriteImmediate("' + $marker + '"')) "Missing synchronous trace marker: $marker"
}
Require ($popup.Contains('if (this is StoryAlbumsPopup) Amugram.Common.MediaTrace.WriteImmediate("feature.show.begin"')) 'The shared feature presenter must mark the story route entry.'
Require ($popup.Contains('if (this is StoryAlbumsPopup) Amugram.Common.MediaTrace.WriteImmediate("feature.activate.begin"')) 'The shared feature presenter must mark story activation.'
foreach ($marker in @('feature.page.navigate.begin','feature.page.navigation-service.begin','feature.page.navigation-service.returned','feature.page.navigate.returned','feature.page.navigating.sync','feature.page.activate.call','feature.page.activated.sync','feature.page.ctor.begin','feature.page.ctor.xaml-ready','feature.page.ctor.header-ready','feature.page.ctor.complete')) {
    Require ($page.Contains('WriteImmediate("' + $marker + '"')) "Missing synchronous trace marker: $marker"
}
Require ($navigation.Contains('feature.navigation-service.begin') -and $navigation.Contains('feature.navigation-service.frame.returned')) 'The navigation-service boundary must be traced.'
Require ($frame.Contains('feature.frame.navigate.begin') -and $frame.Contains('feature.frame.navigate.returned')) 'The XAML Frame.Navigate boundary must be traced.'
Require ($pageXaml.Contains('x:Class="Amugram.Views.ModernFeaturePage"') -and $pageXaml.Contains('<Grid />')) 'The feature host must be registered as a XAML-instantiable page.'
Require ($project.Contains('<Page Include="Views\ModernFeaturePage.xaml">')) 'The feature host XAML must be compiled into the app type map.'
Require ($albums.Contains('WriteImmediate("stories.albums.load.begin"')) 'Album request start must survive an abrupt process exit.'
Write-Output 'PASS: story profile route checkpoints are synchronously persisted and distinguish construction, navigation, activation and album loading.'
