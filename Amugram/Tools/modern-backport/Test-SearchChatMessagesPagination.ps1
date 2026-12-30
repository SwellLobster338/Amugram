$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Collections/SearchChatMessagesCollection.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Missing search collection source: $sourcePath" }
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Require([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw $Message }
}

function Get-MethodBody([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Could not find method '$Signature'." }
    $open = $Text.IndexOf('{', $start)
    if ($open -lt 0) { throw "Could not find method body for '$Signature'." }
    $depth = 0
    for ($index = $open; $index -lt $Text.Length; $index++) {
        if ($Text[$index] -eq '{') { $depth++ }
        elseif ($Text[$index] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $Text.Substring($open, $index - $open + 1) }
        }
    }
    throw "Unclosed method body for '$Signature'."
}

$load = Get-MethodBody $source 'public IAsyncOperation<LoadMoreItemsResult> LoadMoreItemsAsync('
Require $source.Contains('SearchChatMessagesCollection : MvxObservableCollection<Message>, ISupportIncrementalLoading') 'Search results must remain an incremental-loading collection.'
Require $source.Contains('ISupportIncrementalLoading, IDisposable') 'Search results must expose an explicit lifecycle for releasing cached messages.'
Require $source.Contains('private bool _hasMoreItems = true;') 'A fresh query must start with pagination enabled.'
Require $source.Contains('private long _nextFromMessageId;') 'The current TDLib response cursor must be persisted for subsequent requests.'
Require $source.Contains('public bool HasMoreItems => !_disposed && _hasMoreItems;') 'HasMoreItems must expose pagination state and return false after disposal.'
Require $load.Contains('if (_disposed || !_hasMoreItems)') 'Finished, failed, or disposed pagination must not issue another TDLib request.'
Require ($load.IndexOf('token.ThrowIfCancellationRequested();', [StringComparison]::Ordinal) -gt $load.IndexOf('await _protoService.SendAsync(', [StringComparison]::Ordinal)) 'A cancelled request must not mutate the collection after its response arrives.'
Require ($load.IndexOf('token.ThrowIfCancellationRequested();', [StringComparison]::Ordinal) -lt $load.IndexOf('AddRange(messages.MessagesValue);', [StringComparison]::Ordinal)) 'Cancellation must be observed before adding results.'
Require $load.Contains('fromMessageId = last.Id;') -and $load.Contains('offset = 0;') 'Subsequent pages must continue from the last result.'
Require $load.Contains('fromMessageId = _nextFromMessageId;') -and $load.Contains('_nextFromMessageId != 0') 'Current TDLib pages must use the exact continuation cursor returned by the previous page.'
$cursorAssignmentIndex = $load.IndexOf('fromMessageId = _nextFromMessageId;', [StringComparison]::Ordinal)
$cursorOffsetIndex = $load.IndexOf('offset = 0;', $cursorAssignmentIndex, [StringComparison]::Ordinal)
Require ($cursorAssignmentIndex -ge 0 -and $cursorOffsetIndex -gt $cursorAssignmentIndex) 'Modern TDLib continuation must send the stored cursor with offset zero.'
Require $load.Contains('response is FoundChatMessages found') -and $load.Contains('found.TotalCount') -and $load.Contains('AddRange(foundMessages)') 'Current TDLib SearchChatMessages results must be consumed from FoundChatMessages.'
Require $load.Contains('_nextFromMessageId = found.NextFromMessageId;') -and $load.Contains('_hasMoreItems = _nextFromMessageId != 0;') 'FoundChatMessages must persist its next cursor and derive continuation from it.'
Require $load.Contains('_nextFromMessageId = 0;') 'Legacy Messages responses must not reuse a cursor from another response shape.'
Require $load.Contains('messages.MessagesValue.Count > 0 && Count < TotalCount') 'More items must remain available only while results arrived and TotalCount is not exhausted.'
Require $load.Contains('_hasMoreItems = false;') 'Empty/invalid terminal responses must prevent repeated automatic requests.'
Require $load.Contains('if (_disposed)') -and $load.Contains('return new LoadMoreItemsResult { Count = 0 };') 'A late TDLib response must not mutate a disposed search collection.'
Require $source.Contains('public new void Dispose()') -and $source.Contains('_hasMoreItems = false;') -and $source.Contains('Clear();') -and $source.Contains('base.Dispose();') 'Disposing search results must clear cached messages, stop further paging, and suppress later collection notifications.'

$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/Chats/ChatSearchViewModel.cs'
if (-not (Test-Path -LiteralPath $viewModelPath)) { throw "Missing search view-model source: $viewModelPath" }
$viewModelSource = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$search = Get-MethodBody $viewModelSource 'public async void Search('
$searchCatch = Get-MethodBody $search 'catch (Exception error)'
$disposeSearch = Get-MethodBody $viewModelSource 'public void Dispose()'
Require $search.Contains('chat.search.request queryLength=') -and $search.Contains('(query?.Length ?? 0)') 'Runtime search diagnostics must record only query length, not query text.'
Require $search.Contains('chat.search.response count=') -and $search.Contains('collection.TotalCount') -and $search.Contains('collection.HasMoreItems') 'Runtime search diagnostics must report bounded result state.'
Require $search.Contains('chat.search.error type=') -and $search.Contains('error.GetType().Name') 'Runtime search diagnostics must report only the exception type.'
Require $searchCatch.Contains('_pendingSearchItems = null;') -and $searchCatch.Contains('collection.Dispose();') -and $searchCatch.Contains('Items = collection;') -and (-not $searchCatch.Contains('throw;')) 'A current TDLib failure must release pending results and leave an empty terminal collection instead of escaping from async void as an unhandled exception.'
Require (-not $search.Contains('"chat.search.request " + query')) 'Runtime search diagnostics must not persist the search query itself.'
Require $viewModelSource.Contains('private bool _disposed;') -and $search.Contains('if (_disposed)') 'Disposed search view models must reject new searches.'
Require $search.Contains('var searchGeneration = ++_searchGeneration;') -and $search.Contains('if (!IsCurrentSearch(searchGeneration))') 'Stale async search responses must not update the current view model or navigate the dialog.'
Require $search.Contains('chat.search.result discarded=stale errorType=') -and $disposeSearch.Contains('chat.search.close pending=true') 'A search closed while awaiting TDLib must emit privacy-safe markers when its late response is discarded.'
Require ($disposeSearch -notmatch 'StartupDiagnostics\.Trace[^\r\n]*Query') -and ($search -notmatch 'chat\.search\.result discarded=stale [^\r\n]*query') 'Search close/stale-response diagnostics must not persist query text.'
Require ($search.IndexOf('catch (Exception error)', [StringComparison]::Ordinal) -lt $search.IndexOf('if (!IsCurrentSearch(searchGeneration))', [StringComparison]::Ordinal) -and $search.Contains('collection.Dispose();') -and $search.Contains('return;')) 'An obsolete request that completes with an error must be released without surfacing an unhandled exception.'
Require $viewModelSource.Contains('pending?.Dispose();') -and $viewModelSource.Contains('items?.Dispose();') 'Replacing or disposing a search must release pending and displayed result collections.'

$dialogViewModelPath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs'
if (-not (Test-Path -LiteralPath $dialogViewModelPath)) { throw "Missing dialog view-model source: $dialogViewModelPath" }
$dialogViewModelSource = [IO.File]::ReadAllText((Resolve-Path $dialogViewModelPath))
$searchExecute = Get-MethodBody $dialogViewModelSource 'private void SearchExecute()'
Require $searchExecute.Contains('DisposeSearch();') 'Closing message search must dispose its view model and results instead of only nulling the property.'

# Boundary cases for the production condition: a partial page continues only if the total has not been reached.
$cases = @(
    @{ Existing = 0; Returned = 100; Total = 240; Expected = $true },
    @{ Existing = 100; Returned = 100; Total = 240; Expected = $true },
    @{ Existing = 200; Returned = 40; Total = 240; Expected = $false },
    @{ Existing = 100; Returned = 0; Total = 240; Expected = $false },
    @{ Existing = 10; Returned = 10; Total = 10; Expected = $false }
)
foreach ($case in $cases) {
    $actual = ($case.Returned -gt 0) -and (($case.Existing + $case.Returned) -lt $case.Total)
    Require ($actual -eq $case.Expected) "Pagination boundary mismatch for existing=$($case.Existing), returned=$($case.Returned), total=$($case.Total)."
}

Write-Output 'PASS: Search messages consume current and legacy TDLib response types, expose exhaustion, preserve paging, observe cancellation before mutation, and emit privacy-safe bounded runtime diagnostics.'
