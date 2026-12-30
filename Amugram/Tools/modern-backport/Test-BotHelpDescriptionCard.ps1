$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))
$start = $source.IndexOf('protected async Task AddHeaderAsync()')
$next = $source.IndexOf('AddDate:', $start)
if ($start -lt 0 -or $next -le $start) { throw 'Bot intro header method was not found.' }
$method = $source.Substring($start, $next - $start)

foreach ($needle in @(
    'user.Type is UserTypeBot',
    'var description = fullInfo?.GetDescriptionCompat();',
    'CreateLegacyMessageText(text, null)',
    'new TextEntity(0, Strings.Resources.BotInfoTitle.Length, new TextEntityTypeBold())'
)) {
    if (-not $method.Contains($needle)) { throw "Bot intro card behavior is missing: $needle" }
}

if ($method.Contains('new MessagePhoto') -or $method -match 'fullInfo\.BotInfo\?\.Photo') { throw 'Bot intro must not render a photo card.' }

'PASS: bot intro keeps its formatted title and description as compact text without a photo card.'
