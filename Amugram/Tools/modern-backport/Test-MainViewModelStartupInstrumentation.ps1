$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/ViewModels/MainViewModel.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

if (-not $source.Contains('var startupTimer = Stopwatch.StartNew();')) {
    throw 'MainViewModel constructor timer is missing.'
}

$measurements = @(
    @{ Constructor = 'Filters = new ChatFilterCollection();'; Name = 'filters' },
    @{ Constructor = 'Chats = new ChatsViewModel('; Name = 'chats' },
    @{ Constructor = 'ArchivedChats = new ChatsViewModel('; Name = 'archive' },
    @{ Constructor = 'Contacts = new ContactsViewModel('; Name = 'contacts' },
    @{ Constructor = 'Calls = new CallsViewModel('; Name = 'calls' },
    @{ Constructor = 'Settings = new SettingsViewModel('; Name = 'settings' }
)

$previousTraceIndex = -1
foreach ($measurement in $measurements) {
    $constructorIndex = $source.IndexOf($measurement.Constructor, [StringComparison]::Ordinal)
    $trace = 'StartupDiagnostics.Trace("Main.viewmodel.construct.' + $measurement.Name + ' ms=" + startupTimer.ElapsedMilliseconds);'
    $traceIndex = $source.IndexOf($trace, [StringComparison]::Ordinal)

    if ($constructorIndex -lt 0 -or $traceIndex -lt 0 -or $traceIndex -le $constructorIndex) {
        throw "Missing or misplaced timing trace for $($measurement.Name)."
    }
    if ($constructorIndex -le $previousTraceIndex) {
        throw "Constructor timing order changed before $($measurement.Name)."
    }
    $previousTraceIndex = $traceIndex
}

Write-Output 'MainViewModel startup instrumentation source contract passed.'
