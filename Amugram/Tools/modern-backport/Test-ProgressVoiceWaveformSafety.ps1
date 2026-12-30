$ErrorActionPreference = 'Stop'

$path = Join-Path $PSScriptRoot '../../Amugram/Controls/ProgressVoice.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path), [Text.Encoding]::UTF8)

$required = @(
    'private readonly object _waveformLock = new object\(\);',
    'private byte\[\] _waveform = Array\.Empty<byte>\(\);',
    'var count = Math\.Max\(0, Math\.Min\(source\.Count, 8192\)\);',
    'snapshot\[index\] = source\[index\];',
    'catch \(ArgumentException\)',
    'catch \(InvalidOperationException\)',
    'lock \(_waveformLock\)[\s\S]{0,300}_waveform = snapshot;',
    'private void RequestWaveformRebuild\(\)',
    'Dispatcher\.HasThreadAccess',
    'Dispatcher\.RunAsync\(Windows\.UI\.Core\.CoreDispatcherPriority\.Normal',
    'private void RebuildWaveform\(\)[\s\S]*?BuildWaveformGeometry\(\);[\s\S]*?catch \(ArgumentException\)',
    'var waveform = new GeometryGroup\(\);[\s\S]*?var playedWaveform = new GeometryGroup\(\);',
    'playedWaveform\.Children\.Add\(new LineGeometry',
    '_played\.Data = playedWaveform;[\s\S]*?_unplayed\.Data = waveform;',
    'double\.IsNaN\(width\)',
    'double\.IsInfinity\(width\)',
    'Math\.Min\(512, \(int\)Math\.Floor',
    'ReadSample\(byte\[\] waveform, int index\)',
    'byteIndex >= waveform\.Length',
    'private void UpdateProgressClip\(\)[\s\S]{0,500}!IsFinite\(width\) \|\| !IsFinite\(height\)',
    'var minimum = Minimum;[\s\S]{0,300}var value = Value;',
    'var range = maximum - minimum;[\s\S]{0,300}var normalized = \(value - minimum\) / range;',
    'var rect = new Rect\(0, 0, width \* progress, height\)',
    '_progressClip\.Rect = rect',
    'if \(WaveformsEqual\(_waveform, snapshot\)\) return;',
    'private static bool WaveformsEqual\(byte\[\] left, byte\[\] right\)'
)

foreach ($pattern in $required) {
    if ($source -notmatch $pattern) {
        throw "Waveform safety contract missing: $pattern"
    }
}

Write-Output 'PASS: waveform input is snapshotted, bounded and marshalled to the UI thread; invalid sizes and recycled data are guarded.'
Write-Output 'This source contract does not replace a Lumia voice-message playback check.'
