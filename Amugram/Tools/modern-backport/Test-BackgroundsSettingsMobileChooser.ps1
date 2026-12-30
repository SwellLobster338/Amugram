$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsBackgroundsPage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Settings/SettingsBackgroundsPage.xaml.cs'
$appearancePath = Join-Path $appRoot 'Views/Settings/SettingsAppearancePage.xaml'
$appearanceCodePath = Join-Path $appRoot 'Views/Settings/SettingsAppearancePage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsBackgroundsViewModel.cs'
$backgroundPagePath = Join-Path $appRoot 'Views/BackgroundPage.xaml'
$backgroundViewModelPath = Join-Path $appRoot 'ViewModels/BackgroundViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$fluidGridPath = Join-Path $appRoot 'Common/FluidGridView.cs'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

$script:checks = 0
$xamlText = [IO.File]::ReadAllText($pagePath)
$pageCode = [IO.File]::ReadAllText($pageCodePath)
$appearance = [IO.File]::ReadAllText($appearancePath)
$appearanceCode = [IO.File]::ReadAllText($appearanceCodePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$backgroundPage = [IO.File]::ReadAllText($backgroundPagePath)
$backgroundViewModel = [IO.File]::ReadAllText($backgroundViewModelPath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$tokens = [IO.File]::ReadAllText($tokensPath)
$fluidGrid = [IO.File]::ReadAllText($fluidGridPath)
$xaml = Read-Xml $pagePath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsBackgroundsPage') 'Background chooser XAML class identity changed.'
Assert-That ($appearance.Contains('Click="Wallpaper_Click"') -and $appearanceCode.Contains('private void Wallpaper_Click') -and $appearanceCode.Contains('Frame.Navigate(typeof(SettingsBackgroundsPage))')) 'The chooser is no longer reachable through Appearance > Chat Background.'

$list = $xaml.SelectSingleNode("//*[local-name()='GridView' and @*[local-name()='Name']='List']")
Assert-That ($null -ne $list -and $list.GetAttribute('ItemsSource').Contains('ViewModel.Items')) 'The installed wallpaper collection binding changed.'
Assert-That ($list.GetAttribute('ItemClick') -eq 'List_ItemClick' -and $list.GetAttribute('IsItemClickEnabled') -eq 'True') 'Wallpaper selection no longer opens the existing preview/crop flow.'
Assert-That ($list.GetAttribute('ContainerContentChanging') -eq 'OnContainerContentChanging') 'The recycled wallpaper preview callback was removed.'
Assert-That ($list.GetAttribute('SelectionMode') -eq 'None') 'Wallpaper tap selection semantics changed.'
Assert-That ($list.GetAttribute('ScrollViewer.HorizontalScrollMode') -eq 'Disabled' -and $list.GetAttribute('ScrollViewer.HorizontalScrollBarVisibility') -eq 'Disabled') 'The chooser can scroll sideways on a narrow phone.'

$triggers = @($xaml.SelectNodes("//*[local-name()='FluidGridView.Triggers']/*[local-name()='FluidGridViewTrigger']"))
Assert-That ($triggers.Count -eq 2) "Expected two responsive preview-column breakpoints, found $($triggers.Count)."
Assert-That ($triggers[0].GetAttribute('MinLength') -eq '0' -and $triggers[0].GetAttribute('RowsOrColumns') -eq '2' -and $triggers[0].GetAttribute('MaxLength') -eq '240') 'Phone-width previews no longer use two readable columns.'
Assert-That ($triggers[1].GetAttribute('MinLength') -eq '600' -and $triggers[1].GetAttribute('RowsOrColumns') -eq '3' -and $triggers[1].GetAttribute('MaxLength') -eq '216') 'The wider layout no longer switches to three bounded preview columns.'
Assert-That ($fluidGrid.Contains('return parentWidth >= MinLength;') -and $fluidGrid.Contains('return Math.Min(MaxLength, parentLength / RowsOrColumns);')) 'The responsive breakpoints no longer map to the application grid-width behavior.'
$itemsPanel = $list.SelectSingleNode("./*[local-name()='GridView.ItemsPanel']/*[local-name()='ItemsPanelTemplate']/*[local-name()='ItemsWrapGrid']")
Assert-That ($null -ne $itemsPanel -and $itemsPanel.GetAttribute('MaximumRowsOrColumns') -eq '3' -and $itemsPanel.GetAttribute('MaxWidth') -eq '648') 'The virtualized horizontal wrap grid or its width cap changed.'

$selector = $list.SelectSingleNode("./*[local-name()='GridView.ItemTemplateSelector']/*[local-name()='WallPaperTemplateSelector']")
Assert-That ($null -ne $selector) 'The wallpaper-type template selector was removed.'
$templateNames = @('WallPaperTemplateSelector.DefaultTemplate', 'WallPaperTemplateSelector.ItemTemplate', 'WallPaperTemplateSelector.SolidTemplate')
$expectedFirstChildren = @('Image', 'Image', 'Rectangle')
for ($index = 0; $index -lt $templateNames.Count; $index++) {
    $template = $selector.SelectSingleNode("./*[local-name()='$($templateNames[$index])']/*[local-name()='DataTemplate']")
    Assert-That ($null -ne $template) "Wallpaper preview template '$($templateNames[$index])' is missing."
    $aspect = $template.SelectSingleNode("./*[local-name()='AspectView']")
    $children = @($aspect.ChildNodes | Where-Object { $_.NodeType -eq 'Element' } | ForEach-Object { $_.LocalName })
    Assert-That (($children -join ',') -eq "$($expectedFirstChildren[$index]),Grid") "Preview child order changed for '$($templateNames[$index])'; code-behind expects preview at index 0 and selected marker at index 1."
    Assert-That ($aspect.GetAttribute('AutomationProperties.Name').Contains('Name')) "Wallpaper preview '$($templateNames[$index])' is missing its accessible item label."
}
Assert-That ($xamlText.Contains('Stretch="UniformToFill"') -and $xamlText.Contains('DefaultBackgroundBrush') -and $xamlText.Contains('CheckGlyph')) 'Wallpaper image previews, default preview, or selected marker were lost.'

$header = $list.SelectSingleNode("./*[local-name()='GridView.Header']")
$footer = $list.SelectSingleNode("./*[local-name()='GridView.Footer']")
Assert-That ($null -ne $header -and $null -ne $footer) 'The chooser actions and reset guidance must remain visible while the asynchronous list is empty/loading.'
Assert-That ($xamlText.Contains('Command="{x:Bind ViewModel.LocalCommand}"') -and $xamlText.Contains('Command="{x:Bind ViewModel.ColorCommand}"') -and $xamlText.Contains('Command="{x:Bind ViewModel.ResetCommand}"')) 'Gallery, solid-color, or reset command binding changed.'
Assert-That ($xamlText.Contains('AutomationProperties.Name="{CustomResource SelectFromGallery}"') -and $xamlText.Contains('AutomationProperties.Name="{CustomResource SetColor}"') -and $xamlText.Contains('AutomationProperties.Name="{CustomResource ResetChatBackgrounds}"')) 'A primary action lost its localized accessible name.'
Assert-That ($xamlText.Contains('MinHeight="{StaticResource AmugramMobileRowMinimum}"') -and $xamlText.Contains('TextWrapping="Wrap"')) 'Action touch targets or long-label wrapping changed.'
Assert-That ($xamlText.Contains('Text="{CustomResource ResetChatBackgroundsInfo}"')) 'Reset guidance was removed from the page footer.'

Assert-That ($pageCode.Contains('ViewModel.Aggregator.Subscribe(this)') -and $pageCode.Contains('ViewModel.Aggregator.Unsubscribe(this)')) 'Wallpaper update subscription lifecycle changed.'
Assert-That ($pageCode.Contains('if (args.InRecycleQueue)') -and $pageCode.Contains('root.Children[0]') -and $pageCode.Contains('root.Children[1]')) 'Recycler guards or the preview/selection child-index contract changed.'
Assert-That ($pageCode.Contains('ViewModel.NavigationService.Navigate(typeof(BackgroundPage), TdBackground.ToString(wallpaper))')) 'Tapping an installed wallpaper no longer navigates to its existing detail route.'
Assert-That ($viewModel.Contains('RefreshItems();') -and $viewModel.Contains('GetInstalledBackgrounds') -and $viewModel.Contains('items.Insert(0, predefined)') -and $viewModel.Contains('items.Insert(0, selected)')) 'Installed wallpaper loading or default/selected-first ordering changed.'
Assert-That ($viewModel.Contains('FileOpenPicker') -and $viewModel.Contains('NavigationService.Navigate(typeof(BackgroundPage), Constants.WallpaperLocalFileName')) 'Gallery selection no longer routes the chosen local image to the preview/crop page.'
Assert-That ($viewModel.Contains('NavigationService.Navigate(typeof(BackgroundPage), Constants.WallpaperColorFileName)')) 'Solid-color selection no longer routes to the preview page.'
$confirmIndex = $viewModel.IndexOf('MessagePopup.ShowAsync(Strings.Resources.ResetChatBackgroundsAlert', [StringComparison]::Ordinal)
$resetIndex = $viewModel.IndexOf('SendAsync(new ResetInstalledBackgrounds())', [StringComparison]::Ordinal)
Assert-That ($confirmIndex -ge 0 -and $resetIndex -gt $confirmIndex -and $viewModel.Contains('confirm != Windows.UI.Xaml.Controls.ContentDialogResult.Primary')) 'The reset confirmation no longer gates the reset request.'
Assert-That ($backgroundPage.Contains('Command="{x:Bind ViewModel.DoneCommand}"') -and $backgroundViewModel.Contains('SetDefaultBackground(') -and $backgroundViewModel.Contains('NavigationService.GoBack()')) 'The detail page Apply flow no longer saves the selected wallpaper/crop result and returns.'

Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'
$customResources = @([regex]::Matches($xamlText, '\{CustomResource\s+([^}\s]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    $resourcePath = Join-Path (Join-Path $appRoot "Strings/$culture") 'Resources.resw'
    $resources = Read-Xml $resourcePath
    foreach ($key in $customResources) {
        $resource = $resources.SelectSingleNode("//*[local-name()='data' and @name='$key']")
        Assert-That ($null -ne $resource -and -not [string]::IsNullOrWhiteSpace($resource.value)) "Missing/empty $culture string resource '$key'."
    }
}
$tokenKeys = @([regex]::Matches($tokens, 'x:Key="(AmugramMobile[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile token '$key'."
}
Assert-That (-not $xamlText.Contains('StackPanel Spacing=') -and -not $xamlText.Contains('ItemsRepeater') -and -not $xamlText.Contains('ColumnSpacing=')) 'A control or property unavailable to Windows 10 Mobile 15063 was introduced.'
$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."

Write-Output "PASS: $script:checks background chooser route, responsive virtualized previews, accessibility, action/reset/crop/apply contracts, RU/EN resources, token closure and Windows 10 Mobile 15063 preflight. Source checks only; no picker, wallpaper mutation, build or install was performed."
