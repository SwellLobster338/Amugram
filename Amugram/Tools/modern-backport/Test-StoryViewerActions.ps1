$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$storyProfilePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryProfilePopup.cs'
$storyProfile = [IO.File]::ReadAllText((Resolve-Path $storyProfilePath))
$ruPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'
$enPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'
$ru = [xml][IO.File]::ReadAllText((Resolve-Path $ruPath))
$en = [xml][IO.File]::ReadAllText((Resolve-Path $enPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$text, [string]$value, [string]$message) {
    Require $text.Contains($value) $message
}

function Get-BracedBlock([string]$text, [string]$marker) {
    $start = $text.IndexOf($marker, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find source marker: $marker" }
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed source block: $marker"
}

function Get-ResourceValue([xml]$document, [string]$name) {
    $node = $document.root.data | Where-Object { $_.name -eq $name } | Select-Object -First 1
    if ($null -eq $node) { throw "Missing resource $name" }
    return [string]$node.value
}

$controls = Get-BracedBlock $source 'private void OpenActiveStoryControlsPopup('
$rights = Get-BracedBlock $source 'private bool CanReactToStory('
$context = Get-BracedBlock $source 'private bool IsStoryActionContextCurrent('
$share = Get-BracedBlock $source 'private async void ActiveStoryShare_Click('
$reaction = Get-BracedBlock $source 'private async void ActiveStoryReaction_Click('
$applyReaction = Get-BracedBlock $source 'private async Task ApplyStoryReactionAsync('
$moveStory = Get-BracedBlock $source 'private async Task MoveActiveStoryAsync(int delta)'
$openStory = Get-BracedBlock $source 'private async Task OpenActiveStoryAsync(long chatId, int storyId, bool clearSequence = true)'
$albumStories = Get-BracedBlock $storyProfile 'internal sealed class StoryAlbumStoriesPopup'
$removeAlbumStory = Get-BracedBlock $albumStories 'private async Task RemoveStoryAsync(Story story)'

Contains $controls 'story.CanBeForwarded' 'Share must be shown only when TDLib allows forwarding.'
Contains $controls 'CanReactToStory(story, storyChat)' 'Reaction controls must use the current Story and chat.'
Contains $controls 'story.Id, _activeStoryActionsVersion' 'Each overlay action must capture its story generation.'
Contains $rights 'story.CanBeReplied || chat.Type is ChatTypeSupergroup' 'Reaction UI must respect story reply/channel constraints.'
Contains $rights 'IsSavedMessages(chat)' 'The current account must not react to its own Saved Messages story.'
Contains $context 'context.Item3 == _activeStoryActionsVersion' 'Actions from an older story must be ignored.'
Contains $context '!_activeStoryClosing && !_activeStoryNavigationBusy' 'Actions must stop during close or story navigation.'
Contains $share 'SharePopup.PickChatsAsync' 'Sharing must use the existing chat picker.'
Contains $share 'new InputMessageStory(context.Item1, context.Item2)' 'Sharing must send TDLib InputMessageStory.'
Contains $share 'ForwardTopicPicker.PickAsync' 'Forum targets must retain the existing topic selection flow.'
Contains $share '_activeStoryShareBusy' 'Duplicate share taps must be blocked.'
Contains $share '_activeStoryData?.CanBeForwarded != true' 'Story forwarding permission must be rechecked after each asynchronous destination selection and before send.'
Require (([regex]::Matches($share, '_activeStoryData\?\.CanBeForwarded != true')).Count -ge 3) 'Forwarding rights must be rechecked after picker awaits and before each message dispatch.'
Contains $share 'if (!IsStoryActionContextCurrent(context)) return;' 'Stale share responses must not continue sending.'
Require (-not $share.Contains('e.Handled')) 'The Button Click handler must not access RoutedEventArgs.Handled.'
Contains $reaction 'new GetStoryAvailableReactions(8)' 'Reaction choices must come from the server.'
Contains $reaction 'option.NeedsPremium' 'Premium-only reactions must not be offered.'
Contains $reaction '_activeStoryReactionBusy' 'Duplicate reaction picker taps must be blocked.'
Contains $reaction 'CanReactToStory(_activeStoryData, _cacheService.GetChat(context.Item1))' 'Reaction eligibility must be rechecked after loading server choices.'
$availableResponse = $reaction.IndexOf('await ViewModel.ProtoService.SendAsync(new GetStoryAvailableReactions(8))', [StringComparison]::Ordinal)
$reactionRightsRecheck = $reaction.IndexOf('if (!CanReactToStory(_activeStoryData, _cacheService.GetChat(context.Item1))) return;', [StringComparison]::Ordinal)
Require ($availableResponse -ge 0 -and $reactionRightsRecheck -gt $availableResponse) 'Reaction rights must be checked again after the asynchronous choices request.'
Require (-not $reaction.Contains('e.Handled')) 'The Button Click handler must not access RoutedEventArgs.Handled.'
Contains $applyReaction 'new SetStoryReaction(' 'A selected reaction must use the TDLib story reaction API.'
Contains $applyReaction 'response is Error error' 'Reaction API errors must be shown.'
Contains $applyReaction 'response is Ok' 'Reaction state must update only after TDLib success.'
Contains $applyReaction 'reactionType = null' 'Tapping the selected emoji must clear that reaction.'
Require (-not $source.Contains('new InputMessageReplyToStory')) 'The profile/archive viewer must not fake a reply flow.'
Contains $moveStory 'var sessionVersion = _activeStorySessionVersion;' 'Story navigation must capture a session generation.'
Contains $moveStory '_activeStoryActionsVersion++;' 'The outgoing story controls must become stale as soon as navigation starts.'
Contains $moveStory '_activeStoryShareBusy = false;' 'A failed navigation must not leave the outgoing share action busy.'
Contains $moveStory '_activeStoryReactionBusy = false;' 'A failed navigation must not leave the outgoing reaction action busy.'
Contains $moveStory '_activeStorySequenceIndex = previousIndex;' 'A failed story transition must restore the selected sequence item.'
Contains $moveStory 'OpenActiveStoryControlsPopup(Window.Current.Bounds' 'A failed transition must recreate controls with the current story generation.'
Contains $moveStory 'if (sessionVersion == _activeStorySessionVersion)' 'A prior navigation completion must not clear a newer viewer transition lock.'
$finalSessionGuard = $moveStory.LastIndexOf('if (sessionVersion == _activeStorySessionVersion)', [StringComparison]::Ordinal)
$navigationUnlock = $moveStory.LastIndexOf('_activeStoryNavigationBusy = false;', [StringComparison]::Ordinal)
Require ($finalSessionGuard -ge 0 -and $navigationUnlock -gt $finalSessionGuard) 'Only the same viewer session may clear its navigation lock.'

$loadingShell = $openStory.IndexOf('if (_activeStoryPopup == null)', [StringComparison]::Ordinal)
$loadingPopupOpen = $openStory.IndexOf('IsOpen = true', $loadingShell, [StringComparison]::Ordinal)
$firstStoryAwait = $openStory.IndexOf('await ViewModel.ProtoService.SendAsync(', [StringComparison]::Ordinal)
Require ($loadingShell -ge 0 -and $loadingPopupOpen -gt $loadingShell -and $firstStoryAwait -gt $loadingPopupOpen) 'A first story open must show its loading shell before the first TDLib request.'
Contains $openStory 'ReferenceEquals(_activeStoryPopup, initialLoadingPopup)' 'A stale failed load must only dismiss the loading shell it created.'
Contains $openStory 'reason=load-failed' 'A failed first-story load must record and dismiss its loading shell.'

$generationCapture = $removeAlbumStory.IndexOf('var generation = _generation;', [StringComparison]::Ordinal)
$confirmation = $removeAlbumStory.IndexOf('await MessagePopup.ShowAsync(', [StringComparison]::Ordinal)
$mutationLock = $removeAlbumStory.IndexOf('_mutating = true;', [StringComparison]::Ordinal)
$removeRequest = $removeAlbumStory.IndexOf('Request(new RemoveStoryAlbumStories(', [StringComparison]::Ordinal)
Require ($generationCapture -ge 0 -and $generationCapture -lt $confirmation) 'Story removal must capture the album-list generation before awaiting confirmation.'
Require ($confirmation -ge 0 -and $confirmation -lt $mutationLock -and $mutationLock -lt $removeRequest) 'Story removal must revalidate after confirmation before locking and sending TDLib mutation.'
$afterConfirmation = $removeAlbumStory.Substring($confirmation, $mutationLock - $confirmation)
Contains $afterConfirmation 'generation != _generation' 'A removal confirmation from an obsolete album view must be ignored.'
Contains $afterConfirmation '_mutating' 'Parallel removal confirmations must observe an in-flight mutation.'
Contains $afterConfirmation '_storyIds.Contains(story.Id)' 'Removal must re-check that the story is still in the active album.'
Contains $afterConfirmation '!_canEdit' 'Story removal must re-check edit rights after the confirmation await.'

# Mock two confirmations waiting for the same story. The first locks the mutation;
# a second confirmation cannot send while it is in flight or after it removed the row.
function Invoke-MockConfirmedRemoval($state, [int]$capturedGeneration, [int]$storyId) {
    if ($state.IsClosed -or -not $state.CanEdit -or $capturedGeneration -ne $state.Generation -or
        $state.Mutating -or -not $state.ActiveStoryIds.ContainsKey($storyId)) { return }
    $state.Mutating = $true
    $state.RequestCount++
}

$removeState = @{
    IsClosed = $false
    CanEdit = $true
    Mutating = $false
    Generation = 7
    RequestCount = 0
    ActiveStoryIds = @{ 42 = $true }
}
Invoke-MockConfirmedRemoval $removeState 7 42
Invoke-MockConfirmedRemoval $removeState 7 42
Require ($removeState.RequestCount -eq 1) 'A second open confirmation must not issue a duplicate removal while the first is in flight.'
$removeState.Mutating = $false
$removeState.ActiveStoryIds.Remove(42)
Invoke-MockConfirmedRemoval $removeState 7 42
Require ($removeState.RequestCount -eq 1) 'A delayed confirmation must not remove a story already removed from the album.'
$removeState.ActiveStoryIds[42] = $true
$removeState.Generation++
Invoke-MockConfirmedRemoval $removeState 7 42
Require ($removeState.RequestCount -eq 1) 'A confirmation from an older album generation must not issue a mutation.'

$requiredResources = @('StoryShare', 'StoryReaction', 'StoryReactionRemove', 'StoryReactionUnavailable', 'StoryReactionFailed')
foreach ($key in $requiredResources) {
    $ruValue = Get-ResourceValue $ru $key
    $enValue = Get-ResourceValue $en $key
    Require (-not [string]::IsNullOrWhiteSpace($ruValue)) "Russian resource $key must not be blank."
    Require (-not [string]::IsNullOrWhiteSpace($enValue)) "English resource $key must not be blank."
    Require ($ruValue -ne $enValue) "Russian and English resource $key must be localized separately."
}

# Small mock matrix for the gating rule represented by CanReactToStory.
function Mock-CanReact([bool]$canBeReplied, [bool]$isChannel, [bool]$isOwn) {
    return -not $isOwn -and ($canBeReplied -or $isChannel)
}
Require (Mock-CanReact $true $false $false) 'A reply-enabled external user story must expose reactions.'
Require (Mock-CanReact $false $true $false) 'Channel stories may expose reactions even when replies are disabled.'
Require (-not (Mock-CanReact $false $false $false)) 'Stories without reaction/reply eligibility must hide the control.'
Require (-not (Mock-CanReact $true $false $true)) 'Own stories must hide quick reactions.'

# Mock duplicate action taps, then a failed next-story load while the old story's
# picker/request is pending. Old tags stay stale; fresh controls remain usable.
function Invoke-MockViewerDispatch($state, [string]$kind, [int]$contextVersion, [int]$storyId) {
    if ($state.Closing -or $state.NavigationBusy -or
        $contextVersion -ne $state.ActionsVersion -or $storyId -ne $state.StoryId) { return }
    $busyKey = $kind + 'Busy'
    $dispatchKey = $kind + 'DispatchCount'
    if ($state[$busyKey]) { return }
    $state[$busyKey] = $true
    $state[$dispatchKey]++
}

$viewerState = @{
    Closing = $false
    NavigationBusy = $false
    StoryId = 91
    SequenceIndex = 2
    ActionsVersion = 4
    ShareBusy = $false
    ReactionBusy = $false
    ShareDispatchCount = 0
    ReactionDispatchCount = 0
}
Invoke-MockViewerDispatch $viewerState 'Share' 4 91
Invoke-MockViewerDispatch $viewerState 'Share' 4 91
Invoke-MockViewerDispatch $viewerState 'Reaction' 4 91
Invoke-MockViewerDispatch $viewerState 'Reaction' 4 91
Require ($viewerState.ShareDispatchCount -eq 1 -and $viewerState.ReactionDispatchCount -eq 1) 'Duplicate taps must dispatch each viewer action at most once.'

$oldControlVersion = $viewerState.ActionsVersion
$previousIndex = $viewerState.SequenceIndex
$viewerState.NavigationBusy = $true
$viewerState.ActionsVersion++
$viewerState.ShareBusy = $false
$viewerState.ReactionBusy = $false
$viewerState.SequenceIndex++
Invoke-MockViewerDispatch $viewerState 'Share' $oldControlVersion 91
Invoke-MockViewerDispatch $viewerState 'Reaction' $oldControlVersion 91
Require ($viewerState.ShareDispatchCount -eq 1 -and $viewerState.ReactionDispatchCount -eq 1) 'Old story actions must not dispatch while navigation is in progress.'

# Simulate the target failing to load: the old story remains visible, the index is
# restored and controls are rebuilt with a new action version.
$viewerState.SequenceIndex = $previousIndex
$viewerState.ControlVersion = $viewerState.ActionsVersion
$viewerState.NavigationBusy = $false
Invoke-MockViewerDispatch $viewerState 'Share' $oldControlVersion 91
Invoke-MockViewerDispatch $viewerState 'Reaction' $oldControlVersion 91
Require ($viewerState.ShareDispatchCount -eq 1 -and $viewerState.ReactionDispatchCount -eq 1) 'A failed transition must not revive stale action controls.'
Invoke-MockViewerDispatch $viewerState 'Share' $viewerState.ControlVersion 91
Invoke-MockViewerDispatch $viewerState 'Reaction' $viewerState.ControlVersion 91
Require ($viewerState.ShareDispatchCount -eq 2 -and $viewerState.ReactionDispatchCount -eq 2) 'Rebuilt controls must allow fresh share/reaction actions after a failed transition.'

'PASS: TDLib-gated story sharing/reactions, failed-transition recovery, duplicate/stale viewer action mocks, album removal confirmation race mock, topic-aware destinations, RU/EN strings and no fake reply flow.'
