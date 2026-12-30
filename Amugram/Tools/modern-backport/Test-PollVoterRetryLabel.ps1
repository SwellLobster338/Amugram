$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/PollResultsPopup.xaml.cs')
if (!$source.Contains('if (_hasLoadError) return Strings.Resources.Retry;')) { throw 'Missing explicit retry label' }
if ($source -match 'await MessagePopup.ShowAsync') { throw 'Poll pagination errors should stay inline' }
if (!$source.Contains('RaisePropertyChanged(() => LoadMoreLabel);')) { throw 'Retry label must update' }
Write-Output 'Poll voter retry label checks passed'
