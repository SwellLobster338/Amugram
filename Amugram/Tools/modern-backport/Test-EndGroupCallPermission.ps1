$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs')))
foreach ($pattern in @('ActiveGroupCall\?\.CanBeManaged == true', 'ActiveGroupCallId != callId', 'new EndGroupCall\(callId\)', 'choice == leave', 'choice != end')) {
    if ($source -notmatch $pattern) { throw "Missing group call safety contract: $pattern" }
}
$dialogChoice = $source.IndexOf('var choice = await dialog.ShowAsync();', [StringComparison]::Ordinal)
$endChoice = $source.IndexOf('if (choice != end) return;', [StringComparison]::Ordinal)
$permissionRecheck = $source.IndexOf('if (_voipService.ActiveGroupCall?.CanBeManaged != true)', [StringComparison]::Ordinal)
$endRequest = $source.IndexOf('new EndGroupCall(callId)', [StringComparison]::Ordinal)
if ($dialogChoice -lt 0 -or $endChoice -lt $dialogChoice -or $permissionRecheck -lt $endChoice -or $endRequest -lt $permissionRecheck) {
    throw 'Manage permission must be revalidated after confirmation and before EndGroupCall is sent.'
}
$leaveAction = $source.IndexOf('if (choice == leave)', [StringComparison]::Ordinal)
$leaveRequest = $source.IndexOf('_voipService.LeaveGroupCall();', $leaveAction, [StringComparison]::Ordinal)
if ($leaveAction -lt 0 -or $leaveRequest -lt $leaveAction -or $leaveRequest -gt $endRequest) {
    throw 'Confirmed leave must remain a separate action from ending the group call.'
}

foreach ($language in @('ru', 'en')) {
    [xml]$resources = [IO.File]::ReadAllText((Resolve-Path (Join-Path $PSScriptRoot "../../Amugram/Strings/$language/Additional.resw")))
    foreach ($key in @('EndGroupCallConfirm', 'EndGroupCallTitle', 'LeaveGroupCallTitle', 'EndGroupCallFailed')) {
        if (-not ($resources.root.data | Where-Object name -eq $key)) { throw "Missing $language $key" }
    }
}
Write-Output 'Group call ending permission source contract passed.'
