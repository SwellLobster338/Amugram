param()
$ErrorActionPreference = 'Stop'

$pagePath = Join-Path $PSScriptRoot '..\..\Amugram\Views\MiniAppPage.cs'
$page = [IO.File]::ReadAllText((Resolve-Path $pagePath))
$mainPath = Join-Path $PSScriptRoot '..\..\Amugram\Views\MainPage.xaml'
$main = [IO.File]::ReadAllText((Resolve-Path $mainPath))

$logoStart = $main.IndexOf('<Grid x:Name="ClientLogo"', [StringComparison]::Ordinal)
if ($logoStart -lt 0) { throw 'Legacy Amugram wave header was not found.' }
$logoEnd = $main.IndexOf('</Grid>', $logoStart, [StringComparison]::Ordinal)
if ($logoEnd -lt 0) { throw 'Legacy Amugram wave header is incomplete.' }
$logo = $main.Substring($logoStart, $logoEnd - $logoStart)
$legacyWaves = @([regex]::Matches($logo, '<Path Data="([^"]+)"\s+Fill="#([0-9A-Fa-f]{8})"') | ForEach-Object {
    $_.Groups[1].Value + '|' + $_.Groups[2].Value.ToUpperInvariant()
})
$miniAppWaves = @([regex]::Matches($page, 'AddWave\(waveCanvas,\s*"([^"]+)",\s*Color\.FromArgb\(255,\s*(0x[0-9A-Fa-f]{2}),\s*(0x[0-9A-Fa-f]{2}),\s*(0x[0-9A-Fa-f]{2})\)\);') | ForEach-Object {
    $_.Groups[1].Value + '|FF' + $_.Groups[2].Value.Substring(2) + $_.Groups[3].Value.Substring(2) + $_.Groups[4].Value.Substring(2)
})
if ($legacyWaves.Count -ne 5 -or $miniAppWaves.Count -ne 5) { throw "Expected five legacy wave layers; found main=$($legacyWaves.Count), Mini App=$($miniAppWaves.Count)." }
for ($index = 0; $index -lt 5; $index++) {
    if ($legacyWaves[$index] -ne $miniAppWaves[$index]) { throw "Mini App wave layer $($index + 1) differs from MainPage." }
}

$checks = @(
    @{ Name = 'Mini App participates in shell Back routing'; Text = 'MiniAppPage : HostedPage, INavigablePage' },
    @{ Name = 'Page exposes a native header to the Amugram shell'; Text = 'Header = CreateHeader();' },
    @{ Name = 'Header has fixed mobile height and opaque background'; Text = 'Height = 48'; Required = 'Color.FromArgb(255, themeColor.R, themeColor.G, themeColor.B)' },
    @{ Name = 'Header uses the legacy Amugram wave layers'; Text = 'AddWave(waveCanvas,' },
    @{ Name = 'Header title uses the launching bot name'; Text = 'user?.GetFullName()' },
    @{ Name = 'Header Back follows Telegram Back and close confirmation'; Text = 'public void OnBackRequested(HandledRoutedEventArgs args)' },
    @{ Name = 'Web surface remains laid out below the shell header'; Text = 'Grid.SetRow(_web, 1)' },
    @{ Name = 'Telegram viewport follows the rendered web surface height'; Text = 'var viewportHeight = _web.ActualHeight;'; Required = 'if (viewportHeight <= 0)' },
    @{ Name = 'Venetium viewport follows the native surface height'; Text = 'viewportHeight = (_nativeView.Root as FrameworkElement)?.ActualHeight ?? 0;' }
)

foreach ($check in $checks) {
    if (!$page.Contains($check.Text)) { throw "Missing contract: $($check.Name)" }
    if ($check.Required -and !$page.Contains($check.Required)) { throw "Incomplete contract: $($check.Name)" }
}

Write-Output "PASS: $($checks.Count) Mini App header, Back, and viewport contracts; all five wave layers match MainPage."
