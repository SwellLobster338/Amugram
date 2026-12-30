$ErrorActionPreference = 'Stop'

$basePath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ProfileMediaGrid.cs'
$storiesPath = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ProfileStoriesGrid.cs'
$templatePath = Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopStoryResources.xaml'
$base = [IO.File]::ReadAllText((Resolve-Path $basePath))
$stories = [IO.File]::ReadAllText((Resolve-Path $storiesPath))
$template = [IO.File]::ReadAllText((Resolve-Path $templatePath))

foreach ($contract in @(
    'private readonly StackPanel _emptyState;',
    'private readonly TextBlock _emptyStateText;',
    'CornerRadius = new CornerRadius(32)',
    'Application.Current.Resources["AmugramMobilePressedBrush"]',
    'SystemControlForegroundAccentBrush',
    'SystemControlForegroundBaseMediumBrush',
    '_emptyState.Children.Add(emptyIcon);',
    '_emptyState.Children.Add(_emptyStateText);',
    'Tiles.CollectionChanged += (s, e) => UpdateEmptyState();',
    '_emptyStateText.Text = text ?? string.Empty;')) {
    if (-not $base.Contains($contract)) { throw "Profile story empty visual contract missing: $contract" }
}
if ($base.Contains('Resources["SystemControlBackgroundChromeMediumLowBrush"]')) {
    throw 'Profile story empty icon must use the visible shared mobile surface token.'
}

if (-not $stories.Contains('SetEmptyState(LocaleService.Current.GetString("Additional.ProfileStoriesEmpty"));')) {
    throw 'Profile and archive story empty copy must remain localized.'
}
if (-not $base.Contains('public Visibility PreviewVisibility => Preview == null ? Visibility.Visible : Visibility.Collapsed;') -or
    -not $base.Contains('nameof(PreviewVisibility)') -or
    -not $template.Contains('Visibility="{Binding PreviewVisibility}"') -or
    -not $template.Contains('<SymbolIcon Symbol="Pictures"')) {
    throw 'Story tiles with no downloaded preview must show a themed placeholder until the preview arrives.'
}
if (-not $base.Contains('UpdateEmptyState();') -or -not $base.Contains('finally') -or
    -not $base.Contains('Loading = false; Resize();')) {
    throw 'Empty visuals must remain tied to completed paging and preserve the existing load lifecycle.'
}

$helperStart = $base.IndexOf('private static bool ShouldShowEmptyState(bool enabled, bool end, int tileCount, bool paginationError)')
if ($helperStart -lt 0) { throw 'Completed-empty predicate is missing.' }
$open = $base.IndexOf('{', $helperStart)
$depth = 1
$index = $open + 1
while ($index -lt $base.Length -and $depth -gt 0) {
    if ($base[$index] -eq '{') { $depth++ }
    elseif ($base[$index] -eq '}') { $depth-- }
    $index++
}
if ($depth -ne 0) { throw 'Completed-empty predicate has unbalanced braces.' }
$helper = $base.Substring($helperStart, $index - $helperStart).Replace('private static bool ShouldShowEmptyState', 'public static bool ShouldShowEmptyState')
Add-Type -TypeDefinition "public static class ProfileStoryEmptyStateProbe { $helper }"

if ([ProfileStoryEmptyStateProbe]::ShouldShowEmptyState($false, $true, 0, $false)) { throw 'An unconfigured empty state must not show.' }
if ([ProfileStoryEmptyStateProbe]::ShouldShowEmptyState($true, $false, 0, $false)) { throw 'An incomplete story result must not show empty.' }
if ([ProfileStoryEmptyStateProbe]::ShouldShowEmptyState($true, $true, 0, $true)) { throw 'A pagination error must not show empty.' }
if ([ProfileStoryEmptyStateProbe]::ShouldShowEmptyState($true, $true, 1, $false)) { throw 'A populated story grid must not show empty.' }
if (-not [ProfileStoryEmptyStateProbe]::ShouldShowEmptyState($true, $true, 0, $false)) { throw 'A completed empty story result should show the themed empty state.' }

'PASS: localized Profile/Archive Stories empty state uses themed icon treatment and appears only after completed, error-free empty paging.'
