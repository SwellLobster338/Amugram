$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '..\..\Amugram\Views\ChatView.Bubbles.xaml.cs'
$source = Get-Content -LiteralPath $sourcePath -Raw

function Assert-Contains([string]$Text, [string]$Pattern, [string]$Message) {
    if ($Text -notmatch $Pattern) { throw $Message }
}

$viewChanged = [regex]::Match($source, '(?s)private void OnViewChanged\(.*?\n        }')
if (-not $viewChanged.Success) { throw 'OnViewChanged was not found.' }
Assert-Contains $viewChanged.Value 'ViewVisibleMessages\(e\.IsIntermediate\);\s*ScheduleHeaderDateUpdate\(e\.IsIntermediate\);' 'Every view-change must still account for visible messages synchronously before coalescing header work.'

$scheduler = [regex]::Match($source, '(?s)private void ScheduleHeaderDateUpdate\(bool intermediate\).*?(?=\s+public void ViewVisibleMessages)')
if (-not $scheduler.Success) { throw 'The date-header scheduler was not found.' }
$body = $scheduler.Value
Assert-Contains $body '_headerDateUpdateIntermediate\s*=\s*intermediate;\s*if \(_headerDateUpdatePending\)\s*\{\s*return;' 'A pending dispatch must retain the newest intermediate/final state.'
Assert-Contains $body 'RunAsync\(CoreDispatcherPriority\.Normal, \(\)\s*=>\s*\{\s*_headerDateUpdatePending\s*=\s*false;\s*UpdateHeaderDate\(_headerDateUpdateIntermediate\);' 'Coalesced work must recompute from the latest virtualized panel state in the dispatcher callback.'
Assert-Contains $body '_\s*=\s*Window\.Current\.Dispatcher\.RunAsync' 'The fire-and-forget dispatcher operation must be explicit, avoiding an unawaited-task warning.'
if ([regex]::Matches($body, 'RunAsync\(').Count -ne 1) { throw 'Expected one dispatcher post per pending header update.' }

$visibleMessages = [regex]::Match($source, '(?s)public void ViewVisibleMessages\(bool intermediate\).*?(?=\s+private void UnloadVisibleMessages)')
if (-not $visibleMessages.Success) { throw 'ViewVisibleMessages implementation was not found.' }
Assert-Contains $visibleMessages.Value 'FirstVisibleIndex; i <= panel\.LastVisibleIndex; i\+\+' 'Read/view accounting must retain the complete current visible index range.'
Assert-Contains $visibleMessages.Value 'CreateLegacyViewMessages\(chat\.Id, ViewModel\.ThreadId, messages, false\)' 'Message view accounting must remain in the synchronous per-scroll path.'
Assert-Contains $visibleMessages.Value 'if \((animations\.Count > 0 && !intermediate|!intermediate && animations\.Count > 0)\)\s*\{\s*PlayAutomaticMedia\(animations\);' 'Automatic media must continue to start only after scrolling settles.'

'PASS: repeated header layout work is coalesced to one dispatcher post, latest state wins, and every event still performs full visible-range read/view accounting.'
