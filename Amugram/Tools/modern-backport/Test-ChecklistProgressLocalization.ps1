$ErrorActionPreference = 'Stop'
$app = Join-Path $PSScriptRoot '../../Amugram'
$sourcePath = Join-Path $app 'Controls/Messages/Content/ChecklistContent.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
if (-not $source.Contains('Additional.ChecklistProgress') -or -not $source.Contains('string.Format(')) {
    throw 'Checklist progress must use the localized formatted resource.'
}
if ($source.Contains('Выполнено ')) { throw 'Checklist progress still contains a hardcoded Russian caption.' }
foreach ($locale in @('en', 'ru')) {
    $path = Join-Path $app "Strings/$locale/Additional.resw"
    $xml = New-Object System.Xml.XmlDocument
    $xml.Load((Resolve-Path $path))
    $node = $xml.SelectSingleNode("/root/data[@name='ChecklistProgress']/value")
    if ($null -eq $node) { throw "$locale ChecklistProgress resource is missing." }
    foreach ($case in @(@(0, 0), @(2, 5), @(5, 5))) {
        $formatted = [string]::Format($node.InnerText, [object[]]$case)
        if (-not $formatted.Contains([string]$case[0]) -or -not $formatted.Contains([string]$case[1])) {
            throw "$locale ChecklistProgress does not include both counts for $($case[0])/$($case[1])."
        }
    }
}
Write-Output 'PASS: checklist progress uses RU/EN localized formatting for empty, partial, and completed lists.'
