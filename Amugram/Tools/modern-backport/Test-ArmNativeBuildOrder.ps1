param([string]$Wrapper = (Join-Path $PSScriptRoot 'Build-AmugramArmRelease.ps1'))
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText($Wrapper)
$tokens = $null
$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseInput($source, [ref]$tokens, [ref]$errors)
if ($errors.Count) { throw ($errors | Out-String) }
$native = $source.IndexOf('& $msbuild @nativeArgs')
$managed = $source.IndexOf('& $msbuild @buildArgs')
$restore = $source.IndexOf('finally {', $managed)
if ($native -lt 0 -or $managed -le $native -or $restore -le $managed) { throw 'Native build must precede managed packaging inside the protected build.' }
foreach ($required in @(
    "'/t:Build'", "'/p:Configuration=Release'", "'/p:Platform=ARM'",
    'Amugram\Amugram.Native\Amugram.Native.vcxproj',
    'Amugram\Amugram.Native\VideoAnimation.cpp',
    'Amugram\ARM\Release\Amugram.Native\Unigram.Native.dll',
    'ARM Unigram.Native build failed.',
    'Unigram.Native.dll is older than VideoAnimation.cpp',
    'if (!$UsePrebuiltNative)',
    'Prebuilt native inputs are reserved for the validated Store CI pipeline.'
)) {
    if (!$source.Contains($required)) { throw "Missing native build safeguard: $required" }
}
Write-Output 'PASS: ARM native incremental build precedes managed packaging; output and freshness guards present.'
