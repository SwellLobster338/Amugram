param([string]$SamplePath)

$ErrorActionPreference = 'Stop'
$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/MainPage.xaml.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $sourcePath))

function Extract-Method([string]$text, [string]$signature) {
    $start = $text.IndexOf($signature, [StringComparison]::Ordinal)
    if ($start -lt 0) { throw "Production method is missing: $signature" }
    $open = $text.IndexOf('{', $start)
    $depth = 1; $index = $open + 1
    while ($index -lt $text.Length -and $depth -gt 0) {
        if ($text[$index] -eq '{') { $depth++ }
        elseif ($text[$index] -eq '}') { $depth-- }
        $index++
    }
    if ($depth -ne 0) { throw "Production method has unbalanced braces: $signature" }
    $text.Substring($start, $index - $start)
}

$methods = @(
    'private static string ProbeStoryMp4SampleEntry(string path)',
    'private static string ProbeStoryMp4Boxes(System.IO.BinaryReader reader, long end,',
    'private static string ProbeStoryMp4SampleDescription(System.IO.BinaryReader reader,',
    'private static uint ReadStoryMp4UInt32(System.IO.BinaryReader reader)',
    'private static ulong ReadStoryMp4UInt64(System.IO.BinaryReader reader)',
    'private static string ReadStoryMp4FourCc(System.IO.BinaryReader reader)'
) | ForEach-Object { Extract-Method $source $_ }

if (-not $source.Contains('knownSoftwareVideo = IsHevcSampleEntry(storyVideoCodec);')) {
    throw 'The HEVC probe result is not used to select the immediate software fallback.'
}
if (-not $source.Contains('elapsedMs=" + codecProbeTimer.ElapsedMilliseconds')) {
    throw 'The codec probe duration is not traced.'
}

$probe = @"
using System;
using System.IO;
public static class StoryHevcSampleEntryProbe {
    $($methods -join "`n")
    public static string Run(string path) { return ProbeStoryMp4SampleEntry(path); }
}
"@
Add-Type -TypeDefinition $probe

function BigEndian32([uint32]$value) {
    return ,[byte[]]@([byte](($value -shr 24) -band 255), [byte](($value -shr 16) -band 255), [byte](($value -shr 8) -band 255), [byte]($value -band 255))
}
function Box([string]$type, [byte[]]$payload) {
    $size = [uint32](8 + $payload.Length)
    return ,[byte[]]((BigEndian32 $size) + [Text.Encoding]::ASCII.GetBytes($type) + $payload)
}
function MakeMp4([string]$codec) {
    $entry = Box $codec ([byte[]]::new(78))
    $stsdPayload = [byte[]]@((0,0,0,0) + (BigEndian32 1) + $entry)
    $stbl = Box 'stbl' (Box 'stsd' $stsdPayload)
    $minf = Box 'minf' $stbl
    $mdia = Box 'mdia' $minf
    $trak = Box 'trak' $mdia
    return ,(Box 'moov' $trak)
}

$fixtures = @(
    @{ Codec = 'hvc1'; Expected = 'hvc1' },
    @{ Codec = 'hev1'; Expected = 'hev1' },
    @{ Codec = 'avc1'; Expected = 'unknown' }
)
foreach ($fixture in $fixtures) {
    $path = Join-Path ([IO.Path]::GetTempPath()) ('amugram-story-codec-' + [Guid]::NewGuid().ToString('N') + '.mp4')
    try {
        [IO.File]::WriteAllBytes($path, (MakeMp4 $fixture.Codec))
        $actual = [StoryHevcSampleEntryProbe]::Run($path)
        if ($actual -ne $fixture.Expected) { throw "${($fixture.Codec)} sample entry returned '$actual', expected '$($fixture.Expected)'" }
    }
    finally { Remove-Item -LiteralPath $path -Force -ErrorAction SilentlyContinue }
}

if (-not [string]::IsNullOrWhiteSpace($SamplePath)) {
    $actualCodec = [StoryHevcSampleEntryProbe]::Run((Resolve-Path -LiteralPath $SamplePath).Path)
    if ($actualCodec -ne 'hvc1' -and $actualCodec -ne 'hev1') {
        throw "Expected an HEVC sample entry in '$SamplePath', got '$actualCodec'."
    }
    Write-Output "PASS: real sample entry is $actualCodec."
}

$invalidPath = Join-Path ([IO.Path]::GetTempPath()) ('amugram-story-codec-invalid-' + [Guid]::NewGuid().ToString('N') + '.mp4')
try {
    # A moov claims an oversized child box; malformed input must safely fall back.
    [IO.File]::WriteAllBytes($invalidPath, [byte[]]((BigEndian32 16) + [Text.Encoding]::ASCII.GetBytes('moov') + (BigEndian32 0x7FFFFFFF) + [Text.Encoding]::ASCII.GetBytes('trak')))
    if ([StoryHevcSampleEntryProbe]::Run($invalidPath) -ne 'unknown') { throw 'Oversized box was not rejected.' }
}
finally { Remove-Item -LiteralPath $invalidPath -Force -ErrorAction SilentlyContinue }

'PASS: bounded MP4 sample-entry probe recognizes hvc1/hev1, leaves other codecs unknown, and rejects oversized box lengths.'
