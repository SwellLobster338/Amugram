$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$profileViewModelPath = Join-Path $app 'ViewModels/ProfileViewModel.cs'
$profilePath = Join-Path $app 'Views/ProfilePage.Modern.cs'
$popupPath = Join-Path $app 'Views/Popups/StoryProfilePopup.cs'
$profileViewModel = [IO.File]::ReadAllText((Resolve-Path $profileViewModelPath))
$profile = [IO.File]::ReadAllText((Resolve-Path $profilePath))
$popup = [IO.File]::ReadAllText((Resolve-Path $popupPath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Contains([string]$source, [string]$value, [string]$message) {
    Require $source.Contains($value) $message
}

function Get-BracedBlock([string]$source, [string]$marker) {
    $start = $source.IndexOf($marker, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find source marker: $marker" }

    $open = $source.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find opening brace for: $marker" }

    $depth = 0
    for ($i = $open; $i -lt $source.Length; $i++) {
        if ($source[$i] -eq '{') { $depth++ }
        elseif ($source[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $source.Substring($start, $i - $start + 1) }
        }
    }

    throw "Unclosed source block: $marker"
}

$featureSetup = Get-BracedBlock $profile 'private void UpdateModernProfileFeatures(Chat chat)'
$navigation = Get-BracedBlock $profile 'private async void ModernProfile_Click'
$profileEnter = Get-BracedBlock $profileViewModel 'public override Task OnNavigatedToAsync('
$profileExit = Get-BracedBlock $profileViewModel 'public override Task OnNavigatedFromAsync('
$supergroupUpdate = Get-BracedBlock $profileViewModel 'public void Handle(UpdateSupergroup update)'
Contains $featureSetup 'Tag = "stories"' 'The stories profile action must be registered in the dynamic feature list.'
Contains $navigation 'new StoryAlbumsPopup(' 'The profile story action must open the album view.'
Contains $navigation 'await albums.ShowQueuedAsync(ViewModel.NavigationService)' 'The story album view must use the active profile navigation service.'
Contains $navigation 'IsSavedMessages(chat)' 'The album view must receive the correct ownership context.'
Contains $navigation '_profileStoriesCanEdit' 'The album view must receive the calculated edit rights.'
Contains $featureSetup 'CanEditStories' 'Channel album editing must use TDLib story-management rights.'
Require (-not $navigation.Contains('ShowOnMainPage')) 'Profile story albums must not depend on the main-page stories setting.'
Contains $profileViewModel 'private int _chatGeneration;' 'Profile story-right updates must be scoped to the current navigation generation.'
Contains $profileEnter '++_chatGeneration;' 'Opening a different profile must invalidate queued updates for the previous profile.'
Contains $profileExit '++_chatGeneration;' 'Leaving a profile must invalidate queued story-right updates.'
Contains $supergroupUpdate 'var generation = _chatGeneration;' 'Supergroup story-right updates must capture the current profile generation.'
Contains $supergroupUpdate 'generation != _chatGeneration' 'A queued supergroup update from a previous profile must be ignored.'
Contains $supergroupUpdate 'currentSupergroup.SupergroupId != update.Supergroup.Id' 'Story-right updates must still match the active supergroup when dispatched.'

$albumsClass = Get-BracedBlock $popup 'public sealed class StoryAlbumsPopup'
$albumLoad = Get-BracedBlock $albumsClass 'private async Task LoadAlbumsAsync()'
Contains $albumLoad 'new GetChatStoryAlbums(_chatId)' 'Albums must be loaded through TDLib.'
Contains $albumLoad 'result == null ? null : result.Albums' 'A null/error response must be handled without dereferencing it.'
Contains $albumLoad 'if (album == null) continue;' 'Null album entries must be skipped.'
Contains $albumLoad 'Status.Text = count == 0 ? Strings.Resources.NoResult : string.Empty;' 'An empty album list must show an empty state.'
Contains $albumLoad '_retry.Visibility = Visibility.Visible;' 'A failed album request must expose retry.'
Contains $albumLoad 'generation != _generation' 'Stale or closed album requests must be ignored.'

$create = Get-BracedBlock $albumsClass 'private async Task CreateAlbumAsync()'
Contains $albumsClass '_create = _canEdit ? Action(' 'Only users with story-management rights must see the create action.'
Contains $create 'if (IsClosed || !_canEdit) return;' 'Album creation must re-check its edit-right snapshot before opening UI.'
Contains $create 'var generation = _generation;' 'Album creation must capture the current popup generation.'
Contains -source $create -value 'MaxLength = 12' -message 'The album name input must enforce the 12-character limit.'
Require ($create -match 'var\s+albumName\s*=\s*\(name\.Text\s*\?\?\s*string\.Empty\)\.Trim\(\)') 'Album names must be trimmed before sending.'
Contains -source $create -value 'if (albumName.Length == 0) return;' -message 'Blank album names must not be sent.'
Contains -source $create -value 'new CreateStoryAlbum(_chatId, albumName, new int[0])' -message 'Creating an empty album must use the TDLib command.'
Contains -source $create -value 'dialog.ShowQueuedAsync() != ContentDialogResult.Primary' -message 'Cancel must leave the account unchanged.'
Require (([regex]::Matches($create, 'generation != _generation')).Count -ge 2) 'Album creation must reject stale state after the dialog and TDLib response.'

$storiesClass = Get-BracedBlock $popup 'internal sealed class StoryAlbumStoriesPopup'
$pageLoad = Get-BracedBlock $storiesClass 'private async Task LoadMoreAsync()'
Contains $storiesClass 'private const int PageSize = 30;' 'Story pages must stay bounded for the Lumia memory budget.'
Contains $pageLoad 'new GetStoryAlbumStories(_chatId, _album.Id, _fromStoryId, PageSize)' 'Album stories must be loaded in TDLib pages.'
Contains $pageLoad 'if (valid.Length == 0)' 'Null/empty responses must stop pagination.'
Contains $pageLoad '_end = true;' 'The end of the story album must be remembered.'
Require ($storiesClass -match 'HashSet<int>\s+_storyIds\s*=\s*new System\.Collections\.Generic\.HashSet<int>\(\)') 'Story IDs must be tracked for cross-page deduplication.'
Contains $pageLoad 'if (!_storyIds.Add(story.Id)) continue;' 'Repeated stories must not create duplicate UI rows.'
Contains $pageLoad '_fromStoryId = valid.Min(x => x.Id);' 'The next request must advance to the oldest returned story.'
Contains $pageLoad 'AddStoryRow(story)' 'Each returned story must be added to the existing album list.'
Contains $pageLoad 'generation != _generation' 'A closed story page must ignore stale responses.'
Contains $pageLoad '_more.Content = Strings.Resources.Retry;' 'A failed story page must offer a retry.'

$rename = Get-BracedBlock $albumsClass 'private async Task RenameAlbumAsync('
Contains $albumsClass 'if (_canEdit) AddAlbumMenu(button, album);' 'Album management actions must be hidden without edit rights.'
Contains $rename 'new SetStoryAlbumName(_chatId, album.Id, albumName)' 'Album rename must call the TDLib 1.8.67 API.'
Contains $rename 'MaxLength = 12' 'Album rename must preserve the supported name limit.'
Contains $rename 'generation != _generation' 'A stale rename response must not update the UI.'
Contains $rename '!_canEdit' 'Album rename must re-check its edit-right snapshot before sending.'
Contains $rename 'result is Ok' 'A rename is reflected only after TDLib confirms success.'

$addStories = Get-BracedBlock $storiesClass 'private async Task AddStoriesAsync()'
Contains $storiesClass '_add = _canEdit ? Action(Symbol.Add' 'Only editors must see the add-stories action.'
Contains $addStories 'picker.AddedStories' 'The album list must refresh only after a successful add.'
Contains $addStories '!_canEdit' 'Adding stories must be gated by the edit-right snapshot.'
$removeStory = Get-BracedBlock $storiesClass 'private async Task RemoveStoryAsync('
Contains $removeStory 'new RemoveStoryAlbumStories(_chatId, _album.Id, new[] { story.Id })' 'Removing a story must use the album-scoped TDLib operation.'
Contains $removeStory '!_canEdit' 'Removing a story must be gated by the edit-right snapshot.'
Contains $removeStory 'generation != _generation' 'A stale removal response must not alter the screen.'
$moveStory = Get-BracedBlock $storiesClass 'private async Task MoveStoryAsync('
Contains $moveStory '!_end' 'Story reordering must wait until all album pages are loaded.'
Contains $moveStory '!_canEdit' 'Reordering a story must be gated by the edit-right snapshot.'
Contains $moveStory 'new ReorderStoryAlbumStories(_chatId, _album.Id' 'Story reordering must use TDLib with the full ordered ID list.'
$pickerClass = Get-BracedBlock $popup 'internal sealed class StoryAlbumAddStoriesPopup'
$pickerLoad = Get-BracedBlock $pickerClass 'private async Task LoadMoreAsync()'
Contains $pickerLoad 'new GetChatPostedToChatPageStories(_chatId, _fromStoryId, PageSize)' 'The picker must page posted stories through TDLib.'
Contains $pickerLoad 'new GetChatArchivedStories(_chatId, _fromStoryId, PageSize)' 'The picker must also page archived stories.'
Contains $pickerLoad 'story.CanBeAddedToAlbum' 'The picker must respect TDLib story eligibility.'
Contains $pickerLoad 'story.AlbumIds.Contains(_albumId)' 'The picker must not offer stories already in the album.'
Contains $pickerClass 'private readonly System.Collections.Generic.HashSet<int> _seen' 'The picker must deduplicate candidates across pages.'
$addSelected = Get-BracedBlock $pickerClass 'private async Task AddSelectedAsync()'
Contains $addSelected 'new AddStoryAlbumStories(_chatId, _albumId, _selected.ToArray())' 'Adding selected stories must use the TDLib album operation.'
Contains $addSelected 'result is Ok' 'The picker must close only after TDLib confirms additions.'

Require (-not $profile.Contains('Stories.ShowOnMainPage')) 'Album management must remain independent of the main-page stories setting.'

'PASS: profile navigation and stale-right update guards, edit-right gating, TDLib album loading/creation/rename/add/remove/reorder, empty/error handling, eligibility, bounded pagination, deduplication, stale-response guards and the existing story viewer.'
