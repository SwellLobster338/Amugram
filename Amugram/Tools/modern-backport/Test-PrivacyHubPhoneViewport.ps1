$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$appRoot = Join-Path $repoRoot 'Amugram'
$pagePath = Join-Path $appRoot 'Views/Settings/SettingsPrivacyAndSecurityPage.xaml'
$tokensPath = Join-Path $appRoot 'Themes/AmugramMobileTokens.xaml'
$projectPath = Join-Path $appRoot 'Amugram.csproj'
$xaml = [xml][IO.File]::ReadAllText($pagePath)
$xamlText = [IO.File]::ReadAllText($pagePath)
$tokens = [IO.File]::ReadAllText($tokensPath)
$project = [IO.File]::ReadAllText($projectPath)
$script:checks = 0

function Assert-That([bool]$condition, [string]$message) {
    if (-not $condition) { throw "FAIL: $message" }
    $script:checks++
}

$targetMin = [regex]::Match($project, '<TargetPlatformMinVersion>([^<]+)</TargetPlatformMinVersion>').Groups[1].Value
Assert-That ($targetMin -eq '10.0.15063.0') 'The minimum Lumia OS target changed.'
Assert-That ($xamlText.Contains('HorizontalScrollBarVisibility="Disabled"') -and $xamlText.Contains('HorizontalScrollMode="Disabled"')) 'The hub must scroll vertically without creating a horizontal pan surface.'
Assert-That ($xamlText.Contains('VerticalScrollBarVisibility="Auto"') -and $xamlText.Contains('VerticalScrollMode="Auto"')) 'All settings groups must remain vertically reachable on a phone.'
Assert-That ($xamlText.Contains('MaxWidth="640"') -and $xamlText -notmatch '<Grid[^>]*\bWidth="(?:[3-9]\d\d|\d{4,})"') 'The category cards must remain bounded on desktop and fluid on 450-DIP phones.'
Assert-That ($tokens -match '<x:Double x:Key="AmugramMobileRowMinimum">56</x:Double>') 'Shared settings rows must retain a comfortable 56-DIP minimum target.'

$rows = @($xaml.SelectNodes('//*[local-name()="DesktopSettingsButton" or local-name()="DesktopSettingsCheckBox"]'))
Assert-That ($rows.Count -ge 25) 'The privacy/security categories lost a significant part of their actionable settings.'
foreach ($row in $rows) {
    Assert-That ($row.GetAttribute('MinHeight') -eq '{StaticResource AmugramMobileRowMinimum}') "Row '$($row.GetAttribute('Content'))' no longer uses the shared phone row target."
}

$dangerRows = @($xaml.SelectNodes('//*[local-name()="DesktopSettingsButton"]') | Where-Object { $_.GetAttribute('Command') -in @('{x:Bind ViewModel.ClearDraftsCommand}', '{x:Bind ViewModel.ClearPaymentsCommand}', '{x:Bind ViewModel.ClearContactsCommand}') })
Assert-That ($dangerRows.Count -eq 3) 'Cloud draft, payment and contact cleanup actions must remain identifiable and separate from policy toggles.'
Assert-That ($xamlText.Contains('AmugramMobileCanvasBrush') -and $xamlText.Contains('AmugramMobileSurfaceCardStyle') -and $xamlText.Contains('AmugramMobileTextPrimaryBrush')) 'The hub must preserve theme-aware canvas, cards and text.'

Write-Output "PASS: $script:checks privacy/security hub phone viewport, vertical-only access, shared touch targets, theme tokens and separated cleanup actions. Source/XML check only; no privacy setting or account state was changed."
