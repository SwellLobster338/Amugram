$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/ProfilePage.xaml.cs')
$start = $source.IndexOf('private async void Photo_Click(')
$end = $source.IndexOf('private void Notifications_Toggled(', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Photo action missing' }
$handler = $source.Substring($start, $end - $start)
foreach ($fragment in @('GetUserFullInfo', 'GetBasicGroupFullInfo', 'GetSupergroupFullInfo', 'ViewModel.Chat?.Id != chat.Id', 'finally', '_photoOpening = false')) {
    if (!$handler.Contains($fragment)) { throw "Missing photo loading safeguard $fragment" }
}
Write-Output 'Profile photo loading checks passed'
