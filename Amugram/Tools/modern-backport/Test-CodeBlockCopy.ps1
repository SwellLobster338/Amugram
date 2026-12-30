$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$normal = [IO.File]::ReadAllText((Join-Path $root 'Controls/Messages/MessageBubble.xaml.cs'))
$rich = [IO.File]::ReadAllText((Join-Path $root 'Controls/Messages/MessageBubble.Rich.cs'))
foreach ($needle in @('WithCodeHeader(block, paragraph.Language, paragraph.Text)', 'Content = Strings.Resources.Copy', 'MessageHelper.CopyText(code)', 'block.IsTextSelectionEnabled = true')) {
    if (-not $normal.Contains($needle)) { throw "Missing code copy behavior: $needle" }
}
if (-not $rich.Contains('WithCodeHeader(text, code.Language, code.Text?.ToPlainText())')) { throw 'Rich code must use the shared copy action.' }
'PASS: both code renderers expose a localized copy action using original code text.'
