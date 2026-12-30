$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$bubblePath = Join-Path $appRoot 'Controls/Messages/MessageBubble.xaml'
$codePath = Join-Path $appRoot 'Controls/Messages/MessageBubble.xaml.cs'
$richCodePath = Join-Path $appRoot 'Controls/Messages/MessageBubble.Rich.cs'
$chatPath = Join-Path $appRoot 'Views/ChatView.xaml'
$mobileTokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$accentPath = Join-Path $appRoot 'Themes/Accent.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'

$bubbleText = [IO.File]::ReadAllText((Resolve-Path $bubblePath))
$codeText = [IO.File]::ReadAllText((Resolve-Path $codePath))
$richCodeText = [IO.File]::ReadAllText((Resolve-Path $richCodePath))
$chatText = [IO.File]::ReadAllText((Resolve-Path $chatPath))
$mobileTokensText = [IO.File]::ReadAllText((Resolve-Path $mobileTokensPath))
$accentText = [IO.File]::ReadAllText((Resolve-Path $accentPath))
$projectText = [IO.File]::ReadAllText((Resolve-Path $projectPath))
try { [xml]$mobileTokens = $mobileTokensText }
catch { throw "AmugramMobileTokens.xaml is not valid XML: $_" }
try { [xml]$accent = $accentText }
catch { throw "Accent.xaml is not valid XML: $_" }

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

try { [xml]$bubble = $bubbleText }
catch { throw "MessageBubble.xaml is not valid XML: $_" }
try { [xml]$chat = $chatText }
catch { throw "ChatView.xaml is not valid XML: $_" }

$ns = New-Object Xml.XmlNamespaceManager($bubble.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$ns.AddNamespace('p', 'http://schemas.microsoft.com/winfx/2006/xaml/presentation')

function Find-Name([string]$name) {
    return $bubble.SelectSingleNode("//*[@x:Name='$name']", $ns)
}

Require ($bubble.DocumentElement.LocalName -eq 'StackPanel' -and
    $bubble.DocumentElement.GetAttribute('x:Class') -eq 'Amugram.Controls.Messages.MessageBubble') 'MessageBubble must keep its native StackPanel partial class root.'
Require ($bubbleText -notmatch 'Microsoft\.UI\.Xaml|muxc:') 'MessageBubble must remain compatible with native UWP on Windows 10 Mobile 15063.'
Require ($projectText.Contains('<TargetPlatformMinVersion>10.0.15063.0</TargetPlatformMinVersion>')) 'The application minimum OS target changed.'

$requiredNames = @(
    'LayoutRoot', 'ContentPanel', 'Header', 'ForwardPhoto', 'HeaderLabel', 'HeaderParagraph',
    'AdminBadge', 'AdminLabel', 'PsaInfo', 'Reply', 'Message', 'Span', 'MessageBlocks',
    'Media', 'SpoilerOverlay', 'SpoilerOverlayLabel', 'Footer', 'Thread', 'ThreadBody',
    'RecentRepliers', 'ThreadGlyph', 'ThreadLabel', 'ThreadArrow', 'ReactionsScroll',
    'ReactionsPanel', 'Markup'
)
foreach ($name in $requiredNames) {
    Require ($null -ne (Find-Name $name)) "Required MessageBubble element '$name' was removed."
}

$contentPanel = Find-Name 'ContentPanel'
$header = Find-Name 'Header'
$reply = Find-Name 'Reply'
$message = Find-Name 'Message'
$messageBlocks = Find-Name 'MessageBlocks'
$media = Find-Name 'Media'
$spoiler = Find-Name 'SpoilerOverlay'
$footer = Find-Name 'Footer'
$thread = Find-Name 'Thread'
$threadBody = Find-Name 'ThreadBody'
$threadLabel = Find-Name 'ThreadLabel'
$spoilerLabel = Find-Name 'SpoilerOverlayLabel'
$reactionsScroll = Find-Name 'ReactionsScroll'
$reactionsPanel = Find-Name 'ReactionsPanel'
$markup = Find-Name 'Markup'

Require ($contentPanel.LocalName -eq 'Grid' -and
    $contentPanel.GetAttribute('Padding') -eq '{StaticResource ModernMessageContentPadding}' -and
    $bubble.DocumentElement.GetAttribute('MaxWidth') -eq '{StaticResource ModernMessageMaxWidth}') 'Bubble width/content inset contract changed.'
$rows = $contentPanel.SelectNodes('p:Grid.RowDefinitions/p:RowDefinition', $ns)
Require ($rows.Count -ge 7) 'Dynamic media/footer/thread placement requires seven message rows.'
foreach ($node in @($header, $message, $messageBlocks, $media, $spoiler, $footer, $thread)) {
    Require ([object]::ReferenceEquals($node.ParentNode, $contentPanel)) "Code-behind expects '$($node.GetAttribute('x:Name'))' as a direct ContentPanel child."
}
Require ($message.GetAttribute('Grid.Row') -eq '2' -and $media.GetAttribute('Grid.Row') -eq '3' -and $footer.GetAttribute('Grid.Row') -eq '5' -and $thread.GetAttribute('Grid.Row') -eq '6') 'Default message/media/footer/thread row positions changed.'
Require ($messageBlocks.GetAttribute('x:DeferLoadStrategy') -eq 'Lazy' -and $thread.GetAttribute('x:Load') -eq 'False' -and $reply.GetAttribute('x:DeferLoadStrategy') -eq 'Lazy') 'Lazy message-rich/reply/thread loading contract changed.'
Require ($messageBlocks.GetAttribute('Visibility') -eq 'Collapsed' -and $reactionsScroll.GetAttribute('Visibility') -eq 'Collapsed' -and $reactionsScroll.GetAttribute('HorizontalScrollMode') -eq 'Auto' -and $reactionsScroll.GetAttribute('VerticalScrollMode') -eq 'Disabled' -and $reactionsPanel.GetAttribute('Orientation') -eq 'Horizontal') 'Rich block/reaction visibility or horizontal reaction scrolling changed.'
Require ($reply.GetAttribute('Click') -eq 'Reply_Click' -and $thread.GetAttribute('Click') -eq 'Thread_Click' -and $markup.GetAttribute('InlineButtonClick') -eq 'ReplyMarkup_ButtonClick' -and $spoiler.GetAttribute('Tapped') -eq 'SpoilerOverlay_Tapped') 'Reply/thread/bot keyboard/spoiler interaction routes changed.'
Require ($reply.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}' -and $thread.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileTouchPreferred}') 'Reply and thread action targets lost their shared mobile touch height.'
Require ($message.GetAttribute('TextWrapping') -eq 'Wrap' -and $message.GetAttribute('Style') -eq '{StaticResource BodyRichTextBlockStyle}' -and $message.GetAttribute('SizeChanged') -eq 'OnSizeChanged' -and $message.GetAttribute('ContextMenuOpening') -eq 'Message_ContextMenuOpening') 'Message text wrap, selection context, or footer sizing hooks changed.'
Require ($spoilerLabel.GetAttribute('TextWrapping') -eq 'Wrap') 'Long localized spoiler guidance can no longer wrap on a narrow portrait screen.'
Require ($header.GetAttribute('Margin') -eq '0,0,0,4' -and $bubble.SelectSingleNode("//*[@x:Name='HeaderLabel']", $ns).GetAttribute('FontSize') -eq '{StaticResource AmugramMobileTypeSecondary}') 'Sender/forward metadata hierarchy lost its compact gap or shared readable type size.'
Require ($threadLabel.GetAttribute('TextTrimming') -eq 'CharacterEllipsis' -and $threadLabel.GetAttribute('TextWrapping') -eq 'NoWrap') 'Long localized thread labels can overflow the narrow phone row.'

$states = $contentPanel.SelectNodes('.//p:VisualState[@x:Name]', $ns) | ForEach-Object { $_.GetAttribute('x:Name') }
foreach ($state in @('Normal', 'LightStateOut', 'LightState', 'MediaState', 'HiddenState')) {
    Require ($states -contains $state) "Required message rendering state '$state' is missing."
}
foreach ($setter in $contentPanel.SelectNodes('.//p:VisualState.Setters/p:Setter[@Target]', $ns)) {
    $targetName = ($setter.GetAttribute('Target') -split '[.(]')[0]
    Require ($null -ne (Find-Name $targetName)) "Visual state setter target '$targetName' has no named element."
}

foreach ($contract in @('UpdateMessageHeader(message)', 'UpdateMessageReply(message)', 'UpdateMessageContent(message)', 'UpdateMediaSpoiler(message)', 'UpdateMessageInteractionInfo(message)', 'Footer.UpdateMessage(message)', 'Markup.Update(message, message.ReplyMarkup)', 'Grid.GetRow(Message)', 'Grid.SetRow(Footer', 'Grid.SetColumn(Thread', 'FooterToNormal()', 'FooterToMedia()', 'FooterToHidden()', 'Message_ContextMenuOpening', 'PsaInfo_Click', 'Reply_Click', 'Thread_Click', 'SpoilerOverlay_Tapped')) {
    Require ($codeText.Contains($contract)) "Existing MessageBubble feature contract '$contract' is missing."
}
foreach ($contract in @('FindName(nameof(MessageBlocks))', 'Grid.SetRow(MessageBlocks, Grid.GetRow(Message))', 'MessageBlocks.Children.Add', 'rich.MaxLines = 3', 'MessageBlocks.Visibility = Visibility.Visible')) {
    Require ($richCodeText.Contains($contract) -or $codeText.Contains($contract)) "Rich-text/quote rendering contract '$contract' is missing."
}

$resourceNs = New-Object Xml.XmlNamespaceManager($mobileTokens.NameTable)
$resourceNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($resource in @('AmugramMobileTypeSecondary', 'AmugramMobileTouchPreferred')) {
    Require ($null -ne $mobileTokens.SelectSingleNode("//*[@x:Key='$resource']", $resourceNs)) "Shared mobile token '$resource' is missing."
}
$accentNs = New-Object Xml.XmlNamespaceManager($accent.NameTable)
$accentNs.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
foreach ($resource in @('ModernMessageMaxWidth', 'ModernMessageContentPadding', 'ModernMessageContentMargin')) {
    Require ($null -ne $accent.SelectSingleNode("//*[@x:Key='$resource']", $accentNs)) "Message theme resource '$resource' is missing."
}
Require ($accentText -match '<x:Double x:Key="ModernMessageMaxWidth">460</x:Double>') 'Portrait message width cap changed from the existing responsive theme resource.'
Require ($chatText -match '<messages:MessageBubble[^>]+MaxWidth="520"') 'ChatView sender templates no longer provide their established outer width cap.'
foreach ($template in @('FriendMessageTemplate', 'UserMessageTemplate')) {
    Require ($chatText.Contains("x:Key=`"$template`"")) "ChatView message sender template '$template' was removed."
}

Write-Output 'PASS: MessageBubble XML, direct-child/grid-row and lazy-load contracts, all required names/states and setter targets, reply/thread routes and 44px shared targets, rich/entity/media/spoiler/footer structure, theme/mobile resources, message width caps and UWP API 15063 passed. Source-only; no build/Lumia verification.'
