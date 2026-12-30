$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/Folders/FolderPage.xaml'
$codePath = Join-Path $appRoot 'Views/Folders/FolderPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Folders/FolderViewModel.cs'
$mainPagePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$foldersViewModelPath = Join-Path $appRoot 'ViewModels/Folders/FoldersViewModel.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$script:checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.PreserveWhitespace = $true
    $document.Load($path)
    return $document
}

$xamlText = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$mainPage = [IO.File]::ReadAllText($mainPagePath)
$foldersViewModel = [IO.File]::ReadAllText($foldersViewModelPath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xaml = Read-Xml $xamlPath
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Folders.FolderPage') 'Folder editor XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'

$xNs = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$xNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$names = @($xaml.SelectNodes('//@x:Name', $xNs) | ForEach-Object { $_.Value })
$duplicates = @($names | Group-Object | Where-Object { $_.Count -gt 1 })
Assert-That ($duplicates.Count -eq 0) ('Duplicate x:Name values: ' + (($duplicates | ForEach-Object Name) -join ', '))

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile design token: $key"
}

$resourceRefs = @([regex]::Matches($xamlText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('en', 'ru')) {
    foreach ($resource in $resourceRefs) {
        $file = if ($resource.StartsWith('Additional.', [StringComparison]::Ordinal)) { 'Additional.resw' } else { 'Resources.resw' }
        $resourceName = $resource -replace '^Additional\.', ''
        $resourceDoc = Read-Xml (Join-Path $appRoot "Strings/$culture/$file")
        $resourceNode = $resourceDoc.SelectSingleNode("/root/data[@name='$resourceName']")
        Assert-That ($null -ne $resourceNode) "Missing $culture $file resource '$resourceName' used by the folder editor."
    }
}

Assert-That ($xamlText.Contains('Header="{CustomResource FilterNameHint}"') -and $xamlText.Contains('Header="{CustomResource FilterInclude}"') -and $xamlText.Contains('Header="{CustomResource FilterExclude}"')) 'The editor is missing a localized name/includes/excludes section.'
Assert-That ($xamlText.Contains('FilterIncludeInfo') -and $xamlText.Contains('FilterExcludeInfo')) 'The include/exclude guidance footers were removed.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and $xamlText.Contains('AmugramMobileRadiusCard')) 'The folder editor must use theme-aware mobile surfaces.'
Assert-That ($xamlText.Contains('AmugramMobileRowMinimum') -and $xamlText.Contains('AmugramMobileTouchPreferred') -and $xamlText.Contains('AmugramMobileTypeBody')) 'The folder editor lost mobile touch targets or readable text sizing.'
Assert-That ($xamlText.Contains('VerticalScrollMode="Auto"') -and $xamlText.Contains('HorizontalScrollMode="Disabled"')) 'The portrait editor must remain vertically scrollable without horizontal scrolling.'

Assert-That ($xamlText.Contains('Text="{x:Bind ConvertTitle(ViewModel.Filter), Mode=OneWay}"') -and $xamlText.Contains('Command="{x:Bind ViewModel.SendCommand}"') -and $xamlText.Contains('Glyph="&#xE10B;"')) 'The existing save action and bound folder title are missing from the header.'
Assert-That ($xamlText.Contains('x:Name="TitleField"') -and $xamlText.Contains('Text="{x:Bind ViewModel.Title, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}"') -and $xamlText.Contains('MaxLength="12"')) 'Folder title editing binding/limit changed.'
Assert-That ($xamlText.Contains('UriSource="{x:Bind ConvertEmoji(ViewModel.Icon), Mode=OneWay}"') -and $xamlText.Contains('Click="Emoji_Click"') -and $xamlText.Contains('x:Name="EmojiList"')) 'The folder icon picker action was removed.'

Assert-That ($xamlText.Contains('ItemsSource="{x:Bind ViewModel.Include}"') -and $xamlText.Contains('ItemsSource="{x:Bind ViewModel.Exclude}"')) 'Included or excluded folder membership binding changed.'
Assert-That ([regex]::Matches($xamlText, 'Layout="\{StaticResource ThreadStackLayout\}"').Count -eq 2 -and [regex]::Matches($xamlText, 'ElementPrepared="OnElementPrepared"').Count -eq 2) 'Membership lists must preserve their virtualized ItemsRepeater and recycled-element setup.'
Assert-That ([regex]::Matches($xamlText, 'ContextRequested="Include_ContextRequested"').Count -eq 1 -and [regex]::Matches($xamlText, 'ContextRequested="Exclude_ContextRequested"').Count -eq 1) 'Context removal actions were removed from membership rows.'
Assert-That ([regex]::Matches($xamlText, 'Command="\{x:Bind ViewModel.Add(?:Include|Exclude)Command\}"').Count -eq 2) 'The add-chat actions no longer bind to the existing include/exclude commands.'

Assert-That ($code.Contains('private void OnLoaded') -and $code.Contains('TitleField.Focus(FocusState.Keyboard)')) 'Existing title focus behavior changed.'
Assert-That ($code.Contains('var title = content.Children[1] as TextBlock;') -and $code.Contains('var photo = content.Children[0] as ProfilePicture;')) 'The membership row visual tree no longer matches the element-preparation contract.'
Assert-That ($code.Contains('viewModel.RemoveIncludeCommand') -and $code.Contains('viewModel.RemoveExcludeCommand') -and $code.Contains('args.ShowAt(flyout, element)')) 'The include/exclude context menus must keep their remove commands.'
Assert-That ($code.Contains('EmojiList.ItemsSource = Icons.Filters;') -and $code.Contains('ViewModel.SetIcon(icon)') -and $code.Contains('ApiInfo.CanUseNewFlyoutPlacementMode')) 'The icon picker loading, selection, or 15063 placement guard changed.'

Assert-That ($viewModel.Contains('SharePopup.AddExecute(true, Include.ToList())') -and $viewModel.Contains('SharePopup.AddExecute(false, Exclude.ToList())')) 'The include/exclude picker no longer delegates to the existing chat-selection flow.'
Assert-That ($viewModel.Contains('Include.ReplaceWith(flags.Union(chats))') -and $viewModel.Contains('Exclude.ReplaceWith(result)')) 'The existing membership ordering/replacement behavior changed.'
Assert-That ($viewModel.Contains('new EditChatFolder(id, GetFilter())') -and $viewModel.Contains('new CreateChatFolder(GetFilter())') -and $viewModel.Contains('return !string.IsNullOrEmpty(Title) && Include.Count > 0;')) 'Folder save/create behavior or its validation changed.'
Assert-That ($foldersViewModel.Contains('NavigationService.Navigate(typeof(FolderPage), filter.Id)') -and $foldersViewModel.Contains('NavigationService.Navigate(typeof(FolderPage))')) 'Folder edit/create routes changed.'
Assert-That ($mainPage.Contains('var list = new ChatsPage') -and $mainPage.Contains('FolderPager.Items.Add(new PivotItem { Content = list })')) 'MainPage folder contents are no longer provided by the existing ChatsPage pager.'
Assert-That (-not $mainPage.Contains('new FolderPage') -and -not $mainPage.Contains('typeof(FolderPage)')) 'The folder editor must not be substituted for the MainPage folder chat-list pager.'

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected the Windows 10 Mobile 15063 minimum, found '$platformMin'."
Assert-That (-not $xamlText.Contains('NavigationView') -and -not $xamlText.Contains('TextLineBounds=')) 'A UI API outside the Windows 10 Mobile 15063 baseline was introduced.'

'PASS: folder editor XAML, localization, membership virtualization, commands, context actions, pager boundary and 15063 preflight ({0} assertions).' -f $script:checks
