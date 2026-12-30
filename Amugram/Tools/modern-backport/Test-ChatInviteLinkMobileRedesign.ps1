$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Chats/ChatInviteLinkPage.xaml'
$codePath = Join-Path $appRoot 'Views/Chats/ChatInviteLinkPage.xaml.cs'
$viewModelPath = Join-Path $appRoot 'ViewModels/Chats/ChatInviteLinkViewModel.cs'
$editPagePath = Join-Path $appRoot 'Views/Supergroups/SupergroupEditPage.xaml'
$editCodePath = Join-Path $appRoot 'Views/Supergroups/SupergroupEditPage.xaml.cs'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$appXamlPath = Join-Path $appRoot 'App.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'

$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$editPage = [IO.File]::ReadAllText((Resolve-Path $editPagePath))
$editCode = [IO.File]::ReadAllText((Resolve-Path $editCodePath))
$project = [IO.File]::ReadAllText((Resolve-Path $projectPath))
$appXaml = [IO.File]::ReadAllText((Resolve-Path $appXamlPath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))

try { [xml]$xml = $page }
catch { throw "ChatInviteLinkPage.xaml is not valid XML: $_" }

if ($xml.DocumentElement.LocalName -ne 'HostedPage' -or
    $xml.DocumentElement.GetAttribute('Class', 'http://schemas.microsoft.com/winfx/2006/xaml') -ne 'Amugram.Views.Chats.ChatInviteLinkPage') {
    throw 'The invite link page lost its native HostedPage/root identity.'
}
if ($page -match 'Microsoft\.UI\.Xaml|muxc:') { throw 'The page introduced a WinUI dependency.' }
if ($page -match 'SlideNavigationTransitionInfo\s+Effect=') { throw 'SlideNavigationTransitionInfo.Effect is unavailable on the Windows 10 Mobile 15063 contract.' }
$minPlatform = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
if ($minPlatform -ne '10.0.15063.0') { throw "Expected API 15063 minimum, found '$minPlatform'." }
if ($project -notmatch '<Page Include="Views\\Chats\\ChatInviteLinkPage\.xaml">') {
    throw 'ChatInviteLinkPage.xaml is no longer included in the app project.'
}
if ($appXaml -notmatch 'ms-appx:///Themes/AmugramMobileTokens\.xaml') { throw 'Mobile tokens are not loaded by App.xaml.' }

$mobileTokens = [regex]::Matches($page, '\{StaticResource (AmugramMobile[A-Za-z0-9]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
foreach ($token in $mobileTokens) {
    if ($tokens -notmatch "x:Key=`"$token`"") { throw "Undefined shared mobile token '$token'." }
}

$resourceKeys = [regex]::Matches($page, '\{CustomResource ([A-Za-z0-9_.]+)\}') |
    ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$listResourceKeys = [regex]::Matches($viewModel, '"(Additional\.ChatInviteList[A-Za-z]+)"') |
    ForEach-Object { $_.Groups[1].Value }
$resourceKeys = @($resourceKeys + $listResourceKeys + @('ChannelLinkInfo', 'LinkInfo', 'RevokeAlert', 'RevokeButton', 'Cancel', 'LinkCopied', 'AppName', 'OK', 'ManageInviteLink') | Sort-Object -Unique)
foreach ($culture in @('ru', 'en')) {
    $resourcesPath = Join-Path $appRoot "Strings/$culture/Resources.resw"
    try {
        [xml]$resources = [IO.File]::ReadAllText((Resolve-Path $resourcesPath))
        [xml]$additional = [IO.File]::ReadAllText((Join-Path $appRoot "Strings/$culture/Additional.resw"))
    }
    catch { throw "Could not parse $culture resource catalog: $_" }
    foreach ($key in $resourceKeys) {
        $node = if ($key.StartsWith('Additional.', [StringComparison]::Ordinal)) {
            $localKey = $key.Substring(11)
            $additional.SelectSingleNode("/root/data[@name='$localKey']/value")
        } else {
            $resources.SelectSingleNode("/root/data[@name='$key']/value")
        }
        if ($null -eq $node -or [string]::IsNullOrWhiteSpace($node.InnerText)) {
            throw "$culture resources are missing '$key'."
        }
    }
}

foreach ($contract in @(
    'Text="{x:Bind ViewModel.InviteLink, Mode=OneWay}"',
    'AutomationProperties.Name="{CustomResource InviteLink}"',
    'AutomationProperties.HelpText="{x:Bind ConvertLinkInfo(ViewModel.Chat), Mode=OneWay}"',
    'IsReadOnly="True"',
    'AcceptsReturn="True"',
    'TextWrapping="Wrap"',
    'ScrollViewer.HorizontalScrollBarVisibility="Disabled"',
    'ScrollViewer.VerticalScrollBarVisibility="Auto"',
    'MinHeight="56"',
    'MaxHeight="144"',
    'Command="{x:Bind ViewModel.CopyCommand}"',
    'Command="{x:Bind ViewModel.CreateCommand}"',
    'Command="{x:Bind ViewModel.RetryCommand}"',
    'Command="{x:Bind ViewModel.RevokeCommand}"',
    'ItemsSource="{x:Bind ViewModel.AdditionalLinks}"',
    '<ItemsStackPanel Orientation="Vertical"/>',
    'Command="{x:Bind ViewModel.LoadMoreAdditionalLinksCommand}"',
    'Click="CopyAdditionalLink_Click"',
    'Click="Share_Click"',
    'MinHeight="{StaticResource AmugramMobileTouchPreferred}"',
    'Text="{CustomResource Loading}"')) {
    if (-not $page.Contains($contract)) { throw "The mobile invite link page is missing '$contract'." }
}

if ($page -notmatch 'VerticalScrollBarVisibility="Auto"' -or
    $page -notmatch 'Visibility="\{x:Bind ViewModel\.InviteLink, Mode=OneWay, Converter=\{StaticResource NullToVisibilityConverter\}\}"') {
    throw 'The page lost its scrollable, link-ready state.'
}
if ($page -notmatch 'IsActive="\{x:Bind ViewModel\.IsLoading, Mode=OneWay\}"' -or
    $page -notmatch 'AutomationProperties\.LiveSetting="Polite"') {
    throw 'The initial link-loading state is not announced while the link is unavailable.'
}

if ($code -notmatch 'DataContext = TLContainer\.Current\.Resolve<ChatInviteLinkViewModel>\(\)' -or
    $code -notmatch 'DataRequested \+= OnDataRequested' -or
    $code -notmatch 'DataRequested -= OnDataRequested' -or
    $code -notmatch 'DataTransferManager\.ShowShareUI\(\)' -or
    $code -notmatch 'Uri\.TryCreate\(ViewModel\.InviteLink, UriKind\.Absolute, out var inviteLink\)' -or
    $code -notmatch 'SetWebLink\(inviteLink\)') {
    throw 'The page lost its view-model setup or share-request lifecycle.'
}

foreach ($contract in @(
    'CopyCommand = new RelayCommand(CopyExecute, CopyCanExecute)',
    'CreateCommand = new RelayCommand(CreateExecute, CreateCanExecute)',
    'RetryCommand = new RelayCommand(RetryExecute, RetryCanExecute)',
    'RevokeCommand = new RelayCommand(RevokeExecute, RevokeCanExecute)',
    'GetBasicGroupFullInfo',
    'GetSupergroupFullInfo',
    'GetChatInviteLinks(',
    'chat.Id, creatorId, false, offsetDate, offsetUrl, AdditionalLinksPageSize',
    'if (generation != _additionalLinksGeneration) return;',
    'if (!link.IsPrimary && !link.IsRevoked)',
    'ProtoService.SendAsync(new CreateChatInviteLink(chat.Id, string.Empty, 0, 0, false))',
    'ProtoService.SendAsync(new ReplacePrimaryChatInviteLink(chat.Id))',
    'ChatInviteLinkRequestTracker',
    'ChatInviteLinkRoutePolicy.ShouldPromptCreate(state)',
    'HasInviteLinkPermission(chat)',
    'HasPublicUsername(chat)',
    'ApplyRequestError(chat.Id, generation',
    '_requestTracker.Deactivate()')) {
    if (-not $viewModel.Contains($contract)) { throw "The invite-link lifecycle is missing '$contract'." }
}

$revokeStart = $viewModel.IndexOf('private async void RevokeExecute()', [StringComparison]::Ordinal)
$revokeEnd = $viewModel.IndexOf('private async void CopyExecute()', $revokeStart, [StringComparison]::Ordinal)
if ($revokeStart -lt 0 -or $revokeEnd -lt $revokeStart) { throw 'The guarded revoke command is missing.' }
$revokeMethod = $viewModel.Substring($revokeStart, $revokeEnd - $revokeStart)
if ($revokeMethod.IndexOf('await MessagePopup.ShowAsync', [StringComparison]::Ordinal) -gt
    $revokeMethod.IndexOf('new ReplacePrimaryChatInviteLink', [StringComparison]::Ordinal) -or
    $revokeMethod -notmatch 'confirm != ContentDialogResult\.Primary' -or
    $revokeMethod -notmatch 'string\.Equals\(_inviteLink, oldLink, StringComparison\.Ordinal\)') {
    throw 'Revoke must be confirmed, and stale link/chat/navigation state must be rejected before the TDLib request.'
}

if ($viewModel -match 'new RevokeChatInviteLink\(') { throw 'Primary-link replacement must use TDLib ReplacePrimaryChatInviteLink.' }

if ($viewModel -notmatch 'public bool CanCreateInviteLink' -or
    $viewModel -notmatch 'public bool CanRevokeInviteLink' -or
    $viewModel -notmatch 'public string ErrorMessage' -or
    $viewModel -notmatch 'private void ApplyRequestError' -or
    $viewModel -notmatch 'private bool ApplyInviteLink') {
    throw 'The invite-link page must expose explicit loading, failure, capability, and stale-response state.'
}
if ($viewModel -notmatch 'internal enum ChatInviteLinkRequestStatus' -or
    $viewModel -notmatch 'internal ChatInviteLinkRequestStatus Status => _requestTracker\.Status;') {
    throw 'The internal status enum and its view-model projection must have consistent accessibility.'
}

try { [xml]$editXml = $editPage }
catch { throw "SupergroupEditPage.xaml is not valid XML: $_" }
if ($editXml.DocumentElement.LocalName -ne 'HostedPage' -or
    $editPage -notmatch 'x:Name="ManageInviteLink"' -or
    $editPage -notmatch 'Content="\{CustomResource ManageInviteLink\}"' -or
    $editPage -notmatch 'Click="ManageInviteLink_Click"') {
    throw 'The actual group-management screen is missing its localized invite-link management entry.'
}
if ($editCode -notmatch 'private void ManageInviteLink_Click\(' -or
    $editCode -notmatch 'ChatInviteLinkRoutePolicy\.CanOpen\(chat\.Id, canManage, hasPublicUsername\)' -or
    $editCode -notmatch 'ChatInviteLinkRoutePolicy\.CreateNavigationState\(string\.IsNullOrWhiteSpace\(inviteLink\)\)' -or
    $editCode -notmatch 'NavigationService\.Navigate\(typeof\(ChatInviteLinkPage\), chat\.Id, state\)' -or
    $editCode -notmatch 'group\.CanInviteUsers\(\)' -or
    $editCode -notmatch 'group\.GetActiveUsername\(\)') {
    throw 'The caller must validate permissions/public-link context and navigate with an explicit missing-link confirmation state.'
}
if ($editCode -match 'new CreateChatInviteLink\(') { throw 'Opening the group-management page must not automatically create an invite link.' }
if ($editCode -match 'RevokeLink') { throw 'The dead legacy revoke control must not remain beside the dedicated invite-management page.' }
foreach ($contract in @(
    'ManageInviteLink.Visibility = canManageInviteLinks && !hasPublicUsername ? Visibility.Visible : Visibility.Collapsed',
    'ManageInviteLink.Visibility = canManageInviteLinks ? Visibility.Visible : Visibility.Collapsed',
    'InviteLink.Text = fullInfo.InviteLink?.InviteLink ?? string.Empty')) {
    if (-not $editCode.Contains($contract)) { throw "The management entry does not handle authorized empty/existing-link states: '$contract'." }
}

$enumStart = $viewModel.IndexOf('internal enum ChatInviteLinkRequestStatus', [StringComparison]::Ordinal)
$trackerStart = $viewModel.IndexOf('internal sealed class ChatInviteLinkRequestTracker', [StringComparison]::Ordinal)
$routeStart = $viewModel.IndexOf('internal static class ChatInviteLinkRoutePolicy', [StringComparison]::Ordinal)
function Extract-Declaration([string]$source, [int]$start, [string]$label) {
    if ($start -lt 0) { throw "Production declaration is missing: $label" }
    $open = $source.IndexOf('{', $start)
    $depth = 1
    $index = $open + 1
    while ($index -lt $source.Length -and $depth -gt 0) {
        if ($source[$index] -eq '{') { $depth++ }
        elseif ($source[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Production declaration is unbalanced: $label" }
    return $source.Substring($start, $index - $start)
}

$statusEnum = Extract-Declaration $viewModel $enumStart 'ChatInviteLinkRequestStatus'
$tracker = Extract-Declaration $viewModel $trackerStart 'ChatInviteLinkRequestTracker'
$routePolicy = Extract-Declaration $viewModel $routeStart 'ChatInviteLinkRoutePolicy'
$fixture = @'
using System;
using System.Collections.Generic;
'@ + "`r`n" + $statusEnum + "`r`n" + $tracker + "`r`n" + $routePolicy + @'
public static class ChatInviteLinkLifecycleRegression {
 private static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
 public static void Run() {
  var tracker = new ChatInviteLinkRequestTracker();
  var first = tracker.Begin();
  Check(first == 1 && tracker.Status == ChatInviteLinkRequestStatus.Loading, "Begin must enter loading state");
  Check(!tracker.Succeed(first - 1, "https://t.me/old"), "Stale response must be ignored");
  Check(tracker.IsCurrent(first), "A stale response must not invalidate the current request");
  Check(tracker.Succeed(first, "https://t.me/current") && tracker.Status == ChatInviteLinkRequestStatus.Ready, "Success must publish a usable link state");
  var second = tracker.Begin();
  Check(!tracker.Succeed(first, "https://t.me/stale") && tracker.Status == ChatInviteLinkRequestStatus.Loading, "Older generation must not overwrite a newer loading request");
  Check(tracker.Succeed(second, null) && tracker.Status == ChatInviteLinkRequestStatus.Empty, "Successful empty response must allow explicit creation flow");
  var third = tracker.Begin();
  Check(tracker.Fail(third, "server error") && tracker.Status == ChatInviteLinkRequestStatus.Error && tracker.ErrorMessage == "server error", "Failure must preserve visible retryable error state");
  var fourth = tracker.Begin(); tracker.Deactivate();
  Check(!tracker.IsCurrent(fourth) && !tracker.Succeed(fourth, "https://t.me/late") && tracker.Status == ChatInviteLinkRequestStatus.Idle, "Navigation away must reject late responses");
  Check(ChatInviteLinkRoutePolicy.CanOpen(-55, true, false) && ChatInviteLinkRoutePolicy.CanOpen(-1000000000055, true, false), "Signed TDLib basic and supergroup IDs should open management");
  Check(!ChatInviteLinkRoutePolicy.CanOpen(-55, false, false) && !ChatInviteLinkRoutePolicy.CanOpen(-55, true, true) && !ChatInviteLinkRoutePolicy.CanOpen(0, true, false), "Invalid, unauthorized, or public-username routes must fail closed");
  var state = ChatInviteLinkRoutePolicy.CreateNavigationState(true);
  Check(ChatInviteLinkRoutePolicy.ShouldPromptCreate(state) && !ChatInviteLinkRoutePolicy.ShouldPromptCreate(ChatInviteLinkRoutePolicy.CreateNavigationState(false)) && !ChatInviteLinkRoutePolicy.ShouldPromptCreate(null), "Create confirmation route state must be explicit and opt-in");
 }
}
'@

Add-Type -TypeDefinition $fixture -Language CSharp -ErrorAction Stop
[ChatInviteLinkLifecycleRegression]::Run()


'PASS: Amugram invite-link XAML/resources/tokens/API floor and caller-to-page route plus source/mock lifecycle verified: loading, errors, route policy, explicit create confirmation, retry, permission/public-link gates, stale generations, confirmed primary-link replacement and copy/share. No Telegram request was executed.'
