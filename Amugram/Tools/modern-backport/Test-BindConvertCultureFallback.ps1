$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$source = Get-Content (Join-Path $root 'Amugram\Converters\BindConvert.cs') -Raw

if ($source -notmatch 'private static volatile BindConvert _current;[\s\S]*?lock \(CurrentLock\)[\s\S]*?new BindConvert\(\)') {
    throw 'BindConvert.Current must publish a single instance safely across UI and background startup.'
}

$constructor = [regex]::Match($source, 'private BindConvert\(\)(?<body>[\s\S]*?)\n        }')
if (-not $constructor.Success) {
    throw 'BindConvert constructor is missing.'
}
if ($constructor.Value -match 'NativeUtils\.GetCurrentCulture|GlobalizationPreferences\.(Languages|Calendars|Clocks|HomeGeographicRegion)') {
    throw 'BindConvert must not use optional native or profile globalization APIs during MainViewModel resolution.'
}

$patterns = @(
    'shortdate', 'shorttime', 'longdate', 'longtime', 'month\.full',
    'month\.abbreviated day', 'month\.full year', 'day month\.full',
    'day month\.full year', 'month\.abbreviated year', 'day month\.abbreviated year'
)
foreach ($pattern in $patterns) {
    if ($constructor.Value -notmatch "new DateTimeFormatter\(`"$pattern`"\)") {
        throw "BindConvert must use the system-locale formatter overload for '$pattern'."
    }
}

'PASS: BindConvert uses one thread-safe instance and system-locale formatter constructors without native culture lookup during startup.'
