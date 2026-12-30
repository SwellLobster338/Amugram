#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$views = Join-Path $PSScriptRoot '../../Amugram/Views'
$xml = [xml](Get-Content -LiteralPath (Join-Path $views 'MainPage.xaml') -Raw)
$bar = $xml.SelectSingleNode('//*[@*[local-name()="Name"]="GlobalGroupCallBar"]')
if (!$bar -or $bar.Background -ne '{ThemeResource PageSubHeaderBackgroundBrush}') { throw 'Missing themed call surface.' }
foreach ($name in @('GlobalGroupCallTitle', 'GlobalGroupCallSubtitle')) {
    $node = $bar.SelectSingleNode(".//*[@*[local-name()='Name']='$name']")
    if (!$node -or $node.Foreground -notlike '{ThemeResource SystemControlForegroundBase*Brush}') { throw "Missing themed text: $name" }
}
foreach ($name in @('GlobalGroupCallMute', 'GlobalGroupCallLeave')) {
    $node = $bar.SelectSingleNode(".//*[@*[local-name()='Name']='$name']")
    if (!$node -or $node.LocalName -ne 'Button' -or $node.HasAttribute('Radius')) { throw "Missing rectangular control: $name" }
}
$code = Get-Content -LiteralPath (Join-Path $views 'MainPage.xaml.cs') -Raw
if (!$code.Contains('GlobalGroupCallMicSlash.Visibility') -or !$code.Contains('IsGroupCallBannerVisible(groupCallId)')) {
    throw 'Missing mute state or banner navigation contract.'
}
Write-Output 'PASS: global call bar uses themed text and rectangular controls.'
