$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

$closeStart = $source.IndexOf('var closeButton = new Button')
$actionsStart = $source.IndexOf('var actionButtons = new Amugram.Controls.MobileStackPanel', $closeStart)
$nextPopup = $source.IndexOf('var nextControlsPopup = new Popup', $actionsStart)
if ($closeStart -lt 0 -or $actionsStart -lt 0 -or $nextPopup -lt 0) {
    throw 'Story viewer close/action construction was not found.'
}
$viewerActions = $source.Substring($closeStart, $nextPopup - $closeStart)

if ($viewerActions -notmatch 'AutomationProperties\.SetName\(closeButton,\s*Strings\.Resources\.Close\)') {
    throw 'Story viewer close action must expose a localized accessible name.'
}
if ($viewerActions -notmatch 'IsTabStop\s*=\s*true' -or $viewerActions -notmatch 'closeButton\.Click\s*\+=') {
    throw 'Story viewer close action must be keyboard focusable and invokable.'
}
if ($viewerActions -notmatch 'closeButton\.PointerReleased\s*\+=\s*ActiveStoryOverlayClose_PointerReleased') {
    throw 'Story viewer close action must retain its touch route.'
}
if (($viewerActions -notmatch 'Width\s*=\s*64') -or ($viewerActions -notmatch 'Height\s*=\s*64') -or
    ($viewerActions -notmatch 'Margin\s*=\s*new Thickness\(0,\s*Math\.Max\(0,\s*visibleBounds\.Y\s*-\s*windowBounds\.Y\),\s*4,\s*0\)')) {
    throw 'Story viewer close target must retain its existing 64×64 size and placement.'
}
$closeMethodStart = $source.IndexOf('private void CloseActiveStoryViewer(bool clearSequence)')
$closeMethodEnd = $source.IndexOf('private ', $closeMethodStart + 10)
$closeMethod = $source.Substring($closeMethodStart, $closeMethodEnd - $closeMethodStart)
if ($closeMethod -notmatch 'if\s*\(_activeStoryClosing\)') {
    throw 'Pointer and automation invocation must be safe from duplicate close handling.'
}
if (($viewerActions -notmatch 'CreateStoryViewerActionButton\("↗",\s*GetStoryActionString\("StoryShare"\)\)') -or
    ($viewerActions -notmatch 'GetStoryActionString\("StoryReaction"\)')) {
    throw 'Share and reaction actions must keep their localized names.'
}
$helperStart = $source.IndexOf('private static Button CreateStoryViewerActionButton')
$helperOpen = $source.IndexOf('{', $helperStart)
$depth = 1
$helperEnd = $helperOpen + 1
while ($helperStart -ge 0 -and $depth -gt 0 -and $helperEnd -lt $source.Length) {
    if ($source[$helperEnd] -eq '{') { $depth++ }
    elseif ($source[$helperEnd] -eq '}') { $depth-- }
    $helperEnd++
}
if ($helperStart -lt 0 -or $depth -ne 0) { throw 'Story viewer action button helper was not found.' }
$helper = $source.Substring($helperStart, $helperEnd - $helperStart)
if (($helper -notmatch 'AutomationProperties\.SetName\(button,\s*accessibleName\)') -or
    ($helper -notmatch 'Width\s*=\s*56') -or ($helper -notmatch 'Height\s*=\s*56')) {
    throw 'Viewer action buttons must expose their supplied accessible names and retain the existing touch target.'
}

'PASS: close/share/reaction viewer actions have localized accessible names; existing touch route and action target sizes are preserved.'
