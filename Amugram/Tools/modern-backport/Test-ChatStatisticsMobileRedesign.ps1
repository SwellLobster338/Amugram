$ErrorActionPreference = 'Stop'

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.XmlResolver = $null
    $document.Load($path)
    return $document
}

$cursor = (Get-Item -LiteralPath $PSScriptRoot).FullName
$appRoot = $null
for ($depth = 0; $depth -lt 8 -and $null -eq $appRoot; $depth++) {
    if (Test-Path -LiteralPath (Join-Path $cursor 'Amugram.csproj')) {
        $appRoot = $cursor
    }
    elseif (Test-Path -LiteralPath (Join-Path $cursor 'Amugram/Amugram.csproj')) {
        $appRoot = Join-Path $cursor 'Amugram'
    }
    else {
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
}
if ($null -eq $appRoot) { throw 'FAIL: could not locate Amugram.csproj from the test script.' }

$pagePath = Join-Path $appRoot 'Views/Chats/ChatStatisticsPage.xaml'
$codePath = Join-Path $appRoot 'Views/Chats/ChatStatisticsPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Chats/ChatStatisticsViewModel.cs'
$profilePath = Join-Path $appRoot 'ViewModels/ProfileViewModel.cs'
$profilePageCodePath = Join-Path $appRoot 'Views/ProfilePage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$genericPath = Join-Path $appRoot 'Themes/Generic.xaml'
foreach ($path in @($pagePath, $codePath, $viewModelPath, $profilePath, $profilePageCodePath, $projectPath, $appXamlPath, $tokensPath, $genericPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "FAIL: missing chat-statistics source '$path'." }
}

$script:checks = 0
$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$profile = [IO.File]::ReadAllText((Resolve-Path $profilePath))
$profilePageCode = [IO.File]::ReadAllText((Resolve-Path $profilePageCodePath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$generic = [IO.File]::ReadAllText((Resolve-Path $genericPath))
$page = Read-Xml $pagePath
$project = Read-Xml $projectPath
$tokens = Read-Xml $tokensPath

Assert-That ($page.DocumentElement.LocalName -eq 'HostedPage' -and
    $page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Chats.ChatStatisticsPage') 'HostedPage root or page class changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The page no longer receives the shared mobile design tokens.'
Assert-That ($pageText -notmatch 'Header="xxx"|Debugger\.Break\(') 'A chart placeholder or debugger stop remains in the statistics screen.'

$ns = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$header = $page.SelectSingleNode("//*[local-name()='ContentPageHeader']")
Assert-That ($null -ne $header -and
    $header.GetAttribute('IsLoading') -eq '{x:Bind ConvertPageLoading(ViewModel.IsLoading, ViewModel.Statistics), Mode=OneWay}' -and
    $pageText.Contains('Click="RefreshStatistics_Click"') -and
    $code.Contains('NavigationMode.Refresh')) 'Statistics refresh/progress wiring or the existing page-header back affordance changed.'
Assert-That ($generic.Contains('<local:BackButton') -and $generic.Contains('Visibility="{TemplateBinding BackVisibility}"') -and
    $header.GetAttribute('BackVisibility') -ne 'Collapsed') 'The standard header back button is no longer available.'

$statisticsList = $page.SelectSingleNode("//*[local-name()='ListView' and @x:Name='StatisticsList']", $ns)
Assert-That ($null -ne $statisticsList -and
    $statisticsList.GetAttribute('ItemsSource') -eq '{x:Bind ViewModel.Items}' -and
    $statisticsList.GetAttribute('ContainerContentChanging') -eq 'OnContainerContentChanging' -and
    $statisticsList.GetAttribute('SelectionMode') -eq 'None' -and
    $statisticsList.GetAttribute('ScrollViewer.HorizontalScrollMode') -eq 'Disabled' -and
    $statisticsList.GetAttribute('AutomationProperties.LandmarkType') -eq 'Main') 'Virtualized, read-only chart list or its accessible scrolling landmark changed.'

$chartTemplate = $page.SelectSingleNode("//*[local-name()='ListView.ItemTemplate']/*[local-name()='DataTemplate']/*[local-name()='HeaderedControl']")
$chartChildren = @($chartTemplate.ChildNodes | Where-Object { $_.NodeType -eq [System.Xml.XmlNodeType]::Element })
Assert-That ($chartChildren.Count -eq 3 -and
    $chartChildren[0].LocalName -eq 'AspectView' -and
    $chartChildren[1].LocalName -eq 'WrapPanel' -and
    $chartChildren[2].GetAttribute('x:Name') -eq 'ChartStatusPanel') 'Chart, legend and status slots no longer match the recycling handler contract.'
Assert-That ($code.Contains('root.Items[0] as AspectView') -and
    $code.Contains('root.Items[1] as WrapPanel') -and
    $code.Contains('root.Items[2] as Grid') -and
    $code.Contains('data.LoadAsync(ViewModel.ProtoService, ViewModel.Chat.Id)') -and
    $code.Contains('data.isError') -and $code.Contains('data.isEmpty')) 'Chart data, async loading, error or empty handling changed.'
Assert-That ($code.Contains('new DoubleLinearChartView()') -and $code.Contains('new StackBarChartView()') -and
    $code.Contains('new BarChartView()') -and $code.Contains('new StackLinearChartView()') -and
    $code.Contains('new StepChartView()') -and $code.Contains('new DoubleStepChartView()') -and
    $code.Contains('SetDataPublic(data.chartData)')) 'One or more chart view/data contracts were removed.'

$overview = $page.SelectSingleNode("//*[local-name()='ListView.Header']/*[local-name()='HeaderedControl']")
Assert-That ($null -ne $overview -and
    $overview.GetAttribute('Header') -eq '{CustomResource StatisticOverview}' -and
    $overview.GetAttribute('Footer').Contains('ConvertPeriod(ViewModel.Period)') -and
    $overview.GetAttribute('AutomationProperties.Name') -eq '{CustomResource StatisticOverview}' -and
    $pageText.Contains('Visibility="{x:Bind ViewModel.Statistics, Mode=OneWay, Converter={StaticResource NullToVisibilityConverter}}"') -and
    $pageText.Contains('ChannelOverviewTemplate') -and $pageText.Contains('SupergroupOverviewTemplate')) 'Overview metrics, date range or statistics-type template selection changed.'
Assert-That ($code.Contains('private string ConvertPeriod(DateRange period)') -and
    $code.Contains('if (period == null)') -and $code.Contains('return string.Empty;')) 'The overview date binding must remain safe before statistics load.'
Assert-That ($pageText.Contains('Title="{CustomResource FollowersChartTitle}"') -and
    $pageText.Contains('Title="{CustomResource MembersOverviewTitle}"') -and
    $pageText.Contains('Value="{x:Bind MeanMessageViewCount}"') -and
    $pageText.Contains('Value="{x:Bind SenderCount}"') -and
    $pageText.Contains('MobileStatisticsSectionStyle') -and
    $pageText.Contains('TextWrapping="Wrap"') -and $pageText.Contains('TextTrimming="None"')) 'Portrait grouping, overview value bindings or long-label wrapping changed.'

$recent = $page.SelectSingleNode("//*[@x:Key='RecentPostTemplate']", $ns)
$repeaters = @($page.SelectNodes("//*[local-name()='ItemsRepeater']"))
Assert-That ($null -ne $recent -and $repeaters.Count -eq 4 -and
    $pageText.Contains('ItemsSource="{x:Bind ViewModel.Interactions}"') -and
    $pageText.Contains('ItemTemplate="{StaticResource RecentPostTemplate}"') -and
    $pageText.Contains('ElementPrepared="OnRecentPostElementPrepared"') -and
    $code.Contains('ViewModel.OpenPostCommand.Execute(interaction.Message)')) 'Recent post previews, read-only counters or opening a post no longer work.'
Assert-That ($viewModel.Contains('new GetChatStatistics(chatId, false)') -and
    $viewModel.Contains('GetStatisticalGraph(chatId, token, 0)') -and
    $viewModel.Contains('channelStats.RecentInteractions') -and
    $viewModel.Contains('new MessageInteractionCounters(message, counters.ForwardCount, counters.ViewCount)') -and
    $viewModel.Contains('TopSenders.ReplaceWith') -and $viewModel.Contains('TopAdministrators.ReplaceWith') -and
    $viewModel.Contains('TopInviters.ReplaceWith')) 'Read-only TDLib statistics and participant collection bindings changed.'
Assert-That ($pageText.Contains('ItemsSource="{x:Bind ViewModel.TopSenders}"') -and
    $pageText.Contains('ItemsSource="{x:Bind ViewModel.TopAdministrators}"') -and
    $pageText.Contains('ItemsSource="{x:Bind ViewModel.TopInviters}"') -and
    $pageText.Contains('ViewModel.TopSendersCommand') -and
    $code.Contains('OnElementPrepared') -and $code.Contains('AutomationProperties.SetName(button')) 'Participant rows, show-more command or accessible item names changed.'

Assert-That ($pageText.Contains('LoadingStatsDescription') -and
    $pageText.Contains('ConvertLoading(ViewModel.IsLoading, ViewModel.Statistics)') -and
    $pageText.Contains('ConvertErrorState(ViewModel.IsLoading, ViewModel.Statistics)') -and
    $pageText.Contains('ConvertNoCharts(ViewModel.Items.Count)') -and
    $pageText.Contains('ChartRetryButton') -and
    $pageText.Contains('AutomationProperties.LiveSetting="Polite"') -and
    $pageText.Contains('AutomationProperties.LiveSetting="Assertive"')) 'Initial loading, load error/retry, empty graph and chart state announcements are missing.'
Assert-That ($pageText.Contains('AmugramMobileTouchPreferred') -and
    $pageText.Contains('AmugramMobileRowMinimum') -and
    $pageText.Contains('UseSystemFocusVisuals="True"') -and
    $pageText.Contains('AutomationProperties.Name="{CustomResource Statistics}"') -and
    $pageText.Contains('AutomationProperties.LandmarkType="Main"')) 'Touch targets, keyboard focus or screen-reader names/landmarks are missing.'

Assert-That ($profile.Contains('StatisticsCommand = new RelayCommand(StatisticsExecute)') -and
    $profile.Contains('NavigationService.Navigate(typeof(ChatStatisticsPage), chat.Id)') -and
    $profilePageCode.Contains('ViewModel.StatisticsCommand')) 'The profile-to-statistics route is no longer connected.'

$projectMin = $project.Project.PropertyGroup.TargetPlatformMinVersion | Select-Object -First 1
Assert-That ($projectMin -eq '10.0.15063.0') "Expected minimum Windows version 10.0.15063.0; found '$projectMin'."
Assert-That ($projectText.Contains('<PackageReference Include="Microsoft.UI.Xaml">') -and
    $projectText.Contains('<Version>2.4.2</Version>') -and
    $pageText.Contains('xmlns:muxc="using:Microsoft.UI.Xaml.Controls"')) 'The existing WinUI 2.4 repeater/progress controls were removed or changed.'
$compileCount = ([regex]::Matches($projectText, '<Compile Include="Views\\Chats\\ChatStatisticsPage\.xaml\.cs"')).Count
$pageCount = ([regex]::Matches($projectText, '<Page Include="Views\\Chats\\ChatStatisticsPage\.xaml"')).Count
Assert-That ($compileCount -eq 1 -and $pageCount -eq 1) 'The statistics page/code-behind registration changed or is duplicated.'

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($pageText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($token in $tokenRefs) { Assert-That ($tokenKeys -contains $token) "Unresolved mobile token '$token'." }

$customKeys = @([regex]::Matches($pageText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value.Replace('.', '') } | Sort-Object -Unique)
foreach ($culture in @('en', 'ru')) {
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    $resourceKeys = @($resources.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($key in $customKeys) { Assert-That ($resourceKeys -contains $key) "Missing $culture resource '$key'." }
}

Write-Output "PASS: $script:checks chat statistics route, read-only chart/data contracts, mobile layout, empty/loading/error states, accessibility, RU/EN resources, and Windows 10 15063 source checks. Source-only; no build/install/account data changed."
