$ErrorActionPreference = 'Stop'

$viewModelPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.ModernUI.cs'
$viewPath = Join-Path $PSScriptRoot '../../Amugram/Views/ChatView.xaml.cs'
$viewModel = [IO.File]::ReadAllText((Resolve-Path $viewModelPath))
$view = [IO.File]::ReadAllText((Resolve-Path $viewPath))

foreach ($required in @(
    'service.GetUser(userId)?.IsPremium == true',
    'chat != null && CanUsePremiumComposerFeatures()'
)) {
    if (-not ($viewModel + $view).Contains($required)) {
        throw "Missing premium composer visibility contract: $required"
    }
}

if (($viewModel + $view).Contains('PremiumComposerFeaturesVisibleForTesting')) {
    throw 'The temporary premium composer test override must be removed after feature verification.'
}

if ($view -notmatch 'AttachChecklist\.Visibility\s*=\s*!premium\s*\|\|\s*chat\.Type is ChatTypeSecret\s*\|\|\s*\(chat\.Type is ChatTypeSupergroup channel && channel\.IsChannel\)\s*\?\s*Visibility\.Collapsed\s*:\s*Visibility\.Visible' -or
    $view -notmatch 'AttachQuickReplies\.Visibility\s*=\s*premium && chat\.Type is ChatTypePrivate && !ViewModel\.ProtoService\.IsSavedMessages\(chat\)\s*\?\s*Visibility\.Visible\s*:\s*Visibility\.Collapsed') {
    throw 'Premium-only checklist and quick replies must be hidden in the attachment menu for non-premium accounts.'
}

if (-not $view.Contains('AttachGift.Visibility = chat.Type is ChatTypePrivate')) {
    throw 'Gift visibility should remain independent of Premium; basic Telegram gifts are not Premium-only.'
}

Write-Output 'Premium composer visibility source contract passed.'
