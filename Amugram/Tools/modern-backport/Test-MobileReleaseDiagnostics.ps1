#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../../Amugram')).Path
$diagnostics = Get-Content -Raw (Join-Path $root 'Common/StartupDiagnostics.cs')
$mini = Get-Content -Raw (Join-Path $root 'Views/MiniAppPage.cs')
$theme = Get-Content -Raw (Join-Path $root 'Common/Theme.cs')
$window = Get-Content -Raw (Join-Path $root 'App.xaml.cs')
foreach ($check in @(
    @{ Text=$diagnostics; Pattern='#if DEBUG \|\| AMUGRAM_DIAGNOSTICS[\s\S]*#else[\s\S]*Conditional\("DEBUG"\)[\s\S]*Conditional\("AMUGRAM_DIAGNOSTICS"\)' },
    @{ Text=$mini; Pattern='#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+private static readonly object BridgeLogLock' },
    @{ Text=$window; Pattern='#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var timer = new DispatcherTimer' },
    @{ Text=$theme; Pattern='noto\.ttf#Amugram Noto Emoji, Segoe UI' },
    @{ Text=$theme; Pattern='fluent\.ttf#Amugram Fluent Emoji, Segoe UI' }
)) {
    if ($check.Text -notmatch $check.Pattern) { throw "Missing release or font contract: $($check.Pattern)" }
}
Write-Output 'Mobile release diagnostics and font fallback contracts passed.'
