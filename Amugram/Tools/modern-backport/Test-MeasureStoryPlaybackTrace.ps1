$ErrorActionPreference = 'Stop'

$script = Join-Path $PSScriptRoot 'Measure-StoryPlaybackTrace.ps1'
if (-not (Test-Path -LiteralPath $script)) { throw 'Trace analyzer script is missing.' }
$tempPath = Join-Path ([IO.Path]::GetTempPath()) ('story-trace-' + [guid]::NewGuid().ToString('N') + '.txt')
$oldCulture = [Threading.Thread]::CurrentThread.CurrentCulture
try {
    [Threading.Thread]::CurrentThread.CurrentCulture = [Globalization.CultureInfo]::GetCultureInfo('ru-RU')
    @'
2026-12-19T13:27:05.7677918Z trace=stories.viewer.video.play requested story=604
2026-12-19T13:27:05.7677918Z trace=stories.viewer.popup.open story=604 elapsedMs=117 memory=128462848/408944640 thread=5
2026-12-19T13:27:05.8000000Z trace=stories.viewer.decoder.start story=601 bytes=12000
2026-12-19T13:27:05.8100000Z trace=stories.viewer.decoder state=opened,threads=1,activeThreadType=0,width=720,height=1280
2026-12-19T13:27:05.9000000Z trace=stories.viewer.decoder.activate story=604
2026-12-19T13:27:05.9100000Z trace=stories.viewer.decoder.start story=604 bytes=24000
2026-12-19T13:27:05.9200000Z trace=stories.viewer.decoder state=opened,loadMs=29,thread_count=4,
 activeThreadType=2,width=720,height=1280
2026-12-19T13:27:06.3817358Z trace=stories.viewer.decoder.first-frame story=604 memory=158146560/408944640 thread=5
2026-12-19T13:27:07.2104087Z trace=media.stories.viewer.fps decodeFps=7.9,canvasDrawFps=
  25.5,windowMs=1019 memory=163016704/408944640 thread=5
2026-12-19T13:27:08.2299337Z trace=media.stories.viewer.fps decodeFps=8.0,canvasDrawFps=30.0,windowMs=1000 memory=159350784/408944640 thread=5
2026-12-19T13:27:09.0000000Z UnhandledException: sample failure
'@ | Set-Content -LiteralPath $tempPath -Encoding UTF8

    $result = & $script -TracePath $tempPath -StoryId 604
    if ($result.PopupEvents.Count -ne 1 -or $result.PopupEvents[0].ElapsedMs -ne 117) { throw 'Popup timing was not parsed.' }
    if ($result.FirstFrameLatenciesMs.Count -ne 1 -or $result.FirstFrameLatenciesMs[0] -ne 614) { throw 'First-frame latency was not calculated.' }
    if ($result.DecoderFps.Count -ne 2 -or [Math]::Abs($result.DecoderFps.Average - 7.95) -gt 0.001) { throw 'Decoder FPS statistics are incorrect under comma-decimal culture.' }
    if ($result.CanvasDrawFps.Count -ne 2 -or [Math]::Abs($result.CanvasDrawFps.Average - 27.75) -gt 0.001) { throw 'Canvas FPS statistics or continuation-line handling failed.' }
    if ($result.DecoderConfiguration.StoryId -ne 604 -or $result.DecoderConfiguration.ThreadCount -ne 4 -or $result.DecoderConfiguration.ActiveThreadType -ne 2) { throw 'Selected story decoder threading diagnostics were not associated or parsed.' }
    if ($result.FailureCount -ne 1) { throw 'Runtime failure marker was not detected.' }

    '2026-12-19T13:27:05Z trace=unrelated.runtime active=true' | Set-Content -LiteralPath $tempPath -Encoding UTF8
    $empty = & $script -TracePath $tempPath
    if ($empty.DecoderFps.Count -ne 0 -or $empty.CanvasDrawFps.Count -ne 0 -or $empty.FirstFrameLatenciesMs.Count -ne 0 -or $null -ne $empty.DecoderConfiguration -or $empty.FailureCount -ne 0) {
        throw 'Missing Story metrics should return empty summaries without failure.'
    }

    @'
2026-12-19T13:27:05.9000000Z trace=stories.viewer.decoder.start story=604 bytes=24000
2026-12-19T13:27:05.9100000Z trace=stories.viewer.decoder state=opened,threads=unavailable,activeThreadType=unavailable,width=720,height=1280
'@ | Set-Content -LiteralPath $tempPath -Encoding UTF8
    $unavailable = & $script -TracePath $tempPath -StoryId 604
    if ($null -eq $unavailable.DecoderConfiguration -or $null -ne $unavailable.DecoderConfiguration.ThreadCount -or $null -ne $unavailable.DecoderConfiguration.ActiveThreadType) {
        throw 'Unavailable decoder threading diagnostics should be represented as null values.'
    }
}
finally {
    [Threading.Thread]::CurrentThread.CurrentCulture = $oldCulture
    Remove-Item -LiteralPath $tempPath -Force -ErrorAction SilentlyContinue
}

'PASS: trace parser handles continuation lines, invariant decimal parsing, event timing, FPS summaries, story-scoped decoder thread diagnostics, failure markers, filtering, and absent metrics.'
