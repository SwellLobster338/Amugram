$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$lexer = [IO.File]::ReadAllText((Join-Path $root 'Common/CodeSyntaxHighlighter.cs'))
$bubble = [IO.File]::ReadAllText((Join-Path $root 'Controls/Messages/MessageBubble.xaml.cs'))
$rich = [IO.File]::ReadAllText((Join-Path $root 'Controls/Messages/MessageBubble.Rich.cs'))
$project = [xml][IO.File]::ReadAllText((Join-Path $root 'Amugram.csproj'))
foreach ($needle in @('text.Length > 16000', 'count > 600', 'target.Inlines.Clear()', 'if (!hash && !sql && !slash) return false;', 'brush = literal;', 'brush = comment;', 'brush = number;', 'Keywords.Contains', 'text.Substring(start)')) {
    if (-not $lexer.Contains($needle)) { throw "Missing lexer safeguard or token handling: $needle" }
}
foreach ($language in @('python','javascript','typescript','c#','json','sql','powershell','bash')) {
    if (-not $lexer.Contains('"' + $language + '"')) { throw "Missing language: $language" }
}
if (-not $bubble.Contains('CodeSyntaxHighlighter.Apply(code, data, paragraph.Language') -or -not $bubble.Contains('code.Inlines.Add(new Run { Text = data })')) { throw 'Message code needs a plain fallback.' }
if (-not $rich.Contains('code.Text is RichTextPlain && CodeSyntaxHighlighter.Apply') -or -not $rich.Contains('WithCodeHeader(text, code.Language, code.Text?.ToPlainText())')) { throw 'Rich code must preserve formatted content and copy.' }
if (-not ($project.Project.ItemGroup.Compile | Where-Object Include -eq 'Common\CodeSyntaxHighlighter.cs')) { throw 'Highlighter missing from project.' }
'PASS: bounded code highlighting is wired into both message renderers with plain fallback.'
