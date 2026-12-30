$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Views/Popups'
foreach ($file in @('ProfileGiftsGrid.cs', 'ProfileStoriesGrid.cs', 'SendGiftPopup.cs', 'GiftMarketPopup.cs')) {
    $source = Get-Content -Raw (Join-Path $root $file)
    if ($source -notmatch 'if \(page == null\) throw new (System\.)?InvalidOperationException') {
        throw "$file must report an invalid page instead of retrying indefinitely"
    }
}
$grid = Get-Content -Raw (Join-Path $root 'ProfileMediaGrid.cs')
foreach ($fragment in @('_grid.Footer = _retryPanel', '_retryPanel.Visibility = Visibility.Visible',
    'if (Status.Text == loadingText)', 'string.IsNullOrEmpty(Status.Text)')) {
    if (!$grid.Contains($fragment)) { throw "Missing pagination presentation safeguard $fragment" }
}
Write-Output 'Profile media page progress checks passed'
