$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$mainXaml = Get-Content (Join-Path $root 'Amugram\Views\MainPage.xaml') -Raw
$mainCode = Get-Content (Join-Path $root 'Amugram\Views\MainPage.xaml.cs') -Raw
$rootCode = Get-Content (Join-Path $root 'Amugram\Views\Host\RootPage.xaml.cs') -Raw
$navigationCode = Get-Content (Join-Path $root 'Amugram\Controls\NavigationView.cs') -Raw

$phoneNavigation = [regex]::Match($mainXaml, '<Border x:Name="PhoneNavigation"[\s\S]*?</Border>').Value
if ([string]::IsNullOrWhiteSpace($phoneNavigation)) {
    throw 'The compact phone navigation bar is missing.'
}
foreach ($tab in @('PhoneChatsTab', 'PhoneContactsTab', 'PhoneCallsTab', 'PhoneSettingsTab')) {
    if ($phoneNavigation -notmatch [regex]::Escape("x:Name=`"$tab`"")) {
        throw "The compact phone navigation bar is missing $tab."
    }
}
if ([regex]::Matches($phoneNavigation, '<RadioButton\b').Count -ne 4) {
    throw 'The compact phone navigation must contain exactly the four primary sections.'
}

if ($mainXaml -notmatch 'x:Name="ChatMore"[\s\S]*?Click="ChatMore_Click"') {
    throw 'Compact chat overflow button is missing.'
}
if ($mainCode -notmatch 'ChatMore\.Visibility = compactPhone && SelectedRootTab == 0 \? Visibility\.Visible : Visibility\.Collapsed;') {
    throw 'Chat overflow button is not limited to the compact Chats tab.'
}
if ($mainXaml -match 'x:Name="NewChatFab"|Click="ComposeNewMessage_Click"') {
    throw 'The removed floating compose button must not return to the Chats screen.'
}
foreach ($action in @(
    'AddAction(Strings.Resources.NewGroup, "\uE902", RootDestination.NewChat)',
    'AddAction(Strings.Resources.NewSecretChat, "\uE72E", RootDestination.NewSecretChat)',
    'AddAction(Strings.Resources.NewChannel, "\uE789", RootDestination.NewChannel)')) {
    if (-not $mainCode.Contains($action)) { throw "The Chats overflow is missing creation route $action." }
}
if ($mainXaml -match 'Click="Compose_Click"') {
    throw 'The create flyout still relies on runtime ShowAt event handling.'
}
if ($mainCode -notmatch 'private void ChatMore_Click[\s\S]*?RootDestination\.SavedMessages[\s\S]*?RootDestination\.News') {
    throw 'Saved Messages or News is missing from the compact chat overflow.'
}
if ($mainXaml -match 'x:Name="Proxy"|Click="Proxy_Click"') {
    throw 'The proxy shortcut must be removed from the Chats header and exposed through its overflow menu.'
}
if ($mainCode -notmatch 'AddAction\(Strings\.Additional\.News[\s\S]*?var proxy = new MenuFlyoutItem[\s\S]*?Text = Strings\.Resources\.ProxySettings[\s\S]*?Glyph = _proxyMenuGlyph[\s\S]*?proxy\.Click \+= Proxy_Click[\s\S]*?menu\.Items\.Add\(proxy\)[\s\S]*?menu\.ShowAt\(anchor\)') {
    throw 'The Chats overflow must always expose Proxy Settings and preserve its status glyph and Proxy_Click route.'
}
if ($mainCode -notmatch 'private void Proxy_Click\(object sender, RoutedEventArgs e\)[\s\S]*?Navigate\(typeof\(SettingsProxiesPage\)\)') {
    throw 'The proxy overflow action must keep opening proxy settings.'
}
if ($mainCode -notmatch 'ComposeNewGroup_Click\(object sender, RoutedEventArgs e\) => NavigationView_ItemClick\(RootDestination\.NewChat\)' -or
    $mainCode -notmatch 'ComposeNewSecretChat_Click\(object sender, RoutedEventArgs e\) => NavigationView_ItemClick\(RootDestination\.NewSecretChat\)' -or
    $mainCode -notmatch 'ComposeNewChannel_Click\(object sender, RoutedEventArgs e\) => NavigationView_ItemClick\(RootDestination\.NewChannel\)') {
    throw 'A compose action no longer maps to its original navigation destination.'
}
if ($mainCode -notmatch 'Root\?\.SetDrawerEnabled\(!compactPhone\);' -or
    $navigationCode -notmatch 'RootSplitView\.DisplayMode = SplitViewDisplayMode\.Inline;[\s\S]*?RootSplitView\.OpenPaneLength = 0;[\s\S]*?RootSplitView\.CompactPaneLength = 0;' -or
    $rootCode -notmatch 'public void SetDrawerEnabled\(bool enabled\)') {
    throw 'The compact drawer is not disabled while desktop pane settings are restorable.'
}

'Phone navigation relocation assertions passed.'
