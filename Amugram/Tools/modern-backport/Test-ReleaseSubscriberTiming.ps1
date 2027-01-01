$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Services/EventAggregator.cs') -Raw
if ($source -notmatch '(?s)#if DEBUG \|\| AMUGRAM_DIAGNOSTICS\s+var began = System.Diagnostics.Stopwatch.GetTimestamp\(\);.*?#else\s+method.Invoke\(target, new\[\] \{ message \}\);\s+#endif') {
    throw 'Release subscriber delivery must not run diagnostic timing'
}
if ($source -notmatch 'supportedHandlers.TryGetValue\(messageType, out MethodInfo method\)') {
    throw 'Subscriber type routing changed'
}
Write-Output 'Release subscriber timing guard verified.'
