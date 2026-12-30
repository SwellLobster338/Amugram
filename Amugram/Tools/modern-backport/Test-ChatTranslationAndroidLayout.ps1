$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot '../../Amugram/Views/Popups/ChatTranslationPopup.cs'
$text = Get-Content -LiteralPath $source -Raw

foreach ($required in @(
    'ChatTranslationPopup : ModernFeaturePopup',
    'PlainComboBoxStyle',
    'TranslationLanguages.Codes',
    'AmugramMobileSurfaceCardStyle',
    'BackportText096',
    'BackportText098',
    'MinHeight = 52',
    'HorizontalAlignment = HorizontalAlignment.Stretch',
    'TranslateMessageText'
)) {
    if ($required -eq 'TranslateMessageText') {
        $translation = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.Translation.cs'
        if (-not (Get-Content -LiteralPath $translation -Raw).Contains($required)) {
            throw "Existing TDLib translation behavior missing: $required"
        }
    } elseif (-not $text.Contains($required)) {
        throw "Android-style chat translation layout contract missing: $required"
    }
}

if ($text -notmatch 'ApplicationData\.Current\.LocalSettings\.Values\[Key\(service, chatId\)\] = code') {
    throw 'Per-chat target language is no longer saved when enabling translation.'
}
if ($text -notmatch 'LocalSettings\.Values\.Remove\(Key\(service, chatId\)\)') {
    throw 'Per-chat translation disable action is missing.'
}
$translation = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.Translation.cs') -Raw
if ($translation -notmatch 'message\.Content\?\.GetCaption\(\)\?\.Text != original' -or
    $translation -notmatch 'catch\s*\{\s*if \(generation == _translationGeneration && ReferenceEquals\(vm, ViewModel\) && vm.Chat\?\.Id == chat.Id\)') {
    throw 'Edited messages and switched chats must reject stale translation results and retry state.'
}
'Android-style chat translation layout and TDLib-backed actions PASS'
