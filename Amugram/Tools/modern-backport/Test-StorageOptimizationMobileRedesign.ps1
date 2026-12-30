$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsStorageOptimizationPage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Settings/SettingsStorageOptimizationPage.xaml.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$genericPath = Join-Path $appRoot 'Themes/Generic.xaml'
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
    $document.Load((Resolve-Path $path))
    return $document
}

function Read-Text([string]$path) {
    return [IO.File]::ReadAllText((Resolve-Path $path))
}

$page = Read-Xml $pagePath
$tokens = Read-Xml $tokensPath
$pageText = Read-Text $pagePath
$pageCode = Read-Text $pageCodePath
$generic = Read-Text $genericPath
$project = Read-Text $projectPath
$appXaml = Read-Text $appXamlPath
$xamlNs = New-Object System.Xml.XmlNamespaceManager($page.NameTable)
$xamlNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$presentationNs = 'http://schemas.microsoft.com/winfx/2006/xaml/presentation'

Assert-That ($page.DocumentElement.LocalName -eq 'ContentPopup' -and $page.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -eq 'Amugram.Views.Settings.SettingsStorageOptimizationPage') 'The optimization UI must remain the runtime ContentPopup class.'
Assert-That ($pageText.Contains('TitleTemplate="{x:Null}"') -and $pageText.Contains('PrimaryButtonClick="ContentDialog_PrimaryButtonClick"') -and $pageText.Contains('SecondaryButtonClick="ContentDialog_SecondaryButtonClick"')) 'The popup title template or commit/cancel handlers changed.'
Assert-That ($pageText.Contains('AmugramMobileCanvasBrush') -and $pageText.Contains('AmugramMobileSurfaceCardStyle') -and $pageText.Contains('AmugramMobileTypeBody') -and $pageText.Contains('AmugramMobileSecondaryTextStyle')) 'The redesigned popup lost its shared mobile canvas, surface or readable typography.'
Assert-That ($appXaml.Contains('ms-appx:///Themes/AmugramMobileTokens.xaml')) 'The shared mobile token dictionary is no longer merged by App.xaml.'

$names = @($page.SelectNodes('//@x:Name', $xamlNs) | ForEach-Object { $_.Value })
$duplicates = @($names | Group-Object | Where-Object { $_.Count -gt 1 })
Assert-That ($duplicates.Count -eq 0) ('Duplicate named XAML parts: ' + (($duplicates | ForEach-Object Name) -join ', '))

$header = $page.SelectSingleNode("//*[local-name()='ContentDialog.Title']/*[local-name()='Grid']")
$title = $page.SelectSingleNode("//*[@x:Name='TitleChat']", $xamlNs)
$subtitle = $page.SelectSingleNode("//*[@x:Name='Subtitle']", $xamlNs)
Assert-That ($null -ne $header -and $header.GetAttribute('MinHeight') -eq '64') 'The dialog title area must fit a wrapped two-line chat name on a phone.'
Assert-That ($null -ne $title -and $title.GetAttribute('TextWrapping') -eq 'Wrap' -and $title.GetAttribute('MaxLines') -eq '2' -and $title.GetAttribute('TextTrimming') -eq 'CharacterEllipsis') 'Long localized chat names must wrap before truncating.'
Assert-That ($null -ne $subtitle -and $subtitle.GetAttribute('TextWrapping') -eq 'NoWrap' -and $subtitle.GetAttribute('MaxLines') -eq '1') 'The storage-size subtitle must remain legible without disrupting the title hierarchy.'
Assert-That ($pageCode.Contains('TitleChat.Text = chat == null ? Strings.Additional.SettingsStorageOtherChats : protoService.GetTitle(chat)') -and $pageCode.Contains('Subtitle.Text = FileSizeConverter.Convert(statistics.Size, true)') -and $pageCode.Contains('Photo.Source = chat == null ? null : PlaceholderHelper.GetChat')) 'The runtime popup header bindings for chat, size and photo changed.'

$list = $page.SelectSingleNode("//*[@x:Name='List']", $xamlNs)
$chart = $page.SelectSingleNode("//*[@x:Name='Chart']", $xamlNs)
$sizeLabel = $page.SelectSingleNode("//*[@x:Name='SizeLabel']", $xamlNs)
$unitLabel = $page.SelectSingleNode("//*[@x:Name='UnitLabel']", $xamlNs)
Assert-That ($null -ne $list -and $list.LocalName -eq 'TableListView' -and $list.GetAttribute('ContainerContentChanging') -eq 'OnContainerContentChanging' -and $list.GetAttribute('SelectionMode') -eq 'None') 'The virtualized category list, recycling handler or checkbox selection model changed.'
Assert-That ($list.GetAttribute('ScrollViewer.VerticalScrollBarVisibility') -eq 'Auto' -and $list.GetAttribute('ScrollViewer.VerticalScrollMode') -eq 'Enabled' -and $list.GetAttribute('ScrollViewer.HorizontalScrollBarVisibility') -eq 'Disabled' -and $list.GetAttribute('ScrollViewer.HorizontalScrollMode') -eq 'Disabled') 'The compact popup must scroll vertically without horizontal drift.'
Assert-That ($null -ne $chart -and $chart.LocalName -eq 'StorageChart' -and $chart.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw') 'The chart should remain decorative and excluded from screen-reader navigation.'
Assert-That ($null -ne $sizeLabel -and $null -ne $unitLabel -and $sizeLabel.ParentNode.LocalName -eq 'StackPanel' -and $unitLabel.ParentNode -eq $sizeLabel.ParentNode) 'The live selected-size number and unit must stay together in the summary card.'
$sizeHeading = $page.SelectSingleNode("//*[local-name()='TextBlock' and @Text='{CustomResource StorageOptimizationSelectedSize}']")
$explanation = $page.SelectSingleNode("//*[local-name()='TextBlock' and @Text='{CustomResource StorageOptimizationInfo}']")
Assert-That ($null -ne $sizeHeading -and $null -ne $explanation -and $explanation.GetAttribute('TextWrapping') -eq 'Wrap' -and $explanation.GetAttribute('TextTrimming') -eq 'None') 'The total size and effect of cache cleanup need localized, readable explanations.'

$itemsTemplate = $page.SelectSingleNode("//*[local-name()='ListView.ItemTemplate']/*[local-name()='DataTemplate']")
$check = $itemsTemplate.SelectSingleNode("*[local-name()='FauxCheckBox']")
$category = $itemsTemplate.SelectSingleNode(".//*[@x:Name='CategoryLabel']", $xamlNs)
$categorySize = $itemsTemplate.SelectSingleNode(".//*[@x:Name='CategorySizeLabel']", $xamlNs)
Assert-That ($null -ne $check -and $check.GetAttribute('Style') -eq '{StaticResource DefaultCheckBoxStyle}' -and $check.GetAttribute('Margin') -eq '0,2') 'Each cache category must remain a full-row FauxCheckBox with the existing checkbox template.'
Assert-That ($check.GetAttribute('AutomationProperties.Name') -eq '{Binding ElementName=CategoryLabel, Path=Text}' -and $check.GetAttribute('AutomationProperties.HelpText') -eq '{Binding ElementName=CategorySizeLabel, Path=Text}') 'Each selectable cache category must expose its live localized category and formatted size to accessibility tools.'
Assert-That ($null -ne $category -and $category.GetAttribute('TextWrapping') -eq 'Wrap' -and $category.GetAttribute('TextTrimming') -eq 'None' -and $category.GetAttribute('MaxLines') -eq '2') 'Category names must wrap on narrow screens without truncating their labels.'
Assert-That ($null -ne $categorySize -and $categorySize.GetAttribute('TextWrapping') -eq 'NoWrap' -and $categorySize.GetAttribute('MaxLines') -eq '1' -and $categorySize.GetAttribute('TextTrimming') -eq 'CharacterEllipsis') 'Category sizes must remain in a single readable line.'
Assert-That ($pageCode.Contains('args.ItemContainer.ContentTemplateRoot as CheckBox') -and $pageCode.Contains('check.Content as StackPanel') -and $pageCode.Contains('content.Children[0] as TextBlock') -and $pageCode.Contains('content.Children[1] as TextBlock')) 'The two child labels, in their current order, must remain compatible with the recycler.'
Assert-That ($pageCode.Contains('title.Text = item.Name') -and $pageCode.Contains('subtitle.Text = FileSizeConverter.Convert(item.Size, true)')) 'The visible category label and human-readable size must remain sourced from the current StorageChartItem.'

$style = $page.SelectSingleNode("//*[local-name()='Style' and @x:Key='DefaultCheckBoxStyle']", $xamlNs)
$minHeight = $style.SelectSingleNode("*[local-name()='Setter' and @Property='MinHeight']")
Assert-That ($null -ne $minHeight -and $minHeight.GetAttribute('Value') -eq '{StaticResource AmugramMobileRowMinimum}') 'Category selection targets must keep the shared mobile row minimum.'
$itemContainerStyle = $page.SelectSingleNode("//*[local-name()='ListView.ItemContainerStyle']/*[local-name()='Style']")
Assert-That ($null -ne $itemContainerStyle -and $itemContainerStyle.SelectSingleNode("*[local-name()='Setter' and @Property='HorizontalContentAlignment' and @Value='Stretch']") -ne $null -and $itemContainerStyle.SelectSingleNode("*[local-name()='Setter' and @Property='MinHeight' and @Value='{StaticResource AmugramMobileRowMinimum}']") -ne $null) 'Virtualized list rows must keep their full-width, touch-sized item containers.'

$resourceRefs = @([regex]::Matches($pageText, '\{CustomResource\s+([A-Za-z0-9_.]+)\s*\}') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    $resources = Read-Xml (Join-Path $appRoot "Strings/$culture/Resources.resw")
    foreach ($key in @('StorageOptimizationInfo', 'StorageOptimizationSelectedSize')) {
        Assert-That ($null -ne $resources.SelectSingleNode("/root/data[@name='$key']")) "Missing $culture localized cache explanation '$key'."
    }
    foreach ($resource in $resourceRefs) {
        if ($resource.StartsWith('Additional.', [StringComparison]::Ordinal)) { continue }
        Assert-That ($null -ne $resources.SelectSingleNode("/root/data[@name='$resource']")) "Missing $culture string resource '$resource' used in the optimization popup."
    }
}

$tokenNs = New-Object System.Xml.XmlNamespaceManager($tokens.NameTable)
$tokenNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$tokenKeys = @($tokens.SelectNodes('//*[@x:Key]', $tokenNs) | ForEach-Object { $_.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') })
foreach ($key in @([regex]::Matches($pageText, '\{(?:StaticResource|ThemeResource)\s+(AmugramMobile[A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)) {
    Assert-That ($tokenKeys -contains $key) "Undefined shared mobile token '$key'."
}

Assert-That ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The Windows 10 Mobile 15063 baseline changed.'
Assert-That ($pageText -notmatch 'Microsoft\.UI\.Xaml|\bmuxc:|NavigationView|ItemsRepeater|TeachingTip|CommandBarFlyout|TextLineBounds=') 'An API outside the Windows 10 Mobile 15063 XAML surface was introduced.'

'PASS: storage optimization mobile layout, dynamic accessible labels/sizes, virtualization, localized explanations, shared touch tokens and API 15063 preflight ({0} assertions). Source-only; no dialog was opened and no cleanup executed.' -f $script:checks
