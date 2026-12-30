#requires -Version 7.2
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'AmugramTdlibCompatibility.ps1')
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$cases = @{
    'Amugram/Amugram/Controls/Cells/ChatCell.xaml.cs' = 'new GetForumTopics(chatId, string.Empty, 0, 0, 0, 5)'
    'Amugram/Amugram/Views/ForumTopicsPage.xaml.cs' = 'new GetForumTopics(' + [Environment]::NewLine + '                    _chatId, normalizedQuery, previousDate, previousMessageId, previousTopicId, 100)'
    'Amugram/Amugram/Views/Popups/ForwardTopicPicker.cs' = 'new GetForumTopics(chat.Id, search.Text ?? string.Empty, date, messageOffset, topicOffset, 50)'
    'Amugram/Amugram/Views/Popups/CreateStoryPopup.cs' = 'new StoryAreaPosition('
    'Amugram/Amugram/ViewModels/DialogViewModel.Messages.cs' = 'new InputTextQuote(quote, position)'
    'Amugram/Amugram/Controls/Messages/MessageBubble.Rich.cs' = 'expandable.Text'
    'Amugram/Amugram/ViewModels/Communities/CommunityViewModel.cs' = 'new LoadCommunityFullInfo(id)'
}
foreach ($relative in $cases.Keys) {
    $working = [IO.File]::ReadAllText((Join-Path $root $relative))
    if (-not $working.Contains($cases[$relative])) {
        throw "Current supported TDLib contract is missing from $relative"
    }
}

$communitySource = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/ViewModels/Communities/CommunityViewModel.cs'))
if ($communitySource -notmatch 'new LoadCommunityFullInfo\(id\)' -or
    $communitySource -notmatch 'result is Ok && ProtoService\.TryGetCommunityFull\(id, out CommunityFullInfo fullInfo\)' -or
    $communitySource -notmatch 'else if \(result is Error\)' -or
    $communitySource -notmatch 'public void Handle\(UpdateCommunityFullInfo update\)') {
    throw 'Community full-info loading must use the supported load request, accept the cache/update result, and preserve explicit error handling.'
}

$giftSource = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/Views/Popups/GiftMarketPopup.cs'))
$storySource = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/Views/Popups/CreateStoryPopup.cs'))
if ($giftSource -notmatch 'new SearchGiftsForResale\(\s*_giftId,\s*order,\s*false,\s*true,\s*new UpgradedGiftAttributeId\[0\],\s*_offset,\s*30\)') {
    throw 'Gift resale query does not use the supported scalar-ID constructor.'
}
if ($giftSource -match 'new SearchGiftsForResale\(\s*new long\[\]') {
    throw 'Gift resale query still uses the unsupported array/filter constructor.'
}
if ($storySource -match 'new PostStory\([^\r\n]*options\.Caption, null, options\.PrivacySettings') {
    throw 'Story posting still supplies the obsolete null argument.'
}
if ($storySource -match 'new AreaPosition\(') {
    throw 'Story areas still use the obsolete AreaPosition type.'
}

# The build wrapper starts from an older API baseline. It must adapt legacy
# constructor calls but also accept a current working tree that already has the
# supported signature, without rewriting unrelated user edits around that call.
$legacyForward = 'var response = await service.SendAsync(new GetForumTopics(chat.Id, search.Text ?? string.Empty, 0, false, false, date, messageOffset, topicOffset, 50));'
$currentForward = 'var response = await service.SendAsync(new GetForumTopics(chat.Id, search.Text ?? string.Empty, date, messageOffset, topicOffset, 50));'
$legacyResult = ConvertTo-AmugramCompatibleSource 'Amugram/Amugram/Views/Popups/ForwardTopicPicker.cs' $legacyForward $legacyForward
if (-not $legacyResult.Contains($currentForward)) {
    throw 'ForwardTopicPicker legacy TDLib constructor was not adapted to the current constructor shape.'
}
$surroundingEdit = "// Preserve this current UI change.`n$currentForward"
$currentResult = ConvertTo-AmugramCompatibleSource 'Amugram/Amugram/Views/Popups/ForwardTopicPicker.cs' $surroundingEdit $legacyForward
if ($currentResult.Replace("`r`n", "`n") -cne $surroundingEdit.Replace("`r`n", "`n")) {
    throw 'An already-current ForwardTopicPicker call or unrelated working-tree edit was changed.'
}
$duplicateFailed = $false
try {
    $duplicate = "$legacyForward`n$legacyForward"
    ConvertTo-AmugramCompatibleSource 'Amugram/Amugram/Views/Popups/ForwardTopicPicker.cs' $duplicate $legacyForward | Out-Null
}
catch { $duplicateFailed = $true }
if (-not $duplicateFailed) { throw 'Ambiguous duplicate compatibility matches must be rejected.' }
$buildScript = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'))
if ($buildScript -notmatch '\[string\]\$SDKReferenceDirectoryRoot' -or
    $buildScript -notmatch 'SDK reference root not found' -or
    $buildScript -notmatch 'SDKReferenceDirectoryRoot=\$SDKReferenceDirectoryRoot') {
    throw 'The ARM release helper must accept and pass through an explicitly requested isolated TDLib SDK root.'
}
Write-Output 'TDLib compatibility source checks passed for currently supported forum, gift, story, quote, rich-page and community API contracts.'
