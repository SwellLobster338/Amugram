$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$bar = Get-Content -Raw (Join-Path $root 'Controls/MenuFlyoutReactionsBar.cs')
$chat = Get-Content -Raw (Join-Path $root 'Views/ChatView.xaml.cs')
foreach ($fragment in @('ReactionTypeCustomEmoji custom', 'custom.CustomEmojiId != 0',
    'CustomEmojiInlineHelper.CreatePlaceholder', 'CustomEmojiInlineHelper.LoadAsync(_protoService, targets, 24)',
    'Tag = item', 'ReactionSelected?.Invoke(this, reaction)')) {
    if (!$bar.Contains($fragment)) { throw "Missing custom reaction support $fragment" }
}
if (!$chat.Contains('bar.SetReactions(reactions, message.ProtoService)')) { throw 'Missing reaction service binding' }
Write-Output 'Quick custom reaction checks passed'
