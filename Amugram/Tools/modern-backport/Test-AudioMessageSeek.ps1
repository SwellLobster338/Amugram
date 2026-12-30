$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/Content'
$xaml = Get-Content (Join-Path $root 'AudioContent.xaml') -Raw
$code = Get-Content (Join-Path $root 'AudioContent.xaml.cs') -Raw
foreach ($pattern in @('x:Name="SeekSlider"', 'ValueChanged="SeekSlider_ValueChanged"', 'Visibility="Collapsed"')) {
    if (-not $xaml.Contains($pattern)) { throw "Missing XAML contract: $pattern" }
}
foreach ($pattern in @('_updatingSeek', 'Equals(message, message.PlaybackService.CurrentItem)', 'SetPosition(TimeSpan.FromSeconds', 'Math.Min(duration, value)', 'SeekSlider.Visibility = Visibility.Collapsed', 'if (_updatingSeek) return;', 'if (_pointerSeeking)', 'FormatTime(TimeSpan.FromSeconds(e.NewValue))', 'AutomationProperties.SetName(SeekSlider, Title.Text)', 'CommitSeek(SeekSlider.Value)', 'SeekPointerCanceled', '_seekPointerId != e.Pointer.PointerId')) {
    if (-not $code.Contains($pattern)) { throw "Missing playback contract: $pattern" }
}
'Audio message seek source contracts passed.'
