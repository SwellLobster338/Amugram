$ErrorActionPreference = 'Stop'
$s = Get-Content -Raw (Join-Path $PSScriptRoot '../../Amugram/ViewModels/Settings/SettingsBlockedChatsViewModel.cs')
foreach ($fragment in @('if (_changingBlockList) return;', 'if (_changingBlockList || sender == null) return;',
    'await ProtoService.SendAsync(new SetMessageSenderBlockList', 'if (result is Error error)',
    'if (!Items.Any(item => SameSender(item, sender)))', 'finally { _changingBlockList = false; }')) {
    if (!$s.Contains($fragment)) { throw "Missing block list safeguard $fragment" }
}
Write-Output 'Block list update checks passed'
