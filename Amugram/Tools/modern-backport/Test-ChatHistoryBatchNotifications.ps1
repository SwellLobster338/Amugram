$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$source = [IO.File]::ReadAllText((Join-Path $root 'ViewModels/DialogViewModel.cs'))
function Assert-Match([string]$text, [string]$pattern, [string]$description) {
    if ($text -notmatch $pattern) { throw $description }
}
Assert-Match $source 'Items\.ReplaceHistory\(replied\)' 'Initial history must use the batched path.'
Assert-Match $source '(?s)internal void ReplaceHistory\(.*?_replacingHistory = true;.*?using \(SuppressEvents\(\)\).*?Clear\(\);.*?foreach \(var item in items\).*?Add\(item\);.*?finally.*?_replacingHistory = false;.*?base\.OnPropertyChanged\(.*?"Count".*?base\.OnPropertyChanged\(.*?"Item\[\]".*?RaiseCollectionChanged\(' 'Reset must follow batch construction and restored notifications.'
Assert-Match $source '(?s)protected override void OnPropertyChanged\(.*?if \(!_replacingHistory\).*?base\.OnPropertyChanged\(e\)' 'Property notifications must be suppressed only inside the batch.'
Assert-Match $source '(?s)protected override void ClearItems\(\).*?_messages\.Clear\(\);.*?base\.ClearItems\(\)' 'Clear must invalidate the message ID index.'
Assert-Match $source 'if \(!_replacingHistory\) AttachChanged\?\.Invoke\(new\[\]' 'Detached containers must not be queried while building history.'
Assert-Match $source '(?s)if \(message\.MediaAlbumId == 0\).*?if \(groups == null\).*?groups = new Dictionary' 'Album maps must be allocated only when needed.'
Assert-Match $source '(?s)customText\.Text\.Entities\.Count > 0 && customText\.Text\.Entities\.Count <= 3\).*?Entities\.OrderBy' 'Only candidate custom emoji should be sorted.'
'PASS: chat history batch notification and allocation guards'
