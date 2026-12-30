$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$profile = [xml][IO.File]::ReadAllText((Join-Path $projectRoot 'Views/ProfilePage.xaml'))
$mediaXamlText = [IO.File]::ReadAllText((Join-Path $projectRoot 'Views/Chats/ChatSharedMediaView.xaml'))
$mediaXaml = [xml]$mediaXamlText
$mediaSource = [IO.File]::ReadAllText((Join-Path $projectRoot 'Views/Chats/ChatSharedMediaView.xaml.cs'))
$themes = [xml][IO.File]::ReadAllText((Join-Path $projectRoot 'Themes/Generic.xaml'))

function Find-Element([xml]$document, [string]$name) {
    $namespaces = [Xml.XmlNamespaceManager]::new($document.NameTable)
    $namespaces.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
    $element = $document.SelectSingleNode("//*[@x:Name='$name']", $namespaces)
    if ($null -eq $element) {
        throw "Missing runtime element $name."
    }

    $element
}

function Require-Setter([Xml.XmlElement]$style, [string]$property, [string]$value) {
    if ($null -eq $style) {
        throw "Missing active setter scope for $property."
    }

    $setter = $style.SelectSingleNode("./*[@Property='$property']")
    if ($null -eq $setter -or $setter.GetAttribute('Value') -ne $value) {
        throw "The active style must set $property to $value."
    }
}

$body = Find-Element $profile 'Test'
$profileScroll = Find-Element $profile 'ScrollingHost'
$media = Find-Element $profile 'SharedMedia'
if ($media.ParentNode -ne $body -or $body.ParentNode -ne $profileScroll -or
    $media.GetAttribute('IsEmbedded') -ne 'True' -or
    $profileScroll.GetAttribute('HorizontalScrollMode') -ne 'Disabled') {
    throw 'The profile must retain its nested Shared Media viewport and vertical parent scroll.'
}

$tabStyle = $body.SelectSingleNode("./*[local-name()='StackPanel.Resources']/*[@TargetType='controls:TopNavView']")
$headerStyle = $body.SelectSingleNode("./*[local-name()='StackPanel.Resources']/*[@TargetType='controls:ContentPageHeader']")
Require-Setter $tabStyle 'MinHeight' '48'
Require-Setter $headerStyle 'MinHeight' '48'
Require-Setter $tabStyle 'ScrollViewer.HorizontalScrollMode' 'Enabled'
Require-Setter $tabStyle 'ScrollViewer.HorizontalScrollBarVisibility' 'Auto'
Require-Setter $tabStyle 'ScrollViewer.IsHorizontalScrollChainingEnabled' 'False'
Require-Setter $tabStyle 'ScrollViewer.IsHorizontalRailEnabled' 'True'
Require-Setter $tabStyle 'ScrollViewer.IsVerticalScrollChainingEnabled' 'True'
Require-Setter $tabStyle 'ScrollViewer.BringIntoViewOnFocusChange' 'True'

$themeStyle = $themes.SelectSingleNode("//*[local-name()='Style'][@TargetType='local:TopNavView']")
$nativeScroll = $themeStyle.SelectSingleNode(".//*[local-name()='ScrollViewer']")
foreach ($property in @('HorizontalScrollMode', 'HorizontalScrollBarVisibility', 'IsHorizontalScrollChainingEnabled', 'IsHorizontalRailEnabled', 'IsVerticalScrollChainingEnabled', 'BringIntoViewOnFocusChange')) {
    if ($nativeScroll.GetAttribute($property) -ne "{TemplateBinding ScrollViewer.$property}") {
        throw "The actual tab scroll viewer does not read the $property profile setting."
    }
}
if ($null -eq $themeStyle.SelectSingleNode(".//*[local-name()='ItemsPanelTemplate']/*[@Orientation='Horizontal']") -or
    $null -eq $nativeScroll.SelectSingleNode("./*[local-name()='ItemsPresenter']")) {
    throw 'The profile tab labels must have a continuous horizontal content surface.'
}

$runtimeHeader = Find-Element $mediaXaml 'Header'
$runtimePanel = Find-Element $mediaXaml 'HeaderPanel'
$runtimeBoundaries = @($body, $media, $runtimePanel, (Find-Element $mediaXaml 'HeaderPage'), $runtimeHeader, $nativeScroll)
foreach ($boundary in $runtimeBoundaries) {
    if ($boundary.HasAttribute('Width') -or $boundary.HasAttribute('MaxWidth') -or $boundary.HasAttribute('Clip')) {
        throw 'A fixed width or clip on the runtime tab strip would hide items outside its scrollable extent.'
    }
}
if ($runtimeHeader.GetAttribute('SelectionChanged') -ne 'Header_SelectionChanged' -or
    (Find-Element $mediaXaml 'ScrollingHost').GetAttribute('SelectedIndex') -ne '{x:Bind ViewModel.SelectedIndex, Mode=TwoWay}') {
    throw 'The original tap and pivot selection routes must serve all profile tabs.'
}
foreach ($required in @(
    'AddModernTab(stories, () => new ProfileStoriesGrid',
    'AddModernTab(archive, () => new ProfileStoriesGrid',
    'SharedMediaTab2', 'SharedFilesTab2', 'SharedLinksTab2', 'SharedMusicTab2',
    'SharedVoiceTab2', 'Additional.SharedPollTab',
    'Header.ItemsSource = _tabs', 'SelectHeaderIndex(Header.SelectedIndex)',
    'SelectHeaderIndex(target)', 'ScrollingHost.SelectedIndex = index - _modernTabs.Count',
    'HeaderPanel.MaxWidth = double.PositiveInfinity'
)) {
    if (!$mediaSource.Contains($required)) {
        throw "The runtime tab collection or tap/swipe route changed: $required"
    }
}
$minimumTabWidth = [int]$runtimeHeader.SelectSingleNode(".//*[local-name()='Setter'][@Property='MinWidth']").GetAttribute('Value')
$selfProfileTabs = 8
foreach ($viewport in @(320, 360, 400, 450)) {
    if ($minimumTabWidth * $selfProfileTabs -le $viewport) {
        throw "Expected a native overflow range at $viewport DIP for the full self-profile tab strip."
    }
}

$sectionStyle = $body.SelectSingleNode("./*[local-name()='StackPanel.Resources']/*[@TargetType='controls:HeaderedControl']")
if ($sectionStyle.GetAttribute('BasedOn') -ne '{StaticResource ProfileSectionStyle}') {
    throw 'Profile and nested Stories sections must resolve the same themed section template.'
}
$profileNamespaces = [Xml.XmlNamespaceManager]::new($profile.NameTable)
$profileNamespaces.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$sectionTemplate = $profile.SelectSingleNode("//*[@x:Key='ProfileSectionStyle']", $profileNamespaces)
Require-Setter $sectionTemplate 'Radius' '0'
if ($null -eq $sectionTemplate.SelectSingleNode(".//*[local-name()='Border'][@Background='{StaticResource AmugramMobileSurfaceBrush}']/*[local-name()='ItemsPresenter']") -or
    $null -eq $sectionTemplate.SelectSingleNode(".//*[local-name()='TextBlock'][@Text='{TemplateBinding Header}']") -or
    $sectionTemplate.OuterXml -notmatch 'TextBlockHelper\.Markdown="\{TemplateBinding Footer\}"') {
    throw 'The flat sections must preserve the themed surface, runtime items, heading, and footer.'
}
foreach ($name in @('UserPhone', 'Username', 'Location', 'Notifications', 'ModernSendGift',
                    'ModernCreateStory', 'ModernChannelMessages', 'ModernChannelMessagesSettings')) {
    if ([double](Find-Element $profile $name).GetAttribute('MinHeight') -lt 48) {
        throw "Profile action $name lost its touch target."
    }
}

# Verify the baseline portrait layout, build target, bindings, and route gates.
& (Join-Path $PSScriptRoot 'Test-ProfilePortraitHeader.ps1')
Write-Output 'PASS: existing Profile tabs, native horizontal overflow and tap/swipe routes, themed sections and action targets. Viewport checks are source-only.'
