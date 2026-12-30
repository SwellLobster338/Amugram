$ErrorActionPreference = 'Stop'

$projectRoot = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$xamlPath = Join-Path $projectRoot 'Views/ProfilePage.xaml'
$codeBehindPath = Join-Path $projectRoot 'Views/ProfilePage.xaml.cs'
$profileViewModelPath = Join-Path $projectRoot 'ViewModels/ProfileViewModel.cs'
$modernPath = Join-Path $projectRoot 'Views/ProfilePage.Modern.cs'
$tokensPath = Join-Path $projectRoot 'Themes/AmugramMobileTokens.xaml'

$xamlText = [IO.File]::ReadAllText($xamlPath)
$codeBehind = [IO.File]::ReadAllText($codeBehindPath)
$profileViewModel = [IO.File]::ReadAllText($profileViewModelPath)
$xaml = [xml]$xamlText
$ns = [Xml.XmlNamespaceManager]::new($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')

function Find-Element([string]$name) {
    $node = $xaml.SelectSingleNode("//*[@x:Name='$name']", $ns)
    if ($null -eq $node) { throw "ProfilePage element is missing: $name" }
    return $node
}

function Require-Attribute([Xml.XmlNode]$node, [string]$name, [string]$value) {
    if ($node.GetAttribute($name) -ne $value) {
        throw "Expected $($node.LocalName) '$($node.GetAttribute('x:Name'))' $name='$value'"
    }
}

if ($xaml.DocumentElement.GetAttribute('Class', $ns.LookupNamespace('x')) -ne 'Amugram.Views.ProfilePage') {
    throw 'ProfilePage x:Class changed'
}

# Keep every element referenced by the page code-behind and modern profile adapter.
$requiredNames = @(
    'ScrollingInfo','InfoPanel','PhotoInfo','TitleInfo','EmojiStatusInfo','ProfileAccentBadgeInfo','SubtitleInfo',
    'Call','GroupInvite','Edit','EllipsisIcon','ContentPanel','ScrollingHost','Test','HeaderPanel','HeaderOverlay',
    'Photo','LabelTitle','Title','EmojiStatus','ProfileAccentBadge','Verified','Subtitle','SendMessage',
    'ModernProfileAudio','ModernProfileAudioTitle','DescriptionPanel','DescriptionLabel','DescriptionSpan','DescriptionTitle',
    'UserPhone','Username','Location','NotificationsPanel','NotificationGlyph','Notifications',
    'ChannelMembersPanel','Members','Admins','Banned','CommunityPanel','CommunityButton','MiscPanel',
    'SecretLifetime','SecretHashKey','UserStartSecret','GroupLeave','MembersPanel','ModernProfileFeatures',
    'ModernSendGift','ModernCreateStory','ModernChannelMessages','ModernChannelMessagesSettings','SharedMedia'
)
foreach ($name in $requiredNames) { $null = Find-Element $name }

# The modern profile feature adapter injects its Stories row and uses the existing media host.
$modern = [IO.File]::ReadAllText($modernPath)
foreach ($contract in @(
    'SharedMedia.SetModernTabs(chat, ViewModel.NavigationService)',
    'ModernProfileFeatures.Items.Add(_profileStoriesButton)',
    '_profileStoriesButton.Click += ModernProfile_Click',
    'Tag = "stories"'
)) {
    if (!$modern.Contains($contract)) { throw "Profile media/story route contract missing: $contract" }
}
$sharedMedia = Find-Element 'SharedMedia'
Require-Attribute $sharedMedia 'IsEmbedded' 'True'
if ([double]$sharedMedia.GetAttribute('Height') -lt 64 -or [double]$sharedMedia.GetAttribute('MinHeight') -lt 64) {
    throw 'SharedMedia initial viewport must remain safe for the first native Pivot layout'
}
$profileSectionStyle = $xaml.SelectSingleNode("//*[@x:Key='ProfileSectionStyle']", $ns)
if ($null -eq $profileSectionStyle) { throw 'Profile section card style is missing' }
$profileRadius = $profileSectionStyle.SelectSingleNode("*[local-name()='Setter' and @Property='Radius']")
if ($null -eq $profileRadius -or $profileRadius.GetAttribute('Value') -ne '{StaticResource AmugramMobileRadiusCard}') {
    throw 'Profile info/action sections must use the shared rounded mobile card radius.'
}

# Preserve visible-state gates for profile types, permissions, and optional data.
foreach ($name in @(
    'InfoPanel','Call','GroupInvite','Edit','EmojiStatusInfo','ProfileAccentBadgeInfo','EmojiStatus',
    'ProfileAccentBadge','Verified','ModernProfileAudio','DescriptionPanel','UserPhone','Username','Location',
    'ChannelMembersPanel','CommunityPanel','SecretLifetime','SecretHashKey','UserStartSecret','GroupLeave',
    'MembersPanel','ModernProfileFeatures','ModernCreateStory','ModernChannelMessages','ModernChannelMessagesSettings'
)) {
    Require-Attribute (Find-Element $name) 'Visibility' 'Collapsed'
}

# Check all XAML event entry points are still methods on the page.
$codeBehind = [IO.File]::ReadAllText($codeBehindPath)
$events = @(
    @{ Element = ''; Name = 'Loaded'; Handler = 'OnLoaded' },
    @{ Element = 'ContentPanel'; Name = 'SizeChanged'; Handler = 'OnSizeChanged' },
    @{ Element = 'Photo'; Name = 'Click'; Handler = 'Photo_Click' },
    @{ Element = ''; Name = 'Click'; Handler = 'Menu_ContextRequested' },
    @{ Element = 'DescriptionLabel'; Name = 'ContextRequested'; Handler = 'About_ContextRequested' },
    @{ Element = 'DescriptionLabel'; Name = 'ContextMenuOpening'; Handler = 'About_ContextMenuOpening' },
    @{ Element = 'Notifications'; Name = 'Toggled'; Handler = 'Notifications_Toggled' },
    @{ Element = 'ModernProfileAudio'; Name = 'Click'; Handler = 'ModernProfile_Click' },
    @{ Element = 'ModernSendGift'; Name = 'Click'; Handler = 'ModernProfile_Click' },
    @{ Element = 'ModernCreateStory'; Name = 'Click'; Handler = 'ModernProfile_Click' },
    @{ Element = 'ModernChannelMessages'; Name = 'Click'; Handler = 'ModernProfile_Click' },
    @{ Element = 'ModernChannelMessagesSettings'; Name = 'Click'; Handler = 'ModernProfile_Click' }
)
foreach ($event in $events) {
    if ($event.Element) {
        $node = Find-Element $event.Element
    }
    elseif ($event.Name -eq 'Loaded') {
        $node = $xaml.DocumentElement
    }
    else {
        $node = $xaml.SelectSingleNode("//*[@$($event.Name)='$($event.Handler)']")
        if ($null -eq $node) { throw "XAML event hookup is missing: $($event.Name)=$($event.Handler)" }
    }
    Require-Attribute $node $event.Name $event.Handler
    if (!$codeBehind.Contains($event.Handler) -and !$modern.Contains($event.Handler)) {
        throw "XAML handler has no implementation: $($event.Handler)"
    }
}

# Retain existing bound actions and copy operations, including permission gated actions.
$commands = @(
    'ViewModel.CallCommand','ViewModel.InviteCommand','ViewModel.EditCommand','ViewModel.SendMessageCommand',
    'ViewModel.CopyDescriptionCommand','ViewModel.CopyPhoneCommand','ViewModel.CopyUsernameCommand',
    'ViewModel.CopyUsernameLinkCommand','ViewModel.MembersCommand','ViewModel.AdminsCommand',
    'ViewModel.BannedCommand','ViewModel.OpenCommunityCommand','ViewModel.SetTimerCommand',
    'ViewModel.IdenticonCommand','ViewModel.SecretChatCommand','ViewModel.DeleteCommand'
)
foreach ($command in $commands) {
    if (!$xamlText.Contains("`{x:Bind $command`}")) { throw "Profile command binding was removed: $command" }
}

# Validate the Lumia-first hierarchy and shared token usage without compiling or opening the app.
$photo = Find-Element 'Photo'
if ([double]$photo.GetAttribute('Width') -lt 88 -or [double]$photo.GetAttribute('Height') -lt 88) {
    throw 'Profile avatar needs a portrait-friendly 88px+ display target'
}
$title = Find-Element 'Title'
Require-Attribute $title 'TextWrapping' 'Wrap'
Require-Attribute $title 'MaxLines' '2'
if ([double]$title.GetAttribute('MaxWidth') -gt 240) { throw 'Identity title must leave room for status and verification marks on a narrow phone' }
$subtitle = Find-Element 'Subtitle'
Require-Attribute $subtitle 'TextWrapping' 'Wrap'
if ([double]$subtitle.GetAttribute('MaxWidth') -gt 280) { throw 'Subtitle must stay within the narrow profile card width' }
$cta = Find-Element 'SendMessage'
if ([double]$cta.GetAttribute('Height') -lt 48) { throw 'Primary profile action is below the 48px touch target' }
if (!$codeBehind.Contains('SendMessage.Visibility = ViewModel.IsMyProfile ? Visibility.Collapsed : Visibility.Visible;')) {
    throw 'The account profile must not show the open-chat action that leads back to Saved Messages.'
}
if (!$profileViewModel.Contains('var chatId = (long)parameter;') -or
    !$profileViewModel.Contains('IsMyProfile = chatId == ProtoService.Options.MyId') -or
    !$profileViewModel.Contains('base.OnNavigatedToAsync(parameter, mode, state)')) {
    throw 'Self profiles must be identified from the serializable chat ID and child tabs must receive that original ID.'
}
foreach ($name in @('UserPhone','Username','Location','Members','Admins','Banned','CommunityButton','SecretLifetime','SecretHashKey','UserStartSecret','GroupLeave')) {
    if ([double](Find-Element $name).GetAttribute('MinHeight') -lt 48) {
        throw "Profile row is below the 48px touch target: $name"
    }
}
foreach ($token in @('AmugramMobileRadiusCard','AmugramMobileRadiusPill','AmugramMobileTitleTextStyle','AmugramMobileSecondaryTextStyle','AmugramMobileBodyTextStyle')) {
    if (!$xamlText.Contains($token)) { throw "Profile mobile design token not used: $token" }
}
$tokenXaml = [xml][IO.File]::ReadAllText($tokensPath)
foreach ($token in @('AmugramMobileRadiusCard','AmugramMobileRadiusPill','AmugramMobileTitleTextStyle','AmugramMobileSecondaryTextStyle','AmugramMobileBodyTextStyle')) {
    if ($null -eq $tokenXaml.SelectSingleNode("//*[@x:Key='$token']", $ns)) { throw "Referenced mobile token is undefined: $token" }
}

Write-Output 'PASS: ProfilePage XML, mobile hierarchy/touch sizing, responsive identity, theme tokens, commands, visibility gates, handlers, stories and SharedMedia route.'
Write-Output 'SOURCE-ONLY: no XAML compiler, ARM32 build, install or Lumia visual/device verification was run.'
