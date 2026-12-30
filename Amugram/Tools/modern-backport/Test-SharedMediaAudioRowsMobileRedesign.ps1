$ErrorActionPreference = 'Stop'

$audioXamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/SharedAudioCell.xaml'
$voiceXamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/SharedVoiceCell.xaml'
$audioCodePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/SharedAudioCell.xaml.cs'
$voiceCodePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/SharedVoiceCell.xaml.cs'
$viewXamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml'
$viewCodePath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs'
$listCodePath = Join-Path $PSScriptRoot '../../Amugram/Controls/SelectListView.cs'
$projectPath = Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj'
$tokensPath = Join-Path $PSScriptRoot '../../Amugram/Themes/AmugramMobileTokens.xaml'
$audioXaml = [xml][IO.File]::ReadAllText((Resolve-Path $audioXamlPath))
$voiceXaml = [xml][IO.File]::ReadAllText((Resolve-Path $voiceXamlPath))
$viewXaml = [xml][IO.File]::ReadAllText((Resolve-Path $viewXamlPath))
$audioCode = [IO.File]::ReadAllText((Resolve-Path $audioCodePath))
$voiceCode = [IO.File]::ReadAllText((Resolve-Path $voiceCodePath))
$viewCode = [IO.File]::ReadAllText((Resolve-Path $viewCodePath))
$listCode = [IO.File]::ReadAllText((Resolve-Path $listCodePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$xNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

function Get-XamlElementByName([xml]$document, [string]$name) {
    foreach ($node in $document.SelectNodes('//*')) {
        if ($node.GetAttribute('Name', $xNamespace) -eq $name) { return $node }
    }
    throw "Missing XAML element named $name."
}

function Assert-Contains([string]$text, [string]$expected, [string]$message) {
    if (-not $text.Contains($expected)) { throw $message }
}

function Assert-Row([xml]$document, [string]$className, [string[]]$names, [object[]]$events) {
    $root = $document.DocumentElement
    if ($root.LocalName -ne 'Grid' -or $root.GetAttribute('Class', $xNamespace) -ne $className) {
        throw "$className root type/class changed; the existing shared-media DataTemplate can no longer instantiate it."
    }
    if ($root.GetAttribute('MinHeight') -ne '{StaticResource AmugramMobileRowMinimum}' -or
        $root.GetAttribute('Padding') -ne '0,8,12,8' -or
        $root.GetAttribute('Background') -ne 'Transparent') {
        throw "$className no longer uses the shared phone-row size, narrow-screen inset, or transparent list hit surface."
    }

    foreach ($name in $names) { [void](Get-XamlElementByName $document $name) }
    foreach ($event in $events) {
        if ($root.GetAttribute($event.Name) -ne $event.Handler) { throw "$className lost its $($event.Name) lifecycle handler." }
    }

    $title = Get-XamlElementByName $document 'Title'
    $subtitle = Get-XamlElementByName $document 'Subtitle'
    if ($title.LocalName -ne 'TextBlock' -or $subtitle.LocalName -ne 'TextBlock') { throw "$className must expose readable title and metadata text." }
    if ($title.GetAttribute('FontWeight') -ne 'SemiBold' -or $title.GetAttribute('MaxLines') -ne '1') { throw "$className title no longer leads the mobile text hierarchy." }
    if ($subtitle.GetAttribute('MaxLines') -ne '1' -or $subtitle.GetAttribute('TextTrimming') -ne 'CharacterEllipsis') { throw "$className metadata no longer stays compact and readable on a phone." }
    if ($title.GetAttribute('Style') -ne '{StaticResource AmugramMobileBodyTextStyle}' -or
        $subtitle.GetAttribute('Style') -ne '{StaticResource AmugramMobileSecondaryTextStyle}') {
        throw "$className no longer uses the shared mobile typography scale."
    }

    $playerSurface = $document.SelectSingleNode('/*[local-name()="Grid"]/*[local-name()="Grid"][@Width="48" and @Height="48"]')
    if ($playerSurface -eq $null) { throw "$className lost its 48x48 player touch area." }
    $columns = $document.SelectNodes('/*[local-name()="Grid"]/*[local-name()="Grid.ColumnDefinitions"]/*[local-name()="ColumnDefinition"]')
    if ($columns.Count -ne 3 -or $columns[0].GetAttribute('Width') -ne 'Auto' -or
        $columns[1].GetAttribute('Width') -ne '12' -or
        $columns[2].GetAttribute('Width') -ne '*' -or $columns[2].GetAttribute('MinWidth') -ne '0') {
        throw "$className lost the phone-width player/gutter/flexible-text hierarchy."
    }

    $button = Get-XamlElementByName $document 'Button'
    if ($button.LocalName -ne 'FileButton' -or $button.GetAttribute('Click') -ne 'Button_Click' -or
        $button.GetAttribute('Style') -ne '{StaticResource InlineFileButtonStyle}') {
        throw "$className lost its playback control, click command, or theme-aware playback style."
    }

    $separator = $document.SelectSingleNode('//*[local-name()="Border" and @Height="1"]')
    if ($separator -eq $null -or $separator.GetAttribute('IsHitTestVisible') -ne 'False') { throw "$className separator must remain non-interactive." }
    if ($document.OuterXml -match '#[0-9A-Fa-f]{6}') { throw "$className introduced a fixed color that would bypass user theme colors." }
}

Assert-Row $audioXaml 'Amugram.Controls.Cells.SharedAudioCell' @('Texture','Button','DownloadPanel','Download','Title','Subtitle') @(
    @{ Name = 'Loaded'; Handler = 'OnLoaded' },
    @{ Name = 'Unloaded'; Handler = 'OnUnloaded' }
)
Assert-Row $voiceXaml 'Amugram.Controls.Cells.SharedVoiceCell' @('Texture','Button','Title','Subtitle') @(
    @{ Name = 'Unloaded'; Handler = 'OnUnloaded' }
)

$audioTexture = Get-XamlElementByName $audioXaml 'Texture'
$audioDownloadPanel = Get-XamlElementByName $audioXaml 'DownloadPanel'
$download = Get-XamlElementByName $audioXaml 'Download'
if ($audioTexture.LocalName -ne 'Border' -or $audioTexture.GetAttribute('CornerRadius') -ne '24') { throw 'Album artwork texture lost its rounded clipping surface.' }
if ($audioDownloadPanel.LocalName -ne 'Grid' -or $audioDownloadPanel.GetAttribute('Width') -ne '22' -or $audioDownloadPanel.GetAttribute('Height') -ne '22') { throw 'The streaming download overlay changed its expected compact footprint.' }
if ($download.LocalName -ne 'FileButton' -or $download.GetAttribute('IsSmall') -ne 'True' -or
    $download.GetAttribute('Click') -ne 'Download_Click' -or
    $download.GetAttribute('Style') -ne '{StaticResource StreamFileButtonStyle}') {
    throw 'The audio streaming download control or its command/style was removed.'
}

$voiceTexture = Get-XamlElementByName $voiceXaml 'Texture'
if ($voiceTexture.LocalName -ne 'Border' -or $voiceTexture.GetAttribute('CornerRadius') -ne '24') { throw 'Voice-note artwork texture lost its rounded surface.' }

foreach ($token in @('AmugramMobileRowMinimum','AmugramMobileBodyTextStyle','AmugramMobileSecondaryTextStyle','AmugramMobileSeparatorBrush')) {
    Assert-Contains $tokens ('x:Key="' + $token + '"') "Missing shared mobile token: $token."
}

foreach ($entry in @(
    @{ Code = $audioCode; Name = 'SharedAudioCell'; RootHandler = 'UpdateMessage'; SourceLabel = 'audio.GetTitle()' },
    @{ Code = $voiceCode; Name = 'SharedVoiceCell'; RootHandler = 'UpdateMessage'; SourceLabel = 'user.GetFullName()' }
)) {
    foreach ($field in @('Title.Text =','Subtitle.Text =','Button.SetGlyph(','Button.Progress =')) {
        Assert-Contains $entry.Code $field "$($entry.Name) no longer updates $field on a recycled row."
    }
    Assert-Contains $entry.Code 'PropertyChanged -= OnCurrentItemChanged' "$($entry.Name) no longer detaches prior playback state handlers."
    Assert-Contains $entry.Code 'PropertyChanged += OnCurrentItemChanged' "$($entry.Name) no longer attaches current playback state handlers."
    Assert-Contains $entry.Code 'PlaybackStateChanged -= OnPlaybackStateChanged' "$($entry.Name) no longer detaches playback-state subscriptions."
    Assert-Contains $entry.Code 'PositionChanged -= OnPositionChanged' "$($entry.Name) no longer clears position subscriptions on unload."
    Assert-Contains $entry.Code $entry.SourceLabel "$($entry.Name) no longer resolves localized sender/title content."
}
Assert-Contains $audioCode 'DownloadPanel.Visibility =' 'Audio download/stream progress visibility is no longer updated.'
Assert-Contains $audioCode 'target = Download;' 'Audio streaming mode no longer routes the small download action to its overlay control.'
Assert-Contains $audioCode 'target.SetGlyph(' 'Audio stream-download glyph/progress state is no longer updated.'
Assert-Contains $audioCode 'target.Progress =' 'Audio stream-download progress is no longer reflected in its overlay control.'
Assert-Contains $audioCode 'audio.GetDuration()' 'Audio duration metadata no longer appears in row status.'
Assert-Contains $audioCode 'FileSizeConverter.Convert(' 'Audio file size/progress metadata no longer appears in row status.'
Assert-Contains $voiceCode 'voiceNote.GetDuration()' 'Voice-note duration metadata no longer appears in row status.'
Assert-Contains $voiceCode 'FileSizeConverter.Convert(' 'Voice-note file size/progress metadata no longer appears in row status.'

$music = Get-XamlElementByName $viewXaml 'ScrollingMusic'
$voice = Get-XamlElementByName $viewXaml 'ScrollingVoice'
foreach ($list in @($music,$voice)) {
    if ($list.LocalName -ne 'SelectListView' -or
        $list.GetAttribute('SelectionChanged') -ne 'List_SelectionChanged' -or
        $list.GetAttribute('ChoosingItemContainer') -ne 'OnChoosingItemContainer' -or
        $list.GetAttribute('ContainerContentChanging') -ne 'OnContainerContentChanging') {
        throw 'Shared-audio/voice selection, context-container, or recycling hook changed.'
    }
}
Assert-Contains ($music.GetAttribute('SelectionMode')) 'Mode=TwoWay' 'Music selection mode binding was removed.'
Assert-Contains ($voice.GetAttribute('SelectionMode')) 'Mode=TwoWay' 'Voice selection mode binding was removed.'
Assert-Contains ($music.GetAttribute('ItemsSource')) 'ViewModel.Music' 'Music message collection binding was removed.'
Assert-Contains ($voice.GetAttribute('ItemsSource')) 'ViewModel.Voice' 'Voice message collection binding was removed.'
Assert-Contains $viewXaml.OuterXml '<cells:SharedAudioCell Margin="0,7"' 'SharedAudioCell DataTemplate placement changed.'
Assert-Contains $viewXaml.OuterXml '<cells:SharedVoiceCell Margin="0,7"' 'SharedVoiceCell DataTemplate placement changed.'
Assert-Contains $viewCode 'if (args.InRecycleQueue)' 'Parent list no longer avoids updating a cell while it is being recycled.'
Assert-Contains $viewCode 'audioCell.UpdateMessage(ViewModel.PlaybackService, ViewModel.ProtoService, message);' 'Parent list lost the SharedAudioCell recycled-row update contract.'
Assert-Contains $viewCode 'voiceCell.UpdateMessage(ViewModel.PlaybackService, ViewModel.ProtoService, message);' 'Parent list lost the SharedVoiceCell recycled-row update contract.'
Assert-Contains $viewCode 'args.ItemContainer.ContextRequested += Message_ContextRequested;' 'Shared-media context gestures are no longer attached to virtualized item containers.'
Assert-Contains $listCode 'content.IsHitTestVisible = SelectionMode != ListViewSelectionMode.Multiple;' 'Multi-select mode no longer routes input through the parent list item.'

if ($project -notmatch '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') {
    throw 'The project no longer targets the Windows 10 Mobile 15063 minimum API contract.'
}
foreach ($document in @($audioXaml,$voiceXaml)) {
    foreach ($unsupported in @('ItemsRepeater','NavigationView','ColumnSpacing=','RowSpacing=','x:Bind')) {
        if ($document.OuterXml.Contains($unsupported)) { throw "Media row uses a construct outside its lightweight 15063 XAML surface: $unsupported" }
    }
}

Write-Output 'PASS: both media-row XAML templates parse; names, playback/download commands, metadata/progress, parent selection/context/recycling hooks, event lifecycle, themes/accessibility, shared tokens and API 15063 constraints are retained.'
