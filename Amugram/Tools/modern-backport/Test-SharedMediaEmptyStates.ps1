$ErrorActionPreference = 'Stop'

$xamlPath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml'
$codePath = Join-Path $PSScriptRoot '../../Amugram/Views/Chats/ChatSharedMediaView.xaml.cs'
$collectionPath = Join-Path $PSScriptRoot '../../Amugram/Collections/IncrementalCollection.cs'
[xml]$xaml = [IO.File]::ReadAllText((Resolve-Path $xamlPath))
$code = [IO.File]::ReadAllText((Resolve-Path $codePath))
$collectionCode = [IO.File]::ReadAllText((Resolve-Path $collectionPath))

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
}

function Read-Method([string]$signature) {
    $start = $code.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $code.IndexOf('{', $start)
    $depth = 1
    $index = $open + 1
    while ($index -lt $code.Length -and $depth -gt 0) {
        if ($code[$index] -eq '{') { $depth++ }
        elseif ($code[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Unbalanced method: $signature" }
    return $code.Substring($start, $index - $start)
}

foreach ($name in @('MediaEmptyState', 'FilesEmptyState', 'LinksEmptyState', 'MusicEmptyState', 'VoiceEmptyState', 'PollsEmptyState')) {
    $state = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml']='$name']")
    Assert-That ($null -ne $state) "$name must be a named overlay controlled by the active collection state."
    Assert-That ($state.GetAttribute('Visibility') -eq 'Collapsed') "$name must default hidden until its collection confirms an empty result."
    Assert-That (-not $state.GetAttribute('Visibility').Contains('HasItems')) "$name must not rely on stale ItemsControl.HasItems state."
}
$filesLoadState = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml']='FilesLoadState']")
Assert-That ($null -ne $filesLoadState -and $filesLoadState.GetAttribute('Grid.RowSpan') -eq '2') 'Files loading and failure feedback must overlay the full blank panel below search.'
$filesLoadProgress = $filesLoadState.SelectSingleNode("./*[local-name()='ProgressRing']")
$filesLoadRetry = $filesLoadState.SelectSingleNode("./*[local-name()='Button']")
Assert-That ($filesLoadProgress.OuterXml.Contains('FilesLoadingRing') -and $code.Contains('var filesWaiting = filesSelected && ViewModel?.Chat != null && (_emptyStateFiles == null || (_emptyStateFiles.Count == 0 && _emptyStateFiles.HasMoreItems && !_emptyStateFiles.HasLoadError));')) 'Files must show centered loading while its collection is absent or awaiting the first result.'
Assert-That ($filesLoadRetry.GetAttribute('Visibility').Contains('ViewModel.Files.HasLoadError') -and $filesLoadRetry.GetAttribute('Click') -eq 'RetryMedia_Click') 'Files error must expose an in-place retry.'
Assert-That ($code.Contains('case 1:') -and $code.Contains('vm.Find(new SearchMessagesFilterDocument(), null);') -and $code.Contains('RefreshEmptyStateCollections();')) 'Selecting Files must create and observe the collection.'
$update = Read-Method 'private void UpdateEmptyStateVisibility()'
$refresh = Read-Method 'private void RefreshEmptyStateCollections()'
$replace = Read-Method 'private void ReplaceEmptyStateCollection(ref MediaCollection current, MediaCollection next)'
$collectionChanged = Read-Method 'private void EmptyStateCollection_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)'
$propertyChanged = Read-Method 'private void EmptyStateCollection_PropertyChanged(object sender, PropertyChangedEventArgs e)'
foreach ($collection in @('Media', 'Files', 'Links', 'Music', 'Voice', 'Polls')) {
    Assert-That ($update.Contains("_emptyState${collection}?.Count") -and $update.Contains("${collection}EmptyState.Visibility")) "$collection empty state must track its own collection count."
    Assert-That ($refresh.Contains("_emptyState$collection")) "$collection lazy/search collection must be observed when replaced."
}
Assert-That ($update.Contains('ShouldShowEmptyState')) 'Empty states must share the completed-empty predicate.'
Assert-That ($update.Contains('ShouldShowMediaEmptyState') -and $code.Contains('_mediaTotalCount = found.TotalCount;') -and $code.Contains('_mediaTotalCount = messages.TotalCount;')) 'Media empty state must also use the authoritative TDLib total count published to the Media tab, including legacy Messages responses.'
Assert-That ($code.Contains('if (_mediaStateChatId != chat.Id)') -and $code.Contains('_mediaStateChatId = chat.Id;') -and $code.Contains('_mediaTotalCount = null;')) 'Switching chats must reset the media chat ID and discard the previous authoritative total.'
Assert-That ($code.Contains('_mediaHeader.Subtitle = null;') -and $code.Contains('_filesHeader.Subtitle = null;') -and $code.Contains('_linksHeader.Subtitle = null;') -and $code.Contains('_musicHeader.Subtitle = null;') -and $code.Contains('_voiceHeader.Subtitle = null;')) 'Switching chats must clear all old media tab counts before new replies arrive.'
$sharedCountMethod = Read-Method 'public void UpdateSharedCount(Chat chat)'
Assert-That ($sharedCountMethod.Contains('if (!IsCurrentSharedCountChat(chat.Id)) return;')) 'Late shared-count responses must not update a different currently selected chat.'
Assert-That ($code.Contains('private bool IsCurrentSharedCountChat(long chatId)') -and $code.Contains('return _mediaStateChatId == chatId;')) 'Shared-count replies must match the request-state chat ID without depending on ViewModel.Chat timing.'
Assert-That ($xaml.SelectSingleNode("//*[local-name()='ItemsWrapGrid']").GetAttribute('Background') -eq '{StaticResource AmugramMobileCanvasBrush}') 'The Media grid empty surface must blend with the theme-aware mobile canvas.'
$mediaState = $xaml.SelectSingleNode("//*[@*[local-name()='Name' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml']='MediaEmptyState']")
$mediaSurface = $mediaState.SelectSingleNode("./*[local-name()='Border']")
Assert-That ($mediaSurface.GetAttribute('Background') -eq '{StaticResource AmugramMobilePressedBrush}') 'The Media empty-state glyph must use the visible accent-tinted circular surface shared by mobile selection states.'
Assert-That ($refresh.Contains('ReplaceEmptyStateCollection') -and $refresh.Contains('QueueEmptyStateUpdate')) 'Replacing search/lazy collections must refresh state subscriptions.'
Assert-That ($replace.Contains('((INotifyPropertyChanged)current).PropertyChanged')) 'Loading notifications must use the ObservableCollection INotifyPropertyChanged interface event.'
Assert-That ($collectionCode.Contains('RaisePropertyChanged(nameof(HasMoreItems))')) 'The final empty-result transition must notify observers when incremental loading sets HasMoreItems to false.'
Assert-That ($collectionChanged.Contains('QueueEmptyStateUpdate') -and $propertyChanged.Contains('nameof(MediaCollection.IsLoading)')) 'Count and loading transitions must recalculate empty overlays.'

$helper = (Read-Method 'private static bool ShouldShowEmptyState(bool hasCollection, bool isLoading, int itemCount, bool hasMoreItems)')
$helper = $helper.Replace('private static bool ShouldShowEmptyState', 'public static bool ShouldShowEmptyState')
$probeSource = @"
public static class SharedMediaEmptyStateProbe {
 $helper
}
"@
Add-Type -TypeDefinition $probeSource
Assert-That (-not [SharedMediaEmptyStateProbe]::ShouldShowEmptyState($false, $false, 0, $false)) 'An unmaterialized lazy collection must not claim there is no content.'
Assert-That (-not [SharedMediaEmptyStateProbe]::ShouldShowEmptyState($true, $true, 0, $false)) 'An in-flight empty page must not show the empty result.'
Assert-That (-not [SharedMediaEmptyStateProbe]::ShouldShowEmptyState($true, $false, 1, $true)) 'Loaded media items must hide the empty overlay.'
Assert-That (-not [SharedMediaEmptyStateProbe]::ShouldShowEmptyState($true, $false, 0, $true)) 'An untouched incremental collection must not show the empty overlay.'
Assert-That ([SharedMediaEmptyStateProbe]::ShouldShowEmptyState($true, $false, 0, $false)) 'A completed empty result must show its empty overlay.'
$mediaEmptyHelper = (Read-Method 'private static bool ShouldShowMediaEmptyState(bool hasCollection, bool isLoading, int itemCount, bool hasMoreItems, int? knownTotalCount)')
$mediaEmptyHelper = $mediaEmptyHelper.Replace('private static bool ShouldShowMediaEmptyState', 'public static bool ShouldShowMediaEmptyState')
$mediaEmptyProbe = @"
public static class SharedMediaKnownEmptyProbe {
 $helper
 $mediaEmptyHelper
}
"@
Add-Type -TypeDefinition $mediaEmptyProbe
Assert-That ([SharedMediaKnownEmptyProbe]::ShouldShowMediaEmptyState($true, $false, 0, $true, 0)) 'An authoritative completed zero total must show empty even while the incremental collection has more pages by default.'
Assert-That (-not [SharedMediaKnownEmptyProbe]::ShouldShowMediaEmptyState($true, $true, 0, $true, 0)) 'Do not show empty while the media collection is loading.'
Assert-That (-not [SharedMediaKnownEmptyProbe]::ShouldShowMediaEmptyState($true, $false, 1, $true, 0)) 'A live item must override an older zero total and hide empty.'
Assert-That (-not [SharedMediaKnownEmptyProbe]::ShouldShowMediaEmptyState($true, $false, 0, $true, 3)) 'A nonzero authoritative total is not an empty result.'
$loadActionProbe = @"
public static class SharedMediaLoadActionProbe {
 $loadActionHelper
}
"@
Add-Type -TypeDefinition $loadActionProbe

'PASS: shared-media empty states follow collection/loading/completion signals and authoritative profile media totals.'
