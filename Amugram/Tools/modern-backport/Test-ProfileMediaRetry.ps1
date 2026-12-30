$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ProfileMediaGrid.cs')
foreach ($fragment in @('_retryButton = new Button', '_retryButton.Click +=', 'if (_paginationError && !Loading && !IsClosed)',
    'if (!_paginationError && _viewer != null', 'Status.Text = Strings.Resources.UnknownError',
    '_retryButton.Visibility = Visibility.Visible', 'Status.Visibility = string.IsNullOrEmpty(Status.Text)')) {
    if (!$source.Contains($fragment)) { throw "Missing profile media retry safeguard $fragment" }
}
Write-Output 'Profile media retry checks passed'
