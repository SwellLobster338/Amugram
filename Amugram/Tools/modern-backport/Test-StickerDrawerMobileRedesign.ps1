$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Drawers/StickerDrawer.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Drawers/StickerDrawer.xaml.cs'
$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Drawers/StickerDrawerViewModel.cs'
$panelPath = Join-Path $PSScriptRoot '../../Amugram/Controls/StickerPanel.xaml'
$panelCodePath = Join-Path $PSScriptRoot '../../Amugram/Controls/StickerPanel.xaml.cs'
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml'
$tokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$englishPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'
$russianPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'

$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$panel = [IO.File]::ReadAllText((Resolve-Path $panelPath))
$panelCode = [IO.File]::ReadAllText((Resolve-Path $panelCodePath))
$app = [IO.File]::ReadAllText((Resolve-Path $appPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$english = [xml][IO.File]::ReadAllText((Resolve-Path $englishPath))
$russian = [xml][IO.File]::ReadAllText((Resolve-Path $russianPath))
$xNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

function Assert-Contains([string]$text, [string]$expected, [string]$message) {
    if (-not $text.Contains($expected)) { throw $message }
}

function Get-XamlElementByName([xml]$document, [string]$name) {
    foreach ($node in $document.SelectNodes('//*')) {
        if ($node.GetAttribute('Name', $xNamespace) -eq $name) { return $node }
    }
    throw "Missing StickerDrawer XAML element named $name."
}

function Assert-LocalizedKey([xml]$document, [string]$name, [string]$language) {
    $entry = $document.SelectSingleNode('//*[local-name()="data" and @name="' + $name + '"]')
    if ($entry -eq $null -or [string]::IsNullOrWhiteSpace($entry.SelectSingleNode('./*[local-name()="value"]').InnerText)) {
        throw "Sticker drawer localization key $name is missing for $language."
    }
}

$root = $xaml.DocumentElement
if ($root.LocalName -ne 'UserControl' -or $root.GetAttribute('Class', $xNamespace) -ne 'Amugram.Controls.Drawers.StickerDrawer') {
    throw 'StickerDrawer root/class changed; the composer sticker panel can no longer instantiate it.'
}

$requiredNames = @('StickersSource','StickersRoot','FieldStickers','ClearSearchButton','Stickers','SearchProgress','NoStickersLabel','ToolbarContainer','Separator','Toolbar')
foreach ($name in $requiredNames) { [void](Get-XamlElementByName $xaml $name) }
$definedNames = @($xaml.SelectNodes('//*') | ForEach-Object { $_.GetAttribute('Name', $xNamespace) } | Where-Object { $_ })
if (($definedNames | Sort-Object -Unique).Count -ne $definedNames.Count) { throw 'StickerDrawer XAML names must remain unique for generated fields and lifecycle wiring.' }

$rows = $xaml.SelectNodes('/*[local-name()="UserControl"]/*[local-name()="Grid"]/*[local-name()="Grid.RowDefinitions"]/*[local-name()="RowDefinition"]')
if ($rows.Count -ne 3 -or $rows[0].GetAttribute('Height') -ne 'Auto' -or
    $rows[1].GetAttribute('Height') -ne '' -or $rows[2].GetAttribute('Height') -ne 'Auto') {
    throw 'Sticker search, scrollable set contents, and saved-pack strip must remain separate adaptive rows.'
}

$search = Get-XamlElementByName $xaml 'FieldStickers'
$clear = Get-XamlElementByName $xaml 'ClearSearchButton'
$searchShell = $search.ParentNode.ParentNode
if ($search.LocalName -ne 'TextBox' -or $search.GetAttribute('TextChanged') -ne 'FieldStickers_TextChanged' -or
    $search.GetAttribute('InputScope') -ne 'Search' -or $search.GetAttribute('MinHeight') -ne '44' -or
    $search.GetAttribute('AutomationProperties.Name') -ne '{CustomResource SearchStickersHint}' -or
    $search.GetAttribute('PlaceholderText') -ne '{CustomResource SearchStickersHint}') {
    throw 'Sticker search lost its localized mobile keyboard, touch height, accessible label, or query handler.'
}
if ($clear.LocalName -ne 'Button' -or $clear.GetAttribute('Click') -ne 'ClearSearch_Click' -or
    $clear.GetAttribute('MinWidth') -ne '44' -or $clear.GetAttribute('MinHeight') -ne '44' -or
    $clear.GetAttribute('AutomationProperties.Name') -ne '{CustomResource ClearSearch}') {
    throw 'The clear-search action lost its 44-pixel target, accessible label, or clearing handler.'
}
if ($searchShell.LocalName -ne 'Border' -or $searchShell.GetAttribute('CornerRadius') -ne '{StaticResource AmugramMobileRadiusCard}') {
    throw 'The phone search control no longer uses a single bounded surface around its icon, field, and clear action.'
}

$stickers = Get-XamlElementByName $xaml 'Stickers'
if ($stickers.LocalName -ne 'GridView' -or $stickers.GetAttribute('Grid.Row') -ne '1' -or
    $stickers.GetAttribute('ItemsSource') -ne '{x:Bind StickersSource.View, Mode=OneWay}' -or
    $stickers.GetAttribute('IsItemClickEnabled') -ne 'True' -or $stickers.GetAttribute('SelectionMode') -ne 'None' -or
    $stickers.GetAttribute('ItemClick') -ne 'Stickers_ItemClick' -or
    $stickers.GetAttribute('ChoosingGroupHeaderContainer') -ne 'OnChoosingGroupHeaderContainer' -or
    $stickers.GetAttribute('ChoosingItemContainer') -ne 'OnChoosingItemContainer' -or
    $stickers.GetAttribute('ContainerContentChanging') -ne 'OnContainerContentChanging' -or
    $stickers.GetAttribute('Loaded') -ne 'Stickers_Loaded') {
    throw 'Sticker results lost their grouped binding, selection/click semantics, lazy group load, or virtualized-container lifecycle hooks.'
}
$source = Get-XamlElementByName $xaml 'StickersSource'
if ($source.LocalName -ne 'CollectionViewSource' -or
    $source.GetAttribute('Source') -ne '{x:Bind ViewModel.Stickers, Mode=OneWay}' -or
    $source.GetAttribute('ItemsPath') -ne 'Stickers' -or $source.GetAttribute('IsSourceGrouped') -ne 'True') {
    throw 'The grouped sticker-set collection source changed.'
}
$panelTemplate = $stickers.SelectSingleNode('./*[local-name()="GridView.ItemsPanel"]//*[local-name()="ItemsWrapGrid"]')
$fluidTrigger = $xaml.SelectSingleNode('//*[local-name()="FluidGridView.Triggers"]/*[local-name()="FluidGridViewTrigger"]')
if ($panelTemplate -eq $null -or $panelTemplate.GetAttribute('AreStickyGroupHeadersEnabled') -ne 'False' -or
    $fluidTrigger -eq $null -or $fluidTrigger.GetAttribute('RowsOrColumns') -ne '5') {
    throw 'The five-column virtualized, responsive sticker grid changed its low-memory cell density.'
}
$itemRoot = $stickers.SelectSingleNode('./*[local-name()="GridView.ItemTemplate"]/*[local-name()="DataTemplate"]/*[local-name()="Grid"]')
if ($itemRoot -eq $null -or $itemRoot.GetAttribute('AutomationProperties.Name') -ne '{Binding Emoji}' -or
    $itemRoot.SelectSingleNode('./*[local-name()="Image"]') -eq $null) {
    throw 'Sticker tiles must retain their lightweight image hierarchy and accessible emoji label.'
}

$toolbarContainer = Get-XamlElementByName $xaml 'ToolbarContainer'
$toolbar = Get-XamlElementByName $xaml 'Toolbar'
if ($toolbarContainer.GetAttribute('Grid.Row') -ne '2' -or $toolbarContainer.GetAttribute('Height') -ne '60' -or
    $toolbar.GetAttribute('ItemsSource') -ne '{x:Bind ViewModel.SavedStickers}' -or
    $toolbar.GetAttribute('ItemClick') -ne 'Toolbar_ItemClick' -or
    $toolbar.GetAttribute('ContainerContentChanging') -ne 'Toolbar_ContainerContentChanging' -or
    $toolbar.GetAttribute('ScrollViewer.HorizontalScrollMode') -ne 'Auto' -or
    $toolbar.GetAttribute('ScrollViewer.VerticalScrollMode') -ne 'Disabled') {
    throw 'The pack strip lost its saved-set binding, horizontal touch navigation, or recycled-thumbnail handler.'
}
$toolbarItemStyle = $xaml.SelectSingleNode('//*[local-name()="ListView.ItemContainerStyle"]/*[local-name()="Style"]')
if ($toolbarItemStyle -eq $null -or
    $toolbarItemStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="Width"]/@Value').Value -ne '56' -or
    $toolbarItemStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="Height"]/@Value').Value -ne '56' -or
    $toolbarItemStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="UseSystemFocusVisuals"]/@Value').Value -ne 'True') {
    throw 'Pack selection icons must retain a 56-pixel target and native keyboard/focus visuals.'
}
if ($xaml.SelectSingleNode('//*[local-name()="ListViewItemPresenter" and @SelectedBackground and @PressedBackground and @FocusBorderBrush]') -eq $null) {
    throw 'Theme-aware pressed, selected, and focus states were removed from the pack strip.'
}

foreach ($handler in @('FieldStickers_TextChanged','ClearSearch_Click','OnChoosingGroupHeaderContainer','OnChoosingItemContainer','OnContainerContentChanging','Stickers_ItemClick','Stickers_Loaded','Toolbar_ItemClick','Toolbar_ContainerContentChanging')) {
    if ($code -notmatch ('\b' + [regex]::Escape($handler) + '\s*\(')) { throw "StickerDrawer XAML event target $handler has no code-behind method." }
}
foreach ($attribute in $xaml.SelectNodes('//@*')) {
    if ($attribute.LocalName -in @('Click','ItemClick','TextChanged','Loaded','ChoosingGroupHeaderContainer','ChoosingItemContainer','ContainerContentChanging')) {
        if ($code -notmatch ('\b' + [regex]::Escape($attribute.Value) + '\s*\(')) { throw "StickerDrawer event target $($attribute.Value) has no code-behind method." }
    }
}

Assert-Contains $code 'Observable.FromEventPattern<TextChangedEventArgs>(FieldStickers, "TextChanged")' 'Search throttle no longer observes the named field.'
Assert-Contains $code 'var generation = _searchGeneration;' 'Async query progress no longer tracks the active search generation.'
Assert-Contains $code 'ReferenceEquals(ViewModel?.SearchStickers, items)' 'Stale async search results are no longer rejected.'
Assert-Contains $code 'UpdateSearchIndicators();' 'Accessible search progress and clear-button state synchronization was removed.'
Assert-Contains $code 'args.Group is StickerSetViewModel group && !group.IsLoaded' 'Sticker-set full data is no longer loaded lazily per group.'
Assert-Contains $code 'new GetStickerSet(group.Id)' 'Lazy set load request was removed.'
Assert-Contains $code 'if (args.InRecycleQueue)' 'Sticker thumbnail recycled-container cleanup was removed.'
Assert-Contains $code 'var photo = content.Children[0] as Image;' 'The thumbnail child-index contract changed.'
Assert-Contains $code 'while (content.Children.Count > 1)' 'Recycled sticker item image cleanup was removed.'
Assert-Contains $code 'scrollingHost.ViewChanged += ScrollingHost_ViewChanged;' 'Pack-strip selection no longer follows scrolling set headers.'
Assert-Contains $code 'Toolbar.SelectedItem = header.Content;' 'Selected pack synchronization was removed.'
Assert-Contains $code 'Stickers.ScrollIntoView(e.ClickedItem, ScrollIntoViewAlignment.Leading);' 'Pack selection no longer scrolls the corresponding set into view.'
Assert-Contains $code 'public void Activate()' 'Sticker drawer activation lifecycle was removed.'
Assert-Contains $code 'public void Deactivate()' 'Sticker drawer deactivation lifecycle was removed.'
Assert-Contains $code 'ViewModel.Aggregator.Subscribe(this);' 'Sticker-file updates no longer subscribe while the drawer is active.'
Assert-Contains $code 'ViewModel.Aggregator.Unsubscribe(this);' 'Sticker-file updates no longer detach when the drawer is inactive.'
Assert-Contains $panel '<drawers:StickerDrawer x:Name="StickersRoot"/>' 'Composer no longer hosts this sticker drawer.'
Assert-Contains $panelCode 'StickersRoot.DataContext = StickerDrawerViewModel.GetForCurrentView(protoService.SessionId);' 'Composer view-model lifetime contract changed.'
Assert-Contains $panelCode 'StickersRoot.ItemClick = Stickers_ItemClick;' 'Sticker selection no longer routes to the composer.'
Assert-Contains $panelCode 'drawer.Activate();' 'Composer tab activation no longer activates the selected drawer.'
Assert-Contains $panelCode 'drawer?.Deactivate();' 'Composer tab changes no longer deactivate inactive drawers.'
Assert-Contains $viewModel 'public MvxObservableCollection<StickerSetViewModel> Stickers => SearchStickers ??' 'Search results no longer replace the saved-set collection only while querying.'
Assert-Contains $viewModel 'await Task.Delay(Constants.TypingTimeout * 2 / 3, cancellation.Token);' 'Sticker query debounce/cancellation lifecycle changed.'
Assert-Contains $viewModel 'MaxEmojiStickerResults = 200' 'Sticker search result memory limit changed.'

Assert-LocalizedKey $english 'SearchStickersHint' 'English'
Assert-LocalizedKey $russian 'SearchStickersHint' 'Russian'
Assert-LocalizedKey $english 'ClearSearch' 'English'
Assert-LocalizedKey $russian 'ClearSearch' 'Russian'
Assert-LocalizedKey $english 'NoStickersFound' 'English'
Assert-LocalizedKey $russian 'NoStickersFound' 'Russian'

if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') { throw 'The application minimum API target is no longer Windows 10 version 15063.' }
Assert-Contains $app 'Themes/AmugramMobileTokens.xaml' 'Shared mobile design tokens are not globally registered.'
foreach ($token in @('AmugramMobileCanvasBrush','AmugramMobileSurfaceBrush','AmugramMobileSeparatorBrush','AmugramMobileRadiusCard')) {
    Assert-Contains $tokens ('x:Key="' + $token + '"') "Missing shared mobile design token: $token."
    Assert-Contains $xaml.OuterXml ('{StaticResource ' + $token + '}') "StickerDrawer does not use mobile design token $token."
}
if ($xaml.OuterXml -match '#[0-9A-Fa-f]{6}') { throw 'StickerDrawer introduced a fixed color that bypasses user themes.' }

Write-Output 'PASS: StickerDrawer mobile search, grouped sticker virtualization, lazy loading, recycling, pack-scroll synchronization, lifecycle, localization, accessibility, theme states, and API 15063 contracts are intact.'
