param()
$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '..\..\Amugram\ViewModels\DialogViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$viewPath = Join-Path $PSScriptRoot '..\..\Amugram\Views\ChatView.xaml'
$view = [IO.File]::ReadAllText((Resolve-Path $viewPath))
$xaml = New-Object System.Xml.XmlDocument
$xaml.Load((Resolve-Path $viewPath))
$ns = New-Object System.Xml.XmlNamespaceManager($xaml.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$start = $source.IndexOf('private async void PreviousSliceExecute()', [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'PreviousSliceExecute was not found.' }
$open = $source.IndexOf('{', $start)
if ($open -lt 0) { throw 'PreviousSliceExecute body was not found.' }
$depth = 0
$end = -1
for ($index = $open; $index -lt $source.Length; $index++) {
    if ($source[$index] -eq '{') { $depth++ }
    elseif ($source[$index] -eq '}') {
        $depth--
        if ($depth -eq 0) { $end = $index; break }
    }
}
if ($end -lt 0) { throw 'PreviousSliceExecute body is incomplete.' }
$method = $source.Substring($start, $end - $start + 1)

$forumTarget = $method.IndexOf('lastMessageId = _forumTopic?.LastMessage?.Id ?? long.MaxValue')
$threadTarget = $method.IndexOf('lastMessageId = thread.ReplyInfo?.LastMessageId ?? long.MaxValue')
$chatTarget = $method.IndexOf('lastMessageId = chat.LastMessage?.Id ?? long.MaxValue')
if ($forumTarget -lt 0 -or $threadTarget -le $forumTarget -or $chatTarget -le $threadTarget) {
    throw 'Jumping to latest must prefer the forum topic over the parent chat and preserve thread targets.'
}

if ($method -notmatch '_forumThreadId != forumThreadId' -or
    $method -notmatch '_navigationGeneration != navigationGeneration' -or
    $method -notmatch '_loadMoreLock\.WaitAsync\(cancellation\.Token\)' -or
    $source -notmatch '_pendingJumpCancellation\?\.Cancel\(\)' -or
    $method -match 'timed out waiting for the active message slice') {
    throw 'A pending jump must survive a slow load and stop when the forum topic changes.'
}
foreach ($required in @('var requestedThreadId = _threadId', 'var requestedForumThreadId = _forumThreadId',
    '_forumThreadId != requestedForumThreadId || _type != requestedType')) {
    if (-not $source.Contains($required)) { throw "Missing history destination guard: $required" }
}

$fastPath = $method.IndexOf('if (_type == DialogType.History && _goBackStack.Count == 0', [StringComparison]::Ordinal)
$fastScroll = $method.IndexOf('ScrollToBottom(null)', [StringComparison]::Ordinal)
$wait = $method.IndexOf('_loadMoreLock.WaitAsync(cancellation.Token)', [StringComparison]::Ordinal)
if ($fastPath -lt 0 -or $fastScroll -le $fastPath -or $wait -le $fastScroll -or
    $method -notmatch 'last\?\.Content is MessageAlbum album[\s\S]*?last = album\.Messages\.LastOrDefault\(\)' -or
    $method -notmatch 'last\.Id != 0 && last\.Id == chat\.LastMessage\?\.Id\)\s*\{\s*ScrollToBottom\(null\);\s*return;' -or
    $method -notmatch 'ListField != null && chat\.LastMessage != null') {
    throw 'Only an already loaded latest message in ordinary history may scroll before waiting.'
}

$contracts = @(
    @{ Name = 'overlapping taps coalesce before any navigation target is consumed'; Pattern = 'if\s*\(_isExecutingPreviousSliceCommand\)\s*\{\s*return;\s*\}' },
    @{ Name = 'waits for active history slices before executing'; Pattern = 'if\s*\(_isLoadingNextSlice\s*\|\|\s*_isLoadingPreviousSlice\)' },
    @{ Name = 'waits for the slice lock without polling'; Pattern = '_loadMoreLock\.WaitAsync\(cancellation\.Token\)' },
    @{ Name = 'abandons stale chat or topic work'; Pattern = '_chat\?\.Id\s*!=\s*chat\.Id\s*\|\|\s*_threadId\s*!=\s*threadId' },
    @{ Name = 'keeps the go-back stack destination'; Pattern = '_goBackStack\.Pop\(\)' },
    @{ Name = 'keeps thread last-message destination'; Pattern = 'thread\.ReplyInfo\?\.LastMessageId' },
    @{ Name = 'jumps without scroll animation'; Pattern = 'disableAnimation:\s*true' },
    @{ Name = 'does not steal focus from the composer'; Pattern = 'TextField\?\.Focus' }
)

foreach ($contract in $contracts) {
    $matched = [regex]::IsMatch($method, $contract.Pattern)
    if ($contract.Name -eq 'does not steal focus from the composer') { $matched = !$matched }
    if (!$matched) { throw "Missing jump-to-latest contract: $($contract.Name)." }
}

$overlapGuard = $method.IndexOf('if (_isExecutingPreviousSliceCommand)', [StringComparison]::Ordinal)
$stackPop = $method.IndexOf('_goBackStack.Pop()', [StringComparison]::Ordinal)
if ($overlapGuard -lt 0 -or $stackPop -lt 0 -or $overlapGuard -gt $stackPop) {
    throw 'Rapid repeat taps must be coalesced before consuming a go-back stack destination.'
}

$arrowStart = $view.IndexOf('<StackPanel x:Name="Arrow"', [StringComparison]::Ordinal)
$arrowTagEnd = $view.IndexOf('>', $arrowStart)
if ($arrowStart -lt 0 -or $arrowTagEnd -lt 0) { throw 'Chat jump arrow panel was not found.' }
$arrowTag = $view.Substring($arrowStart, $arrowTagEnd - $arrowStart)
if (!$arrowTag.Contains('Canvas.ZIndex="6"') -or !$arrowTag.Contains('IsHitTestVisible="True"')) {
    throw 'Chat jump arrow must be hit-testable above message content.'
}
$glyphIndex = $view.IndexOf('Glyph="&#xE74B;"', $arrowTagEnd, [StringComparison]::Ordinal)
$buttonStart = if ($glyphIndex -ge 0) { $view.LastIndexOf('<controls:GlyphButton', $glyphIndex, [StringComparison]::Ordinal) } else { -1 }
$buttonEnd = $view.IndexOf('/>', $buttonStart, [StringComparison]::Ordinal)
if ($buttonStart -lt 0 -or $buttonEnd -lt 0) { throw 'Chat jump button was not found inside the arrow panel.' }
$buttonMarkup = $view.Substring($buttonStart, $buttonEnd - $buttonStart)
if (!$buttonMarkup.Contains('Glyph="&#xE74B;"') -or !$buttonMarkup.Contains('IsHitTestVisible="True"')) {
    throw 'Chat jump button must remain hit-testable and preserve its down-arrow glyph.'
}
$arrowNode = $xaml.SelectSingleNode('//*[@x:Name="Arrow"]', $ns)
$overlayNode = $null
$rootNode = $null
if ($arrowNode) { $overlayNode = $arrowNode.ParentNode }
if ($overlayNode) { $rootNode = $overlayNode.ParentNode }
if (!$arrowNode -or !$overlayNode -or $overlayNode.Name -ne 'StackPanel' -or !$rootNode -or $rootNode.GetAttribute('Name', 'http://schemas.microsoft.com/winfx/2006/xaml') -ne 'LayoutRoot') {
    throw 'Chat jump arrow must be reparented to LayoutRoot so it can layer above ContentPanel and Clipper.'
}
if ($overlayNode.GetAttribute('Grid.Row') -ne '2' -or $overlayNode.GetAttribute('Canvas.ZIndex') -ne '3') {
    throw 'Chat jump overlay must occupy the message row above the message panel while leaving other overlays untouched.'
}

Write-Output "PASS: $($contracts.Count + 7) jump-to-latest contracts, including idempotent go-back handling and LayoutRoot hit-test layering."
