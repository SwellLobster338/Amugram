$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.Translation.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))

if ($source -notmatch 'ModernTranslationActiveInterval\s*=\s*TimeSpan\.FromSeconds\(2\)' -or
    $source -notmatch 'ModernTranslationIdleInterval\s*=\s*TimeSpan\.FromSeconds\(15\)') {
    throw 'Expected a fast active interval and a slower idle interval.'
}

if ($source -notmatch 'if\s*\(_modernTranslationBusy\)\s*\{\s*SetModernTranslationPolling\(false\);\s*return;\s*\}') {
    throw 'Busy translation requests must reduce idle polling.'
}
if ($source -notmatch 'DateTimeOffset\.UtcNow\s*<\s*_modernTranslationRetry\)\s*\{\s*SetModernTranslationPolling\(false\);\s*return;\s*\}') {
    throw 'Retry backoff must reduce idle polling.'
}
if ($source -notmatch 'if\s*\(message\s*==\s*null\)\s*\{\s*SetModernTranslationPolling\(false\);\s*return;\s*\}') {
    throw 'An empty translation queue must reduce idle polling.'
}
if ($source -notmatch 'SetModernTranslationPolling\(true\);\s*_modernTranslationBusy\s*=\s*true;') {
    throw 'Polling must return to the active cadence when a message is ready.'
}
if ($source -notmatch 'finally\s*\{\s*_modernTranslationBusy\s*=\s*false;\s*SetModernTranslationPolling\(true\);\s*\}') {
    throw 'Completing an in-flight translation must restore the active cadence when its timer still exists.'
}
if ($source -notmatch 'active\s*\?\s*ModernTranslationActiveInterval\s*:\s*ModernTranslationIdleInterval') {
    throw 'Polling interval selection does not match the active/idle state.'
}
if ($source -notmatch '_modernTranslationTimer\?\.Stop\(\);\s*_modernTranslationTimer\s*=\s*null;') {
    throw 'Existing unload/disable timer shutdown must remain intact.'
}

Write-Output 'PASS: chat translation polling slows during empty, busy, and retry-backoff periods.'
