$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$xaml = [IO.File]::ReadAllText((Join-Path $root 'Views/MainPage.xaml'))
$code = [IO.File]::ReadAllText((Join-Path $root 'Views/MainPage.xaml.cs'))

if ($xaml -notmatch '(?s)<PivotItem\s+x:Name="Calls".*?<Grid\s+x:Name="CallsTabContent"\s+x:Load="\{x:Bind IsCallsTabLoaded, Mode=OneWay\}".*?x:Name="CallsEmptyText"') {
    throw 'Calls tab visual tree is not bound to its first-use load gate.'
}
if ($xaml -match '(?s)<PivotItem\s+x:Name="Calls".*?<Grid\s+x:Load="False"') {
    throw 'Calls tab uses a static unloaded state with no activation path.'
}
if ($xaml -notmatch '(?s)<PivotItem\s+Header="\{CustomResource Contacts\}"\s*>\s*<Grid\s+x:Name="ContactsTabContent"\s+x:Load="\{x:Bind IsContactsTabLoaded, Mode=OneWay\}"') {
    throw 'Contacts tab visual tree is not bound to its first-use load gate.'
}
if ($code -notmatch 'private bool _contactsTabLoaded;\s*private bool _callsTabLoaded;') {
    throw 'Contacts and Calls tab load gates are not cold by default.'
}
if ($xaml -notmatch '(?s)<Grid\s+x:Name="GlobalGroupCallPanel"\s+x:Load="\{x:Bind IsGlobalGroupCallPanelLoaded, Mode=OneWay\}"') {
    throw 'The global group-call overlay is not deferred from the cold MainPage tree.'
}
if ($code -notmatch 'private bool _globalGroupCallPanelLoaded;') {
    throw 'The group-call overlay load gate is not cold by default.'
}
if ($xaml -notmatch '<controls:PlaybackHeader\s+x:Name="Playback"\s+x:Load="\{x:Bind IsPlaybackHeaderLoaded, Mode=OneWay\}"') {
    throw 'The collapsed playback header is still part of the cold MainPage visual tree.'
}
if ($code -notmatch 'private bool _playbackHeaderLoaded;' -or
    $code -notmatch 'public bool IsPlaybackHeaderLoaded => _playbackHeaderLoaded;') {
    throw 'Playback header does not have a cold-by-default load gate.'
}

function Extract-Method([string]$Text, [string]$Signature) {
    $start = $Text.IndexOf($Signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing method: $Signature" }
    $open = $Text.IndexOf('{', $start)
    $depth = 1
    for ($end = $open + 1; $depth -gt 0 -and $end -lt $Text.Length; $end++) {
        if ($Text[$end] -eq '{') { $depth++ }
        elseif ($Text[$end] -eq '}') { $depth-- }
    }
    if ($depth -ne 0) { throw "Unclosed method: $Signature" }
    return $Text.Substring($start, $end - $start)
}

$ensure = Extract-Method $code 'private void EnsureCallsTabView()'
$playbackQueue = Extract-Method $code 'private void QueuePlaybackInitialization()'
if (!$playbackQueue.Contains('_playbackHeaderLoaded = true;') -or
    $playbackQueue.IndexOf('NotifyPropertyChanged(nameof(IsPlaybackHeaderLoaded));', [StringComparison]::Ordinal) -gt
        $playbackQueue.IndexOf('Playback.Update(', [StringComparison]::Ordinal) -or
    !$playbackQueue.Contains('Playback.Update(ViewModel.ProtoService, playbackService, ViewModel.NavigationService, ViewModel.Aggregator);')) {
    throw 'Playback UI must materialize only in deferred authorized idle work before playback initialization.'
}
if (!$ensure.Contains('if (_callsTabLoaded) return;') -or
    $ensure.IndexOf('_callsTabLoaded = true;', [StringComparison]::Ordinal) -gt $ensure.IndexOf('NotifyPropertyChanged(nameof(IsCallsTabLoaded))', [StringComparison]::Ordinal) -or
    !$ensure.Contains('StartupDiagnostics.Stage("Main.callsTab.materialized")')) {
    throw 'Calls tab materialization is not idempotent, binding-aware, and measurable.'
}
$ensureContacts = Extract-Method $code 'private void EnsureContactsTabView()'
if (!$ensureContacts.Contains('if (_contactsTabLoaded) return;') -or
    $ensureContacts.IndexOf('_contactsTabLoaded = true;', [StringComparison]::Ordinal) -gt $ensureContacts.IndexOf('NotifyPropertyChanged(nameof(IsContactsTabLoaded))', [StringComparison]::Ordinal) -or
    !$ensureContacts.Contains('StartupDiagnostics.Stage("Main.contactsTab.materialized")')) {
    throw 'Contacts tab materialization is not idempotent, binding-aware, and measurable.'
}

$pivot = Extract-Method $code 'private void Pivot_SelectionChanged('
if (!$pivot.Contains('case 1:') -or !$pivot.Contains('EnsureContactsTabView();') -or
    !$pivot.Contains('case 2:') -or !$pivot.Contains('EnsureCallsTabView();')) {
    throw 'Direct Pivot activation does not materialize Contacts and Calls before updating navigation.'
}
$navigation = Extract-Method $code 'public async void NavigationView_ItemClick('
$calls = $navigation.IndexOf('else if (destination == RootDestination.Calls)', [StringComparison]::Ordinal)
if ($calls -lt 0 -or $navigation.IndexOf('EnsureCallsTabView();', $calls, [StringComparison]::Ordinal) -lt 0) {
    throw 'NavigationView Calls activation does not materialize the deferred tab.'
}
$contacts = $navigation.IndexOf('else if (destination == RootDestination.Contacts)', [StringComparison]::Ordinal)
if ($contacts -lt 0 -or $navigation.IndexOf('EnsureContactsTabView();', $contacts, [StringComparison]::Ordinal) -lt 0) {
    throw 'NavigationView Contacts activation does not materialize the deferred tab.'
}
$reset = Extract-Method $code 'private void SearchReset()'
if (!$reset.Contains('if (ContactsPanel != null) ContactsPanel.Visibility = Visibility.Visible;')) {
    throw 'Cold-start search reset touches the deferred Contacts tree before its tab is opened.'
}
$groupCallGate = Extract-Method $code 'private void EnsureGlobalGroupCallPanel()'
if (!$groupCallGate.Contains('if (_globalGroupCallPanelLoaded) return;') -or
    $groupCallGate.IndexOf('_globalGroupCallPanelLoaded = true;', [StringComparison]::Ordinal) -gt $groupCallGate.IndexOf('NotifyPropertyChanged(nameof(IsGlobalGroupCallPanelLoaded))', [StringComparison]::Ordinal) -or
    !$groupCallGate.Contains('StartupDiagnostics.Stage("Main.groupCallPanel.materialized")')) {
    throw 'Group-call overlay materialization is not idempotent, binding-aware, and measurable.'
}
$openGroupCall = Extract-Method $code 'public async void OpenGlobalGroupCallPanel('
if (!$openGroupCall.Contains('EnsureGlobalGroupCallPanel();')) {
    throw 'Opening a group call does not materialize its deferred overlay first.'
}
$callBar = Extract-Method $code 'private void GlobalGroupCallOpen_Tapped('
if (!$callBar.Contains('EnsureGlobalGroupCallPanel();')) {
    throw 'Opening an active group call from its bar does not materialize the deferred overlay.'
}

'PASS: Contacts and Calls tab XAML are omitted on cold start, materialize once before direct pivot or navigation activation, and SearchReset tolerates Contacts being deferred.'
