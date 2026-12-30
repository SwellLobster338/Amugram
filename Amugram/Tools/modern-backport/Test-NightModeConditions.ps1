$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Services/Settings/AppearanceSettings.cs'
$productionSource = [IO.File]::ReadAllText((Resolve-Path $sourcePath).Path)
$signature = 'public bool? CheckNightModeConditions()'
$start = $productionSource.IndexOf($signature, [StringComparison]::Ordinal)
if ($start -lt 0) {
    throw "Could not find production method: $signature"
}

$open = $productionSource.IndexOf('{', $start)
if ($open -lt 0) {
    throw 'Could not find the production method body.'
}

$depth = 1
$end = $open + 1
while ($depth -gt 0 -and $end -lt $productionSource.Length) {
    if ($productionSource[$end] -eq '{') { $depth++ }
    if ($productionSource[$end] -eq '}') { $depth-- }
    $end++
}
if ($depth -ne 0) {
    throw 'The production method body has unmatched braces.'
}
$method = $productionSource.Substring($start, $end - $start)

$conversionSignature = 'internal static float ConvertIlluminanceToBrightness(float lux)'
$conversionStart = $productionSource.IndexOf($conversionSignature, [StringComparison]::Ordinal)
if ($conversionStart -lt 0) {
    throw "Could not find production method: $conversionSignature"
}
$conversionOpen = $productionSource.IndexOf('{', $conversionStart)
$conversionDepth = 1
$conversionEnd = $conversionOpen + 1
while ($conversionDepth -gt 0 -and $conversionEnd -lt $productionSource.Length) {
    if ($productionSource[$conversionEnd] -eq '{') { $conversionDepth++ }
    if ($productionSource[$conversionEnd] -eq '}') { $conversionDepth-- }
    $conversionEnd++
}
if ($conversionDepth -ne 0) {
    throw 'The production brightness conversion method has unmatched braces.'
}
$conversionMethod = $productionSource.Substring($conversionStart, $conversionEnd - $conversionStart)

$automaticSignature = 'internal static bool ShouldUseAutomaticNightMode(bool? currentNight, float brightness, float threshold)'
$automaticStart = $productionSource.IndexOf($automaticSignature, [StringComparison]::Ordinal)
if ($automaticStart -lt 0) {
    throw "Could not find production method: $automaticSignature"
}
$automaticOpen = $productionSource.IndexOf('{', $automaticStart)
$automaticDepth = 1
$automaticEnd = $automaticOpen + 1
while ($automaticDepth -gt 0 -and $automaticEnd -lt $productionSource.Length) {
    if ($productionSource[$automaticEnd] -eq '{') { $automaticDepth++ }
    if ($productionSource[$automaticEnd] -eq '}') { $automaticDepth-- }
    $automaticEnd++
}
if ($automaticDepth -ne 0) {
    throw 'The production automatic mode method has unmatched braces.'
}
$automaticMethod = $productionSource.Substring($automaticStart, $automaticEnd - $automaticStart)

$fixture = @'
using System;
using Amugram.Common;
using Telegram.Td.Api;
using Windows.UI.Xaml;

namespace Windows.UI.Xaml
{
    public enum ElementTheme { Default, Light, Dark }
}

namespace Telegram.Td.Api
{
    public sealed class Location
    {
        public double Latitude { get; set; }
        public double Longitude { get; set; }
    }
}

namespace Amugram.Common
{
    public static class SunDate
    {
        // Production order is [sunrise minutes, sunset minutes].
        public static int[] CalculateSunriseSunset(double latitude, double longitude)
        {
            return new[] { 8 * 60, 20 * 60 };
        }
    }
}

namespace Amugram.Services.Settings
{
    public enum NightMode { Disabled, Scheduled, Automatic }

    public sealed class NightModeFixture
    {
        public NightMode NightMode { get; set; }
        public ElementTheme RequestedTheme { get; set; }
        public bool IsLocationBased { get; set; }
        public Location Location { get; set; }
        public TimeSpan From { get; set; }
        public TimeSpan To { get; set; }
        public float Threshold { get; set; }
        public float? _ambientBrightness { get; set; }
        private const float AutomaticNightHysteresis = 0.03f;

        /*PRODUCTION_METHOD*/
        /*PRODUCTION_CONVERTER*/
        /*PRODUCTION_AUTOMATIC*/
    }
}

public static class Program
{
    private static void Expect(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static bool IsInsideCrossMidnight(TimeSpan now, TimeSpan start, TimeSpan end)
    {
        return now >= start || now <= end;
    }

    public static void Main()
    {
        var fixture = new Amugram.Services.Settings.NightModeFixture
        {
            NightMode = Amugram.Services.Settings.NightMode.Scheduled,
            RequestedTheme = ElementTheme.Light,
            Location = new Location { Latitude = 55.75, Longitude = 37.61 }
        };

        // A regular interval around the current local time must include it.
        var now = DateTime.Now.TimeOfDay;
        fixture.IsLocationBased = false;
        fixture.From = now > TimeSpan.FromMinutes(15)
            ? now.Subtract(TimeSpan.FromMinutes(15))
            : TimeSpan.Zero;
        var lastSafeEnd = TimeSpan.FromDays(1).Subtract(TimeSpan.FromMinutes(15));
        fixture.To = now < lastSafeEnd
            ? now.Add(TimeSpan.FromMinutes(15))
            : TimeSpan.FromDays(1).Subtract(TimeSpan.FromTicks(1));
        Expect(fixture.CheckNightModeConditions() == true, "Scheduled interval should include the current time.");

        // Pick a distant, non-crossing interval so the current time is outside it.
        now = DateTime.Now.TimeOfDay;
        if (now < TimeSpan.FromHours(3))
        {
            fixture.From = TimeSpan.FromHours(12);
            fixture.To = TimeSpan.FromHours(13);
        }
        else
        {
            fixture.From = TimeSpan.Zero;
            fixture.To = TimeSpan.FromHours(1);
        }
        Expect(fixture.CheckNightModeConditions() == false, "Scheduled interval should exclude the current time.");

        // The schedule crosses midnight; compare against the expected result for now.
        fixture.From = TimeSpan.FromHours(20);
        fixture.To = TimeSpan.FromHours(8);
        now = DateTime.Now.TimeOfDay;
        Expect(
            fixture.CheckNightModeConditions() == IsInsideCrossMidnight(now, fixture.From, fixture.To),
            "Manual cross-midnight schedule does not match the current time.");

        // Verify the location branch is preserved and uses sunset as start, sunrise as end.
        fixture.IsLocationBased = true;
        now = DateTime.Now.TimeOfDay;
        Expect(
            fixture.CheckNightModeConditions() == IsInsideCrossMidnight(now, TimeSpan.FromHours(20), TimeSpan.FromHours(8)),
            "Location-based sunset/sunrise schedule does not match the current time.");

        fixture.NightMode = Amugram.Services.Settings.NightMode.Disabled;
        Expect(!fixture.CheckNightModeConditions().HasValue, "Disabled mode should not return a scheduled condition.");

        fixture.NightMode = Amugram.Services.Settings.NightMode.Automatic;
        fixture.RequestedTheme = ElementTheme.Light;
        fixture.Threshold = 0.25f;
        fixture._ambientBrightness = 0.2f;
        Expect(fixture.CheckNightModeConditions() == true, "Automatic mode should enable night theme below its threshold.");
        fixture.Threshold = 0.15f;
        Expect(fixture.CheckNightModeConditions() == false, "Automatic mode should remain light above its threshold.");
        fixture.RequestedTheme = ElementTheme.Dark;
        Expect(!fixture.CheckNightModeConditions().HasValue, "Automatic ambient switching must not override a dark preference.");

        Expect(Math.Abs(Amugram.Services.Settings.NightModeFixture.ConvertIlluminanceToBrightness(1.0f) - 0.28f) < 0.001f, "One lux should map to the legacy 28% brightness scale.");
        Expect(Math.Abs(Amugram.Services.Settings.NightModeFixture.ConvertIlluminanceToBrightness(100.0f) - 0.73f) < 0.001f, "One hundred lux should map to 73% brightness.");
        Expect(Math.Abs(Amugram.Services.Settings.NightModeFixture.ConvertIlluminanceToBrightness(501.0f) - 1.0f) < 0.001f, "Bright ambient light must clamp to 100%.");
        Expect(Amugram.Services.Settings.NightModeFixture.ConvertIlluminanceToBrightness(float.NaN) >= 0.0f, "Invalid sensor readings must be sanitized.");

        Func<bool?, float, float, bool> resolveNight = Amugram.Services.Settings.NightModeFixture.ShouldUseAutomaticNightMode;
        Expect(resolveNight(false, 0.24f, 0.25f), "Automatic mode must enter night below the configured threshold.");
        Expect(!resolveNight(false, 0.26f, 0.25f), "Automatic mode must not enter night above the configured threshold.");
        Expect(resolveNight(true, 0.27f, 0.25f), "Small sensor noise above the threshold must retain night mode.");
        Expect(!resolveNight(true, 0.29f, 0.25f), "Automatic mode must return to light after crossing the hysteresis band.");
        Expect(!resolveNight(true, 1.0f, 1.0f), "The bright end of the sensor range must always release night mode.");

        Console.WriteLine("PASS: production methods compile as C# 7.3; schedule/location windows, automatic hysteresis transitions and sensor brightness mapping behave as expected.");
    }
}
'@
$fixture = $fixture.Replace('/*PRODUCTION_METHOD*/', $method)
$fixture = $fixture.Replace('/*PRODUCTION_CONVERTER*/', $conversionMethod)
$fixture = $fixture.Replace('/*PRODUCTION_AUTOMATIC*/', $automaticMethod)

$dotnetPath = (Get-Command dotnet -ErrorAction Stop).Source
$dotnetRoot = Split-Path $dotnetPath -Parent
$sdkLine = @(& $dotnetPath --list-sdks | Select-Object -Last 1)
if ($LASTEXITCODE -ne 0 -or $sdkLine.Count -eq 0) {
    throw 'A .NET SDK is required to compile the C# 7.3 fixture.'
}
$sdkVersion = ($sdkLine[0] -split '\s+')[0]
$compilerPath = Join-Path $dotnetRoot "sdk\$sdkVersion\Roslyn\bincore\csc.dll"
if (-not (Test-Path -LiteralPath $compilerPath)) {
    throw "C# compiler not found: $compilerPath"
}

$runtimeLine = @(& $dotnetPath --list-runtimes | Where-Object { $_ -match '^Microsoft\.NETCore\.App\s+' } | Select-Object -Last 1)
if ($LASTEXITCODE -ne 0 -or $runtimeLine.Count -eq 0) {
    throw 'A .NET runtime is required to execute the C# 7.3 fixture.'
}
if ($runtimeLine[0] -notmatch '^Microsoft\.NETCore\.App\s+([0-9]+\.[0-9]+\.[0-9]+)\s+') {
    throw "Could not parse installed .NET runtime: $($runtimeLine[0])"
}
$runtimeVersion = [Version]$Matches[1]
$frameworkRefPath = Join-Path $dotnetRoot "packs\Microsoft.NETCore.App.Ref\$runtimeVersion\ref\net$($runtimeVersion.Major).$($runtimeVersion.Minor)"
if (-not (Test-Path -LiteralPath $frameworkRefPath)) {
    throw "Reference assemblies not found: $frameworkRefPath"
}
$references = @(Get-ChildItem -LiteralPath $frameworkRefPath -Filter '*.dll' | ForEach-Object { $_.FullName })
if ($references.Count -eq 0) {
    throw "No framework reference assemblies found: $frameworkRefPath"
}

$tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
$tempDirectory = Join-Path $tempRoot ('amugram-nightmode-' + [Guid]::NewGuid().ToString('N'))
if (Test-Path -LiteralPath $tempDirectory) {
    throw "Temporary test path already exists: $tempDirectory"
}
[void][IO.Directory]::CreateDirectory($tempDirectory)
$resolvedTempDirectory = [IO.Path]::GetFullPath($tempDirectory)
if (-not $resolvedTempDirectory.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to use a temporary path outside the temp directory: $resolvedTempDirectory"
}

try {
    $fixturePath = Join-Path $resolvedTempDirectory 'NightModeFixture.cs'
    $assemblyPath = Join-Path $resolvedTempDirectory 'NightModeFixture.dll'
    $runtimeConfigPath = Join-Path $resolvedTempDirectory 'NightModeFixture.runtimeconfig.json'
    [IO.File]::WriteAllText($fixturePath, $fixture, (New-Object Text.UTF8Encoding($false)))
    $runtimeConfig = @"
{
  "runtimeOptions": {
    "tfm": "net$($runtimeVersion.Major).$($runtimeVersion.Minor)",
    "framework": {
      "name": "Microsoft.NETCore.App",
      "version": "$runtimeVersion"
    }
  }
}
"@
    [IO.File]::WriteAllText($runtimeConfigPath, $runtimeConfig, (New-Object Text.UTF8Encoding($false)))

    $referenceArgument = '/reference:' + ($references -join ';')
    $compilerArguments = @(
        $compilerPath,
        '/nologo',
        '/noconfig',
        '/nostdlib',
        '/langversion:7.3',
        '/target:exe',
        "/out:$assemblyPath",
        $referenceArgument,
        $fixturePath
    )
    & $dotnetPath @compilerArguments
    if ($LASTEXITCODE -ne 0) {
        throw "C# 7.3 fixture compilation failed with exit code $LASTEXITCODE."
    }

    & $dotnetPath $assemblyPath
    if ($LASTEXITCODE -ne 0) {
        throw "Night-mode fixture failed with exit code $LASTEXITCODE."
    }
}
finally {
    if (Test-Path -LiteralPath $resolvedTempDirectory) {
        Remove-Item -LiteralPath $resolvedTempDirectory -Recurse -Force
    }
}
