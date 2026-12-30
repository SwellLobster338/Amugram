$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    Require ($start -ge 0) "Missing method: $signature"
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unbalanced method: $signature"
}

$method = Extract-Method $source 'private void UpdateCustomEmojiBrief(Chat chat, Message message, bool hasDraft)'
$constructor = Extract-Method $source 'public ChatCell()'
Require ($method.Contains('var entities = formatted?.Entities;') -and $method.Contains('foreach (var entity in entities)')) 'Custom emoji discovery must scan existing entities directly.'
Require ($method.Contains('custom == null') -and $method.Contains('custom = new List<TextEntity>()')) 'The custom-emoji list must remain unallocated when the preview has no visible custom emoji.'
Require ($method.Contains('foreach (var spoiler in entities)') -and $method.Contains('hiddenBySpoiler')) 'Fully spoiler-covered custom emoji must remain excluded.'
Require ($method.Contains('custom?.Sort(_textEntityOffsetComparer)') -and $source.Contains('left.Offset.CompareTo(right.Offset)')) 'Preview emoji must retain stable source-offset ordering.'
Require ($method -notmatch '\.Where\(x => x\?\.Type is TextEntityTypeCustomEmoji\).*?\.ToList\(\)') 'Do not rebuild an empty LINQ list for ordinary message previews.'
Require ($source.Contains('private readonly RectangleGeometry _briefRichClip = new RectangleGeometry();') -and
    $constructor.Contains('BriefRichInfo.Clip = _briefRichClip;') -and
    $constructor.Contains('_briefRichClip.Rect = new Windows.Foundation.Rect(') -and
    -not $constructor.Contains('new RectangleGeometry { Rect =')) 'Rich-preview size changes must update one retained clip geometry instead of allocating replacements.'

'PASS: ordinary ChatCell previews avoid LINQ/list allocations, visible custom emoji preserve spoiler filtering/order, and size changes reuse the rich-preview clip geometry.'
