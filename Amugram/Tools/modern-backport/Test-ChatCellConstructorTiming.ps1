$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'))

function Require([bool]$condition, [string]$message) {
    if (-not $condition) { throw $message }
}

$constructorStart = $source.IndexOf('public ChatCell()')
$constructorEnd = $source.IndexOf('protected override AutomationPeer', $constructorStart)
Require ($constructorStart -ge 0 -and $constructorEnd -gt $constructorStart) 'ChatCell constructor could not be located.'
$constructor = $source.Substring($constructorStart, $constructorEnd - $constructorStart)

Require ($constructor.Contains('Interlocked.Increment(ref _startupConstructionSamples)')) 'Constructor samples must be counted safely.'
Require ($constructor.Contains('sample <= 11')) 'Only the first 11 ChatCell constructions should be timed.'
Require ($constructor.IndexOf('InitializeComponent();') -lt $constructor.IndexOf('var xamlComplete =')) 'XAML timing must stop immediately after InitializeComponent.'
Require ($constructor.Contains('var constructionStart = measureStartup ? Stopwatch.GetTimestamp() : 0;')) 'The construction start timestamp must be captured before XAML inflation.'
Require ($constructor.Contains('var xamlMilliseconds = (xamlComplete - constructionStart)')) 'XAML inflation duration must be reported separately.'
Require ($constructor.Contains('var constructorMilliseconds = (constructorComplete - xamlComplete)')) 'Remaining constructor duration must be reported separately.'
Require ($constructor.Contains('StartupDiagnostics.Trace("ChatCell.construct index=" + sample')) 'Timing data must use the existing startup trace.'

'PASS: the first 11 ChatCell constructors trace XAML inflation and remaining constructor time separately.'
