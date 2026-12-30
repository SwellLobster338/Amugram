$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$bar = Get-Content (Join-Path $root 'Controls/Chats/ChatSearchBar.xaml') -Raw
$vm = Get-Content (Join-Path $root 'ViewModels/DialogViewModel.cs') -Raw
if ($bar -notmatch 'ViewModel\.Dialog\.JumpDateCommand') { throw 'Missing date navigation button' }
$jump = [regex]::Match($vm, 'private async void JumpDateExecute\(\)[\s\S]*?#endregion').Value
if ($jump -notmatch 'ContentDialogResult\.Primary' -or
    $jump -notmatch 'SelectedDates\.Count > 0' -or
    $jump -notmatch 'first\.Date\.AddDays\(1\)\.ToTimestamp\(\) - 1' -or
    $jump -notmatch 'LoadDateSliceAsync\(offset\)') { throw 'Invalid date navigation' }
Write-Output 'PASS: date navigation confirms selection and uses end of local day'
