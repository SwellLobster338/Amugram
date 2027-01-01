$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$app = Get-Content -LiteralPath (Join-Path $root 'Amugram/App.xaml.cs') -Raw
$theme = Get-Content -LiteralPath (Join-Path $root 'Amugram/Common/Theme.cs') -Raw

# Evaluate only the symbols involved in the Mini Apps lifecycle guards.
function Get-ReleaseSource([string]$source) {
    $active = $true
    $stack = [Collections.Generic.Stack[bool]]::new()
    $result = [Text.StringBuilder]::new()
    foreach ($line in ($source -split "`n")) {
        $trim = $line.Trim()
        if ($trim -match '^#if\s+(.+)$') {
            $stack.Push($active)
            $condition = $Matches[1]
            if ($condition -eq 'VENETIUM_MINIAPP') { $enabled = $true }
            elseif ($condition -eq 'VENETIUM_MINIAPP && (DEBUG || AMUGRAM_DIAGNOSTICS)' -or
                    $condition -eq 'DEBUG || AMUGRAM_DIAGNOSTICS' -or $condition -eq 'DEBUG') { $enabled = $false }
            elseif ($condition -eq '!DEBUG') { $enabled = $true }
            else { $enabled = $true }
            $active = $active -and $enabled
        } elseif ($trim -eq '#else') {
            if (!$stack.Count) { throw 'Unbalanced conditional' }
            $active = $stack.Peek() -and !$active
        } elseif ($trim -eq '#endif') {
            $active = $stack.Pop()
        } elseif ($active) {
            [void]$result.AppendLine($line)
        }
    }
    if ($stack.Count) { throw 'Unbalanced conditional' }
    $result.ToString()
}
$release = Get-ReleaseSource $app
if ($release -match 'MarkMiniLifecycle|MiniAppAppLifecycle\.txt|CoreApplication\.Suspending \+=|CoreApplication\.EnteredBackground \+=') {
    throw 'Release must omit lifecycle diagnostic writes and subscriptions.'
}
foreach ($required in @('Application\.Current\.Exit\(\)', 'SetApplicationSuspended\(true\)', 'SetApplicationSuspended\(false\)')) {
    if ($release -notmatch $required) { throw "Missing functional lifecycle operation: $required" }
}
if ($theme -notmatch '(?s)InitializeForStartupAsync\(\).*?await Task\.Run\(\(\) => ReadCustomPalette\(path, flags\)\);\s*await ApplyPaletteForStartupAsync\(values, false\);') {
    throw 'Custom theme startup must parse on a worker and apply on the dispatcher.'
}
if ($theme -notmatch '(?s)private static Dictionary<string, Color> ReadCustomPalette\(.*?File\.ReadAllLines\(path\);') {
    throw 'Custom theme parser must remain independent of live XAML resources.'
}
Write-Output 'PASS: release lifecycle diagnostics gated, lifecycle operations retained, custom theme startup parsing deferred.'
