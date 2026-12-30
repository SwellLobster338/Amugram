$ErrorActionPreference = 'Stop'
$path = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/TopicHistoryPopup.cs'
$source = [IO.File]::ReadAllText((Resolve-Path $path))
$interface = ', IHandle<UpdateMessageInteractionInfo>'
if (-not $source.Contains($interface) -or $source -notmatch 'public void Handle\(UpdateMessageInteractionInfo update\)' -or $source -notmatch 'private async void UpdateHistoryIf\(System\.Func<bool> change\)') {
    throw 'Expected live-reaction feature not found; source was not modified.'
}
$handlerStart = $source.IndexOf('        public void Handle(UpdateMessageInteractionInfo update)')
$handlerEnd = $source.IndexOf('        public void Handle(UpdateDeleteMessages update)', $handlerStart)
if ($handlerStart -lt 0 -or $handlerEnd -lt 0) { throw 'Handler boundary missing; source was not modified.' }
$source = $source.Remove($handlerStart, $handlerEnd - $handlerStart)
$source = $source.Replace($interface, '')
$helperStart = $source.IndexOf('        private async void UpdateHistoryIf(System.Func<bool> change)')
if ($helperStart -lt 0) { throw 'UpdateHistoryIf helper not found; source was not modified.' }
$helperEnd = $source.IndexOf('        public void Handle(UpdateNewMessage update)', $helperStart)
if ($helperEnd -lt 0) { throw 'UpdateHistoryIf boundary missing; source was not modified.' }
$source = $source.Remove($helperStart, $helperEnd - $helperStart)
if ($source -match 'IHandle<UpdateMessageInteractionInfo>|Handle\(UpdateMessageInteractionInfo|UpdateHistoryIf' -or
    $source -notmatch 'public void Handle\(UpdateDeleteMessages update\)') {
    throw 'Rollback postcondition failed; no write performed.'
}
[IO.File]::WriteAllText((Resolve-Path $path), $source, [Text.UTF8Encoding]::new($true))
'Live interaction updates and their conditional UI helper rolled back; static reaction summaries and previous Topic History features remain.'