$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/Chats/ChatRecordButton.cs')
$start = $source.IndexOf('public async Task<bool> SwitchCameraCoreAsync')
$end = $source.IndexOf('private async Task InitializeVideoSegmentAsync', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'Camera switch handler missing' }
$body = $source.Substring($start, $end - $start)
$save = $body.IndexOf('var previousFile = m_file;')
$detach = $body.IndexOf('m_file = null;', $save)
$preview = $body.IndexOf('await button.StopVideoPreviewAsync(m_mediaCapture);', $detach)
$finish = $body.IndexOf('await FinishCurrentVideoSegmentAsync();', $preview)
$preserve = $body.IndexOf('if (previousFile != null) _videoSegments.Add(previousFile);', $finish)
$cleanup = $body.IndexOf('if (m_file != null) await m_file.DeleteAsync();', $preserve)
if ($save -lt 0 -or $detach -lt $save -or $preview -lt $detach -or $finish -lt $preview -or $preserve -lt $finish -or $cleanup -lt $preserve) {
    throw 'Previous camera segment must be detached and preserved before recovery cleanup'
}
if ($body.Substring($preview, $preserve - $preview) -notmatch 'finally[\s\S]*?FinishCurrentVideoSegmentAsync\(\);[\s\S]*?finally') {
    throw 'Preview and finalization failures must both preserve the previous segment'
}
Write-Output 'PASS: previous camera segment retained when finalization fails.'
