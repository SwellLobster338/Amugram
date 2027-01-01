$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$source = [IO.File]::ReadAllText((Join-Path $root 'Amugram/Amugram/Controls/Chats/ChatListView.cs'))
function Require-Text([string]$text) {
    if (!$source.Contains($text)) { throw "Missing viewport guard: $text" }
}
Require-Text 'CompositionTarget.Rendering += OnViewportRendering'
Require-Text 'CompositionTarget.Rendering -= OnViewportRendering'
Require-Text 'CoreDispatcherPriority.Low'
Require-Text 'ScrollingHost.ViewportHeight <= 0'
Require-Text 'ItemsStack.ActualHeight <= 0'
Require-Text 'ScrollingHost.ScrollableHeight >= 200'
Require-Text 'ReferenceEquals(ViewModel, viewModel)'
Require-Text 'viewModel.LoadNextSliceAsync(false, true)'
Require-Text 'viewModel.LoadPreviousSliceAsync(false, true)'
$loaded = [regex]::Match($source, '(?s)private void OnLoaded\(.*?private void OnUnloaded\(').Value
if (!$loaded -or $loaded.Contains('LoadNextSliceAsync') -or $loaded.Contains('LoadPreviousSliceAsync')) {
    throw 'Loaded must not fetch before a render opportunity.'
}
Write-Output 'PASS: viewport fill waits for measured layout and a render opportunity; paging remains available.'
