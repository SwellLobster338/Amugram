$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path "$PSScriptRoot\..\..\..").Path
$source = [IO.File]::ReadAllText("$repoRoot\Amugram\Amugram\Services\ProtoService.cs")

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Missing production method: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $text.Length; $i++) {
        if ($text[$i] -eq '{') { $depth++ }
        elseif ($text[$i] -eq '}') {
            $depth--
            if ($depth -eq 0) { return $text.Substring($start, $i - $start + 1) }
        }
    }
    throw "Unclosed production method: $signature"
}

$initializeCore = Extract-Method $source 'private void InitializeCore(bool online)'
$parameters = Extract-Method $source 'private void InitializeTdlibParameters()'
$options = Extract-Method $source 'private void InitializeClientOptions()'
$processResult = Extract-Method $source 'private void ProcessResult(BaseObject update)'

if ($initializeCore -match 'new SetOption\(' -or $initializeCore -match 'new GetApplicationConfig\(') {
    throw 'Regular TDLib startup requests remain in InitializeCore before parameter acceptance.'
}
if ($initializeCore -match 'Interlocked\.Increment\(ref _tdlibParametersGeneration\);\s*InitializeTdlibParameters\(\);') {
    throw 'SetTdlibParameters must not be sent unconditionally after client creation.'
}
if ($processResult -notmatch 'case AuthorizationStateWaitTdlibParameters[\s\S]*?InitializeTdlibParameters\(\);') {
    throw 'WaitTdlibParameters must trigger SetTdlibParameters.'
}
if ($processResult -notmatch '_tdlibParametersClientReady[\s\S]*?_tdlibParametersPending[\s\S]*?_tdlibParametersStarted') {
    throw 'The state handler must defer an early authorization update and prevent duplicate parameter requests.'
}
if ($initializeCore -notmatch '_tdlibParametersPending[\s\S]*?_tdlibParametersStarted[\s\S]*?InitializeTdlibParameters\(\);') {
    throw 'An early WaitTdlibParameters update must be released once client and storage paths are ready.'
}
if ($options -notmatch 'new SetOption\(' -or $options -notmatch 'new GetApplicationConfig\(') {
    throw 'Post-initialization options/config requests are missing from InitializeClientOptions.'
}
if ($parameters -notmatch 'if \(result is Error error\)[\s\S]*?else\s*\{[\s\S]*?InitializeClientOptions\(\);') {
    throw 'Client options must start only in the successful SetTdlibParameters callback branch.'
}
if ($parameters -notmatch 'TDLibStartupError_\{_session\}.*pending' -or
    $parameters -notmatch 'TDLibStartupError_\{_session\}.*message') {
    throw 'Initialization pending and error state must remain observable to sign-in UX.'
}

Write-Output 'PASS: WaitTdlibParameters drives a single SetTdlibParameters request; regular options/config wait for Ok, and early state updates are deferred safely.'
