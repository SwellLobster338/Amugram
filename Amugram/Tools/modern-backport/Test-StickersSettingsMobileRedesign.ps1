$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsStickersPage.xaml'
$codePath = Join-Path $appRoot 'Views/Settings/SettingsStickersPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Settings/SettingsStickersViewModelBase.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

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
$viewModel = [IO.File]::ReadAllText($viewModelPath)
$project = [IO.File]::ReadAllText($projectPath)
$appXaml = [IO.File]::ReadAllText($appXamlPath)
$xaml = Read-Xml $pagePath

Assert-That ($xaml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsStickersPage') 'Sticker settings page XAML class identity changed.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is not merged by App.xaml.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and $xamlText.Contains('AmugramMobileAccentBrush')) 'The phone-first sticker action cards lost their tokenized surface and accent.'
Assert-That ($xamlText.Contains('HorizontalAlignment="Stretch"') -and $xamlText.Contains('TextWrapping="Wrap"')) 'Sticker tile content is not sized for narrow-phone labels.'
Assert-That (-not $xamlText.Contains('StackPanel Spacing=') -and -not $xamlText.Contains('ItemsRepeater') -and -not $xamlText.Contains('ColumnSpacing=')) 'A control or property unavailable to Windows 10 Mobile 15063 was introduced.'

$list = @($xaml.SelectNodes("//*[local-name()='TableListView']"))
Assert-That ($list.Count -eq 1) "Expected one ListView-backed TableListView, found $($list.Count)."
Assert-That ($xamlText.Contains('ItemsSource="{x:Bind ViewModel.Items}"') -and $xamlText.Contains('ContainerContentChanging="OnContainerContentChanging"')) 'Installed packs no longer use the production collection and phased recycling callback.'
Assert-That ($xamlText.Contains('ChoosingItemContainer="OnChoosingItemContainer"') -and $xamlText.Contains('ItemClick="ListView_ItemClick"')) 'Manual virtualized-container preparation or set-open click handling changed.'
Assert-That ($xamlText.Contains('CanReorderItems="True"') -and $xamlText.Contains('CanDragItems="True"') -and $xamlText.Contains('AllowDrop="True"') -and $xamlText.Contains('DragItemsCompleted="ListView_DragItemsCompleted"')) 'Drag reorder support was removed from the installed packs list.'
Assert-That ($xamlText.Contains('SelectionMode="None"') -and $xamlText.Contains('ItemsPanelCornerRadius="{StaticResource AmugramMobileRadiusCard}"')) 'The existing list selection or rounded panel behavior changed.'

$featured = @($xaml.SelectNodes("//*[local-name()='BadgeButton']") | Where-Object { $_.GetAttribute('Click') -eq 'FeaturedStickers_Click' })
$archived = @($xaml.SelectNodes("//*[local-name()='BadgeButton']") | Where-Object { $_.GetAttribute('Click') -eq 'ArchivedStickers_Click' })
$masks = @($xaml.SelectNodes("//*[local-name()='BadgeButton']") | Where-Object { $_.GetAttribute('Click') -eq 'Masks_Click' })
Assert-That ($featured.Count -eq 1 -and $archived.Count -eq 1 -and $masks.Count -eq 1) 'Featured, archived, or mask destination tile is missing or duplicated.'
Assert-That ($featured[0].GetAttribute('Content') -eq '{CustomResource FeaturedStickers}' -and $featured[0].GetAttribute('AutomationProperties.Name') -eq '{CustomResource FeaturedStickers}') 'Featured sticker tile label or accessible name changed.'
Assert-That ($featured[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.FeaturedStickersCount, Mode=OneWay}' -and $featured[0].GetAttribute('BadgeVisibility').Contains('ViewModel.FeaturedStickersCount')) 'Trending sticker count/badge visibility is not preserved.'
Assert-That ($archived[0].GetAttribute('Content') -eq '{CustomResource ArchivedStickers}' -and $archived[0].GetAttribute('Badge') -eq '{x:Bind ViewModel.ArchivedStickersCount, Mode=OneWay}') 'Archived sticker count or destination label changed.'
Assert-That ($archived[0].GetAttribute('Visibility').Contains('ViewModel.ArchivedStickersCount')) 'The archived tile is not hidden when its count is zero.'
Assert-That ($masks[0].GetAttribute('Content') -eq '{CustomResource Masks}' -and $masks[0].GetAttribute('AutomationProperties.Name') -eq '{CustomResource Masks}') 'Mask tile label or accessible name changed.'

$tileGrid = $xaml.SelectSingleNode("//*[local-name()='Grid']/*[local-name()='Border'][@Grid.ColumnSpan='2']")
Assert-That ($null -ne $tileGrid) 'The featured destination no longer receives the primary, full-width tile position.'
Assert-That ($xamlText.Contains('Grid.Column="0"') -and $xamlText.Contains('Grid.Column="1"') -and $xamlText.Contains('Grid.Row="1"')) 'Archived and mask shortcuts no longer occupy distinct secondary tile positions.'
Assert-That ($xamlText.Contains('Glyph="&#xE989;"') -and $xamlText.Contains('Glyph="&#xE7B8;"') -and $xamlText.Contains('Glyph="&#xE997;"')) 'The three shortcut categories lost their corresponding visual icons.'

$expectedBindings = @(
    'ViewModel.Items',
    'ViewModel.FeaturedStickersCount, Mode=OneWay',
    'ViewModel.FeaturedStickersCount, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter',
    'ViewModel.ArchivedStickersCount, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter',
    'ViewModel.ArchivedStickersCount, Mode=OneWay, Converter={StaticResource BooleanToVisibilityConverter',
    'ViewModel.ArchivedStickersCount, Mode=OneWay',
    'ViewModel.SuggestCommand',
    'ConvertSuggest(ViewModel.SuggestStickers), Mode=OneWay',
    'ViewModel.PlayStickers, Mode=TwoWay',
    'ViewModel.IsLoopingEnabled, Mode=TwoWay'
)
$actualBindings = @([regex]::Matches($xamlText, 'x:Bind\s+([^}"]+)') | ForEach-Object { $_.Groups[1].Value.Trim() } | Sort-Object)
$expectedBindingsSorted = @($expectedBindings | Sort-Object)
Assert-That (($actualBindings -join "`n") -ceq ($expectedBindingsSorted -join "`n")) 'A sticker count, list, suggest, or animation setting binding changed.'

$expectedRoutes = [ordered]@{
    'FeaturedStickers_Click' = 'Frame.Navigate(typeof(SettingsStickersFeaturedPage))'
    'ArchivedStickers_Click' = 'Frame.Navigate(typeof(SettingsStickersArchivedPage))'
    'Masks_Click' = 'Frame.Navigate(typeof(SettingsMasksPage))'
}
foreach ($route in $expectedRoutes.GetEnumerator()) {
    Assert-That ($code.Contains("$($route.Key)(")) "Code-behind handler $($route.Key) is missing."
    Assert-That ($code.Contains($route.Value)) "Existing route for $($route.Key) changed."
}
$reorder = Get-MethodBlock $code 'private void ListView_DragItemsCompleted('
Assert-That ($reorder.Contains('DataPackageOperation.Move') -and $reorder.Contains('ViewModel.ReorderCommand.Execute(args.Items.FirstOrDefault())')) 'Move-drop ordering no longer invokes the existing ReorderCommand.'
$open = Get-MethodBlock $code 'private void ListView_ItemClick('
Assert-That ($open.Contains('ViewModel.StickerSetOpenCommand.Execute(e.ClickedItem)')) 'Installed set click no longer opens through the existing sticker-set command.'
$prepare = Get-MethodBlock $code 'private void OnChoosingItemContainer('
Assert-That ($prepare.Contains('new ListViewItem()') -and $prepare.Contains('StickerSet_ContextRequested') -and $prepare.Contains('args.IsContainerPrepared = true')) 'Recycled item container/context menu attachment changed.'
$context = Get-MethodBlock $code 'private void StickerSet_ContextRequested('
Assert-That ($context.Contains('ViewModel.StickerSetHideCommand') -and $context.Contains('ViewModel.StickerSetRemoveCommand') -and $context.Contains('args.ShowAt(flyout, element)')) 'Existing hide/remove context actions or flyout lifecycle changed.'
Assert-That ($viewModel.Contains('StickerSetOpenCommand = new RelayCommand<StickerSetInfo>(StickerSetOpenExecute)') -and $viewModel.Contains('StickerSetPopup.GetForCurrentView().ShowAsync(stickerSet.Id)')) 'The existing installed set detail popup command/lifecycle changed.'

$itemTemplate = $xaml.SelectSingleNode("//*[local-name()='TableListView']/*[local-name()='ListView.ItemTemplate']/*[local-name()='DataTemplate']")
Assert-That ($null -ne $itemTemplate) 'The virtualized installed-set row template is missing.'
$itemGrid = $itemTemplate.SelectSingleNode("./*[local-name()='Grid']")
$itemChildren = @($itemGrid.ChildNodes | Where-Object { $_.NodeType -eq 'Element' -and $_.LocalName -notin @('Grid.ColumnDefinitions', 'Grid.RowDefinitions') } | ForEach-Object { $_.LocalName })
$expectedChildren = @('Image', 'TextBlock', 'TextBlock', 'FontIcon')
Assert-That (($itemChildren -join ',') -eq ($expectedChildren -join ',')) 'Recycled list-item child order changed; code-behind expects Image/title/subtitle at indices 0/1/2.'
Assert-That ($xamlText.Contains('MinHeight="68"') -and $xamlText.Contains('Width="48"') -and $xamlText.Contains('ContainerContentChanging="OnContainerContentChanging"')) 'The already-redesigned installed row or its phased thumbnail load changed.'

$customResources = @([regex]::Matches($xamlText, '\{CustomResource\s+([^}\s]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    foreach ($key in $customResources) {
        $resourceFile = 'Resources.resw'
        $lookupKey = $key
        if ($key.StartsWith('Additional.', [StringComparison]::Ordinal)) {
            $resourceFile = 'Additional.resw'
            $lookupKey = $key.Substring('Additional.'.Length)
        }
        $resourcePath = Join-Path (Join-Path $appRoot "Strings/$culture") $resourceFile
        $resources = Read-Xml $resourcePath
        $node = $resources.SelectSingleNode("//*[local-name()='data' and @name='$lookupKey']")
        Assert-That ($null -ne $node -and -not [string]::IsNullOrWhiteSpace($node.value)) "Missing/empty $culture string resource '$key'."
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

Write-Output "PASS: $script:checks sticker shortcut hierarchy, XML, bindings, routes, drag/reorder, popup/context hooks, virtualization, RU/EN resources and Windows 10 Mobile 15063 preflight. Source checks only; no build or account sticker operation was performed."
