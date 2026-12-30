$ErrorActionPreference = 'Stop'
$root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$source = [IO.File]::ReadAllText((Join-Path $root 'Amugram.Native.Venetium/MiniHost.cpp'))

# The switch belongs to the Mini App launch configuration, outside the
# quota-specific cache policy, so it also applies on larger devices.
$start = $source.IndexOf('params.scale = s->scale;')
if ($start -lt 0) { throw 'Mini App launch configuration not found.' }
$end = $source.IndexOf('params.initialUrl.clear();', $start)
if ($end -lt 0) { throw 'Mini App launch configuration not found.' }
$config = $source.Substring($start, $end - $start)
$catchEnd = $config.IndexOf('catch (winrt::hresult_error const&) {}')
$switch = [regex]::Match($config, 'params\.switches\s*\+=\s*"[^"\r\n]*--hide-scrollbars(?=\s|")[^"\r\n]*"')
if ($catchEnd -lt 0 -or !$switch.Success -or $switch.Index -le $catchEnd) {
    throw 'Mini App scrollbar hiding must be applied outside the quota-specific block.'
}
if ($config -match '--(?:disable|no)-scroll(?:ing|bars)?(?:\s|")' -or
    $config -match 'overflow\s*:\s*hidden|pointer-events\s*:\s*none') {
    throw 'Scrollbar hiding must not disable scrolling or pointer interaction.'
}
Write-Output 'PASS: Mini App launch hides scrollbars without disabling scrolling.'
