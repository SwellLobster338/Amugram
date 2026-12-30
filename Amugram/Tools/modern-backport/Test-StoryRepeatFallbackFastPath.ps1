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

$isKnown = Extract-Method $source 'private static bool IsKnownStorySoftwareVideo(string path)'
$remember = Extract-Method $source 'private static void RememberStorySoftwareVideo(string path)'
$openStart = $source.IndexOf('var knownSoftwareVideo = isVideo && IsKnownStorySoftwareVideo(file.Local.Path);', [StringComparison]::Ordinal)
if ($openStart -lt 0) { throw 'Story open does not look up the known software-video cache.' }
$nativeSet = $source.IndexOf('if (!knownSoftwareVideo)', $openStart, [StringComparison]::Ordinal)
$sourceSet = $source.IndexOf('nextPlayer.Source = MediaSource.CreateFromUri(UriEx.GetLocal(file.Local.Path));', $openStart, [StringComparison]::Ordinal)
$fallbackCall = $source.IndexOf('knownSoftwareVideo);', $sourceSet, [StringComparison]::Ordinal)
if ($openStart -lt 0 -or $nativeSet -lt $openStart -or $sourceSet -lt $nativeSet -or $fallbackCall -lt $sourceSet) {
    throw 'Known failed videos must skip MediaPlayer source assignment and tell the fallback to use its immediate path.'
}
$fallback = Extract-Method $source 'private async void ShowStoryVideoFallbackIfNoFramesAsync('
if (-not $fallback.Contains('while (!knownSoftwareVideo && waitedMilliseconds < maximumWaitMilliseconds)')) {
    throw 'Cached failed videos still wait through the MediaPlayer readiness loop.'
}
if (-not $fallback.Contains('RememberStorySoftwareVideo(videoPath);')) {
    throw 'A confirmed MediaOpened/no-dimensions failure is not remembered for repeat opens.'
}
if (-not $fallback.Contains('softwarePlayer.FirstFrameRendered +=') -or -not $fallback.Contains('thumbnail.Visibility = Visibility.Collapsed;')) {
    throw 'The fast path must retain the poster until the software decoder renders its first frame.'
}

$probe = @"
using System;
using System.Collections.Generic;
using System.IO;
public static class StoryFallbackCacheProbe {
 private static readonly object _knownStorySoftwareVideosLock = new object();
 private static readonly HashSet<string> _knownStorySoftwareVideos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 $isKnown
 $remember
 public static void Run(string path) {
  if (IsKnownStorySoftwareVideo(path)) throw new Exception("unseen file marked");
  RememberStorySoftwareVideo(path);
  if (!IsKnownStorySoftwareVideo(path)) throw new Exception("confirmed failure was not cached");
  File.AppendAllText(path, "changed");
  if (IsKnownStorySoftwareVideo(path)) throw new Exception("changed file reused stale decoder result");
  RememberStorySoftwareVideo(null);
 }
}
"@
Add-Type -TypeDefinition $probe
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('amugram-story-fallback-' + [Guid]::NewGuid().ToString('N') + '.mp4')
try {
    [IO.File]::WriteAllBytes($fixture, [byte[]](1, 2, 3, 4))
    [StoryFallbackCacheProbe]::Run($fixture)
}
finally { Remove-Item -LiteralPath $fixture -Force -ErrorAction SilentlyContinue }

'PASS: repeat opens bypass the already-failed platform decoder; cache is file-version keyed and the poster remains until the first software frame.'
