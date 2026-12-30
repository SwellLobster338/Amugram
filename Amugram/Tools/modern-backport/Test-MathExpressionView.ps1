$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MathExpressionView.cs'
$source = [IO.File]::ReadAllText($sourcePath)

foreach ($required in @(
    'public static bool TryCreate(string source, Brush foreground, double fontSize, out MathExpressionView view)',
    'private const int MaxExpressionLength = 2048;',
    'private const int MaxNodeCount = 512;',
    'private const int MaxDepth = 16;',
    'if (command == "frac")',
    'if (command == "sqrt")',
    'var isLargeOperator = script.Base is GlyphNode op && op.IsOperator;',
    'new Border { Height = 1, MinWidth = fontSize * .65',
    'FontStyle = glyph.Italic ? FontStyle.Italic : FontStyle.Normal',
    'throw new FormatException();'
)) {
    if (-not $source.Contains($required)) { throw "Math renderer contract is missing: $required" }
}

if ($source -notmatch '"int", "∫"' -or $source -notmatch '"sum", "∑"' -or
    $source -notmatch '"infty", "∞"' -or $source -notmatch '"alpha", "α"') {
    throw 'Integral/sum limits and common Unicode/Greek symbols must be supported.'
}
if ($source -notmatch 'grid\.RowDefinitions\.Add\(new RowDefinition[\s\S]{0,900}script\.Superscript[\s\S]{0,700}script\.Subscript') {
    throw 'Large operators must lay out upper and lower limits around the operator.'
}
if ($source -notmatch 'new StackPanel \{ Orientation = Orientation\.Vertical[\s\S]{0,700}numerator[\s\S]{0,500}denominator') {
    throw 'Fractions must render numerator, rule and denominator as a vertical structure.'
}
'PASS: bounded XAML math parser covers scripts, vertical fractions, radicals, operators and inline italics.'
