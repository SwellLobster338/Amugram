$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/App.xaml.cs'
$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($sourcePath))
$signature = 'public override async Task OnInitializeAsync(IActivatedEventArgs args)'
$start = $source.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) { throw 'OnInitializeAsync is missing.' }
$open = $source.IndexOf('{', $start)
$depth = 1
for ($end = $open + 1; $depth -gt 0 -and $end -lt $source.Length; $end++) {
    if ($source[$end] -eq '{') { $depth++ }
    elseif ($source[$end] -eq '}') { $depth-- }
}
if ($depth -ne 0) { throw 'OnInitializeAsync has unbalanced braces.' }
$method = $source.Substring($start, $end - $start)
$boundaries = @(
    'Startup.splash.create.begin', 'Startup.splash.create.done',
    'Startup.frameGate.wait.begin', 'Startup.frameGate.wait.done',
    'Startup.dispatcherIdle.wait.begin', 'Startup.dispatcherIdle.wait.done',
    'Startup.tdlib.initialize.wait', 'Startup.tdlib.initialize.ready',
    'Startup.baseInitialize.wait.begin', 'Startup.baseInitialize.wait.done')
$previous = -1
foreach ($boundary in $boundaries) {
    $current = $method.IndexOf($boundary, [StringComparison]::Ordinal)
    if ($current -lt 0) { throw "Missing startup timing boundary: $boundary" }
    if ($current -le $previous) { throw "Startup timing boundary is out of order: $boundary" }
    $previous = $current
}
if (!$method.Contains('await StartupFrameGate.ShowAsync(') -or !$method.Contains('await window.Dispatcher.RunIdleAsync(') -or !$method.Contains('await clientInitialization;') -or !$method.Contains('await base.OnInitializeAsync(args);')) {
    throw 'Instrumentation must surround the original awaited startup gates.'
}
'PASS: startup splash creation, frame gate, dispatcher idle, TDLib initialization, and base initialization have ordered timing boundaries.'
