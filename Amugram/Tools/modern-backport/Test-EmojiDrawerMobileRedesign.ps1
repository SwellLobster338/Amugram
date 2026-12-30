$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Drawers/EmojiDrawer.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Drawers/EmojiDrawer.xaml.cs'
$panelPath = Join-Path $PSScriptRoot '../../Amugram/Controls/StickerPanel.xaml'
$panelCodePath = Join-Path $PSScriptRoot '../../Amugram/Controls/StickerPanel.xaml.cs'
$appPath = Join-Path $PSScriptRoot '../../Amugram/App.xaml'
$tokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$englishPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'
$russianPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'

$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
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
    throw "Missing EmojiDrawer XAML element named $name."
}

function Get-XamlResourceByKey([xml]$document, [string]$key) {
    foreach ($node in $document.SelectNodes('//*')) {
        if ($node.GetAttribute('Key', $xNamespace) -eq $key) { return $node }
    }
    throw "Missing EmojiDrawer XAML resource $key."
}

function Assert-LocalizedKey([xml]$document, [string]$name, [string]$language) {
    $entry = $document.SelectSingleNode('//*[local-name()="data" and @name="' + $name + '"]')
    if ($entry -eq $null -or [string]::IsNullOrWhiteSpace($entry.SelectSingleNode('./*[local-name()="value"]').InnerText)) {
        throw "Emoji drawer localization key $name is missing for $language."
    }
}

$root = $xaml.DocumentElement
if ($root.LocalName -ne 'UserControl' -or $root.GetAttribute('Class', $xNamespace) -ne 'Amugram.Controls.Drawers.EmojiDrawer') {
    throw 'EmojiDrawer root/class changed; the composer sticker panel can no longer instantiate it.'
}
$requiredNames = @(
    'EmojiCollection','RootGrid','OuterEllipse','ContentPresenter','FieldEmoji',
    'CustomEmojiSection','CustomEmojiPacks','CustomEmojiContent','CustomEmojiPackTitle','CustomEmojiPackCount',
    'CustomEmojiList','List','ToolbarContainer','Separator','SkinDefault','SkinFitz12','SkinFitz3','SkinFitz4',
    'SkinFitz5','SkinFitz6','Toolbar'
)
foreach ($name in $requiredNames) { [void](Get-XamlElementByName $xaml $name) }
$definedNames = @($xaml.SelectNodes('//*') | ForEach-Object { $_.GetAttribute('Name', $xNamespace) } | Where-Object { $_ })
if (($definedNames | Sort-Object -Unique).Count -ne $definedNames.Count) { throw 'EmojiDrawer XAML names must remain unique for generated fields and event wiring.' }

$rows = $xaml.SelectNodes('/*[local-name()="UserControl"]/*[local-name()="Grid"]/*[local-name()="Grid.RowDefinitions"]/*[local-name()="RowDefinition"]')
if ($rows.Count -ne 3 -or $rows[0].GetAttribute('Height') -ne 'Auto' -or
    $rows[1].GetAttribute('Height') -ne '' -or $rows[2].GetAttribute('Height') -ne 'Auto') {
    throw 'Emoji search, virtualized contents, and category controls must remain in three adaptive rows.'
}
$search = Get-XamlElementByName $xaml 'FieldEmoji'
$searchBorder = $search.ParentNode.ParentNode
if ($search.GetAttribute('Grid.Column') -ne '1' -or $search.GetAttribute('PlaceholderText') -ne '{CustomResource SearchEmojiHint}' -or
    $search.GetAttribute('TextChanged') -ne 'FieldEmoji_TextChanged' -or $search.GetAttribute('InputScope') -ne 'Search' -or
    $search.GetAttribute('Height') -ne '44' -or $search.GetAttribute('VerticalAlignment') -ne 'Center' -or
    $search.GetAttribute('VerticalContentAlignment') -ne 'Center' -or $search.GetAttribute('HorizontalAlignment') -ne 'Stretch' -or
    $search.GetAttribute('TextAlignment') -ne 'Left' -or $search.GetAttribute('Padding') -ne '0,0,0,0' -or
    $search.GetAttribute('Margin') -ne '4,0,12,0' -or $search.GetAttribute('AutomationProperties.Name') -ne '{CustomResource SearchEmojiHint}' -or
    $searchBorder.LocalName -ne 'Border' -or $searchBorder.GetAttribute('Grid.Row') -ne '0' -or
    $searchBorder.GetAttribute('CornerRadius') -ne '{StaticResource AmugramMobileRadiusCard}') {
    throw 'Search must stay in the top, keyboard-visible row with a localized accessible label and a 44-pixel input target.'
}
$toolbarContainer = Get-XamlElementByName $xaml 'ToolbarContainer'
if ($toolbarContainer.GetAttribute('Grid.Row') -ne '2') { throw 'Emoji category and skin-tone controls must remain in the lower navigation row.' }
$separator = Get-XamlElementByName $xaml 'Separator'
if ($separator.GetAttribute('Height') -ne '1' -or $separator.GetAttribute('VerticalAlignment') -ne 'Top') {
    throw 'The category strip divider must remain a one-pixel separator rather than cover the toolbar surface.'
}

$emojiList = Get-XamlElementByName $xaml 'List'
if ($emojiList.LocalName -ne 'GridView' -or $emojiList.GetAttribute('Grid.Row') -ne '1' -or
    $emojiList.GetAttribute('ItemsSource') -ne '{x:Bind EmojiCollection.View, Mode=OneWay}' -or
    $emojiList.GetAttribute('ChoosingItemContainer') -ne 'OnChoosingItemContainer' -or
    $emojiList.GetAttribute('ContainerContentChanging') -ne 'OnContainerContentChanging' -or
    $emojiList.GetAttribute('ItemClick') -ne 'ListView_ItemClick' -or $emojiList.GetAttribute('SelectionMode') -ne 'None') {
    throw 'The normal grouped emoji grid lost its collection binding, click route, or recycling handlers.'
}
$fluid = $emojiList.SelectSingleNode('./*[local-name()="FluidGridView.Triggers"]/*[local-name()="FluidGridViewTrigger"]')
$wrapGrid = $emojiList.SelectSingleNode('./*[local-name()="GridView.ItemsPanel"]//*[local-name()="ItemsWrapGrid"]')
if ($fluid -eq $null -or $fluid.GetAttribute('RowsOrColumns') -ne '7' -or $wrapGrid -eq $null -or
    $wrapGrid.GetAttribute('AreStickyGroupHeadersEnabled') -ne 'False') {
    throw 'The seven-column virtualized, responsive emoji grid changed its low-memory cell density.'
}
$normalStyle = $emojiList.SelectSingleNode('./*[local-name()="GridView.ItemContainerStyle"]/*[local-name()="Style"]')
if ($normalStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="Template"]') -ne $null -or
    $normalStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="MinHeight"]/@Value').Value -ne '44' -or
    $normalStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="UseSystemFocusVisuals"]/@Value').Value -ne 'True') {
    throw 'Emoji tiles must retain the native pressed/selected/focus template and minimum phone touch size.'
}
foreach ($templateName in @('EmojiTemplate','EmojiSkinTemplate')) {
    $template = Get-XamlResourceByKey $xaml $templateName
    if ($template.LocalName -ne 'DataTemplate' -or $template.SelectSingleNode('./*[local-name()="TextBlock" and @*[local-name()="Phase"]="0"]') -eq $null) {
        throw "$templateName lost phase-zero text rendering used by the recycled emoji list."
    }
}
$groupHeader = $emojiList.SelectSingleNode('./*[local-name()="GridView.GroupStyle"]//*[local-name()="GroupStyle.HeaderTemplate"]/*[local-name()="DataTemplate"]/*[local-name()="TextBlock"]')
if ($groupHeader -eq $null -or $groupHeader.GetAttribute('AutomationProperties.Name') -ne '{x:Bind Title}') {
    throw 'Emoji group headings lost their accessible names.'
}

$packs = Get-XamlElementByName $xaml 'CustomEmojiPacks'
$packBorder = $packs.SelectSingleNode('./*[local-name()="ListView.ItemTemplate"]/*[local-name()="DataTemplate"]/*[local-name()="Border"]')
if ($packs.GetAttribute('Height') -ne '48' -or $packs.GetAttribute('ItemClick') -ne 'CustomEmojiPacks_ItemClick' -or
    $packs.GetAttribute('ContainerContentChanging') -ne 'CustomEmojiPacks_ContainerContentChanging' -or
    $packs.GetAttribute('ScrollViewer.HorizontalScrollMode') -ne 'Enabled' -or
    $packBorder.GetAttribute('Width') -ne '44' -or $packBorder.SelectSingleNode('./*[local-name()="ContentControl"]') -eq $null -or
    $packBorder.GetAttribute('AutomationProperties.Name') -ne '{Binding Title}') {
    throw 'Installed custom-emoji packs lost their scrollable 44-pixel targets, accessible set name, or Border-to-holder recycle contract.'
}
$packStyle = $packs.SelectSingleNode('./*[local-name()="ListView.ItemContainerStyle"]/*[local-name()="Style"]')
if ($packStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="UseSystemFocusVisuals"]/@Value').Value -ne 'True' -or
    $packStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="MinHeight"]/@Value').Value -ne '44') {
    throw 'Custom-emoji pack entries lost their minimum tap height or system focus visuals.'
}

$customGrid = Get-XamlElementByName $xaml 'CustomEmojiList'
$customHolder = $customGrid.SelectSingleNode('./*[local-name()="GridView.ItemTemplate"]/*[local-name()="DataTemplate"]/*[local-name()="ContentControl"]')
$customStyle = $customGrid.SelectSingleNode('./*[local-name()="GridView.ItemContainerStyle"]/*[local-name()="Style"]')
if ($customGrid.GetAttribute('ItemClick') -ne 'CustomEmojiList_ItemClick' -or
    $customGrid.GetAttribute('ContainerContentChanging') -ne 'CustomEmojiList_ContainerContentChanging' -or
    $customHolder.GetAttribute('Width') -ne '36' -or $customHolder.GetAttribute('IsHitTestVisible') -ne 'False' -or
    $customHolder.GetAttribute('AutomationProperties.Name') -ne '{Binding Emoji}' -or
    $customStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="Width"]/@Value').Value -ne '44' -or
    $customStyle.SelectSingleNode('./*[local-name()="Setter" and @Property="UseSystemFocusVisuals"]/@Value').Value -ne 'True') {
    throw 'The selected custom-emoji grid must preserve Sticker identity, queued-file holder, recycling hooks, accessible emoji names, and 44-pixel focusable hit targets.'
}
if ((Get-XamlElementByName $xaml 'CustomEmojiContent').GetAttribute('Height')) { throw 'Selected custom emoji must continue to use available viewport height instead of a fixed-height panel.' }

$toolbar = Get-XamlElementByName $xaml 'Toolbar'
if ($toolbar.GetAttribute('ItemClick') -ne 'Toolbar_ItemClick' -or $toolbar.GetAttribute('SelectionChanged') -ne 'Toolbar_SelectionChanged' -or
    $toolbar.GetAttribute('ScrollViewer.HorizontalScrollMode') -ne 'Auto' -or $toolbar.GetAttribute('ScrollViewer.VerticalScrollMode') -ne 'Disabled') {
    throw 'Emoji category tap, selected-group synchronization, or horizontal scrolling changed.'
}

foreach ($handler in @('OnLoaded','FieldEmoji_TextChanged','CustomEmojiPacks_ItemClick','CustomEmojiPacks_ContainerContentChanging',
    'CustomEmojiList_ItemClick','CustomEmojiList_ContainerContentChanging','OnChoosingItemContainer','OnContainerContentChanging',
    'ListView_ItemClick','Toolbar_ItemClick','Toolbar_SelectionChanged','SkinTone_Click')) {
    if ($code -notmatch ('\b' + [regex]::Escape($handler) + '\s*\(')) { throw "EmojiDrawer XAML event target $handler has no code-behind method." }
}
foreach ($attribute in $xaml.SelectNodes('//@*')) {
    if ($attribute.LocalName -in @('Click','ItemClick','TextChanged','Loaded','ChoosingItemContainer','ContainerContentChanging','SelectionChanged')) {
        if ($code -notmatch ('\b' + [regex]::Escape($attribute.Value) + '\s*\(')) { throw "EmojiDrawer event target $($attribute.Value) has no code-behind method." }
    }
}

Assert-Contains $code 'CustomEmojiPacks.ItemsSource = _customEmojiPacks;' 'Installed pack collection binding changed.'
Assert-Contains $code 'CustomEmojiList.ItemsSource = _customEmoji;' 'Selected pack sticker collection binding changed.'
Assert-Contains $code 'sets.Sets.Take(24)' 'Custom emoji loading no longer bounds installed sets for mobile memory.'
Assert-Contains $code 'new GetStickerSet(info.Id)' 'Full custom-emoji sets are no longer fetched on selection only.'
Assert-Contains $code 'QueueCustomEmojiLoad(custom.CustomEmojiId, holder, 26, false);' 'Lazy pack-cover emoji loading or its small thumbnail budget changed.'
Assert-Contains $code 'QueueCustomEmojiLoad(custom.CustomEmojiId, holder, 32, false);' 'Lazy selected-pack emoji loading or its non-animated thumbnail mode changed.'
Assert-Contains $code 'args.InRecycleQueue' 'Custom emoji recycled-holder cleanup was removed.'
Assert-Contains $code 'recycled.Tag = null;' 'Recycled custom emoji holders no longer invalidate stale async results.'
Assert-Contains $code 'holder.IsHitTestVisible = false;' 'Custom emoji preview holder must keep taps routed to GridView ItemClick.'
Assert-Contains $code 'args.ItemContainer.ContentTemplateRoot is ContentControl holder' 'Selected custom emoji list holder identity changed.'
Assert-Contains $code 'ToolbarContainer.SizeChanged +=' 'Responsive skin-tone and category layout callback was removed.'
Assert-Contains $code 'wrapGrid.ItemWidth = Math.Floor(ToolbarContainer.ActualWidth / 10);' 'Category strip adaptive width calculation changed.'
Assert-Contains $code 'scrollingHost.ViewChanged += ScrollingHost_ViewChanged;' 'Emoji list no longer synchronizes the selected category on scroll.'
Assert-Contains $code 'Toolbar.SelectedItem = header.Content;' 'Selected emoji category synchronization was removed.'
Assert-Contains $code '_emojiSearchVersion++;' 'Stale emoji search responses are no longer invalidated on drawer deactivation.'
Assert-Contains $code 'requestVersion != _emojiSearchVersion' 'Obsolete emoji search results are no longer rejected.'
Assert-Contains $code 'EmojiCollection.Source = Toolbar.ItemsSource;' 'Clearing search no longer restores the original grouped emoji collection.'
Assert-Contains $code 'CustomEmojiClick?.Invoke(custom.CustomEmojiId' 'Custom emoji selection no longer returns the stable custom ID to the composer.'
Assert-Contains $code 'List.ScrollIntoView(e.ClickedItem, ScrollIntoViewAlignment.Leading);' 'Emoji category selection no longer scrolls the original grouped list.'
Assert-Contains $code 'public void Activate()' 'Emoji drawer activation lifecycle was removed.'
Assert-Contains $code 'public void Deactivate()' 'Emoji drawer deactivation lifecycle was removed.'
Assert-Contains $panel '<drawers:EmojiDrawer x:Name="EmojisRoot" ItemClick="Emojis_ItemClick"/>' 'Composer no longer hosts the emoji drawer.'
Assert-Contains $panelCode 'EmojisRoot.DataContext = StickersRoot.DataContext;' 'Emoji drawer no longer shares its per-view sticker VM.'
Assert-Contains $panelCode 'EmojisRoot.CustomEmojiClick +=' 'Custom emoji selection no longer routes to the composer.'
Assert-Contains $panelCode 'drawer.Activate();' 'Composer tab activation no longer activates the selected drawer.'
Assert-Contains $panelCode 'drawer?.Deactivate();' 'Composer tab changes no longer deactivate inactive drawers.'

Assert-LocalizedKey $english 'SearchEmojiHint' 'English'
Assert-LocalizedKey $russian 'SearchEmojiHint' 'Russian'
if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') { throw 'The application minimum API target is no longer Windows 10 version 15063.' }
Assert-Contains $app 'Themes/AmugramMobileTokens.xaml' 'Shared mobile design tokens are not globally registered.'
foreach ($token in @('AmugramMobileCanvasBrush','AmugramMobileSurfaceBrush','AmugramMobileSeparatorBrush','AmugramMobileRadiusCard','AmugramMobileTypeBody')) {
    Assert-Contains $tokens ('x:Key="' + $token + '"') "Missing shared mobile design token: $token."
    Assert-Contains $xaml.OuterXml ('{StaticResource ' + $token + '}') "EmojiDrawer does not use mobile design token $token."
}

Write-Output 'PASS: EmojiDrawer mobile search row, grid density, custom-emoji lazy loading, recycling, category/pack routes, theme focus states, localization, and API 15063 contracts are intact.'
