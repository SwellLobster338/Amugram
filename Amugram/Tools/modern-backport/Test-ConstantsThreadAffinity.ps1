$ErrorActionPreference = 'Stop'
$root = Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')
$source = [IO.File]::ReadAllText((Join-Path $root 'App.xaml.cs'))
$signature = 'public App()'
$start = $source.IndexOf($signature)
if ($start -lt 0) { throw 'App constructor not found' }
$open = $source.IndexOf('{', $start)
$depth = 0
$end = -1
for ($i = $open; $i -lt $source.Length; ++$i) {
    if ($source[$i] -eq '{') { ++$depth }
    if ($source[$i] -eq '}' -and --$depth -eq 0) { $end = $i; break }
}
if ($end -lt 0) { throw 'App constructor braces are unbalanced' }
$constructor = $source.Substring($start, $end - $start + 1)
$warm = $constructor.IndexOf('GC.KeepAlive(Constants.SymbolThemeFontFamily);')
$worker = $constructor.IndexOf('_mediaInitialization = Task.Run(() => RegisterMediaExtensions());')
if ($warm -lt 0 -or $worker -lt 0 -or $warm -gt $worker) {
    throw 'Constants FontFamily must initialize on the app UI thread before background startup work'
}
Write-Output 'PASS: Constants WinRT FontFamily initializes in the App UI-thread constructor before worker startup.'
