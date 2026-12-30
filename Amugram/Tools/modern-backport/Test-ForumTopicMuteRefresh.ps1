$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/ForumTopicsPage.xaml.cs') -Raw
if ($source -notmatch 'IHandle<UpdateChatNotificationSettings>' -or $source -notmatch 'Handle\(UpdateChatNotificationSettings update\)') { throw 'Forum notification updates missing.' }
if ($source -notmatch 'UseDefaultMuteFor == true && item.IsMuted != muted' -or $source -notmatch 'Topics\[i\] = item') { throw 'Inherited mute status not refreshed.' }
'Forum mute refresh contracts passed.'