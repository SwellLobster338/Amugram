$ErrorActionPreference = 'Stop'

function Read-Xml([string]$path) {
    $document = New-Object System.Xml.XmlDocument
    $document.PreserveWhitespace = $true
    $document.Load((Join-Path $PSScriptRoot $path))
    return $document
}

function Assert-True([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Assert-Contains([string]$text, [string]$value, [string]$message) {
    Assert-True ($text.Contains($value)) $message
}

$galleryPath = '../../Amugram/Controls/Gallery/GalleryView.xaml'
$contentPath = '../../Amugram/Controls/Gallery/GalleryContentView.xaml'
$gallery = Read-Xml $galleryPath
$content = Read-Xml $contentPath

$namespaces = New-Object System.Xml.XmlNamespaceManager($gallery.NameTable)
$namespaces.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$namespaces.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')

$galleryText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $galleryPath))
$contentText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $contentPath))
$codePath = '../../Amugram/Controls/Gallery/GalleryView.xaml.cs'
$codeText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $codePath))
$contentCodePath = '../../Amugram/Controls/Gallery/GalleryContentView.xaml.cs'
$contentCodeText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $contentCodePath))

$names = @($gallery.SelectNodes('//*[@x:Name]', $namespaces) | ForEach-Object {
    $_.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml')
})
$requiredNames = @(
    'Transport', 'Layer', 'Preview', 'ScrollingHost', 'LayoutRoot',
    'Element2', 'Element0', 'Element1', 'TopBar', 'PreviousMediaButton',
    'NextMediaButton', 'EllipsisIcon', 'BotBar', 'Caption', 'Details',
    'MediaPlayerPresenter'
)
foreach ($name in $requiredNames) {
    Assert-True ($names -contains $name) "Gallery viewer lost required x:Name '$name'."
}

Assert-Contains $galleryText 'x:Class="Amugram.Controls.Gallery.GalleryView"' 'Gallery page class changed.'
Assert-Contains $galleryText 'Loaded="OnLoaded"' 'Gallery load handler changed.'
Assert-Contains $galleryText 'Unloaded="OnUnloaded"' 'Gallery unload handler changed.'
Assert-Contains $galleryText 'Switch="Transport_Switch"' 'Media transport switch route changed.'
Assert-Contains $galleryText 'Loaded="Preview_ImageOpened"' 'Single-item preview event changed.'
Assert-Contains $galleryText 'x:Name="Preview" Loaded="Preview_ImageOpened" ContextRequested="ImageView_ContextRequested"' 'Initial transition preview lost its media context menu route.'
Assert-Contains $galleryText 'ViewChanged="ScrollingHost_ViewChanged"' 'Swipe paging event changed.'
Assert-Contains $galleryText 'HorizontalSnapPointsChanged="LayoutRoot_HorizontalSnapPointsChanged"' 'Snap-point callback changed.'
Assert-Contains $galleryText 'ContextRequested="ImageView_ContextRequested"' 'Gallery context menu route changed.'
Assert-Contains $galleryText 'Click="BackButton_Click"' 'Gallery back route changed.'
Assert-Contains $galleryText 'Click="PreviousMedia_Click"' 'Previous-media route changed.'
Assert-Contains $galleryText 'Click="NextMedia_Click"' 'Next-media route changed.'
Assert-Contains $galleryText 'Command="{x:Bind ViewModel.StickersCommand}"' 'Stickers command binding changed.'
Assert-Contains $galleryText 'Click="Compact_Click"' 'Picture-in-Picture route changed.'
Assert-Contains $galleryText 'Click="Menu_ContextRequested"' 'Gallery menu route changed.'
Assert-Contains $galleryText 'Click="{x:Bind ViewModel.SelectedItem.Share, Mode=OneWay}"' 'Share command binding changed.'
Assert-Contains $galleryText 'ViewModel.SelectedItem.Caption' 'Caption binding was lost.'
Assert-Contains $galleryText 'ViewModel.Position, ViewModel.TotalItems' 'Photo count binding was lost.'
Assert-Contains $galleryText 'RequestedTheme="Dark"' 'Immersive dark media surface changed.'

$panel = $gallery.SelectSingleNode('//*[@x:Name="LayoutRoot" and local-name()="GalleryPanel"]', $namespaces)
Assert-True ($panel -ne $null) 'Three-surface swipe gallery panel was not found.'
Assert-True ($panel.SelectNodes('.//*[local-name()="ColumnDefinition"]', $namespaces).Count -eq 3) 'Swipe panel must retain exactly three virtualized media slots.'
foreach ($name in @('Element2', 'Element0', 'Element1')) {
    $slot = $gallery.SelectSingleNode("//*[@x:Name='$name']", $namespaces)
    Assert-True ($slot -ne $null) "Missing swipe slot $name."
}

$header = $gallery.SelectSingleNode('//*[local-name()="GalleryTransportControls.Header"]', $namespaces)
Assert-True ($header -ne $null) 'Media viewer header is missing.'
$headerButtons = $header.SelectNodes('.//*[local-name()="GlyphButton" or local-name()="Button"]', $namespaces)
Assert-True ($headerButtons.Count -eq 5) 'The media header should keep navigation and frequent visual actions without placing the menu in the hard-to-reach top corner.'
foreach ($button in $headerButtons) {
    Assert-True ($button.GetAttribute('Height') -eq '48' -and $button.GetAttribute('Width') -eq '48') 'A gallery header control no longer provides a 48px touch target.'
}
Assert-Contains $galleryText 'AutomationProperties.Name="{CustomResource AccDescrStickers}"' 'Stickers action is missing its localized accessible name.'
Assert-Contains $galleryText 'AutomationProperties.Name="{CustomResource AccDescrPipMode}"' 'Picture-in-Picture action is missing its localized accessible name.'
Assert-Contains $galleryText 'AutomationProperties.Name="{CustomResource ShareFile}"' 'Share action is missing its localized accessible name.'
Assert-True ($header.SelectNodes('.//*[@Click="Menu_ContextRequested"]', $namespaces).Count -eq 0) 'More media actions remain in the top toolbar instead of the reachable bottom action dock.'

$caption = $gallery.SelectSingleNode('//*[@x:Name="Caption"]', $namespaces)
Assert-True ($caption.GetAttribute('TextWrapping') -eq 'Wrap' -and $caption.GetAttribute('MaxLines') -eq '4') 'Caption wrapping limit changed.'
$footer = $gallery.SelectSingleNode('//*[@x:Name="BotBar"]', $namespaces)
$footerRows = $footer.SelectNodes('./*[local-name()="Grid.RowDefinitions"]/*[local-name()="RowDefinition"]', $namespaces)
Assert-True ($footerRows.Count -eq 2 -and $footerRows[1].GetAttribute('Height') -eq 'Auto') 'Gallery footer keeps its attribution and bottom action dock in a compact auto-sized row.'
$details = $gallery.SelectSingleNode('//*[@x:Name="Details"]', $namespaces)
$detailsContent = $details.SelectSingleNode('./*[local-name()="StackPanel"]', $namespaces)
Assert-True ($details -ne $null -and -not $details.HasAttribute('Height') -and $detailsContent.GetAttribute('MinHeight') -eq '56') 'Attribution must retain its touch-height when visible while collapsing fully when no sender is available.'
$share = $gallery.SelectSingleNode('//*[local-name()="GlyphButton" and @Click="{x:Bind ViewModel.SelectedItem.Share, Mode=OneWay}"]', $namespaces)
Assert-True ($share -ne $null -and $share.GetAttribute('Height') -eq '48' -and $share.GetAttribute('Width') -eq '48') 'Share button no longer has its original binding or touch target.'
$footerActions = $footer.SelectSingleNode('./*[local-name()="StackPanel" and @x:Name="FooterActions"]', $namespaces)
Assert-True ($footerActions -ne $null -and $footerActions.GetAttribute('Orientation') -eq 'Horizontal') 'Reachable lower-edge action dock is missing or not laid out as a compact mobile row.'
$more = $footerActions.SelectSingleNode('./*[local-name()="Button" and @Click="Menu_ContextRequested"]', $namespaces)
$footerShare = $footerActions.SelectSingleNode('./*[local-name()="GlyphButton" and @Click="{x:Bind ViewModel.SelectedItem.Share, Mode=OneWay}"]', $namespaces)
Assert-True ($more -ne $null -and $more.GetAttribute('Height') -eq '48' -and $more.GetAttribute('Width') -eq '48' -and $more.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AccDescrMoreOptions}') 'More-options menu must be reachable at the bottom with its 48px accessible control.'
Assert-True ($footerShare -ne $null -and $footerShare.GetAttribute('Height') -eq '48' -and $footerShare.GetAttribute('Width') -eq '48') 'Share must remain inside the new lower-edge action dock.'
Assert-Contains $codeText 'flyout.Placement = FlyoutPlacementMode.Top;' 'The relocated bottom menu is not anchored to open into the visible media area.'

foreach ($handler in @(
    'OnLoaded', 'OnUnloaded', 'Preview_ImageOpened', 'Transport_Switch',
    'LayoutRoot_HorizontalSnapPointsChanged', 'ScrollingHost_ViewChanged',
    'BackButton_Click', 'PreviousMedia_Click', 'NextMedia_Click',
    'Compact_Click', 'Menu_ContextRequested', 'ImageView_ContextRequested'
)) {
    Assert-True ($codeText -match "\b$([regex]::Escape($handler))\s*\(") "Code-behind event handler '$handler' is missing."
}

$contentScroll = $content.SelectSingleNode('//*[local-name()="ScrollViewer" and @x:Name="ScrollingHost"]', $namespaces)
Assert-True ($contentScroll -ne $null -and $contentScroll.GetAttribute('ZoomMode') -eq 'Enabled' -and $contentScroll.GetAttribute('MinZoomFactor') -eq '1' -and $contentScroll.GetAttribute('MaxZoomFactor') -eq '4') 'Photo zoom and pan contract changed.'
$texture = $content.SelectSingleNode('//*[@x:Name="Texture"]', $namespaces)
Assert-True ($texture -ne $null -and $texture.GetAttribute('Stretch') -eq 'UniformToFill') 'Photo/video fit and crop behavior changed.'
Assert-Contains $contentText 'Click="Button_Click"' 'Media download/play action route changed.'
Assert-Contains $contentText 'Tapped="SpoilerOverlay_Tapped"' 'Spoiler reveal action route changed.'
Assert-Contains $contentText 'AutomationProperties.Name="{CustomResource OpenFile}"' 'Media action control lost its localized accessible name.'
Assert-Contains $contentText 'Text="{CustomResource Additional.RichReveal}"' 'Spoiler hint is no longer localized through the existing RU/EN resource.'
Assert-Contains $contentText 'AutomationProperties.Name="{CustomResource Additional.RichReveal}"' 'Spoiler reveal surface has no localized screen-reader label.'
foreach ($resourceKey in @('Strings.Resources.AccActionCancelDownload', 'Strings.Resources.SendingFile', 'Strings.Resources.TapToDownload', 'Strings.Resources.AccActionPlay', 'Strings.Resources.OpenFile')) {
    Assert-Contains $contentCodeText $resourceKey "Accessible media action state '$resourceKey' was removed."
}
Assert-Contains $contentCodeText 'AutomationProperties.SetName(Button, name);' 'The file action accessible name no longer follows its current download/play state.'

$projectPath = '../../Amugram/Amugram.csproj'
$project = Read-Xml $projectPath
$minVersion = $project.SelectSingleNode('//*[local-name()="TargetPlatformMinVersion"]')
Assert-True ($minVersion -ne $null -and $minVersion.InnerText -eq '10.0.15063.0') 'Project API floor is no longer Windows 10 Mobile 15063.'
$overlayPath = '../../Amugram/Controls/OverlayPage.cs'
$overlayText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $overlayPath))
Assert-Contains $overlayText 'VisibleBounds' 'Overlay host no longer responds to safe-area bounds.'
Assert-Contains $overlayText 'TitleBar.Height' 'Overlay host title-bar inset changed.'

$templatePath = '../../Amugram/Themes/Generic.xaml'
$template = Read-Xml $templatePath
$transportStyle = $template.SelectSingleNode('//*[local-name()="Style" and @TargetType="gallery:GalleryTransportControls"]', $namespaces)
Assert-True ($transportStyle -ne $null) 'GalleryTransportControls runtime style is missing.'
$headerPresenter = $transportStyle.SelectSingleNode('.//*[local-name()="ContentPresenter" and @Content="{TemplateBinding Header}"]', $namespaces)
$contentPresenter = $transportStyle.SelectSingleNode('.//*[local-name()="ContentPresenter" and @Content="{TemplateBinding Content}"]', $namespaces)
$footerPresenter = $transportStyle.SelectSingleNode('.//*[local-name()="ContentPresenter" and @Content="{TemplateBinding Footer}"]', $namespaces)
Assert-True ($headerPresenter -ne $null -and $contentPresenter -ne $null -and $footerPresenter -ne $null) 'Gallery template does not compose its actual header, media surface and footer presenters.'
$headerGrid = $transportStyle.SelectSingleNode('.//*[@x:Name="HeaderPanelGrid"]', $namespaces)
$controlPanel = $transportStyle.SelectSingleNode('.//*[@x:Name="ControlPanelGrid"]', $namespaces)
Assert-True ($headerGrid.GetAttribute('VerticalAlignment') -eq 'Top' -and $controlPanel.GetAttribute('VerticalAlignment') -eq 'Bottom') 'Gallery chrome no longer overlays the media surface at the top and bottom.'

foreach ($route in @(
    '../../Amugram/Views/ChatView.Bubbles.xaml.cs',
    '../../Amugram/Views/ChatView.xaml.cs',
    '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs',
    '../../Amugram/Views/ProfilePage.xaml.cs',
    '../../Amugram/Views/InstantPage.xaml.cs'
)) {
    $routeText = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $route))
    Assert-Contains $routeText 'GalleryView.GetForCurrentView().ShowAsync' "GalleryView runtime route was removed from $route."
}
$contentModelPath = '../../Amugram/ViewModels/Gallery/GalleryContent.cs'
$photoModelPath = '../../Amugram/ViewModels/Gallery/GalleryPhoto.cs'
$contentModel = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $contentModelPath))
$photoModel = [IO.File]::ReadAllText((Join-Path $PSScriptRoot $photoModelPath))
Assert-Contains $contentModel 'public virtual object From { get; private set; }' 'Default sender metadata contract changed.'
Assert-Contains $contentModel 'public virtual bool CanShare { get; private set; }' 'Default share availability contract changed.'
Assert-Contains $photoModel 'public override string Caption => _caption;' 'Instant-page standalone photo caption model changed.'
Assert-True ($photoModel -notmatch 'override object From|override bool CanShare') 'Standalone instant-page photos no longer exercise the empty-attribution footer state.'

Assert-Contains $codeText 'LayoutRoot.SnapPointWidth = (float)availableSize.Width;' 'Swipe page width no longer follows available phone width.'
Assert-Contains $codeText 'Element0.Width = availableSize.Width;' 'Recycled gallery slots no longer follow viewport width.'
Assert-Contains $codeText 'viewModel.OpenMessage(viewModel.Items[index]);' 'Selected media no longer opens through its runtime view model.'

foreach ($culture in @('en', 'ru')) {
    $resourcePath = "../../Amugram/Strings/$culture/Resources.resw"
    $resources = Read-Xml $resourcePath
    $resourceNames = @($resources.SelectNodes('//*[local-name()="data"]') | ForEach-Object { $_.GetAttribute('name') })
    $keys = [regex]::Matches($galleryText, '\{CustomResource\s+([A-Za-z0-9_]+)') | ForEach-Object { $_.Groups[1].Value } | Select-Object -Unique
    foreach ($key in $keys) {
        Assert-True ($resourceNames -contains $key) "CustomResource '$key' is missing from $culture gallery localization."
    }
    foreach ($key in @('AccActionCancelDownload', 'SendingFile', 'TapToDownload', 'AccActionPlay', 'OpenFile')) {
        Assert-True ($resourceNames -contains $key) "$culture resources are missing accessible media action label '$key'."
    }

    $additional = Read-Xml "../../Amugram/Strings/$culture/Additional.resw"
    Assert-True ($additional.SelectSingleNode('//*[local-name()="data" and @name="RichReveal"]') -ne $null) "$culture Additional resources are missing the existing RichReveal string used by the spoiler overlay."
}

Write-Output 'PASS: GalleryView XML, thumb-reachable footer actions, 48px targets, phone navigation/routes, media zoom/crop, safe-area contract, localized accessibility and API 15063 floor.'
