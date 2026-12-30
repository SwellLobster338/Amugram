$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsThemePage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Settings/SettingsThemePage.xaml.cs'
$appearanceCodePath = Join-Path $appRoot 'Views/Settings/SettingsAppearancePage.xaml.cs'
$themesXamlPath = Join-Path $appRoot 'Views/Settings/SettingsThemesPage.xaml'
$themesCodePath = Join-Path $appRoot 'Views/Settings/SettingsThemesPage.xaml.cs'
$themesViewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsThemesViewModel.cs'
$rootXamlPath = Join-Path $appRoot 'Views/Host/RootPage.xaml'
$rootCodePath = Join-Path $appRoot 'Views/Host/RootPage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

function Assert-True([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Assert-Equal([string]$actual, [string]$expected, [string]$message) {
    if ($actual -cne $expected) { throw "$message Expected '$expected'; got '$actual'." }
}

function Get-ReswValue([string]$path, [string]$key) {
    [xml]$resources = Get-Content -Raw -LiteralPath $path
    $nodes = @($resources.root.data | Where-Object { $_.name -ceq $key })
    Assert-True ($nodes.Count -eq 1) "Expected one resource '$key' in $path."
    $value = [string]$nodes[0].value
    Assert-True (-not [string]::IsNullOrWhiteSpace($value)) "Resource '$key' is empty in $path."
    return $value
}

$xaml = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($pageCodePath)
$appearanceCode = [IO.File]::ReadAllText($appearanceCodePath)
$themesXaml = [IO.File]::ReadAllText($themesXamlPath)
$themesCode = [IO.File]::ReadAllText($themesCodePath)
$themesViewModel = [IO.File]::ReadAllText($themesViewModelPath)
$rootXaml = [IO.File]::ReadAllText($rootXamlPath)
$rootCode = [IO.File]::ReadAllText($rootCodePath)
$project = [IO.File]::ReadAllText($projectPath)
$tokens = [IO.File]::ReadAllText($tokensPath)

$document = [System.Xml.XmlDocument]::new()
$document.Load($pagePath)

Assert-True ($xaml.Contains('x:Class="Amugram.Views.Settings.SettingsThemePage"')) 'Theme editor page class identity changed.'
Assert-True ($project.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'Minimum Windows version is no longer 15063.'
Assert-True ([regex]::Matches($project, '<Page Include="Views\\Settings\\SettingsThemePage\.xaml"').Count -eq 1) 'Theme editor page is not registered exactly once.'
Assert-True ($project.Contains('<PRIResource Include="Strings\ru\Resources.resw">') -and $project.Contains('<PRIResource Include="Strings\en\Resources.resw">')) 'RU/EN theme editor resources are not included in the app package.'

# Verify the real entry point: Settings > Appearance > Themes > custom theme edit.
Assert-True ($appearanceCode.Contains('Frame.Navigate(typeof(SettingsThemesPage));')) 'Appearance page no longer routes to the themes list.'
Assert-True ($themesCode.Contains('flyout.CreateFlyoutItem(ViewModel.ThemeEditCommand, theme, Strings.Resources.Edit')) 'Custom-theme context menu no longer exposes Edit.'
Assert-True ($themesViewModel.Contains('await SetThemeAsync(theme);') -and $themesViewModel.Contains('root.ShowEditor(theme);')) 'Selecting Edit no longer activates the theme and opens its editor.'
Assert-True ($rootXaml.Contains('<settings:SettingsThemePage x:Name="ThemePage" x:Load="False" Width="320" Grid.Row="1"/>')) 'The live editor host entry or its 320px width changed.'
$showEditor = $rootCode.Substring($rootCode.IndexOf('public void ShowEditor(ThemeCustomInfo theme)', [StringComparison]::Ordinal))
Assert-True ($showEditor.Contains('FindName("ThemePage")') -and $showEditor.Contains('ThemePage.Load(theme)')) 'RootPage no longer materializes and loads the editor page.'
Assert-True ($showEditor.Contains('new Size(size.Width + 320, size.Height)')) 'Theme editor host resize contract changed.'
Assert-True ($rootCode.Contains('UnloadObject(ThemePage);')) 'Theme editor Done/Back no longer unloads the hosted page.'
Assert-True ($xaml.Contains('x:Name="ThemePage"') -eq $false) 'Theme page XAML incorrectly duplicates the host name.'

# Check parseable XAML and preserve the grouped virtualized theme-parts list.
$list = $document.SelectSingleNode("//*[local-name()='ListView' and @*[local-name()='Name']='List']")
Assert-True ($null -ne $list) 'Theme parts list is missing.'
Assert-Equal $list.GetAttribute('ContainerContentChanging') 'List_ContainerContentChanging' 'Theme-part recycling/template callback changed.'
Assert-Equal $list.GetAttribute('ItemClick') 'List_ItemClick' 'Theme color-picker click handler changed.'
Assert-Equal $list.GetAttribute('SelectionMode') 'None' 'Theme list selection behavior changed.'
Assert-Equal $list.GetAttribute('IsItemClickEnabled') 'True' 'Theme list color-click behavior changed.'
Assert-Equal $list.GetAttribute('ItemContainerTransitions') '{x:Null}' 'Large theme lists regained per-row entry animations.'
Assert-Equal $list.GetAttribute('ScrollViewer.VerticalScrollMode') 'Auto' 'Theme list no longer scrolls vertically.'
Assert-Equal $list.GetAttribute('ScrollViewer.IsVerticalRailEnabled') 'True' 'Theme list touch scrolling rail is missing.'
Assert-Equal $list.GetAttribute('ScrollViewer.HorizontalScrollMode') 'Disabled' 'Theme editor can overflow horizontally on a phone.'
Assert-Equal $list.GetAttribute('AutomationProperties.Name') '{CustomResource EditThemeColors}' 'Theme list accessible name changed.'
Assert-Equal $list.GetAttribute('AutomationProperties.LandmarkType') 'Main' 'Theme editor main accessibility landmark is missing.'
Assert-True ($code.Contains('collection.IsSourceGrouped = true;') -and $code.Contains('collection.ItemsPath = new PropertyPath("Values");') -and $code.Contains('List.ItemsSource = collection.View;')) 'Grouped theme-part collection binding changed.'
Assert-True ($xaml.Contains('ContainerContentChanging="List_ContainerContentChanging"')) 'Virtualized item template selection callback was removed.'
Assert-True (-not $xaml.Contains('<StackPanel x:Name="List"')) 'Theme list was replaced by a non-virtualized stack.'

# Validate mobile wrapping, touch sizing, row hierarchy and keyboard focus.
Assert-True ($xaml.Contains('<DataTemplate x:Key="ThemeBrushPartTemplate" x:DataType="themes:ThemeColorPart">')) 'Generic brush preview template is missing.'
Assert-True ([regex]::Matches($xaml, '<DataTemplate x:DataType="themes:ThemeColorPart"').Count -eq 1) 'Expected one color-entry template.'
Assert-True ([regex]::Matches($xaml, '<DataTemplate x:DataType="themes:ThemeBooleanPart"').Count -eq 1) 'Theme border toggle template is missing.'
Assert-True ($xaml.Contains('TextWrapping="Wrap"') -and $xaml.Contains('TextTrimming="None"')) 'Long theme labels/descriptions must wrap without clipping.'
Assert-True ($xaml.Contains('AutomationProperties.HelpText="{x:Bind HexValue}"')) 'Theme color swatch does not expose its current hex value to assistive technology.'
Assert-True ($xaml.Contains('AutomationProperties.Name="{x:Bind Key}"')) 'Theme color/toggle controls lost accessible names.'
Assert-True ($xaml.Contains('ScrollViewer.HorizontalScrollBarVisibility="Disabled"')) 'Horizontal theme-editor scrolling was not disabled.'
Assert-True ($xaml.Contains('MinHeight="{StaticResource AmugramMobileRowMinimum}"')) 'Theme rows no longer meet the 56px mobile touch target.'
Assert-True ($xaml.Contains('MinWidth="{StaticResource AmugramMobileTouchPreferred}"') -and $xaml.Contains('MinHeight="{StaticResource AmugramMobileTouchPreferred}"')) 'Done/rename controls lost the shared preferred touch target.'
Assert-True ($xaml.Contains('Width="32"') -and $xaml.Contains('Height="32"')) 'Generic theme swatches are still too small for touch/readability.'
Assert-True ($xaml.Contains('UseSystemFocusVisuals="True"')) 'Keyboard focus visuals were removed from the theme controls.'
Assert-True ($tokens.Contains('<x:Double x:Key="AmugramMobileRowMinimum">56</x:Double>')) 'Shared mobile row sizing is no longer 56 effective pixels.'
Assert-True ($tokens.Contains('<x:Double x:Key="AmugramMobileTouchPreferred">44</x:Double>')) 'Shared preferred touch sizing is no longer 44 effective pixels.'

# Confirm RU and EN labels, including newly localized editor groups, exist exactly once.
$localizedKeys = @(
    'EditThemeColors', 'Done', 'AccDescrMoreOptions', 'EditName', 'Save', 'Default', 'Cancel',
    'ThemeEditorSectionAccent', 'ThemeEditorSectionChats', 'ThemeEditorSectionCheckBoxes',
    'ThemeEditorSectionContent', 'ThemeEditorSectionHeader', 'ThemeEditorSectionIncomingMessages',
    'ThemeEditorSectionOutgoingMessages', 'ThemeEditorSectionRadioButtons', 'ThemeEditorSectionSwitches'
)
foreach ($language in @('ru', 'en')) {
    $resourcePath = Join-Path $appRoot "Strings/$language/Resources.resw"
    foreach ($key in $localizedKeys) {
        [void](Get-ReswValue $resourcePath $key)
    }
}
foreach ($resourceKey in $localizedKeys | Where-Object { $_.StartsWith('ThemeEditorSection', [StringComparison]::Ordinal) }) {
    Assert-True ($code.Contains("GetLocalizedSection(`"$resourceKey`")")) "Theme section title does not use localized resource '$resourceKey'."
}
Assert-True ($code.Contains('var selectedLanguage = LocaleService.Current.Language;') -and $code.Contains('context.Languages = languages;')) 'Theme section localization does not follow the in-app language with an English fallback.'
Assert-True ($code.Contains('.GetValue("Resources/" + resourceKey, context)')) 'Theme section translations no longer come from packaged local resources.'
Assert-True (-not $code.Contains('LocaleService.Current.GetString("ThemeEditorSection')) 'Theme section translations must not trigger language-pack/network lookups for local keys.'

# Keep the existing preview/apply, popup Save/Default/Cancel, and Done semantics.
Assert-True ($themesViewModel.Contains('await SetThemeAsync(theme);')) 'Theme selection no longer applies the theme before preview/edit.'
Assert-True ($code.Contains('dialog.PrimaryButtonText = Strings.Resources.Save;')) 'Color picker Save action changed.'
Assert-True ($code.Contains('dialog.SecondaryButtonText = part.IsDefault ? string.Empty : Strings.Resources.Default;')) 'Default/revert action visibility changed.'
Assert-True ($code.Contains('dialog.CloseButtonText = Strings.Resources.Cancel;')) 'Color picker Cancel action changed.'
Assert-True ($code.Contains('part.Value = picker.Color;') -and $code.Contains('part.Reset();')) 'Color save/default behavior changed.'
Assert-True ([regex]::IsMatch($code, 'else\s*\{\s*return;\s*\}', [Text.RegularExpressions.RegexOptions]::Singleline)) 'Color picker Cancel path no longer exits without applying.'
Assert-True ($code.Contains('Theme.Current.MergedDictionaries[0].MergedDictionaries.Clear();') -and $code.Contains('Theme.Current.MergedDictionaries[0].MergedDictionaries.Add(dict);')) 'Live theme preview resource application changed.'
Assert-True ($code.Contains('SerializeAsync(file, _theme)')) 'Theme edits are no longer persisted to the existing custom-theme file.'
Assert-True ($code.Contains('root.HideEditor();')) 'Done no longer closes the editor host.'
Assert-True ($xaml.Contains('Click="Done_Click"') -and $xaml.Contains('Click="Rename_Click"')) 'Done or Rename control route changed.'

# System Back exits the mobile editor after dialogs have had first refusal.
Assert-True ($xaml.Contains('Loaded="Page_Loaded"') -and $xaml.Contains('Unloaded="Page_Unloaded"')) 'Theme editor back-handler lifecycle events are missing.'
Assert-True ($code.Contains('BootStrapper.BackRequested += Page_BackRequested;') -and $code.Contains('BootStrapper.BackRequested -= Page_BackRequested;')) 'Theme editor Back handler is not attached/detached with its host lifetime.'
Assert-True ($code.Contains('foreach (var popup in VisualTreeHelper.GetOpenPopups(Window.Current))') -and $code.Contains('if (popup != null && popup.IsOpen)')) 'An active dialog may be closed behind by the theme editor Back handler.'
Assert-True ($code.Contains('root.HideEditor();') -and $code.Contains('args.Handled = true;')) 'System Back no longer returns from the live theme editor.'

'PASS: Settings > Appearance > Themes route, live 320px RootPage host, grouped virtualized list, RU/EN labels, mobile wrapping/touch/accessibility, theme preview/apply, Save/Default/Cancel, Done and Back paths verified from source. No theme was changed, and no application build or install was run.'
