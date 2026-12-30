$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$profile = Get-Content -Raw (Join-Path $root 'ViewModels/ProfileViewModel.cs')
$settings = Get-Content -Raw (Join-Path $root 'Views/Desktop/DesktopSettingsProfilePage.xaml.cs')
$picker = Get-Content -Raw (Join-Path $root 'Views/Desktop/DesktopBirthdatePopup.xaml.cs')
if (!$profile.Contains('DesktopSettingsProfilePage')) { throw 'Profile edit route missing' }
foreach ($fragment in @('new DesktopBirthdatePopup(ViewModel.FullInfo.Birthdate)', 'new SetBirthdate(popup.Value)', 'new SetBirthdate(null)', 'ContentDialogResult.Primary', 'confirmation != ContentDialogResult.Primary || !_active', 'if (_action) return;', 'if (result is Error error)')) {
    if (!$settings.Contains($fragment)) { throw "Missing birthdate action $fragment" }
}
foreach ($fragment in @('DayHost', 'MonthHost', 'YearHost', 'UpdateDays', 'UpdateMonths')) {
    if (!$picker.Contains($fragment)) { throw "Missing date picker behavior $fragment" }
}
Write-Output 'Profile birthdate route checks passed'
