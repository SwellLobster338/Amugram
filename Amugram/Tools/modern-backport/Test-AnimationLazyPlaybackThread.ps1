$ErrorActionPreference = 'Stop'
$source = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/Controls/AnimationView.cs')
if ($source -notmatch 'private LoopThread _thread;') { throw 'Static views must not acquire a playback thread.' }
if ($source -notmatch 'subscribe\)\s*\{[\s\S]*?if \(!UseStoryPlaybackCadence && _thread == null\)[\s\S]*?_thread = LoopThreadPool\.Animations\.Get\(\);[\s\S]*?var tickThread = UseStoryPlaybackCadence \? LoopThread\.Stories : _thread;') { throw 'Playback thread must be acquired on demand.' }
if ($source -notmatch '_subscribedTickThread = null;[\s\S]*?Tick -= OnTick;') { throw 'Playback subscriptions must be removed.' }
'Animation lazy playback thread contracts passed.'

if ($source -notmatch 'MaxReusableBufferBytes = 256 \* 1024') { throw 'Reusable buffer must be bounded.' }
if ($source -notmatch 'bufferSize > MaxReusableBufferBytes[\s\S]*?initialBuffer = new byte\[bufferSize\]') { throw 'Large initialization buffers must not be retained.' }
if ($source -notmatch 'CreateFromBytes\(device, initialBuffer,') { throw 'Bitmap must use the selected buffer.' }
'Animation initialization buffer contracts passed.'
