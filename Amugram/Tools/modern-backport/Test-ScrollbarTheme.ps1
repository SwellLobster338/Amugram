#requires -Version 7.2
$ErrorActionPreference = 'Stop'
foreach ($name in @('ThemeSystem.xaml','ThemeGreen.xaml')) {
    $path = Join-Path $PSScriptRoot "../../Amugram/Themes/$name"
    [xml]$xml = Get-Content $path -Raw
    foreach ($key in @('ScrollBarThumbFill','ScrollBarThumbFillPointerOver','ScrollBarThumbFillPressed')) {
        $matches = [regex]::Matches((Get-Content $path -Raw), ('<SolidColorBrush x:Key="' + $key + '" Color="\{ThemeResource SystemAccentColor\}"'))
        if ($matches.Count -ne 2) { throw "Missing light or dark scrollbar brush: $name $key" }
    }
}
Write-Output 'PASS: light and dark scrollbar thumbs use the current accent.'
