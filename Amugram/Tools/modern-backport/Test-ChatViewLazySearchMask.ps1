$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$xaml = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/ChatView.xaml') -Raw
$code = Get-Content -LiteralPath (Join-Path $repo 'Amugram/Views/ChatView.xaml.cs') -Raw

if ($xaml -notmatch '(?s)<chats:ChatSearchBar\s+x:Name="SearchMask"\s+x:DeferLoadStrategy="Lazy"\s+Visibility="Collapsed"') {
    throw 'The initially collapsed search UI must be deferred from ChatView initialization.'
}

function Get-MethodBody([string]$Source, [string]$Name) {
    $match = [regex]::Match($Source, '(?s)(?:private|public|internal) (?:async )?(?:void|bool|Task(?:<[^>]+>)?)\s+' + [regex]::Escape($Name) + '\([^)]*\)(?<body>.*?)(?=\r?\n\s*(?:private|public|internal) |\r?\n\s*#region|\z)')
    if (-not $match.Success) { throw "Could not locate method '$Name'." }
    return $match.Groups['body'].Value
}

$ensure = Get-MethodBody $code 'EnsureSearchMaskLoaded'
if ($ensure -notmatch 'SearchMask != null \|\| FindName\(nameof\(SearchMask\)\) is ChatSearchBar') {
    throw 'SearchMask must be realized through FindName before its deferred field is used.'
}

$activate = Get-MethodBody $code 'Activate'
if ($activate -notmatch '(?s)if \(ViewModel\.Search != null\)\s*\{\s*EnsureSearchMaskLoaded\(\);\s*\}\s*if \(SearchMask != null\)\s*\{\s*SearchMask\.Update\(ViewModel\.Search\);\s*\}') {
    throw 'Activate must materialize an existing search before Update and skip an unrealized empty search.'
}

$propertyChanged = Get-MethodBody $code 'OnPropertyChanged'
if ($propertyChanged -notmatch '(?s)else if \(e\.PropertyName\.Equals\("Search"\)\)\s*\{\s*if \(ViewModel\.Search != null\)\s*\{\s*EnsureSearchMaskLoaded\(\);\s*\}\s*if \(SearchMask != null\)\s*\{\s*SearchMask\.Update\(ViewModel\.Search\);\s*\}') {
    throw 'First entry into search must realize the bar before Update, and closing search must still send Update(null) after realization.'
}

$back = Get-MethodBody $code 'OnBackRequested'
if ($back -notmatch '(?s)if \(ViewModel\.Search != null\)\s*\{\s*if \(EnsureSearchMaskLoaded\(\)\)\s*\{\s*args\.Handled = SearchMask\.OnBackRequested\(\);\s*\}') {
    throw 'Back handling must not access the deferred search bar before it is realized.'
}

$directUses = [regex]::Matches($code, '\bSearchMask\.(?:Update|OnBackRequested)\(').Count
if ($directUses -ne 3) {
    throw "Expected only the guarded Activate, property-change, and Back accesses to SearchMask, found $directUses."
}

Write-Output 'PASS: SearchMask remains unrealized for ordinary chat activation, is materialized before first search update, receives Update(null) after realization, and Back is guarded.'
