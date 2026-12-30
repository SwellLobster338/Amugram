$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$xamlPath = Join-Path $repoRoot 'Amugram/Controls/Cells/CallCell.xaml'
$codePath = Join-Path $repoRoot 'Amugram/Controls/Cells/CallCell.xaml.cs'
$xaml = [IO.File]::ReadAllText($xamlPath)
$code = [IO.File]::ReadAllText($codePath)

if ($xaml -notmatch '<Grid x:Name="CallRowRoot"') {
    throw 'Call rows need a stable visual root for their accessibility name.'
}
if ($code -notmatch 'AutomationProperties\.SetName\(CallRowRoot') {
    throw 'The call row must expose a runtime accessibility name.'
}
foreach ($member in @('DisplayLabel.Text', 'TypeLabel.Text', 'DateLabel.Text')) {
    if ($code -notmatch [regex]::Escape($member)) {
        throw "The accessible call row name must include $member."
    }
}
if ($code -notmatch 'using Windows\.UI\.Xaml\.Automation;') {
    throw 'The Windows UI Automation API must be explicitly imported.'
}

[xml]$null = $xaml
Write-Output 'PASS: call rows expose caller, call type, and date to UI Automation.'
