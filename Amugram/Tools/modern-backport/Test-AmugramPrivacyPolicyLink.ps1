$ErrorActionPreference = 'Stop'

$repoRoot = Resolve-Path (Join-Path $PSScriptRoot '../../..')
$policyPath = Join-Path $repoRoot 'PRIVACY-POLICY.md'
$stringsRoot = Join-Path $repoRoot 'Amugram/Amugram/Strings'
$policyUrl = 'https://swelllobster338.github.io/Amugram-Privacy/'

if (-not (Test-Path -LiteralPath $policyPath -PathType Leaf)) { throw 'Amugram privacy policy is missing.' }
$policy = [IO.File]::ReadAllText($policyPath)
foreach ($required in @('## Information handled by Amugram', '## Diagnostics and usage information', '## Локальное хранение и сроки', '## Your choices', '## Ваш выбор')) {
    if ($policy -notmatch [regex]::Escape($required)) { throw "Privacy policy section is missing: $required" }
}
foreach ($required in @('TDLib', 'Windows Push Notification Services', 'App Center', 'contacts', 'геолокац')) {
    if ($policy -notmatch [regex]::Escape($required)) { throw "Privacy policy disclosure is missing: $required" }
}

$resourceFiles = Get-ChildItem -LiteralPath $stringsRoot -Filter 'Resources.resw' -File -Recurse
$checked = 0
foreach ($file in $resourceFiles) {
    $text = [IO.File]::ReadAllText($file.FullName)
    if ($text -match 'https://telegram\.org/privacy') { throw "Privacy policy link still points to Telegram in $($file.FullName)." }
    [xml]$xml = $text
    $node = $xml.SelectSingleNode("/root/data[@name='PrivacyPolicyUrl']/value")
    if ($null -ne $node) {
        if ($node.InnerText.Trim() -ne $policyUrl) { throw "Unexpected Amugram privacy URL in $($file.FullName): $($node.InnerText)" }
        $checked++
    }
}
if ($checked -lt 2) { throw "Expected English and Russian privacy policy links; found $checked." }

$settingsXaml = [IO.File]::ReadAllText((Join-Path $repoRoot 'Amugram/Amugram/Views/SettingsPage.xaml'))
$settingsCode = [IO.File]::ReadAllText((Join-Path $repoRoot 'Amugram/Amugram/Views/SettingsPage.xaml.cs'))
[xml]$settings = $settingsXaml
$footerLink = $settings.SelectSingleNode("//*[local-name()='HyperlinkButton' and @Click='PrivacyPolicy_Click']")
$handler = [regex]::Match($settingsCode, '(?s)private async void PrivacyPolicy_Click\([^)]*\)\s*\{(?<body>.*?)(?=\r?\n\s*(?:public|private|protected|internal)\s)').Groups['body'].Value
if (!$footerLink -or $footerLink.HasAttribute('NavigateUri') -or
    $settingsXaml -match 'hihain\.github\.io/UnigramMobile/privacy' -or
    !$handler.Contains('new Uri("' + $policyUrl + '")') -or
    !$handler.Contains('Launcher.LaunchUriAsync(uri)') -or
    !$handler.Contains('NavigateToInstant(uri.AbsoluteUri)') -or
    $handler.Contains('Resources.PrivacyPolicyUrl')) {
    throw 'The settings footer must open the explicit Amugram policy URI, bypassing Telegram language-pack overrides.'
}

Write-Output "PASS: bilingual privacy policy exists, all $checked localized URLs point to Amugram, and the shared settings handler launches the explicit project URL."
