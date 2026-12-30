$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$source = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp'))
$start = $source.IndexOf('void OnWeb(')
$end = $source.IndexOf('winrt::Windows::UI::Core::CoreDispatcher uiDispatcher{nullptr}', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Bridge callback missing.' }
$callback = $source.Substring($start, $end - $start)
$filter = $callback.IndexOf('web_app_trigger_haptic_feedback')
$widen = $callback.IndexOf('engine::Widen(origin)')
$dispatch = $callback.IndexOf('uiDispatcher.RunAsync')
if ($filter -lt 0 -or $widen -le $filter -or $dispatch -le $widen -or
    !$callback.Contains('now - previous < 250') -or !$callback.Contains('compare_exchange_strong')) {
    throw 'Haptic events must be coalesced before allocating and dispatching.'
}
'PASS: redundant haptics are filtered before UI dispatch.'
