$ErrorActionPreference = 'Stop'

$sourcePath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$resolvedSource = (Resolve-Path $sourcePath).Path
$source = [IO.File]::ReadAllText($resolvedSource)

$loadedPattern = '(?s)(private void OnLoaded\(object sender, RoutedEventArgs e\)\s*\{\s*_isLoaded = true;\s*)if \(btnVoiceMessage\.IsRecording\)\s*\{\s*_elapsedTimer\.Start\(\);\s*\}\s*\s*(if \(UpdateSlowModeCountdown\(\)\))'
$loadedReplacement = '$1$2'
$unloadedPattern = '(private void OnUnloaded\(object sender, RoutedEventArgs e\)\s*\{\s*_isLoaded = false;\s*)_elapsedTimer\.Stop\(\);\s*'
$recordingPattern = 'if \(_isLoaded && btnVoiceMessage\.IsRecording\)\s*\{\s*_elapsedTimer\.Start\(\);\s*\}'

if ([regex]::Matches($source, $loadedPattern).Count -ne 1 -or
    [regex]::Matches($source, $unloadedPattern).Count -ne 1 -or
    [regex]::Matches($source, $recordingPattern).Count -ne 1) {
    throw 'Rollback stopped: ChatView no longer matches the expected elapsed-timer change.'
}

$source = [regex]::Replace($source, $loadedPattern, $loadedReplacement, 1)
$source = [regex]::Replace($source, $unloadedPattern, '$1', 1)
$source = [regex]::Replace($source, $recordingPattern, '_elapsedTimer.Start();', 1)
[IO.File]::WriteAllText($resolvedSource, $source)
Write-Output 'Rolled back ChatView elapsed timer lifecycle change.'
