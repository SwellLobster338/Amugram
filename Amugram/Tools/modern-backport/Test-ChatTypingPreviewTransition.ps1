$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs')))
$start = $source.IndexOf('public void UpdateChatActions(', [StringComparison]::Ordinal)
$end = $source.IndexOf('private static string CollapseRepeatedTypingText(', $start, [StringComparison]::Ordinal)
if ($start -lt 0 -or $end -lt $start) { throw 'Typing transition handler missing.' }
$handler = $source.Substring($start, $end - $start)
foreach ($contract in @('var wasTyping', 'if (!string.IsNullOrWhiteSpace(TypingLabel.Text))',
    'TypingLabel.Text = string.Empty', 'else if (wasTyping)', 'BriefRichSpan.Inlines.Count',
    'UpdateMinithumbnail(chat?.LastMessage)')) {
    if (!$handler.Contains($contract)) { throw "Missing typing transition contract: $contract" }
}
Write-Output 'Typing preview transition contracts passed.'
