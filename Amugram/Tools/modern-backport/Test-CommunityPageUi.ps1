$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $app 'Views/Communities/CommunityPage.xaml'
$codePath = Join-Path $app 'Views/Communities/CommunityPage.xaml.cs'
$pageText = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$null = [xml]$pageText
$tokens = [IO.File]::ReadAllText((Resolve-Path (Join-Path $app 'Themes/AmugramMobileTokens.xaml')))
$project = [IO.File]::ReadAllText((Resolve-Path (Join-Path $app 'Amugram.csproj')))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$text, [string]$value, [string]$message) {
    Require $text.Contains($value) $message
}

function Get-ResourceValue([xml]$document, [string]$name) {
    $node = $document.root.data | Where-Object { $_.name -eq $name } | Select-Object -First 1
    if ($null -eq $node) { throw "Missing resource $name" }
    return [string]$node.value
}

Contains $pageText 'x:Class="Amugram.Views.Communities.CommunityPage"' 'The page must keep its registered class.'
Contains $pageText 'ItemsSource="{x:Bind ViewModel.Chats}"' 'The chat list must keep its existing view-model source.'
Contains $pageText 'ItemClick="ChatsList_ItemClick"' 'Chat rows must keep their existing open action.'
Contains $pageText 'ContainerContentChanging="ChatsList_ContainerContentChanging"' 'The list must retain its virtualized row loading callback.'
Contains $pageText 'SelectionMode="None"' 'The touch list must remain a non-selecting, clickable list.'
Contains $pageText 'Command="{x:Bind ViewModel.SaveNameCommand}"' 'Community rename must keep its rights-checked command.'
Contains $pageText 'Command="{x:Bind ViewModel.RetryCommand}"' 'Failed loads must keep their retry command.'
Contains $pageText 'Visibility="{x:Bind ConvertVisibility(ViewModel.IsEmpty), Mode=OneWay}"' 'The empty state must remain conditional on the real empty flag.'
Contains $pageText 'ViewModel.IsLoading, ViewModel.LoadError' 'Loading and error states must continue to replace the list.'
foreach ($name in @('ChatPhoto', 'ChatTitle', 'ChatSubtitle')) {
    Contains $pageText "x:Name="$name"" "The recycled row must retain the code-behind target $name."
    Contains $code "FindName(""$name"")" "The code-behind must keep updating the recycled row target $name."
}
Contains $code 'ViewModel?.OpenChat(communityChat.ChatId)' 'Tapping a community chat must preserve chat navigation.'
Contains $code 'generation != _pageGeneration || communityId != _pageCommunityId' 'Delayed chat details must not repaint another community page.'

foreach ($token in @(
    'AmugramMobileCanvasBrush',
    'AmugramMobileSurfaceCardStyle',
    'AmugramMobileSecondaryTextStyle',
    'AmugramMobileBodyTextStyle',
    'AmugramMobileSectionTextStyle',
    'AmugramMobileListRowPadding',
    'AmugramMobileRowMinimum',
    'AmugramMobileRadiusCard',
    'AmugramMobileRadiusPill',
    'AmugramMobileAccentBrush',
    'AmugramMobilePressedBrush',
    'AmugramMobileButtonPadding',
    'AmugramMobileTypeSecondary',
    'AmugramMobileSpace8')) {
    Contains $tokens $token "Missing shared mobile token $token."
    Contains $pageText $token "The community UI must use shared token $token."
}

Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'The page must remain compatible with Windows 10 Mobile 15063.'
Require (-not $pageText.Contains('CommunityMenuAddChat')) 'The summary page must not expose unsupported participant/link management actions.'

$keys = @(
    'CommunityTitle',
    'CommunityNamePlaceholder',
    'CommunityNameInfo',
    'ChannelAdministrators',
    'CommunitySaveName',
    'CommunityChatsTitle',
    'CommunityDescription',
    'CommunityNoChats',
    'CommunityLoading',
    'CommunityChatLoading',
    'CommunityHiddenFromMembers',
    'CommunityChatUnavailable',
    'CommunityChatChannel',
    'CommunityChatGroup',
    'CommunityChatBot',
    'CommunityChat',
    'CommunityLoadError',
    'CommunityNoAccess',
    'Retry')
foreach ($language in @('ru', 'en')) {
    $resourcePath = Join-Path $app "Strings/$language/Resources.resw"
    $resources = [xml][IO.File]::ReadAllText((Resolve-Path $resourcePath))
    foreach ($key in $keys) {
        $value = Get-ResourceValue $resources $key
        Require (-not [string]::IsNullOrWhiteSpace($value)) "$language resource $key must not be blank."
    }
}

'PASS: CommunityPage XAML, mobile tokens, RU/EN resources, row virtualization hooks, navigation and 15063 target.'
