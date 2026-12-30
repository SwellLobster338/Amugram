$ErrorActionPreference = 'Stop'
$source = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/Popups/StoryProfilePopup.cs') -Raw
if ($source -notmatch 'if \(result\.StoriesValue\.Any\(story => story != null\)\)\s*throw new InvalidOperationException') { throw 'Repeated story cursor must remain retryable' }
if ($source -notmatch 'End = true;') { throw 'Empty pages must terminate pagination' }
Write-Output 'PASS: story cursor progress'
