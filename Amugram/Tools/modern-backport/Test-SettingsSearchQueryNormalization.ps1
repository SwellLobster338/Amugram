$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Services/SettingsSearchService.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$emptyGuard = $source.IndexOf('if (string.IsNullOrWhiteSpace(query))', [StringComparison]::Ordinal)
$trim = $source.IndexOf('query = query.Trim();', [StringComparison]::Ordinal)
$searchLoop = $source.IndexOf('foreach (var item in _searchIndex)', [StringComparison]::Ordinal)

if ($emptyGuard -lt 0 -or $trim -le $emptyGuard -or $searchLoop -le $trim) {
    throw 'Settings search must reject an empty query, trim accidental outer whitespace, then search the index.'
}

'PASS: Settings search normalizes leading/trailing whitespace before matching indexed entries.'
