$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$sourcePath = Join-Path $app 'Views/Popups/ProfileMediaGrid.cs'
$tokensPath = Join-Path $app 'Themes/AmugramMobileTokens.xaml'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$tokens = [IO.File]::ReadAllText((Resolve-Path $tokensPath))

foreach ($contract in @(
    'Tiles.CollectionChanged += (s, e) => UpdateEmptyState();',
    'Application.Current.Resources["AmugramMobilePressedBrush"]',
    '_emptyStateText.Text = text ?? string.Empty;',
    '_emptyState.Visibility = ShouldShowEmptyState(_showEmptyState, End, Tiles.Count, _paginationError)',
    'return enabled && end && tileCount == 0 && !paginationError;')) {
    if (-not $source.Contains($contract)) { throw "ProfileMediaGrid empty-state lifecycle missing: $contract" }
}
try { [xml]$tokenDocument = $tokens } catch { throw "Mobile tokens XAML is invalid: $_" }
$pressedBrush = $tokenDocument.SelectSingleNode("//*[@*[local-name()='Key' and namespace-uri()='http://schemas.microsoft.com/winfx/2006/xaml'] = 'AmugramMobilePressedBrush']")
if ($null -eq $pressedBrush -or $pressedBrush.GetAttribute('Opacity') -ne '0.16' -or $pressedBrush.GetAttribute('Color') -ne '{ThemeResource SystemAccentColor}') {
    throw 'Profile media empty icon must use the shared theme-aware accent surface token.'
}
if ($source.Contains('Resources["SystemControlBackgroundChromeMediumLowBrush"]')) {
    throw 'Profile media empty icon must not use the low-contrast chrome surface that blends with its canvas.'
}

$method = [regex]::Match($source, 'private static bool ShouldShowEmptyState\(bool enabled, bool end, int tileCount, bool paginationError\)(?:\r?\n\s*)?\{(?<body>[^{}]*)\}').Groups['body'].Value
if ([string]::IsNullOrWhiteSpace($method)) { throw 'Could not isolate ProfileMediaGrid completed-empty predicate.' }
$method = "public static bool ShouldShowEmptyState(bool enabled, bool end, int tileCount, bool paginationError) { $method }"
Add-Type -TypeDefinition "public static class ProfileMediaGridEmptyProbe { $method }"

if ([ProfileMediaGridEmptyProbe]::ShouldShowEmptyState($false, $true, 0, $false)) { throw 'Do not show empty before the view opts into an empty state.' }
if ([ProfileMediaGridEmptyProbe]::ShouldShowEmptyState($true, $false, 0, $false)) { throw 'Do not show empty while pagination is still active.' }
if ([ProfileMediaGridEmptyProbe]::ShouldShowEmptyState($true, $true, 1, $false)) { throw 'Adding any tile must hide the empty state.' }
if ([ProfileMediaGridEmptyProbe]::ShouldShowEmptyState($true, $true, 0, $true)) { throw 'A pagination error must stay in the error/retry state, not show completed empty.' }
if (-not [ProfileMediaGridEmptyProbe]::ShouldShowEmptyState($true, $true, 0, $false)) { throw 'Completed zero-item results must show empty.' }

'PASS: ProfileMediaGrid empty state appears only for completed, error-free zero-item results; collection changes refresh the overlay.'
