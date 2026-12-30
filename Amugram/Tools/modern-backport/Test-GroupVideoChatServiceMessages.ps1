$ErrorActionPreference = 'Stop'

$servicePath = Join-Path $PSScriptRoot '../../Amugram/Controls/Messages/MessageService.cs'
$ruPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Resources.resw'
$enPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Resources.resw'
$source = [IO.File]::ReadAllText((Resolve-Path $servicePath))
[xml]$ru = [IO.File]::ReadAllText((Resolve-Path $ruPath))
[xml]$en = [IO.File]::ReadAllText((Resolve-Path $enPath))

foreach ($case in @('MessageVideoChatStarted', 'MessageVideoChatEnded', 'MessageVideoChatScheduled')) {
    if (-not $source.Contains("case $case ")) { throw "MessageService does not render $case." }
}
if (-not $source.Contains('message.IsOutgoing') -or
    -not $source.Contains('ReplaceWithLink') -or
    -not $source.Contains('videoChatEnded.Duration') -or
    -not $source.Contains('DateTimeOffset.FromUnixTimeSeconds(videoChatScheduled.StartDate)')) {
    throw 'Group video chat service messages must identify the actor and include duration/scheduled time.'
}

$required = @('VideoChatStarted','VideoChatStartedByYou','VideoChatStartedBy','VideoChatEndedByYou','VideoChatEndedBy','VideoChatScheduled')
foreach ($name in $required) {
    if (-not ($ru.root.data | Where-Object name -eq $name) -or -not ($en.root.data | Where-Object name -eq $name)) {
        throw "Missing RU/EN string resource $name."
    }
}

Write-Output 'Group video-chat service-message source/localization contract passed.'
