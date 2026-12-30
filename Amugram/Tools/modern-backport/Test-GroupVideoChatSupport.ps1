$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$chatXaml = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'Views/ChatView.xaml')))
$chatCode = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'Views/ChatView.xaml.cs')))
$dialogCode = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'ViewModels/DialogViewModel.cs')))
$callCode = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'Services/CallsService.cs')))
$serviceCode = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'Controls/Messages/MessageService.cs')))
$messageCode = [IO.File]::ReadAllText((Resolve-Path (Join-Path $root 'ViewModels/MessageViewModel.cs')))

if ($chatXaml -notmatch 'x:Name="GroupCallJoinButton"[^>]*Click="GroupCall_Click"' -or
    $chatCode -notmatch 'private async void GroupCall_Click[\s\S]*?await ViewModel\.JoinGroupCallAsync\(\);') {
    throw 'The group chat needs an explicit join action wired to the active chat group call.'
}
if ($dialogCode -notmatch 'public async Task JoinGroupCallAsync\(\)[\s\S]*?await _voipService\.JoinGroupCallAsync\(chat\);' -or
    $callCode -notmatch 'new JoinVideoChat\(') {
    throw 'The join action must resolve the chat video-chat ID and reach TDLib JoinVideoChat.'
}
if ($dialogCode -notmatch 'public async Task<int> CreateGroupVoiceChatAsync\(\)[\s\S]*?new CreateVideoChat\(chat\.Id, string\.Empty, 0, false\)[\s\S]*?as GroupCallId[\s\S]*?new GetChat\(chat\.Id\)[\s\S]*?JoinGroupCallAsync\(updatedChat\)' -or
    $dialogCode -notmatch '_isCreatingGroupVoiceChat' -or
    $chatCode -notmatch 'var canStart = chat != null[\s\S]*?chat\.Type is ChatTypeBasicGroup[\s\S]*?GroupCall\.Visibility = ViewModel\.Type == DialogType\.History && \(active \|\| canStart\)' -or
    $chatCode -notmatch 'CreateGroupVoiceChatAsync\(\)') {
    throw 'Eligible group chats need a create-voice-chat action that refreshes the TDLib chat and joins the created group call.'
}
$ruAdditionalPath = Join-Path $PSScriptRoot '../../Amugram/Strings/ru/Additional.resw'
$enAdditionalPath = Join-Path $PSScriptRoot '../../Amugram/Strings/en/Additional.resw'
[xml]$ruAdditional = [IO.File]::ReadAllText((Resolve-Path $ruAdditionalPath))
[xml]$enAdditional = [IO.File]::ReadAllText((Resolve-Path $enAdditionalPath))
if (-not ($ruAdditional.root.data | Where-Object name -eq 'GroupVoiceChatCreateFailed') -or
    -not ($enAdditional.root.data | Where-Object name -eq 'GroupVoiceChatCreateFailed')) {
    throw 'Group voice-chat creation failures need friendly RU/EN user-facing feedback.'
}
if ($messageCode -notmatch 'case MessageVideoChatStarted _:' -or
    $serviceCode -notmatch 'case MessageVideoChatStarted videoChatStarted:[\s\S]*?return UpdateVideoChatStarted\(message, videoChatStarted, active\);' -or
    $serviceCode -notmatch 'VideoChatStartedByYou' -or
    $serviceCode -notmatch 'VideoChatStartedBy') {
    throw 'The started-video-chat service update must render as a localized group event in message history.'
}
Write-Output 'Group video chat entry, TDLib join and service-event source contracts passed.'

