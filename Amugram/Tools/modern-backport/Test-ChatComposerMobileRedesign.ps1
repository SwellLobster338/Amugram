$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$xamlPath = Join-Path $appRoot 'Views/ChatView.xaml'
$codePath = Join-Path $appRoot 'Views/ChatView.xaml.cs'
$recordCodePath = Join-Path $appRoot 'Controls/Chats/ChatRecordButton.cs'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$accentPath = Join-Path $appRoot 'Themes/Accent.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$genericPath = Join-Path $appRoot 'Themes/Generic.xaml'

$xamlText = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$chatViewCodeText = [IO.File]::ReadAllText((Resolve-Path (Join-Path $appRoot 'Views/ChatView.xaml.cs')))
$recordCodeText = [IO.File]::ReadAllText((Resolve-Path $recordCodePath))
$tokensText = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$accentText = [IO.File]::ReadAllText((Resolve-Path $accentPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$genericText = [IO.File]::ReadAllText((Resolve-Path $genericPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

try { [xml]$xaml = $xamlText }
catch { throw "ChatView.xaml is not valid XML: $_" }

$ns = New-Object Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')

function Find-XamlNode([string]$name) {
    return $xaml.SelectSingleNode("//*[@x:Name='$name']", $ns)
}

$root = Find-XamlNode 'TextRoot'
$field = Find-XamlNode 'TextField'
$fieldPanel = Find-XamlNode 'TextFieldPanel'
$waveBackdrop = Find-XamlNode 'ComposerWaveBackdrop'
$attach = Find-XamlNode 'ButtonAttach'
$stickers = Find-XamlNode 'ButtonStickers'
$contextMenu = Find-XamlNode 'ContextMenu'
$buttonsPanel = Find-XamlNode 'ButtonsPanel'
$record = Find-XamlNode 'btnVoiceMessage'
$recordPanel = Find-XamlNode 'ButtonRecord'
$recordHalo = Find-XamlNode 'Ellipse'
$send = Find-XamlNode 'btnSendMessage'
$edit = Find-XamlNode 'btnEdit'
$textArea = Find-XamlNode 'TextArea'
$keyboardPlaceholder = Find-XamlNode 'KeyboardPlaceholder'

foreach ($nodeName in @('TextRoot', 'TextField', 'TextFieldPanel', 'ComposerWaveBackdrop', 'ButtonAttach', 'ButtonStickers', 'btnVoiceMessage', 'btnSendMessage', 'btnEdit', 'TextArea', 'TextFormatting', 'KeyboardPlaceholder')) {
    Require ($null -ne (Find-XamlNode $nodeName)) "Chat composer element '$nodeName' is missing."
}
Require ($xaml.DocumentElement.LocalName -eq 'HostedPage') 'ChatView must keep its native HostedPage/UWP host.'
Require ($xamlText -notmatch 'Microsoft\.UI\.Xaml|muxc:') 'The composer must remain compatible with native UWP on Windows 10 Mobile 15063.'
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'The application minimum OS target changed.'

Require ($root.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') 'Composer lost its shared mobile minimum row height.'
Require ($field.GetAttribute('FontSize') -eq '{StaticResource AmugramMobileTypeBody}') 'Draft text lost shared mobile body typography.'
Require ($field.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') 'The input surface lost its phone-sized minimum height.'
Require ($field.GetAttribute('MaxHeight') -eq '192' -and $field.GetAttribute('TextWrapping') -eq 'Wrap') 'Multiline input max-height or wrapping contract changed.'
Require ($xamlText -match '<Setter Target="TextField\.MaxHeight" Value="144"\s*/>') 'The narrow-phone adaptive max-height override is missing.'
Require ($field.GetAttribute('AcceptsReturn') -eq 'False' -and $field.GetAttribute('InputScope') -eq 'Chat') 'Keyboard input semantics changed.'
Require ($field.GetAttribute('PreventKeyboardDisplayOnProgrammaticFocus') -eq 'True') 'Programmatic-focus keyboard behavior changed.'
Require ($field.GetAttribute('AutomationProperties.Name') -eq '{CustomResource TypeMessage}') 'The draft field has no accessible name.'
Require ($null -eq (Find-XamlNode 'ComposerInputSurface')) 'The opaque rounded composer surface must not overlay the chat wallpaper.'
Require ($waveBackdrop.GetAttribute('IsHitTestVisible') -eq 'False' -and
    $waveBackdrop.GetAttribute('Grid.Row') -eq '1' -and
    $waveBackdrop.GetAttribute('Grid.ColumnSpan') -eq '4' -and
    $waveBackdrop.GetAttribute('VerticalAlignment') -eq 'Stretch' -and
    $waveBackdrop.GetAttribute('Height') -eq '{StaticResource AmugramMobileRowMinimum}' -and
    $waveBackdrop.GetAttribute('Margin') -eq '4,0,4,0' -and
    $waveBackdrop.GetAttribute('Opacity') -eq '0.5' -and
    $waveBackdrop.SelectNodes('p:Canvas/p:Path', $ns).Count -eq 3) 'Composer wave backdrop must remain decorative, layered behind the typing row, and use three distinct low-profile wave bands.'
foreach ($wave in $waveBackdrop.SelectNodes('p:Canvas/p:Path', $ns)) {
    $geometry = $wave.GetAttribute('Data')
    Require ($geometry -match '^M0,48 ' -and $geometry -match '720,48 L720,66\.8 C720,82\.9 709\.8,96 697\.2,96 L22\.8,96 C12\.6,96 0,82\.9 0,66\.8 Z$') 'Each composer wave must reach both capsule edges and follow the same compact rounded lower corners without protruding.'
}
Require ($field.GetAttribute('Background') -eq 'Transparent' -and $field.GetAttribute('IsHitTestVisible') -ne 'False') 'The text field must remain transparent over the wave treatment and keep its active typing hit target.'
Require ($record.GetAttribute('Width') -eq '56' -and $record.GetAttribute('Height') -eq '56' -and
    $record.GetAttribute('IsHitTestVisible') -eq 'True' -and $record.GetAttribute('HorizontalAlignment') -eq 'Center' -and
    $recordPanel.GetAttribute('Width') -eq '56' -and $recordPanel.GetAttribute('Height') -eq '56' -and
    $recordHalo.GetAttribute('IsHitTestVisible') -eq 'False') 'The 56-DIP voice-record hit target must sit above a non-interactive visual halo.'
Require ($null -eq $buttonsPanel.SelectSingleNode('p:Grid.RenderTransform', $ns) -and
    $contextMenu.GetAttribute('Margin') -eq '0,0,-4,0' -and $stickers.GetAttribute('Margin') -eq '-4,0,0,0' -and
    $contextMenu.GetAttribute('MinWidth') -eq '44' -and
    $stickers.GetAttribute('MinWidth') -eq '44' -and
    $contextMenu.GetAttribute('MinHeight') -eq '{StaticResource TelegramToolBarHeight}' -and
    $stickers.GetAttribute('MinHeight') -eq '{StaticResource TelegramToolBarHeight}') 'Composer icons must be closer together without translating the whole group, while preserving 48-DIP touch height.'
Require ($recordCodeText.Contains('record.gesture hold-threshold reached') -and
    $recordCodeText.Contains('record.gesture mode-switch mode=') -and
    $recordCodeText.Contains('record.gesture release-before-capture') -and
    $recordCodeText.Contains('if (_releasingPointerCapture || _pointerReleaseCompleted)')) 'A short tap must switch voice/video mode without recording; hold starts capture and a duplicate capture-lost release must be ignored.'
$composerActionNames = @('TextFieldPanel', 'btnAttach', 'ButtonsPanel', 'SecondaryButtonsPanel', 'ButtonRecord', 'ButtonStickers', 'ContextMenu')
foreach ($controlName in $composerActionNames) {
    $control = Find-XamlNode $controlName
    Require ($control.GetAttribute('VerticalAlignment') -eq 'Center') "Composer control '$controlName' must share the centered action row alignment."
}
foreach ($controlName in @('btnVoiceMessage', 'btnSendMessage', 'btnEdit')) {
    $control = Find-XamlNode $controlName
    Require ($control.GetAttribute('VerticalAlignment') -eq 'Center') "Composer action '$controlName' must align with the attachment, emoji, and recording controls."
}
Require ($field.GetAttribute('Formatting') -eq '{x:Bind TextFormatting}' -and
    $field.GetAttribute('Messages') -eq '{x:Bind Messages}' -and
    $field.GetAttribute('Autocomplete') -eq '{x:Bind ListAutocomplete}') 'Message formatting, history, or autocomplete binding changed.'
foreach ($eventName in @('TextChanged', 'Capture', 'Sending', 'ShowFormatting', 'HideFormatting')) {
    Require (-not [string]::IsNullOrWhiteSpace($field.GetAttribute($eventName))) "Text input event '$eventName' is no longer wired."
}

foreach ($control in @(
    @{ Node = $attach; Name = 'attachment'; Width = 'MinWidth'; Event = 'Click'; Handler = 'Attach_Click' },
    @{ Node = $stickers; Name = 'emoji/sticker'; Width = 'MinWidth'; Event = 'Click'; Handler = 'Stickers_Click' },
    @{ Node = $record; Name = 'voice/video record'; Width = 'MinWidth'; Event = 'RecordingStarted'; Handler = 'VoiceButton_RecordingStarted' },
    @{ Node = $send; Name = 'send'; Width = 'MinWidth'; Event = 'Click'; Handler = 'btnSendMessage_Click' },
    @{ Node = $edit; Name = 'edit confirmation'; Width = 'MinWidth'; Event = 'Click'; Handler = 'btnSendMessage_Click' }
)) {
    $expectedWidth = switch ($control.Name) {
        'voice/video record' { '56' }
        'emoji/sticker' { '44' }
        default { '{StaticResource TelegramToolBarHeight}' }
    }
    $expectedHeight = if ($control.Name -eq 'voice/video record') { '56' } else { '{StaticResource TelegramToolBarHeight}' }
    Require ($control.Node.GetAttribute($control.Width) -eq $expectedWidth -and
        $control.Node.GetAttribute('MinHeight') -eq $expectedHeight) "$($control.Name) target no longer uses its expected $expectedWidth by $expectedHeight DIP size."
    Require (-not [string]::IsNullOrWhiteSpace($control.Node.GetAttribute($control.Event))) "$($control.Name) interaction contract is missing."
}
Require ($attach.GetAttribute('Click') -eq 'Attach_Click' -and $attach.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AccDescrAttachButton}') 'Attachment entry routing/accessibility changed.'
Require ($stickers.GetAttribute('Click') -eq 'Stickers_Click' -and $stickers.GetAttribute('AutomationProperties.Name') -eq '{CustomResource AccDescrEmojiButton}') 'Emoji/sticker entry routing/accessibility changed.'
Require ($record.GetAttribute('RecordingStopped') -eq 'VoiceButton_RecordingStopped' -and
    $record.GetAttribute('RecordingLocked') -eq 'VoiceButton_RecordingLocked' -and
    $record.GetAttribute('RecordingSendCompleted') -eq 'VoiceButton_RecordingSendCompleted' -and
    $record.GetAttribute('ManipulationDelta') -eq 'VoiceButton_ManipulationDelta') 'Recording stop, lock, or slide-to-cancel events changed.'
Require ($chatViewCodeText -match 'private void VoiceButton_RecordingStarted\(object sender, EventArgs e\)[\s\S]{0,700}ContextMenu\.Visibility = Visibility\.Collapsed;' -and
    $chatViewCodeText -match 'private void VoiceButton_RecordingSendCompleted\(object sender, EventArgs e\)[\s\S]{0,2600}ContextMenu\.Visibility = _contextMenuVisibilityBeforeRecording;') `
    'The composer overflow menu must disappear during recording and return only after recording/send completion.'
Require ($send.GetAttribute('ContextRequested') -eq 'Send_ContextRequested' -and $send.GetAttribute('Visibility') -eq 'Collapsed') 'Send action context menu or existing initial visibility changed.'
Require ($edit.GetAttribute('Click') -eq 'btnSendMessage_Click' -and $edit.GetAttribute('Visibility') -eq 'Collapsed') 'Edit confirmation button route/state changed.'
Require ($xamlText.Contains('Click="AttachPickerFlyout_ItemClick"') -and
    $xamlText.Contains('Command="{x:Bind ViewModel.SendMediaCommand}"') -and
    $xamlText.Contains('Command="{x:Bind ViewModel.SendCameraCommand}"') -and
    $xamlText.Contains('Command="{x:Bind ViewModel.SendDocumentCommand}"')) 'Existing media/camera/document attachment actions are missing.'
Require ($xamlText.Contains('Command="{x:Bind ViewModel.SendPollCommand}"') -and
    $xamlText.Contains('Command="{x:Bind ViewModel.SendLocationCommand}"') -and
    $xamlText.Contains('Command="{x:Bind ViewModel.SendContactCommand}"')) 'Existing poll/location/contact attachment actions are missing.'

Require ($keyboardPlaceholder.GetAttribute('Height') -eq 'Auto' -and $keyboardPlaceholder.GetAttribute('x:Name') -eq 'KeyboardPlaceholder') 'The keyboard placeholder row no longer participates in native layout.'
$pageGrid = $keyboardPlaceholder.ParentNode.ParentNode
$pageRows = $pageGrid.SelectNodes('p:Grid.RowDefinitions/p:RowDefinition', $ns)
$keyboardRowIndex = -1
for ($index = 0; $index -lt $pageRows.Count; $index++) {
    if ($pageRows[$index].GetAttribute('x:Name') -eq 'KeyboardPlaceholder') { $keyboardRowIndex = $index; break }
}
Require ($textArea.GetAttribute('Grid.Row') -eq '3' -and $keyboardRowIndex -eq 4) 'Composer is no longer anchored directly above the native keyboard spacer row.'
Require ($xamlText.Contains('SizeChanged="TextArea_SizeChanged"')) 'Composer visual-size callback was removed.'
foreach ($contract in @('InputPane_Showing', 'InputPane_Hiding', 'KeyboardPlaceholder.Height = new GridLength(args.OccludedRect.Height)', 'InputPane.GetForCurrentView().TryShow()', 'InputPane.GetForCurrentView().TryHide()', 'TextField.Focus(FocusState.Keyboard)', 'Grid.SetColumnSpan(TextFieldPanel, TextField.IsFormattingVisible ? 4 : 2);', 'await TextField.SendAsync()')) {
    Require ($codeText.Contains($contract)) "Existing composer keyboard/send behavior '$contract' is missing."
}
foreach ($contract in @('CheckMessageBoxEmpty();', 'private void CheckButtonsVisibility()', 'elementShow = ButtonRecord;', 'elementShow = btnSendMessage;', 'elementShow = btnEdit;', 'VoiceButton_RecordingStarted', 'VoiceButton_RecordingStopped', 'VoiceButton_RecordingLocked')) {
    Require ($codeText.Contains($contract)) "Existing text/record/send-state transition '$contract' is missing."
}
Require ($xamlText.Contains('RecordingSendCompleted="VoiceButton_RecordingSendCompleted"')) 'Composer no longer restores controls after the recording/send pipeline reaches a terminal state.'
Require ($chatViewCodeText -match 'private void VoiceButton_RecordingStarted[\s\S]{0,700}_contextMenuVisibilityBeforeRecording = ContextMenu\.Visibility;[\s\S]{0,240}ContextMenu\.Visibility = Visibility\.Collapsed;') 'The overflow menu must be hidden during recording while preserving its prior state.'
Require ($chatViewCodeText -match 'private void VoiceButton_RecordingStopped[\s\S]{0,1800}batch\.Completed \+= \(s, args\) =>[\s\S]{0,700}ContextMenu\.Visibility = _contextMenuVisibilityBeforeRecording;[\s\S]{0,180}ButtonStickers\.Visibility = _stickerVisibilityBeforeRecording;[\s\S]{0,180}btnAttach\.Visibility = _attachVisibilityBeforeRecording;') 'The ordinary stop/cancel animation must restore the saved composer actions; the terminal callback remains the fallback if animation completion is interrupted.'
Require ($chatViewCodeText.Contains('private void VoiceButton_RecordingSendCompleted') -and
    $chatViewCodeText.Contains('ContextMenu.Visibility = _contextMenuVisibilityBeforeRecording;') -and
    $chatViewCodeText.Contains('CheckButtonsVisibility();')) 'Composer controls must restore their prior overflow visibility and recompute send/mic state after the terminal event.'
Require ($chatViewCodeText -match 'private void VoiceButton_RecordingSendCompleted[\s\S]{0,1800}ButtonCancelRecording\.Visibility = Visibility\.Collapsed;[\s\S]{0,400}PositionRecordingUI\(TextField\.IsFormattingVisible\);[\s\S]{0,700}CheckButtonsVisibility\(\);') 'The recording overlay must be forcibly reset if its stop animation did not complete.'
foreach ($resource in @('AmugramMobileRowMinimum', 'AmugramMobileTypeBody', 'AmugramMobileRadiusPill')) {
    Require ($tokensText -match "x:Key=`"$resource`"") "Shared mobile token '$resource' is missing."
}
Require ($accentText -match '<x:Double x:Key="TelegramToolBarHeight">48</x:Double>') 'Composer one-hand controls no longer map to 48px targets.'
Require ($accentText -match '<Thickness x:Key="ModernComposerMargin">8,4,8,8</Thickness>') 'Composer must keep its outer gap before the keyboard/system navigation area.'
Require ($genericText -match '<Style TargetType="chats:ChatRecordButton">(?s:.*?)<Setter Property="Height" Value="48"\s*/>(?s:.*?)<Setter Property="Width" Value="48"\s*/>') 'Record button template default touch geometry changed.'

foreach ($culture in @('en', 'ru')) {
    $resourcePath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    try { [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcePath)) }
    catch { throw "$culture Resources.resw is invalid or missing: $_" }
    Require ($null -ne $resources.SelectSingleNode("/root/data[@name='TypeMessage']/value")) "$culture resources have no accessible message field name."
}

Write-Output 'PASS: phone composer hierarchy, theme-aware input surface, shared mobile typography/row tokens, 48px controls, multiline/narrow-phone sizing, existing attach/emoji/send/record contracts, keyboard/focus behavior and UWP API 15063 target passed. Source-only; no build/install/device verification.'
