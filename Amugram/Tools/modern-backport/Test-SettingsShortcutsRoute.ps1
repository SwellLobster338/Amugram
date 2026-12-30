$ErrorActionPreference = 'Stop'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$root = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$advancedXamlPath = Join-Path $root 'Views/Settings/SettingsAdvancedPage.xaml'
$advancedCodePath = Join-Path $root 'Views/Settings/SettingsAdvancedPage.xaml.cs'
$shortcutsXamlPath = Join-Path $root 'Views/Settings/SettingsShortcutsPage.xaml'
$shortcutsCodePath = Join-Path $root 'Views/Settings/SettingsShortcutsPage.xaml.cs'
$viewModelPath = Join-Path $root 'ViewModels/Settings/SettingsShortcutsViewModel.cs'
$projectPath = Join-Path $root 'Amugram.csproj'

$advancedXaml = [IO.File]::ReadAllText($advancedXamlPath)
$advancedCode = [IO.File]::ReadAllText($advancedCodePath)
$shortcutsXaml = [IO.File]::ReadAllText($shortcutsXamlPath)
$shortcutsCode = [IO.File]::ReadAllText($shortcutsCodePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)

$xml = New-Object System.Xml.XmlDocument
$xml.XmlResolver = $null
$xml.Load($advancedXamlPath)
$xml = New-Object System.Xml.XmlDocument
$xml.XmlResolver = $null
$xml.Load($shortcutsXamlPath)

Require ($advancedXaml.Contains('Content="{CustomResource KeyboardShortcuts}"') -and
    $advancedXaml.Contains('Click="Shortcuts_Click"') -and
    $advancedXaml.Contains('Glyph="&#xE765;"') -and
    $advancedXaml.Contains('MinHeight="{StaticResource AmugramMobileRowMinimum}"')) 'The mobile Advanced page must expose a touch sized, localized keyboard shortcuts route.'
Require ($advancedCode.Contains('private void Shortcuts_Click') -and
    $advancedCode.Contains('Frame.Navigate(typeof(SettingsShortcutsPage))')) 'The Advanced route must navigate to SettingsShortcutsPage.'

Require ($shortcutsXaml.Contains('Text="{CustomResource KeyboardShortcuts}"') -and
    $shortcutsXaml.Contains('ItemsSource="{x:Bind ViewModel.Items}"') -and
    $shortcutsXaml.Contains('Header="{x:Bind Key}"') -and
    $shortcutsXaml.Contains('ItemsSource="{x:Bind Shortcut.Components, Mode=OneWay}"') -and
    $shortcutsXaml.Contains('ElementPrepared="OnElementPrepared"') -and
    $shortcutsXaml.Contains('AmugramMobileRowMinimum') -and
    $shortcutsXaml.Contains('AmugramMobileCanvasBrush')) 'The shortcuts page must retain its grouped key list and use the mobile layout tokens.'
Require ($shortcutsCode.Contains('button.Content = info.Command;') -and
    $shortcutsCode.Contains('button.Command = ViewModel.EditCommand;') -and
    $shortcutsCode.Contains('button.CommandParameter = info;')) 'Shortcut rows must keep the existing command and shortcut mapping.'
Require ($viewModel.Contains('Items = new MvxObservableCollection<ShortcutList>(shortcutsService.GetShortcuts());') -and
    $viewModel.Contains('EditCommand = new RelayCommand<ShortcutInfo>(EditExecute);') -and
    $viewModel.Contains('new EditShortcutPopup(_shortcutsService, info)')) 'The existing shortcut list and edit popup flow must stay connected.'

foreach ($culture in @('en', 'ru')) {
    $resourcePath = Join-Path $root "Strings/$culture/Resources.resw"
    $resources = New-Object System.Xml.XmlDocument
    $resources.XmlResolver = $null
    $resources.Load($resourcePath)
    $node = $resources.SelectSingleNode("/root/data[@name='KeyboardShortcuts']/value")
    Require ($null -ne $node) "Missing $culture KeyboardShortcuts resource."
    $expected = if ($culture -eq 'en') { 'Keyboard shortcuts' } else { 'Сочетания клавиш' }
    Require ($node.InnerText -eq $expected) "Unexpected $culture KeyboardShortcuts translation."
}

$project = [IO.File]::ReadAllText($projectPath)
Require ($project.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'The project target must remain Windows 10 build 15063.'
Require (-not $shortcutsXaml.Contains('TextLineBounds=')) 'Avoid XAML APIs newer than the Windows 10 build 15063 target.'

'PASS: shortcuts route, bindings, mapping, mobile XAML/resources and API 15063 preflight.'
