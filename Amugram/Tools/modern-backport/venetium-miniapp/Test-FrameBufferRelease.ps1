$ErrorActionPreference = 'Stop'
$key = 'venetium_w10m/browser/vw_frame_sink.cc'
$file = Join-Path (Join-Path $PSScriptRoot 'overlay') $key
$source = [IO.File]::ReadAllText($file)
if ($source -notmatch '(?s)~VwSoftwareOutputDevice\(\).*?if \(the_device->device == this\)\s*\{\s*the_device->device = nullptr;[^}]*FrameBuffer::Get\(\)->Reset\(\);') { throw 'Device destruction does not release its frame.' }
if ($source -notmatch '(?s)void FrameBuffer::Reset\(\).*?std::vector<uint8_t>\(\).swap\(pixels_\);.*?width_ = 0;.*?height_ = 0;') { throw 'Reset does not release frame storage.' }
$manifest = Get-Content -Raw (Join-Path $PSScriptRoot 'manifest.json') | ConvertFrom-Json
if ((Get-FileHash $file -Algorithm SHA256).Hash -ne $manifest.$key) { throw 'Overlay hash mismatch.' }
'PASS: current output device releases software frame storage on destruction.'
