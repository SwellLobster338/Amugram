$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/Desktop/DesktopSettingsProfilePage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$start = $source.IndexOf('private void ProfileChanged(', [StringComparison]::Ordinal)
$end = $source.IndexOf('private async Task RunAsync(', $start, [StringComparison]::Ordinal)
if ($start -lt 0 -or $end -lt $start) {
    throw 'Profile editor refresh handler was not found.'
}
$handler = $source.Substring($start, $end - $start)
if ($handler -notmatch 'Photo\.Source = PlaceholderHelper\.GetUser\(ViewModel\.ProtoService, user, 96\)' -or
    $handler -match 'GetChat\(user\.Id\)|Photo\.SetChat') {
    throw 'Profile editor avatar must be sourced from the current user, not the Saved Messages chat.'
}
if ($source -notmatch 'PhotoService|SetProfilePhoto|RunAsync') {
    throw 'Profile photo editing actions must remain available.'
}
Write-Output 'Profile editor uses the actual user photo/placeholder and preserves photo editing actions.'
