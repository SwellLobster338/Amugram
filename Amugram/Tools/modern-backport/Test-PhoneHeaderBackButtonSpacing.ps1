$ErrorActionPreference = 'Stop'

$templatePath = Join-Path $PSScriptRoot '../../Amugram/Themes/Generic.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $templatePath))
[xml]$template = $source

if ($source.Contains('Margin="0,0,-12,0"')) {
    throw 'A shared back button still uses negative trailing margin and can overlap adjacent header content.'
}

$backButtons = [regex]::Matches($source, '<local:BackButton\b')
if ($backButtons.Count -lt 3) {
    throw 'No shared header back button templates were found.'
}

Write-Output "Phone header back button spacing source contract passed ($($backButtons.Count) named back button template(s))."
