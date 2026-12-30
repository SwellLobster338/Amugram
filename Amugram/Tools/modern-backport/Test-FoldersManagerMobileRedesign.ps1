$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/Folders/FoldersPage.xaml'
$codePath = Join-Path $appRoot 'Views/Folders/FoldersPage.xaml.cs'
$foldersViewModelPath = Join-Path $appRoot 'ViewModels/Folders/FoldersViewModel.cs'
$mainViewModelPath = Join-Path $appRoot 'ViewModels/MainViewModel.cs'
$mainPagePath = Join-Path $appRoot 'Views/MainPage.xaml.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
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

function Test-ResourceExists([string]$culture, [string]$key) {
    $resourceFile = 'Resources.resw'
    $resourceKey = $key
    if ($key.StartsWith('Additional.', [StringComparison]::Ordinal)) {
        $resourceFile = 'Additional.resw'
        $resourceKey = $key.Substring(11)
    }
    elseif ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
        $resourceKey = $key.Substring(8)
    }

    $resourcePath = Join-Path $appRoot "Strings/$culture/$resourceFile"
    $document = Read-Xml $resourcePath
    if ($null -ne $document.SelectSingleNode("/root/data[@name='$resourceKey']")) { return $true }

    if ($key.StartsWith('Desktop.', [StringComparison]::Ordinal)) {
        $additionalDoc = Read-Xml (Join-Path $appRoot "Strings/$culture/Additional.resw")
        return $null -ne $additionalDoc.SelectSingleNode("/root/data[@name='Desktop$resourceKey']")
    }

    return $false
}

$xamlText = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$foldersViewModel = [IO.File]::ReadAllText($foldersViewModelPath)
$mainViewModel = [IO.File]::ReadAllText($mainViewModelPath)
$mainPage = [IO.File]::ReadAllText($mainPagePath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$project = [IO.File]::ReadAllText($projectPath)
$xaml = Read-Xml $xamlPath
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Folders.FoldersPage') 'FoldersPage XAML class identity changed.'
Assert-That ($xamlText.Contains('<controls:PageHeader Text="{CustomResource Filters}"')) 'The existing Settings > Chat Folders page header changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'

$expectedBindings = @(
    'ViewModel.Items',
    'ViewModel.Recommended.Count',
    'ViewModel.Recommended',
    'ViewModel.CreateCommand',
    'ViewModel.UseTopLayout, Mode=TwoWay',
    'ViewModel.UseLeftLayout, Mode=TwoWay',
    'ViewModel.LeftLayoutScale, Mode=TwoWay'
)
foreach ($binding in $expectedBindings) {
    Assert-That ($xamlText.Contains('{x:Bind ' + $binding + '}') -or $xamlText.Contains('{x:Bind ' + $binding + ',')) "Existing folder setting binding '$binding' changed or disappeared."
}
Assert-That ($xamlText.Contains('ConvertCreate(ViewModel.Items.Count)')) 'The existing maximum-folder-count visibility binding changed.'

$expectedEvents = @{
    'ElementPrepared' = @('Items_ElementPrepared', 'Recommended_ElementPrepared')
    'ContextRequested' = @('Item_ContextRequested')
}
foreach ($eventName in $expectedEvents.Keys) {
    $wired = @([regex]::Matches($xamlText, ('\b' + $eventName + '="([A-Za-z_][A-Za-z0-9_]*)"')) | ForEach-Object { $_.Groups[1].Value })
    foreach ($handler in $expectedEvents[$eventName]) {
        Assert-That ($wired -contains $handler) "The '$eventName' action '$handler' is no longer wired."
        Assert-That ($code -match ('(?m)\b' + [regex]::Escape($handler) + '\s*\(')) "The code-behind handler '$handler' is missing."
    }
}

Assert-That ($code -match 'button\.Content\s*=\s*filter\.Name\?\.Text\?\.Text') 'Existing folder names are no longer populated in virtualized rows.'
Assert-That ($code -match 'button\.Command\s*=\s*ViewModel\.EditCommand' -and $code -match 'button\.CommandParameter\s*=\s*filter') 'Tapping a folder no longer opens its edit route with the selected folder id.'
Assert-That ($xamlText -match 'ItemsSource="\{x:Bind ViewModel\.Items\}"') 'The folder manager no longer binds directly to the ordered ViewModel.Items collection.'
Assert-That ($foldersViewModel -match 'Items\.ReplaceWith\(CacheService\.ChatFilters\)') 'The manager no longer materializes folders in TDLib cache order.'
Assert-That ($foldersViewModel -notmatch 'Items\.(Sort|OrderBy|Reverse)\(') 'A new sort or reversal could change the saved folder order.'

Assert-That ($code -match 'content\.Children\[0\] as BadgeButton' -and $code -match 'content\.Children\[1\] as Button') 'Recommended-folder row child ordering changed while the code-behind still indexes its two controls.'
$recommendedRepeater = $xaml.SelectSingleNode('//*[local-name()="ItemsRepeater" and contains(@ItemsSource, "ViewModel.Recommended")]')
$recommendedTemplate = $recommendedRepeater.SelectSingleNode('./*[local-name()="ItemsRepeater.ItemTemplate"]/*[local-name()="DataTemplate"]')
$recommendedGrid = $recommendedTemplate.SelectSingleNode('./*[local-name()="Grid"]')
$recommendedButtons = @($recommendedGrid.SelectNodes('./*[local-name()="BadgeButton"]'))
Assert-That ($recommendedButtons.Count -eq 2) 'The recommended template must keep the name/description button first and the Add action second.'
Assert-That ($recommendedButtons[0].GetAttribute('Grid.Column') -eq '0' -and $recommendedButtons[1].GetAttribute('Grid.Column') -eq '1') 'Recommended folder controls no longer match their prepared-item column order.'
Assert-That ($xamlText.Contains('ViewModel.RecommendCommand') -or $code.Contains('add.Command = ViewModel.RecommendCommand')) 'The recommended-folder Add action no longer invokes RecommendCommand.'
Assert-That ($code.Contains('button.Badge = filter.Description')) 'Recommended-folder descriptions are no longer surfaced.'

Assert-That ($code -match 'flyout\.CreateFlyoutItem\(ViewModel\.DeleteCommand') -and $code -match 'args\.ShowAt\(flyout, element\)' 'The long-press/context delete flyout changed.'
Assert-That ($foldersViewModel.Contains('MessagePopup.ShowAsync(Strings.Resources.FilterDeleteAlert, Strings.Resources.FilterDelete, Strings.Resources.Delete, Strings.Resources.Cancel)') -and
             $foldersViewModel.Contains('confirm != ContentDialogResult.Primary')) 'Folder deletion lost its explicit localized confirmation/cancel gate.'
Assert-That ($foldersViewModel.Contains('new DeleteChatFolder(filter.Id, new long[0])')) 'The confirmed folder deletion request changed.'
Assert-That ($foldersViewModel.Contains('NavigationService.Navigate(typeof(FolderPage), filter.Id)') -and
             $foldersViewModel.Contains('NavigationService.Navigate(typeof(FolderPage))')) 'Existing edit/create navigation targets changed.'
Assert-That ($foldersViewModel.Contains('Recommended.Remove(filter)') -and $foldersViewModel.Contains('new CreateChatFolder(filter.Folder)')) 'Adding a recommended folder no longer issues the existing create request.'
Assert-That ($code.Contains('return count < 10 ? Visibility.Visible : Visibility.Collapsed;')) 'The ten-folder create limit changed.'

Assert-That ($xamlText.Contains('ViewModel.UseTopLayout, Mode=TwoWay') -and $xamlText.Contains('ViewModel.UseLeftLayout, Mode=TwoWay') -and
             $xamlText.Contains('GroupName="Layout"')) 'The mutually exclusive top/left folder-tab layout options changed.'
Assert-That ($xamlText.Contains('ViewModel.LeftLayoutScale, Mode=TwoWay') -and $xamlText.Contains('Visibility="{x:Bind ViewModel.UseLeftLayout, Mode=OneWay}"')) 'The left-tab scale control or its visibility condition changed.'
Assert-That ($xamlText.Contains('Additional.SettingsFoldersTabsAtTheTop') -and $xamlText.Contains('Additional.SettingsFoldersTabsOnTheLeft') -and
             $xamlText.Contains('Additional.SettingsFoldersLeftLayoutScale')) 'Folder-tab choices lost their localized labels.'
Assert-That ($xamlText.Contains('AutomationProperties.Name="{CustomResource Additional.SettingsFoldersTabsAtTheTop}"') -and
             $xamlText.Contains('AutomationProperties.Name="{CustomResource Additional.SettingsFoldersTabsOnTheLeft}"') -and
             $xamlText.Contains('AutomationProperties.Name="{CustomResource Additional.SettingsFoldersLeftLayoutScale}"')) 'Layout choices or slider lost their accessible names.'

Assert-That ($xamlText.Contains('VerticalScrollBarVisibility="Auto"') -and $xamlText.Contains('VerticalScrollMode="Auto"') -and
             $xamlText.Contains('HorizontalScrollBarVisibility="Disabled"') -and $xamlText.Contains('HorizontalScrollMode="Disabled"')) 'The vertically scrolling phone page or its horizontal-scroll guard changed.'
Assert-That ($xamlText.Contains('HorizontalScrollBarVisibility="Auto"') -and $xamlText.Contains('HorizontalScrollMode="Auto"') -and
             $xamlText.Contains('VerticalScrollBarVisibility="Disabled"') -and $xamlText.Contains('VerticalScrollMode="Disabled"')) 'The horizontally swipable folder-tab previews changed their scroll behavior.'
Assert-That ($xamlText.Contains('ContextRequested="Item_ContextRequested"') -and $xamlText.Contains('ItemsRepeaterScrollHost')) 'Virtualized rows or the repeater scroll host were removed.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and
             $xamlText.Contains('AmugramMobileSectionTextStyle') -and $xamlText.Contains('AmugramMobileSecondaryTextStyle')) 'The manager lost its theme-aware mobile canvas, surface or type hierarchy.'
Assert-That ($xamlText.Contains('AmugramMobileRowMinimum') -and $xamlText.Contains('AmugramMobileTouchPreferred') -and
             $xamlText.Contains('AmugramMobileListRowPadding')) 'Folder rows and actions lost their touch sizing or padding tokens.'
Assert-That ($xamlText -notmatch 'DesktopHeaderedControl|DesktopSettingsButton|NavigationView|AcrylicBrush|MicaBackdrop') 'A desktop layout or unsupported visual dependency was introduced.'

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile design token: $key"
}

$styleSources = @(
    [IO.File]::ReadAllText((Join-Path $appRoot 'Common/CommonStyles.xaml')),
    [IO.File]::ReadAllText((Join-Path $appRoot 'Themes/Generic.xaml')),
    [IO.File]::ReadAllText($tokensPath),
    $appXaml
) -join "`n"
foreach ($styleKey in @('SubtitleBadgeButtonStyle', 'StartButtonStyle', 'ChatListRadioButtonStyle', 'AmugramMobileSliderStyle')) {
    Assert-That ($styleSources -match ('x:Key="' + [regex]::Escape($styleKey) + '"')) "Referenced mobile style '$styleKey' is not defined by the app resources."
}
Assert-That ($appXaml.Contains('x:Name="ThreadStackLayout"') -and $appXaml.Contains('x:Key="BooleanToVisibilityConverter"')) 'The existing repeater layout or recommendation visibility converter is no longer registered.'

$iconPath = Join-Path $appRoot 'Assets/Animations/ChatListFolders.tgs'
Assert-That (Test-Path -LiteralPath $iconPath) 'The compact folder illustration asset is missing.'
$resourceRefs = @([regex]::Matches($xamlText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($resource in $resourceRefs) {
    Assert-That (Test-ResourceExists 'en' $resource) "English resources do not resolve '$resource'."
    Assert-That ((Test-ResourceExists 'ru' $resource) -or (Test-ResourceExists 'en' $resource)) "Russian resources and English fallback do not resolve '$resource'."
}

Assert-That ($mainViewModel.Contains('new ChatsViewModel(protoService, cacheService, settingsService, aggregator, pushService, new ChatListMain())') -and
             $mainViewModel.Contains('new ChatsViewModel(protoService, cacheService, settingsService, aggregator, pushService, new ChatListArchive())')) 'The default and archive chat-list models are no longer distinct.'
Assert-That ($mainPage.Contains('public void ArchivedChats_Click') -and $mainPage.Contains('SetFolder(new ChatListArchive())') -and
             $mainPage.Contains('new ChatListMain()')) 'The default/archive tab routes changed.'
Assert-That ($mainPage.Contains('new ReorderChatFolders(items.Where(x => x.ChatList is ChatListFolder).Select(x => x.ChatFilterId).ToArray(), 0)')) 'The existing manual folder reorder request changed.'
Assert-That ($mainPage.Contains('var ids = ViewModel.Filters.Select(x => x.ChatFilterId).ToList();')) 'Main chat-tab order no longer follows the server-provided filter sequence.'

$minimumVersion = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($minimumVersion -eq '10.0.15063.0') "Expected the Windows 10 Mobile 15063 minimum, found '$minimumVersion'."
Assert-That ($xamlText.Contains('<muxc:ItemsRepeaterScrollHost>') -and $xamlText.Contains('<ScrollViewer')) 'The existing mobile repeater scroll host is missing.'
Assert-That ($xamlText -notmatch 'Microsoft\.UI\.Xaml\.Controls\.(NavigationView|ItemsView|ItemsViewBase)|muxc:(NavigationView|ItemsView|ItemsViewBase)|AcrylicBrush|MicaBackdrop') 'A desktop or post-15063-only navigation/visual control was introduced.'

'PASS: folders manager XML, bindings, virtualized routes, recommended-row contract, delete confirmation, folder/tab order, default/archive/reorder integration, localization, touch sizing, theme resources, scrolling and Windows 10 Mobile 15063 baseline verified statically ({0} assertions). No build, install or folder/account action was run.' -f $script:checks
