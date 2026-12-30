$ErrorActionPreference = 'Stop'

$app = Join-Path $PSScriptRoot '../../Amugram'
$viewModelPath = Join-Path $app 'ViewModels/Settings/SettingsNetworkViewModel.cs'
$converterPath = Join-Path $app 'Converters/FileTypeToStringConverter.cs'
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$converter = [IO.File]::ReadAllText((Resolve-Path $converterPath))

function Extract-Class([string]$Source, [string]$Name) {
    $signature = 'public class ' + $Name + ' : FileType'
    $start = $Source.IndexOf($signature)
    if ($start -lt 0) { throw "Missing display-only $Name type." }
    $open = $Source.IndexOf('{', $start)
    $depth = 0
    for ($i = $open; $i -lt $Source.Length; ++$i) {
        if ($Source[$i] -eq '{') { ++$depth }
        if ($Source[$i] -eq '}' -and --$depth -eq 0) {
            return $Source.Substring($start, $i - $start + 1)
        }
    }
    throw "Unbalanced source for $Name."
}

$classes = [System.Collections.Generic.List[string]]::new()
foreach ($name in @('FileTypeNotes', 'FileTypeOther', 'FileTypeTotal')) {
    $class = Extract-Class $viewModel $name
    if ($class -notmatch 'public\s+NativeObject\s+ToUnmanaged\s*\(\)') {
        throw "$name does not implement the required BaseObject.ToUnmanaged contract."
    }
    if ($class -notmatch 'throw\s+new\s+InvalidOperationException\s*\([^;]*display-only') {
        throw "$name does not block serialization of a synthetic display row."
    }
    if ($class -match 'NotImplementedException|return\s+new\s+FileType') {
        throw "$name can leak a fabricated TDLib type through serialization."
    }
    # Compile the extracted implementation directly against the interface. The
    # production FileType base comes from TDLib's WinMD and is not part of this
    # small executable harness.
    $classes.Add(($class -replace ':\s*FileType\b', ': BaseObject'))
    if ($viewModel -notmatch ('new\s+NetworkStatisticsEntryFile\s*\(\s*new\s+' + [regex]::Escape($name))) {
        throw "$name is no longer used as a synthetic statistics display row."
    }
    if ($converter -notmatch ('case\s+' + [regex]::Escape($name) + '\s+')) {
        throw "$name has no display label mapping."
    }
}

if ($viewModel -notmatch 'new\s+GetNetworkStatistics\s*\(\s*false\s*\)') {
    throw 'The network statistics view no longer reads the TDLib statistics response.'
}
if ($viewModel -notmatch 'new\s+ResetNetworkStatistics\s*\(\s*\)') {
    throw 'The reset command no longer uses the supported statistics reset API.'
}
if ($viewModel -match 'ProtoService\.Send(?:Async)?\s*\([^;]*(?:FileTypeNotes|FileTypeOther|FileTypeTotal)') {
    throw 'A synthetic display-only file type is being passed to TDLib.'
}

$stubs = @'
using System;
public sealed class NativeObject { }
public interface BaseObject { NativeObject ToUnmanaged(); }
'@
$checks = @'
public static class SyntheticFileTypeProbe {
    private static void Check(bool condition, string message) { if (!condition) throw new System.Exception(message); }
    private static void MustBlock(BaseObject type) {
        try { type.ToUnmanaged(); throw new System.Exception("Synthetic row unexpectedly became a TDLib object."); }
        catch (System.InvalidOperationException ex) {
            Check(ex.Message.Contains("display-only"), "Serialization guard did not explain that the row is UI-only.");
        }
    }
    public static void Run() {
        MustBlock(new FileTypeNotes());
        MustBlock(new FileTypeOther());
        MustBlock(new FileTypeTotal());
    }
}
'@
Add-Type -TypeDefinition ($stubs + ($classes -join "`n") + $checks)
[SyntheticFileTypeProbe]::Run()

'PASS: synthetic Notes/Other/Total rows implement BaseObject.ToUnmanaged but explicitly reject serialization, keep converter labels, and are not passed into TDLib requests.'
