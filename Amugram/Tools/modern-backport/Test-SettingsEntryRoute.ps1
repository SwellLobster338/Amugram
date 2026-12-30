$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-MethodBody([string]$source, [string]$signature, [string]$label) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    Require ($start -ge 0) "Missing $label method signature."

    $open = $source.IndexOf('{', $start)
    Require ($open -ge 0) "Missing opening brace for $label."

    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($open, $i - $open + 1) }
        }
    }

    throw "Unclosed method body for $label."
}

$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    $directProject = Join-Path $cursor 'Amugram.csproj'
    $nestedProject = Join-Path $cursor 'Amugram/Amugram.csproj'
    if (Test-Path -LiteralPath $directProject) {
        $appRoot = $cursor
    }
    elseif (Test-Path -LiteralPath $nestedProject) {
        $appRoot = Join-Path $cursor 'Amugram'
    }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
Require ($null -ne $appRoot) 'Could not locate the Amugram app project by walking upward from the test script.'
$rootXamlPath = Join-Path $appRoot 'Views/Host/RootPage.xaml'
$rootCodePath = Join-Path $appRoot 'Views/Host/RootPage.xaml.cs'
$mainXamlPath = Join-Path $appRoot 'Views/MainPage.xaml'
$mainCodePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$settingsXamlPath = Join-Path $appRoot 'Views/SettingsPage.xaml'
$settingsCodePath = Join-Path $appRoot 'Views/SettingsPage.xaml.cs'
$appearanceXamlPath = Join-Path $appRoot 'Views/Settings/SettingsAppearancePage.xaml'
$appearanceCodePath = Join-Path $appRoot 'Views/Settings/SettingsAppearancePage.xaml.cs'
$hostCodePath = Join-Path $appRoot 'Controls/NavigationView.cs'
$masterDetailPath = Join-Path $appRoot 'Controls/MasterDetailView.cs'
$genericPath = Join-Path $appRoot 'Themes/Generic.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

foreach ($path in @($rootXamlPath, $rootCodePath, $mainXamlPath, $mainCodePath, $settingsXamlPath, $settingsCodePath, $appearanceXamlPath, $appearanceCodePath, $hostCodePath, $masterDetailPath, $genericPath, $projectPath)) {
    Require (Test-Path -LiteralPath $path) "Missing settings-entry route source: $path"
}

$rootXaml = [IO.File]::ReadAllText((Resolve-Path $rootXamlPath))
$rootCode = [IO.File]::ReadAllText((Resolve-Path $rootCodePath))
$mainXaml = [IO.File]::ReadAllText((Resolve-Path $mainXamlPath))
$mainCode = [IO.File]::ReadAllText((Resolve-Path $mainCodePath))
$settingsXaml = [IO.File]::ReadAllText((Resolve-Path $settingsXamlPath))
$settingsCode = [IO.File]::ReadAllText((Resolve-Path $settingsCodePath))
$appearanceXaml = [IO.File]::ReadAllText((Resolve-Path $appearanceXamlPath))
$appearanceCode = [IO.File]::ReadAllText((Resolve-Path $appearanceCodePath))
$hostCode = [IO.File]::ReadAllText((Resolve-Path $hostCodePath))
$masterDetail = [IO.File]::ReadAllText((Resolve-Path $masterDetailPath))
$generic = [IO.File]::ReadAllText((Resolve-Path $genericPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))

foreach ($path in @($rootXamlPath, $mainXamlPath, $settingsXamlPath, $appearanceXamlPath)) {
    try { [xml]$document = [IO.File]::ReadAllText((Resolve-Path $path)) }
    catch { throw "Invalid XAML/XML in '$path': $_" }
}

# Reproducible Lumia 640 route: signed-in Chats list → top-left hamburger →
# Settings item. Settings hub row → Appearance → touch Back returns to hub;
# the root Back affordance returns from the Settings section to Chats.
Require ($generic.Contains('AutomationProperties.Name="{CustomResource AccDescrOpenMenu}"') -and
    $generic.Contains('x:Name="TogglePaneButton"')) 'The root hamburger is missing its accessible touch target.'
Require ($rootXaml.Contains('<controls:NavigationView.PaneFooter>') -and
    $rootXaml.Contains('x:Name="NavigationViewList"') -and
    $rootXaml.Contains('IsItemClickEnabled="True"') -and
    $rootXaml.Contains('ItemClick="OnItemClick"')) 'The root navigation list is not configured for touch item clicks.'
Require ($rootCode.Contains('RootDestination.Settings,') -and
    $rootCode.Contains('NavigationViewList.ItemsSource = _navigationViewItems;')) 'The Settings destination is missing from the root navigation collection.'

$onItemClick = Get-MethodBody $rootCode 'private void OnItemClick(object sender, ItemClickEventArgs e)' 'RootPage.OnItemClick'
Require ($onItemClick.Contains('content.NavigationView_ItemClick(destination);') -and
    $onItemClick.Contains('Navigation.IsPaneOpen = false;')) 'Tapping a root destination must dispatch to MainPage and close the pane.'
Require ($rootCode.Contains('case RootDestination.Settings:') -and
    $rootCode.Contains('content.Text = Strings.Resources.Settings;') -and
    $rootCode.Contains('content.Glyph = "\uE115";')) 'The Settings item is not populated with its localized caption and icon.'

$route = Get-MethodBody $mainCode 'public async void NavigationView_ItemClick(RootDestination destination)' 'MainPage.NavigationView_ItemClick'
$preparePager = $route.IndexOf('if (!_folderPagerInitialized) RebuildFolderPager();', [StringComparison]::Ordinal)
$materialize = $route.IndexOf('EnsureSettingsView();', [StringComparison]::Ordinal)
$selectSettings = $route.IndexOf('SelectedRootTab = 3;', [StringComparison]::Ordinal)
Require ($preparePager -ge 0 -and $materialize -gt $preparePager -and $selectSettings -gt $materialize) 'Settings entry must initialize the mobile pager and materialize its view before selecting the section.'

$ensureSettings = Get-MethodBody $mainCode 'private SettingsPage EnsureSettingsView()' 'MainPage.EnsureSettingsView'
Require ($ensureSettings.Contains('var view = new SettingsPage();') -and
    $ensureSettings.Contains('view.Attach(ViewModel.Settings);') -and
    $ensureSettings.Contains('view.MasterDetail = MasterDetail;') -and
    $ensureSettings.Contains('SettingsHost.Content = view;')) 'The root Settings page is not attached to its existing view model/navigation host.'
Require ($mainXaml.Contains('<PivotItem Header="{CustomResource Settings}">') -and
    $mainXaml.Contains('x:Name="FolderPager"') -and
    $mainXaml.Contains('SelectionChanged="FolderPager_SelectionChanged"') -and
    $mainXaml.Contains('x:Name="SettingsHost"')) 'The Settings section is not connected to the mobile root pager and visible host.'
Require ($mainCode.Contains('private void Pivot_SelectionChanged(object sender, SelectionChangedEventArgs e)') -and
    $mainCode.Contains('EnsureSettingsView();') -and
    $mainCode.Contains('Root?.SetSelectedIndex(RootDestination.Settings);')) 'Direct section selection and root navigation selection have diverged.'

Require ($hostCode.Contains('TogglePaneButton.Click += Toggle_Click;') -and
    $hostCode.Contains('IsPaneOpen = !IsPaneOpen;')) 'Root hamburger no longer opens/closes the phone navigation pane.'
Require ($generic.Contains('<Grid x:Name="LayoutRoot" Height="56" Background="{TemplateBinding Background}"')) 'Root navigation row lost its 56px full-row mobile hit target.'

$settingsAppearance = Get-MethodBody $settingsCode 'private void Appearance_Click(object sender, RoutedEventArgs e)' 'SettingsPage.Appearance_Click'
Require ($settingsAppearance.Contains('MasterDetail.NavigationService.Navigate(typeof(SettingsAppearancePage));')) 'The landing page Appearance route no longer navigates through the host frame.'
Require ($settingsXaml.Contains('Click="Appearance_Click"')) 'The Settings landing Appearance row is not clickable.'
Require ($settingsXaml.Contains('Click="Devices_Click"') -and $settingsCode.Contains('Navigate(typeof(SettingsSessionsPage))')) 'The Settings landing Devices row is not connected to its existing page route.'
Require ($settingsAppearance.Contains('MasterDetail.NavigationService.GoBackAt(0, false);')) 'The hosted settings child page Back-stack cleanup changed.'
Require ($mainCode.Contains('public class HostedPage : Page') -and
    $appearanceCode.Contains('class SettingsAppearancePage : HostedPage') -and
    $appearanceXaml.Contains('<local:HostedPage')) 'The Settings hub child page no longer uses the shared HostedPage host.'
Require ($masterDetail.Contains('if (CanGoBack') -and
    $masterDetail.Contains('DetailFrame.GoBack();') -and
    $masterDetail.Contains('args.Handled = true;')) 'Native Back no longer returns from a hosted Settings child page to the Settings hub.'
Require ($project.Contains('<Page Include="Views\Host\RootPage.xaml">') -and
    $project.Contains('<Page Include="Views\MainPage.xaml">') -and
    $project.Contains('<Page Include="Views\SettingsPage.xaml">')) 'Root, mobile main page, or Settings hub XAML is missing from the app project registration.'
Require ($mainXaml.Contains('Click="BackButton_Click"') -and
    $mainCode.Contains('else if (SelectedRootTab > 0)') -and
    $mainCode.Contains('SelectedRootTab = 0;')) 'The mobile Back affordance no longer returns from Settings to Chats.'
Require ($rootCode.Contains('StartupOverlay.Visibility = Visibility.Collapsed;')) 'The startup overlay is no longer removed when root content becomes ready.'

Write-Output 'PASS: root hamburger → Settings destination → mobile pager/materialized SettingsPage → hosted settings route → Back path; source-only, no build/install/account changes.'
