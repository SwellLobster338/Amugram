$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsMasksPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsMasksPage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$genericPath = Join-Path $appRoot 'Themes/Generic.xaml'
$tableListViewPath = Join-Path $appRoot 'Controls/TableListView.cs'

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

function Get-MethodBlock([string]$source, [string]$signature) {
    $start = $source.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "FAIL: missing code-behind handler '$signature'." }
    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "FAIL: missing body for '$signature'." }
    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }
    throw "FAIL: unterminated body for '$signature'."
}

$script:checks = 0
$xamlText = [IO.File]::ReadAllText($pagePath)
$code = [IO.File]::ReadAllText($codePath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$generic = [IO.File]::ReadAllText($genericPath)
$tableListView = [IO.File]::ReadAllText($tableListViewPath)
$xaml = Read-Xml $pagePath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsMasksPage') 'Masks settings page XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and $xamlText.Contains('AmugramMobileAccentBrush')) 'The masks management and information surfaces lost their mobile token styling.'
Assert-That ($xamlText.Contains('HorizontalAlignment="Center"') -and $xamlText.Contains('TextWrapping="WrapWholeWords"')) 'The masks information card is not bounded and readable on a narrow phone.'
Assert-That (-not $xamlText.Contains('StackPanel Spacing=') -and -not $xamlText.Contains('ItemsRepeater') -and -not $xamlText.Contains('ColumnSpacing=')) 'A control or property unavailable to Windows 10 Mobile 15063 was introduced.'

$lists = @($xaml.SelectNodes("//*[local-name()='TableListView']"))
Assert-That ($lists.Count -eq 1) "Expected one ListView-backed TableListView, found $($lists.Count)."
Assert-That ($tableListView -match 'class\s+TableListView\s*:\s*ListView' -and $generic -match '<ItemsStackPanel') 'The active mask packs list no longer uses the ListView virtualization host.'
Assert-That ($xamlText.Contains('ItemsSource="{x:Bind ViewModel.Items}"') -and $xamlText.Contains('ContainerContentChanging="OnContainerContentChanging"')) 'Active masks no longer bind to the existing list and phased recycler callback.'
Assert-That ($xamlText.Contains('ChoosingItemContainer="OnChoosingItemContainer"') -and $xamlText.Contains('ItemClick="ListView_ItemClick"')) 'Manual virtualized-container preparation or set-open click handling changed.'
Assert-That ($xamlText.Contains('CanReorderItems="True"') -and $xamlText.Contains('AllowDrop="True"') -and $xamlText.Contains('SelectionMode="None"')) 'Installed-mask drag/reorder/selection behavior changed.'
Assert-That ($xamlText.Contains('ItemsPanelCornerRadius="{StaticResource AmugramMobileRadiusCard}"')) 'The rounded virtualized list surface was removed.'

$archiveSection = @($xaml.SelectNodes("//*[local-name()='HeaderedControl']") | Where-Object { $_.GetAttribute('Footer') -eq '{CustomResource ArchivedMasksInfo}' })
$archiveButton = @($xaml.SelectNodes("//*[local-name()='DesktopSettingsButton']") | Where-Object { $_.GetAttribute('Click') -eq 'ArchivedStickers_Click' })
$emptyStateSpacer = @($xaml.SelectNodes("//*[local-name()='Border']") | Where-Object { $_.GetAttribute('Height') -eq '12' })
Assert-That ($archiveSection.Count -eq 1 -and $archiveSection[0].GetAttribute('Header').Length -eq 0) 'Archived-mask guidance should be secondary copy below the archive action.'
Assert-That ($archiveSection[0].GetAttribute('Visibility').Contains('ViewModel.ArchivedStickersCount') -and $archiveSection[0].GetAttribute('Visibility').Contains('BooleanToVisibilityConverter')) 'The archive entry is no longer hidden when the archived count is zero.'
Assert-That ($archiveButton.Count -eq 1 -and $archiveButton[0].GetAttribute('Content') -eq '{CustomResource ArchivedMasks}') 'The archive destination or localized label is missing.'
Assert-That ($archiveButton[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.ArchivedStickersCount, Mode=OneWay}') 'The archived-mask count badge binding changed.'
Assert-That ($xamlText.Contains('Glyph="&#xE7B8;"') -and $archiveButton[0].GetAttribute('IsChevronVisible') -eq 'True') 'The archive action no longer reads as a navigable archive row.'
Assert-That ($emptyStateSpacer.Count -eq 1 -and $emptyStateSpacer[0].GetAttribute('Visibility').Contains('ConverterParameter=inverse')) 'The original empty-archive spacing state was lost.'

$infoCards = @($xaml.SelectNodes("//*[local-name()='ListView.Footer']/*[local-name()='Border']"))
Assert-That ($infoCards.Count -eq 1 -and $infoCards[0].GetAttribute('Style') -eq '{StaticResource AmugramMobileSurfaceCardStyle}') 'Masks guidance is no longer separated into a mobile info card.'
Assert-That ($xamlText.Contains('Text="{CustomResource MasksInfo}"') -and $xamlText.Contains('Glyph="&#xE946;"') -and $xamlText.Contains('AmugramMobileRaisedSurfaceBrush')) 'The localized masks guidance or info-card visual cue changed.'
Assert-That ($xamlText.Contains('AutomationProperties.Name="{CustomResource Masks}"') -and $xamlText.Contains('AutomationProperties.Name="{CustomResource ArchivedMasks}"')) 'The list or archive route lost its accessible name.'

$expectedBindings = @(
    'ViewModel.Items',
    'ViewModel.ArchivedStickersCount, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter',
    'ViewModel.ArchivedStickersCount, Mode=OneWay',
    'ViewModel.ArchivedStickersCount, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter'
)
$actualBindings = @([regex]::Matches($xamlText, 'x:Bind\s+([^}"]+)') | ForEach-Object { $_.Groups[1].Value.Trim() } | Sort-Object)
$expectedBindingsSorted = @($expectedBindings | Sort-Object)
Assert-That (($actualBindings -join "`n") -ceq ($expectedBindingsSorted -join "`n")) 'A masks collection, archive count, visibility converter, or empty-state binding changed.'

$route = Get-MethodBlock $code 'private void ArchivedStickers_Click('
Assert-That ($xamlText.Contains('Click="ArchivedStickers_Click"') -and $route.Contains('Frame.Navigate(typeof(SettingsMasksArchivedPage))')) 'The archive action no longer routes to archived mask packs.'
$itemClick = Get-MethodBlock $code 'private void ListView_ItemClick('
Assert-That ($itemClick.Contains('ViewModel.StickerSetOpenCommand.Execute(e.ClickedItem)')) 'Active mask pack taps no longer use the existing open command.'
$prepare = Get-MethodBlock $code 'private void OnChoosingItemContainer('
Assert-That ($prepare.Contains('new ListViewItem()') -and $prepare.Contains('args.IsContainerPrepared = true')) 'Manual container preparation for recycled mask rows changed.'
$changing = Get-MethodBlock $code 'private void OnContainerContentChanging('
Assert-That ($changing.Contains('args.InRecycleQueue') -and $changing.Contains('args.Phase == 0') -and $changing.Contains('args.Phase == 1') -and $changing.Contains('args.Phase == 2')) 'The phased recycle/download flow changed.'
Assert-That ($changing.Contains('content.Children[0]') -and $changing.Contains('content.Children[1]') -and $changing.Contains('content.Children[2]') -and $changing.Contains('args.RegisterUpdateCallback(OnContainerContentChanging)')) 'The code-behind recycler child order/update callback contract changed.'
$context = Get-MethodBlock $code 'private void StickerSet_ContextRequested('
Assert-That ($prepare.Contains('StickerSet_ContextRequested') -and $context.Contains('ViewModel.StickerSetHideCommand') -and $context.Contains('ViewModel.StickerSetRemoveCommand') -and $context.Contains('args.ShowAt(flyout, element)')) 'Context hide/remove actions or menu presentation lifecycle changed.'

$itemTemplate = $xaml.SelectSingleNode("//*[local-name()='TableListView']/*[local-name()='ListView.ItemTemplate']/*[local-name()='DataTemplate']")
Assert-That ($null -ne $itemTemplate) 'The active mask-set item template was removed.'
$itemGrid = $itemTemplate.SelectSingleNode("./*[local-name()='Grid']")
$itemChildren = @($itemGrid.ChildNodes | Where-Object { $_.NodeType -eq 'Element' -and $_.LocalName -notin @('Grid.ColumnDefinitions', 'Grid.RowDefinitions') } | ForEach-Object { $_.LocalName })
$expectedChildren = @('Image', 'TextBlock', 'TextBlock')
Assert-That (($itemChildren -join ',') -eq ($expectedChildren -join ',')) 'Recycled row child order changed; code-behind expects Image/title/subtitle at indices 0/1/2.'
Assert-That ($xamlText.Contains('MinHeight="64"') -and $xamlText.Contains('Width="48"') -and $xamlText.Contains('Height="48"')) 'The existing compact mask row dimensions or thumbnail target changed.'

$customResources = @([regex]::Matches($xamlText, '\{CustomResource\s+([^}\s]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    foreach ($key in $customResources) {
        $resourcePath = Join-Path (Join-Path $appRoot "Strings/$culture") 'Resources.resw'
        $resources = Read-Xml $resourcePath
        $resource = $resources.SelectSingleNode("//*[local-name()='data' and @name='$key']")
        Assert-That ($null -ne $resource -and -not [string]::IsNullOrWhiteSpace($resource.value)) "Missing/empty $culture string resource '$key'."
    }
}

$tokenDictionary = [IO.File]::ReadAllText($tokensPath)
$tokenKeys = @([regex]::Matches($tokenDictionary, 'x:Key="(AmugramMobile[A-Za-z0-9_]+)"') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
$tokenRefs = @([regex]::Matches($xamlText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($key in $tokenRefs) {
    Assert-That ($tokenKeys -contains $key) "Unresolved mobile token '$key'."
}
$platformMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($platformMin -eq '10.0.15063.0') "Expected minimum platform 10.0.15063.0, found '$platformMin'."

Write-Output "PASS: $script:checks masks archive hierarchy, XML, bindings, route, recycling, context actions, RU/EN resources, token closure and Windows 10 Mobile 15063 preflight. Source checks only; no build or account sticker operation was performed."
