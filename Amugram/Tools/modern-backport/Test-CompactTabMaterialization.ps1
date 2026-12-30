$ErrorActionPreference = 'Stop'

$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'))
$xaml = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml'))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

function Get-MethodBody([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature)
    if ($start -lt 0) { throw "Missing method: $signature" }
    $open = $text.IndexOf('{', $start)
    $end = $open + 1
    $depth = 1
    while ($depth -gt 0 -and $end -lt $text.Length) {
        if ($text[$end] -eq '{') { $depth++ }
        if ($text[$end] -eq '}') { $depth-- }
        $end++
    }
    if ($depth -ne 0) { throw "Unclosed method: $signature" }
    return $text.Substring($open, $end - $open)
}

Require ($source.Contains('INotifyPropertyChanged,') -and $source.Contains('event PropertyChangedEventHandler PropertyChanged;')) 'MainPage must publish changes for its lazy x:Load bindings.'

$contacts = Get-MethodBody $source 'private void EnsureContactsTabView()'
Require ($contacts.Contains('_contactsTabLoaded = true;') -and $contacts.Contains('NotifyPropertyChanged(nameof(IsContactsTabLoaded));')) 'Contacts must materialize through its targeted x:Load notification.'
Require (-not ($contacts -match '\bBindings\.Update\s*\(\s*\)\s*;')) 'Contacts materialization must not refresh unrelated page bindings.'

foreach ($entry in @(
    @{ Method = 'private void EnsureFolderListView()'; Flag = 'IsFolderListLoaded' },
    @{ Method = 'private void EnsureCallsTabView()'; Flag = 'IsCallsTabLoaded' },
    @{ Method = 'private void EnsureGlobalGroupCallPanel()'; Flag = 'IsGlobalGroupCallPanelLoaded' }
)) {
    $body = Get-MethodBody $source $entry.Method
    Require ($body.Contains("NotifyPropertyChanged(nameof($($entry.Flag)));")) "$($entry.Flag) must use a targeted x:Load notification."
    Require (-not ($body -match '\bBindings\.Update\s*\(\s*\)\s*;')) "$($entry.Flag) must not refresh unrelated page bindings."
}

$updateHeader = Get-MethodBody $source 'private void UpdateHeader()'
Require ($updateHeader.Contains('SettingsHost.Visibility = SelectedRootTab == 3 ? Visibility.Visible : Visibility.Collapsed;')) 'The cached desktop SettingsPage must be excluded from compact layout on other tabs.'
Require ($xaml.Contains('<ColumnDefinition Width="Auto"/>') -and $xaml.Contains('x:Name="MainHeader" Padding="8,0,4,0" Grid.Column="1"') -and $xaml.Contains('x:Name="BackButton"') -and $xaml.Contains('Width="40"')) 'The compact header column must collapse when BackButton is hidden and reserve space when it is visible.'

'PASS: Contacts uses isolated lazy materialization, cached desktop Settings content is collapsed off-tab, and the back-button header column is adaptive.'
