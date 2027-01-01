$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Controls/ProgressBarRing.cs') -Raw
if ($source -notmatch 'var shouldRotate = _ringLoaded && Value > 0 && Value < 1;') {
    throw 'Only loaded, visible-length arcs should rotate'
}
if ($source -notmatch '(?s)private void UpdateRotation\(\).*?StartAnimation\("RotationAngleInDegrees", _rotationAnimation\).*?StopAnimation\("RotationAngleInDegrees"\)') {
    throw 'Rotation must start and stop with the arc lifecycle'
}
if ($source -notmatch 'Unloaded \+= \(sender, args\) => \{ _ringLoaded = false; UpdateRotation\(\); \};' -or
    $source -notmatch '(?s)if \(_ellipse != null\).*?_ellipse.TrimEnd = \(float\)newValue;\s*UpdateRotation\(\);') {
    throw 'Unload and progress changes must update rotation'
}
Write-Output 'Progress ring rotation lifecycle source checks passed.'
