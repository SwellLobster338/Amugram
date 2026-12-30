$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$dialog = Get-Content (Join-Path $root 'ViewModels/DialogViewModel.Messages.cs') -Raw
$links = Get-Content (Join-Path $root 'Common/MessageHelper.cs') -Raw
$profile = Get-Content (Join-Path $root 'Views/ProfilePage.xaml.cs') -Raw
foreach ($source in @($dialog, $links, $profile)) {
    if ($source -notmatch 'Theme\s*=\s*MiniAppTheme\.Create\(\)') { throw 'Mini App launch theme missing' }
}
if ($dialog -notmatch 'ReferenceEquals\(origin, NavigationService\.Content\)') { throw 'Stale navigation guard missing' }
Write-Output 'Mini App entry theme source checks passed.'
