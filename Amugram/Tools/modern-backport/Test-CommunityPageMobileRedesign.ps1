$ErrorActionPreference = 'Stop'

$appRoot = Join-Path $PSScriptRoot '../../Amugram'
$pagePath = Join-Path $appRoot 'Views/Communities/CommunityPage.xaml'
$pageCodePath = Join-Path $appRoot 'Views/Communities/CommunityPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Communities/CommunityViewModel.cs'
$profilePath = Join-Path $appRoot 'Views/ProfilePage.xaml'
$profileViewModelPath = Join-Path $appRoot 'ViewModels/ProfileViewModel.cs'
$editViewModelPath = Join-Path $appRoot 'ViewModels/Supergroups/SupergroupEditViewModel.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$appPath = Join-Path $appRoot 'App.xaml'

$xaml = [xml][IO.File]::ReadAllText((Resolve-Path $pagePath))
$pageCode = [IO.File]::ReadAllText((Resolve-Path $pageCodePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$profile = [IO.File]::ReadAllText((Resolve-Path $profilePath))
$profileViewModel = [IO.File]::ReadAllText((Resolve-Path $profileViewModelPath))
$editViewModel = [IO.File]::ReadAllText((Resolve-Path $editViewModelPath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))
$app = [IO.File]::ReadAllText((Resolve-Path $appPath))
$xNamespace = 'http://schemas.microsoft.com/winfx/2006/xaml'

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$text, [string]$value, [string]$message) {
    Require $text.Contains($value) $message
}

function Get-XamlElementByName([xml]$document, [string]$name) {
    foreach ($node in $document.SelectNodes('//*')) {
        if ($node.GetAttribute('Name', $xNamespace) -eq $name) { return $node }
    }
    throw "Missing CommunityPage XAML element named $name."
}

function Get-ResourceValue([xml]$document, [string]$name) {
    $entry = $document.SelectSingleNode('//*[local-name()="data" and @name="' + $name + '"]')
    if ($entry -eq $null) { throw "Missing localized resource $name." }
    return [string]$entry.SelectSingleNode('./*[local-name()="value"]').InnerText
}

$root = $xaml.DocumentElement
Require ($root.LocalName -eq 'HostedPage' -and $root.GetAttribute('Class', $xNamespace) -eq 'Amugram.Views.Communities.CommunityPage') 'CommunityPage must keep its hosted-page class and shell integration.'

# Verify the two existing ways into this page before validating its layout.
Contains $profile 'Command="{x:Bind ViewModel.OpenCommunityCommand}"' 'The existing profile community entry no longer routes here.'
Contains $profileViewModel 'NavigationService.Navigate(typeof(CommunityPage), fullInfo.CommunityId);' 'The profile route no longer opens the community selected by TDLib full-info.'
Contains $editViewModel 'NavigationService.Navigate(typeof(CommunityPage), CommunityId);' 'The existing edit-page route for a community no longer opens its summary.'
Contains $editViewModel 'var confirm = await dialog.ShowAsync();' 'Community creation confirmation was removed.'
Contains $editViewModel 'if (confirm != ContentDialogResult.Primary)' 'Community creation must still stop when the user cancels confirmation.'
Contains $editViewModel 'new CreateCommunity(name.Text.Trim(), chat.Id, hidden.IsOn)' 'Confirmed community creation command/arguments changed.'

$requiredNames = @('ChatsList','CommunityName','SaveName','ChatPhoto','ChatTitle','ChatSubtitle')
foreach ($name in $requiredNames) { [void](Get-XamlElementByName $xaml $name) }
$definedNames = @($xaml.SelectNodes('//*') | ForEach-Object { $_.GetAttribute('Name', $xNamespace) } | Where-Object { $_ })
Require (($definedNames | Sort-Object -Unique).Count -eq $definedNames.Count) 'CommunityPage generated XAML names must remain unique.'

$list = Get-XamlElementByName $xaml 'ChatsList'
Require ($list.LocalName -eq 'TableListView' -and $list.GetAttribute('ItemsSource') -eq '{x:Bind ViewModel.Chats}' -and
    $list.GetAttribute('ItemClick') -eq 'ChatsList_ItemClick' -and
    $list.GetAttribute('ContainerContentChanging') -eq 'ChatsList_ContainerContentChanging' -and
    $list.GetAttribute('SelectionMode') -eq 'None' -and $list.GetAttribute('IsItemClickEnabled') -eq 'True') 'Linked chats lost their virtualized, accessible open-on-tap list contract.'
Contains $pageCode 'ViewModel?.OpenChat(communityChat.ChatId);' 'Tapping a linked chat no longer opens its conversation through the existing route.'
foreach ($name in @('ChatPhoto','ChatTitle','ChatSubtitle')) {
    Contains $pageCode ('FindName("' + $name + '")') "Recycled linked-chat row no longer updates $name."
}
Contains $pageCode 'if (args.InRecycleQueue)' 'Linked-chat recycled rows lost their cleanup path.'
Contains $pageCode 'CommunityChatUnavailable' 'Failed per-row chat details must remain visible as an unavailable state.'
Contains $pageCode 'generation != _pageGeneration || communityId != _pageCommunityId' 'Delayed row updates must still reject another page/community.'
Contains $pageCode 'return LocaleService.Current.GetString("CommunityTitle");' 'The fallback community role must use the existing localized key without a stale generated-code property.'
Require (-not $pageCode.Contains('Strings.Resources.CommunityTitle')) 'The page must not reference the missing generated Resources.CommunityTitle property.'

$name = Get-XamlElementByName $xaml 'CommunityName'
Require ($name.GetAttribute('Text') -eq '{x:Bind ViewModel.Name, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}' -and
    $name.GetAttribute('IsReadOnly') -eq '{x:Bind ConvertReadOnly(ViewModel.CanRename), Mode=OneWay}' -and
    $name.GetAttribute('Visibility') -eq '{x:Bind ConvertVisibility(ViewModel.CanRename), Mode=OneWay}' -and
    $name.GetAttribute('AutomationProperties.Name') -eq '{CustomResource CommunityNamePlaceholder}' -and
    $name.GetAttribute('MaxLength') -eq '128') 'Community name editing lost its rights-gated binding, input label, or length limit.'
Require ((Get-XamlElementByName $xaml 'SaveName').GetAttribute('Command') -eq '{x:Bind ViewModel.SaveNameCommand}') 'Community rename must keep its existing rights-checked save command.'
Require ((Get-XamlElementByName $xaml 'SaveName').GetAttribute('MinHeight') -eq '48') 'Community name save action lost its touch target.'
Contains $viewModel 'new LoadCommunityFullInfo(id)' 'The page no longer uses the TDLib community full-info request.'
Contains $viewModel 'new SetCommunityName(communityId, newName)' 'The page no longer uses the TDLib 1.8.67 community-name update request.'
Contains $viewModel 'administrator?.Rights?.CanChangeInfo == true' 'Community name editing no longer checks the supported admin permission.'
Contains $viewModel 'CommunityNoAccess' 'Loss of community access no longer produces its localized error state.'

$chatSection = $xaml.SelectSingleNode('//*[local-name()="TextBlock" and @Text="{CustomResource CommunityChatsTitle}"]')
$count = $xaml.SelectSingleNode('//*[local-name()="TextBlock" and @Text="{x:Bind ConvertChatCount(ViewModel.FullInfo), Mode=OneWay}"]')
Require ($chatSection -ne $null -and $count -ne $null) 'Community summary must lead into the linked-chat section with a localized count.'
Require ($xaml.SelectNodes('//*[local-name()="TextBlock" and @Text="{CustomResource CommunityDescription}"]').Count -eq 1) 'The community description should appear once; the empty state must not repeat the same summary text.'

$empty = $xaml.SelectSingleNode('//*[local-name()="Border" and @Visibility="{x:Bind ConvertVisibility(ViewModel.IsEmpty), Mode=OneWay}"]')
Require ($empty -ne $null -and $empty.SelectSingleNode('.//*[local-name()="TextBlock" and @Text="{CustomResource CommunityNoChats}"]') -ne $null) 'The empty linked-chat state must remain conditional on the actual empty flag.'
$loading = $xaml.SelectSingleNode('//*[local-name()="TextBlock" and @Text="{CustomResource CommunityLoading}"]')
$errorText = $xaml.SelectSingleNode('//*[local-name()="TextBlock" and @Text="{x:Bind ViewModel.LoadError, Mode=OneWay}"]')
$retry = $xaml.SelectSingleNode('//*[local-name()="BadgeButton" and @Command="{x:Bind ViewModel.RetryCommand}"]')
Require ($loading -ne $null -and $errorText -ne $null -and $retry -ne $null) 'Loading, load error, and retry states must all remain visible in the page.'
Require ($list.GetAttribute('Visibility') -eq '{x:Bind ConvertListVisibility(ViewModel.IsLoading, ViewModel.LoadError), Mode=OneWay}') 'The list must yield to the active loading/error state.'
Contains $viewModel 'HandleFullInfoLoadFailure' 'Community full-info request failures must remain retryable.'
Contains $viewModel 'public RelayCommand RetryCommand' 'The retry command is missing from the view model.'

foreach ($name in @('ChatPhoto')) {
    $element = Get-XamlElementByName $xaml $name
    Require ($element.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw') "$name is decorative and must not be announced as duplicate screen-reader content."
}
$summaryIcon = @($xaml.SelectNodes('//*[local-name()="FontIcon"]') | Where-Object { $_.GetAttribute('Glyph') -eq [string][char]0xE902 } | Select-Object -First 1)[0]
$errorIcon = @($xaml.SelectNodes('//*[local-name()="FontIcon"]') | Where-Object { $_.GetAttribute('Glyph') -eq [string][char]0xE783 } | Select-Object -First 1)[0]
Require ($summaryIcon -ne $null -and $summaryIcon.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw') 'The decorative community mark must not be announced as a glyph.'
Require ($errorIcon -ne $null -and $errorIcon.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw') 'The decorative load-error glyph must not be announced as a glyph.'
$saveProgress = $xaml.SelectSingleNode('//*[local-name()="ProgressRing" and @IsActive="{x:Bind ViewModel.IsSaving, Mode=OneWay}"]')
$loadProgress = $xaml.SelectSingleNode('//*[local-name()="ProgressRing" and @IsActive="{x:Bind ViewModel.IsLoading, Mode=OneWay}"]')
Require ($saveProgress -ne $null -and $saveProgress.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw') 'Rename progress animation must not add an unlabeled automation node.'
Require ($loadProgress -ne $null -and $loadProgress.GetAttribute('AutomationProperties.AccessibilityView') -eq 'Raw') 'The localized loading text should announce loading without a duplicate progress-ring node.'

Require (-not $xaml.OuterXml.Contains('CommunityMenuAddChat')) 'The summary page must not add chat/member/link management actions.'
foreach ($forbidden in @('AddMember','RemoveMember','AddChat','RemoveChat','InviteLink','SetCommunityMemberStatus')) {
    Require (-not $xaml.OuterXml.Contains($forbidden)) "Community summary must not expose the unsupported or mutating action $forbidden."
}

foreach ($language in @('ru','en')) {
    $resourcesPath = Join-Path $appRoot "Strings/$language/Resources.resw"
    $resources = [xml][IO.File]::ReadAllText((Resolve-Path $resourcesPath))
    $duplicateKeys = @($resources.root.data | Group-Object name | Where-Object Count -gt 1)
    Require ($duplicateKeys.Count -eq 0) "$language Resources.resw must not contain duplicate keys."
    foreach ($key in @('CommunityTitle','CommunityNamePlaceholder','CommunityNameInfo','CommunityChatsTitle','CommunityDescription','CommunityNoChats','CommunityLoading','CommunityChatLoading','CommunityChatUnavailable','CommunityHiddenFromMembers','CommunityChatChannel','CommunityChatGroup','CommunityChatBot','CommunityChat','CommunityLoadError','CommunityNoAccess','CommunitySaveName','Retry')) {
        Require (-not [string]::IsNullOrWhiteSpace((Get-ResourceValue $resources $key))) "$language community resource $key must remain localized."
    }
}

Require ($project -match '<TargetPlatformMinVersion>10\.0\.15063\.0</TargetPlatformMinVersion>') 'CommunityPage must retain the Windows 10 Mobile 15063 target.'
Contains $app 'Themes/AmugramMobileTokens.xaml' 'Shared mobile tokens are not globally registered.'
foreach ($token in @('AmugramMobileCanvasBrush','AmugramMobileSurfaceCardStyle','AmugramMobileSecondaryTextStyle','AmugramMobileBodyTextStyle','AmugramMobileSectionTextStyle','AmugramMobileListRowPadding','AmugramMobileRowMinimum','AmugramMobileRadiusCard','AmugramMobileRadiusPill','AmugramMobileAccentBrush','AmugramMobilePressedBrush','AmugramMobileButtonPadding','AmugramMobileTypeSecondary','AmugramMobileSpace8')) {
    Contains $tokens ('x:Key="' + $token + '"') "Missing shared mobile design token $token."
    Contains $xaml.OuterXml $token "CommunityPage does not use mobile design token $token."
}

Write-Output 'PASS: existing Profile/Edit routes, confirmation, TDLib community commands, mobile summary/chat rows, navigation, lifecycle, loading/errors, accessibility, RU/EN resources, and API 15063 contracts are intact.'
