$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))

function Extract-Method([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $Signature" }
    $open = $Text.IndexOf('{', $start)
    $depth = 1
    for ($end = $open + 1; $depth -gt 0 -and $end -lt $Text.Length; $end++) {
        if ($Text[$end] -eq '{') { $depth++ }
        elseif ($Text[$end] -eq '}') { $depth-- }
    }
    if ($depth -ne 0) { throw "Unclosed method: $Signature" }
    return $Text.Substring($start, $end - $start)
}

$constructor = Extract-Method $source 'public MainPage()'
$initialize = Extract-Method $source 'private void InitializeSearch()'
$searchClick = Extract-Method $source 'private void Search_Click('

if ($constructor.Contains('InitializeSearch()')) { throw 'Search pagination subscription still runs on the cold startup path.' }
if (!$initialize.Contains('if (_searchInitialized) return;') -or !$initialize.Contains('_searchInitialized = true;')) { throw 'Search initialization is not idempotent.' }
$initializeIndex = $searchClick.IndexOf('InitializeSearch()', [StringComparison]::Ordinal)
$focusIndex = $searchClick.IndexOf('SearchField.Focus(', [StringComparison]::Ordinal)
if ($initializeIndex -lt 0 -or $focusIndex -lt 0 -or $initializeIndex -gt $focusIndex) { throw 'Search subscription is not ready before the search field receives focus.' }
if (!$initialize.Contains('Throttle(TimeSpan.FromMilliseconds(Constants.TypingTimeout))')) { throw 'Debounced search pagination was removed.' }

$navigate = Extract-Method $source 'public async void Navigate(object item)'
$changed = Extract-Method $source 'private async void Search_TextChanged('
if ($navigate -notmatch 'Search_LostFocus\(null, null\);\s+SearchField.Text = string.Empty;' -or
    $changed.IndexOf('SearchField.Visibility != Visibility.Visible') -lt 0 -or
    $changed.IndexOf('SearchField.Visibility != Visibility.Visible') -gt $changed.IndexOf('new TopChatsCollection(')) {
    throw 'Opening a bot from search must not restart hidden top-chat loading.'
}
foreach ($phase in 2,3) {
    $from = $initialize.IndexOf("await items.LoadMoreItemsAsync($phase);")
    $to = $initialize.IndexOf("await items.LoadMoreItemsAsync($($phase + 1));")
    if ($from -lt 0 -or $to -le $from -or
        $initialize.Substring($from,$to-$from) -notmatch 'SearchField.Visibility != Visibility.Visible \|\| !ReferenceEquals\(ViewModel.Chats.Search, items\)') {
        throw "Closed or replaced search must stop after phase $phase."
    }
}

'PASS: search pagination observer is omitted from cold launch and initialized once before first search focus.'
