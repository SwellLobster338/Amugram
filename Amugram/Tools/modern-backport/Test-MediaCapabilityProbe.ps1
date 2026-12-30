$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$source = Get-Content (Join-Path $root 'Amugram\Common\ApiInfo.cs') -Raw
$property = [regex]::Match($source, 'public static bool IsMediaSupported(?<body>[\s\S]*?)\n        public static TransitionCollection')
if (-not $property.Success) {
    throw 'ApiInfo.IsMediaSupported property is missing.'
}

foreach ($required in @(
    'if \(_isMediaSupported\.HasValue\) return _isMediaSupported\.Value;?',
    'try\s*\{\s*_isMediaSupported = NativeUtils\.IsMediaSupported\(\);',
    'catch \(Exception error\)',
    'StartupDiagnostics\.Trace\("media\.capabilityProbe\.fallback="',
    '_isMediaSupported = true;'
)) {
    if ($property.Value -notmatch $required) {
        throw "The native media capability fallback is incomplete: $required"
    }
}

'PASS: native MFStartup capability failures are contained and fall back to the supported WinRT MediaPlayer path.'
