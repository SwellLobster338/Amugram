$ErrorActionPreference = 'Stop'

$sourcePath = [System.IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..\Amugram\Controls\Messages\Content\AudioContent.xaml.cs'))
if (-not (Test-Path -LiteralPath $sourcePath)) {
    throw "AudioContent source not found: $sourcePath"
}

$source = Get-Content -LiteralPath $sourcePath -Raw

function Assert-Match {
    param(
        [string] $Name,
        [string] $Pattern
    )

    if ($source -notmatch $Pattern) {
        throw "FAIL: $Name"
    }

    Write-Output "PASS: $Name"
}

function Assert-Count {
    param(
        [string] $Name,
        [string] $Pattern,
        [int] $Expected
    )

    $actual = [regex]::Matches($source, $Pattern).Count
    if ($actual -ne $Expected) {
        throw "FAIL: $Name (expected $Expected, got $actual)"
    }

    Write-Output "PASS: $Name"
}

Assert-Count 'Both constructors register a Loaded handler' 'Loaded\s*\+=\s*OnLoaded\s*;' 2
Assert-Match 'Loaded reattaches playback events' '(?s)private void OnLoaded\(.*?_isLoaded\s*=\s*true\s*;\s*AttachPlaybackEvents\(\)\s*;'
Assert-Match 'Unloaded detaches all playback events' '(?s)private void OnUnloaded\(.*?_isLoaded\s*=\s*false\s*;\s*DetachPlaybackEvents\(\)\s*;'
Assert-Match 'Playback subscriptions are idempotent and loaded-only' '(?s)private void AttachPlaybackEvents\(\)\s*\{.*?if\s*\(!_isLoaded\s*\|\|\s*playbackService\s*==\s*null\).*?if\s*\(!ReferenceEquals\(_subscribedPlaybackService,\s*playbackService\)\).*?PropertyChanged\s*\+=\s*OnCurrentItemChanged.*?PlaybackStateChanged\s*\+=\s*OnPlaybackStateChanged.*?_subscribedPlaybackService\s*=\s*playbackService'
Assert-Match 'Detach removes handlers from the service that was actually subscribed' '(?s)private void DetachPlaybackEvents\(\)\s*\{\s*var playbackService\s*=\s*_subscribedPlaybackService\s*;.*?PropertyChanged\s*-\s*=\s*OnCurrentItemChanged.*?PlaybackStateChanged\s*-\s*=\s*OnPlaybackStateChanged.*?PositionChanged\s*-\s*=\s*OnPositionChanged.*?_subscribedPlaybackService\s*=\s*null'
Assert-Match 'Message rebinding detaches the old service before assigning the new message' '(?s)public void UpdateMessage\(MessageViewModel message\)\s*\{\s*if\s*\(!ReferenceEquals\(_message\?\.PlaybackService,\s*message\?\.PlaybackService\)\)\s*\{\s*DetachPlaybackEvents\(\)\s*;\s*\}\s*_message\s*=\s*message\s*;\s*AttachPlaybackEvents\(\)'
Assert-Match 'Position updates subscribe only for the loaded current message' '(?s)private void UpdatePositionSubscription\(\)\s*\{.*?PositionChanged\s*-\s*=\s*OnPositionChanged\s*;\s*if\s*\(_isLoaded\s*&&\s*_message\s*!=\s*null\s*&&\s*Equals\(_message,\s*playbackService\.CurrentItem\)\)\s*\{\s*playbackService\.PositionChanged\s*\+=\s*OnPositionChanged'
Assert-Match 'Current-item and playback-state events refresh position subscription before file-state UI' '(?s)private void RefreshPlaybackContent\(\)\s*\{\s*if\s*\(!_isLoaded\).*?UpdatePositionSubscription\(\)\s*;\s*UpdateFile\(message,\s*audio\.AudioValue\)'
Assert-Count 'Both playback events use the guarded refresh path' 'BeginOnUIThread\(\(\)\s*=>\s*RefreshPlaybackContent\(\)\)' 2
Assert-Match 'Both current and non-current playback transitions refresh the position subscription' '(?s)private void UpdatePlayback\(MessageViewModel message, Audio audio, File file\).*?else\s*\{.*?\}\s*UpdatePositionSubscription\(\)\s*;'
Assert-Count 'PositionChanged has one add site and two cleanup sites' 'PositionChanged\s*\+=\s*OnPositionChanged' 1
Assert-Count 'PositionChanged has one add site and two cleanup sites (remove count)' 'PositionChanged\s*-\s*=\s*OnPositionChanged' 2

Write-Output 'AudioContent lifecycle static checks passed. No player, source, network, or account operations were performed.'
