$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$files = foreach ($dir in 'Views','Controls','Services','Themes','Common') {
    Get-ChildItem -LiteralPath (Join-Path $root $dir) -Recurse -File -Include '*.cs','*.xaml'
}
foreach ($file in $files) {
    $source = [IO.File]::ReadAllText($file.FullName)
    if ($source -match '<(?:StackPanel|(?:\w+:)?StackPanel)\b[^>]*\bSpacing\s*=' -or
        $source -match 'new\s+(?:Windows\.UI\.Xaml\.Controls\.)?StackPanel\s*\{[^}]*\bSpacing\s*=') {
        throw "StackPanel.Spacing is unavailable on Windows Mobile 15063: $($file.FullName)"
    }
}
Write-Output 'PASS: no direct StackPanel.Spacing assignments in source.'
