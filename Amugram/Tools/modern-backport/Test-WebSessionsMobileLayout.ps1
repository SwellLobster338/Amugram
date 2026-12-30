$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$xamlPath = Join-Path $appRoot 'Views/Settings/SettingsWebSessionsPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsWebSessionsPage.xaml.cs'
$cellXamlPath = Join-Path $appRoot 'Controls/Cells/WebSessionCell.xaml'
$cellCodePath = Join-Path $appRoot 'Controls/Cells/WebSessionCell.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsWebSessionsViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$privacyPageCodePath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml.cs'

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
$xamlText = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)
$cellXamlText = [IO.File]::ReadAllText($cellXamlPath)
$cellCode = [IO.File]::ReadAllText($cellCodePath)
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$privacyPageCode = [IO.File]::ReadAllText($privacyPageCodePath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xaml = Read-Xml $xamlPath
$cellXaml = Read-Xml $cellXamlPath
$tokens = Read-Xml $tokensPath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsWebSessionsPage') 'XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'
Assert-That ($xamlText.Contains('<controls:PageHeader Text="{CustomResource WebSessionsTitle}"')) 'The page title/header was removed.'
Assert-That ($xamlText.Contains('AutomationProperties.Name="{CustomResource WebSessionsTitle}"')) 'The session list has no accessible group name.'
Assert-That ($xamlText.Contains('ScrollViewer.HorizontalScrollMode="Disabled"')) 'The connected-session list must not pan horizontally on the portrait phone.'
$listHeader = $xaml.SelectSingleNode("//*[local-name()='TableListView']/*[local-name()='ListView.Header']")
Assert-That ($null -ne $listHeader) 'The connected-website ListView header is missing.'
$listHeaderRoots = @($listHeader.ChildNodes | Where-Object { $_.NodeType -eq [System.Xml.XmlNodeType]::Element })
Assert-That ($listHeaderRoots.Count -eq 1 -and $listHeaderRoots[0].LocalName -eq 'StackPanel') 'ListView.Header must contain one root element; multiple direct children fail the Windows 10 XAML compiler.'
Assert-That ($xamlText.Contains('ItemsSource="{x:Bind ViewModel.Items}"') -and $xamlText.Contains('IsItemClickEnabled="True"') -and $xamlText.Contains('SelectionMode="None"')) 'The virtualized connected-website list contract changed.'
Assert-That ($xamlText.Contains('ContainerContentChanging="OnContainerContentChanging"')) 'The recycled-cell callback is no longer wired.'
Assert-That ($xamlText.Contains('ItemsPanelCornerRadius="{StaticResource AmugramMobileRadiusCard}"')) 'The session list lost its shared card geometry.'
Assert-That ($xamlText.Contains('MinHeight" Value="{StaticResource AmugramMobileRowMinimum}"') -and $xamlText.Contains('VerticalContentAlignment" Value="Center"')) 'Session rows lost phone touch sizing/alignment.'
Assert-That ($xamlText.Contains('AutomationProperties.Name" Value="{Binding DomainName}"')) 'A session row no longer exposes its domain name to accessibility services.'
Assert-That ($xamlText.Contains('BorderBrush" Value="{StaticResource AmugramMobileSeparatorBrush}"') -and $xamlText.Contains('BorderThickness" Value="0,0,0,1"')) 'Session row separation is missing.'
Assert-That (-not $xamlText.Contains('<ScrollViewer')) 'The list is nested in an outer ScrollViewer and could lose virtualization.'
Assert-That ($xamlText.Contains('ViewModel.TerminateOthersCommand')) 'The existing terminate-all command binding is missing.'
Assert-That ($xamlText.Contains('CustomResource ClearOtherWebSessionsHelp') -and $xamlText.Contains('CustomResource OtherWebSessions') -and $xamlText.Contains('CustomResource TerminateWebSessionInfo')) 'Session explanatory labels are incomplete.'

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$tokenRefs += @([regex]::Matches($cellXamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
Assert-That ($cellXamlText.Contains('AmugramMobileListRowPadding') -and $cellXamlText.Contains('AmugramMobileTouchPreferred')) 'The session identity row lost shared phone spacing/avatar sizing.'
Assert-That ($cellXamlText.Contains('TextWrapping="Wrap"') -and $cellXamlText.Contains('MaxLines="2"')) 'Long session identity/details can no longer wrap within a bounded row.'
foreach ($fieldName in @('Domain', 'Title', 'Subtitle')) {
    $field = $cellXaml.SelectSingleNode("//*[local-name()='TextBlock' and @*[local-name()='Name']='$fieldName']")
    Assert-That ($null -ne $field -and $field.GetAttribute('TextWrapping') -eq 'Wrap' -and $field.GetAttribute('MaxLines') -eq '2') "Session field '$fieldName' is no longer bounded and wrapping on phones."
}
Assert-That ($cellXamlText.Contains('AutomationProperties.Name="{Binding DomainName}"') -or $xamlText.Contains('AutomationProperties.Name" Value="{Binding DomainName}"')) 'The real row/domain is missing an automation name.'
Assert-That ($cellCode.Contains('session?.DomainName') -and $cellCode.Contains('session.Browser, session.Platform') -and $cellCode.Contains('session.Location')) 'Session domain/client/location metadata mapping changed.'
Assert-That ($cellCode.Contains('Photo.SetChat(protoService, chat, 44)') -and $cellCode.Contains('PlaceholderHelper.GetUser(protoService, bot, 44)')) 'The token-sized avatar no longer uses both cached-image paths.'
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile token: $key"
}

$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."
$pageInclude = [regex]::Matches($project, '<Page Include="Views\\Settings\\SettingsWebSessionsPage\.xaml"')
$compileInclude = [regex]::Matches($project, '<Compile Include="Views\\Settings\\SettingsWebSessionsPage\.xaml\.cs"')
Assert-That ($pageInclude.Count -eq 1) "Expected one Page include, found $($pageInclude.Count)."
Assert-That ($compileInclude.Count -eq 1) "Expected one code-behind Compile include, found $($compileInclude.Count)."

foreach ($culture in @('ru', 'en')) {
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    $names = @($resources.SelectNodes('/root/data') | ForEach-Object { $_.GetAttribute('name') })
    foreach ($name in @('WebSessionsTitle', 'ClearOtherWebSessionsHelp', 'OtherWebSessions', 'TerminateAllWebSessions', 'TerminateWebSessionInfo')) {
        Assert-That ($names -contains $name) "Missing $culture resource '$name'."
    }
}

Assert-That ($code.Contains('e?.ClickedItem is ConnectedWebsite session')) 'Item click no longer type-checks the session item.'
Assert-That ($code.Contains('ViewModel.TerminateCommand.Execute(session)')) 'Session item no longer opens the existing confirmation command.'
Assert-That ($privacyPageCode.Contains('Frame.Navigate(typeof(SettingsWebSessionsPage))')) 'The existing Privacy & Security route to Web Sessions changed.'
Assert-That ($code.Contains('args.InRecycleQueue') -and $code.Contains('cell.UpdateConnectedWebsite(ViewModel.ProtoService, session)') -and $code.Contains('args.Handled = true')) 'Recycled WebSessionCell update handling changed.'
Assert-That ($code.Contains('AutomationProperties.SetName(args.ItemContainer, string.Join(", ", details))') -and
    $code.Contains('session.DomainName, session.Browser, session.Platform, session.Location') -and
    $code.Contains('string.IsNullOrWhiteSpace(value)')) 'Accessible session rows must announce the domain and available browser/platform/location details without empty separators.'
$individualStart = $viewModel.IndexOf('private async void TerminateExecute(', [StringComparison]::Ordinal)
$bulkStart = $viewModel.IndexOf('private async void TerminateOtherExecute(', [StringComparison]::Ordinal)
$individualEnd = if ($bulkStart -gt $individualStart) { $bulkStart } else { $viewModel.Length }
$individual = $viewModel.Substring($individualStart, $individualEnd - $individualStart)
$bulk = $viewModel.Substring($bulkStart)
$individualDialog = $individual.IndexOf('await dialog.ShowQueuedAsync()', [StringComparison]::Ordinal)
$individualConfirm = $individual.IndexOf('if (terminate == ContentDialogResult.Primary)', [StringComparison]::Ordinal)
$individualRequest = $individual.IndexOf('DisconnectWebsite(session.Id)', [StringComparison]::Ordinal)
$bulkDialog = $bulk.IndexOf('await MessagePopup.ShowAsync(Strings.Resources.AreYouSureWebSessions', [StringComparison]::Ordinal)
$bulkConfirm = $bulk.IndexOf('if (terminate == ContentDialogResult.Primary)', [StringComparison]::Ordinal)
$bulkRequest = $bulk.IndexOf('DisconnectAllWebsites()', [StringComparison]::Ordinal)
Assert-That ($individualDialog -ge 0 -and $individualDialog -lt $individualConfirm -and $individualConfirm -lt $individualRequest) 'Individual website disconnect no longer waits for explicit primary confirmation.'
Assert-That ($bulkDialog -ge 0 -and $bulkDialog -lt $bulkConfirm -and $bulkConfirm -lt $bulkRequest) 'Bulk website disconnect no longer waits for explicit primary confirmation.'

Assert-That (-not $xamlText.Contains('StackPanel Spacing=') -and -not $cellXamlText.Contains('StackPanel Spacing=') -and -not $xamlText.Contains('ItemsRepeater')) 'A newer-than-15063 layout API was introduced.'

Write-Output "PASS: $script:checks Web Sessions mobile source checks: tokens, 56px touch rows, list accessibility, virtualized recycling, RU/EN resources, project/API 15063, routes and confirmed termination actions. Static only; no build/device/session operation."
