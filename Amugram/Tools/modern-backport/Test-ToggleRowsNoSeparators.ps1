$ErrorActionPreference = 'Stop'
$views = Join-Path $PSScriptRoot '../../Amugram/Views'
$stylesPath = Join-Path $PSScriptRoot '../../Amugram/Common/CommonStyles.xaml'
$violations = [System.Collections.Generic.List[string]]::new()

$styles = [IO.File]::ReadAllText((Resolve-Path $stylesPath))
$checkStyleStart = $styles.IndexOf('<Style x:Key="CheckButtonStyle"', [StringComparison]::Ordinal)
if ($checkStyleStart -lt 0) { throw 'CheckButtonStyle was not found.' }
$checkStyleEnd = $styles.IndexOf('</Style>', $checkStyleStart, [StringComparison]::Ordinal)
$checkStyle = $styles.Substring($checkStyleStart, $checkStyleEnd - $checkStyleStart)
if ($checkStyle -match '<(?:Rectangle|Border)\b(?=[^>]*\bHeight="1")') {
    $violations.Add('CommonStyles.xaml: CheckButtonStyle still draws a one-DIP separator.')
}

foreach ($file in Get-ChildItem -LiteralPath (Resolve-Path $views) -Filter '*.xaml' -Recurse) {
    try { [xml]$document = [IO.File]::ReadAllText($file.FullName) }
    catch { throw "Invalid XAML in $($file.FullName): $_" }

    foreach ($parent in $document.SelectNodes('//*')) {
        $elements = @($parent.ChildNodes | Where-Object NodeType -eq ([System.Xml.XmlNodeType]::Element))
        for ($index = 0; $index -lt $elements.Count; $index++) {
            if ($elements[$index].LocalName -ne 'ToggleSwitch') { continue }
            foreach ($neighbor in @(($index - 1), ($index + 1))) {
                if ($neighbor -lt 0 -or $neighbor -ge $elements.Count) { continue }
                $candidate = $elements[$neighbor]
                if ($candidate.LocalName -in @('Rectangle', 'Border') -and $candidate.GetAttribute('Height') -eq '1') {
                    $violations.Add("$($file.FullName): separator adjacent to ToggleSwitch")
                }
            }
        }
    }
}

if ($violations.Count -gt 0) { throw ($violations -join [Environment]::NewLine) }
Write-Output 'Toggle separator source contract passed.'


