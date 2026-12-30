$ErrorActionPreference = 'Stop'

$cellPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml.cs'
$cellXamlPath = Join-Path $PSScriptRoot '../../Amugram/Controls/Cells/ChatCell.xaml'
$picturePath = Join-Path $PSScriptRoot '../../Amugram/Controls/ProfilePicture.cs'
$placeholderPath = Join-Path $PSScriptRoot '../../Amugram/Common/PlaceholderHelper.cs'
$cell = [IO.File]::ReadAllText((Resolve-Path $cellPath))
$cellXaml = [IO.File]::ReadAllText((Resolve-Path $cellXamlPath))
$picture = [IO.File]::ReadAllText((Resolve-Path $picturePath))
$placeholder = [IO.File]::ReadAllText((Resolve-Path $placeholderPath))

if (-not $cell.Contains('var hasPhoto = !isSavedMessages && !isReplies && !isDeletedAccount')) {
    throw 'Saved Messages and Replies must keep their identity glyph regardless of the account photo.'
}
if (-not $cell.Contains('if (_protoService.IsSavedMessages(chat))') -or
    -not $cell.Contains('EmojiStatusIcon.Content = null;') -or
    -not $cell.Contains('EmojiStatusIcon.Visibility = Visibility.Collapsed;')) {
    throw 'Saved Messages must not inherit the active account custom-emoji status in its title row.'
}
if (-not $cell.Contains('file != null && file.Local.IsDownloadingCompleted && !string.IsNullOrEmpty(file.Local.Path)')) {
    throw 'A regular chat must only suppress its fallback when an avatar file is complete and has a path.'
}
if (-not $cell.Contains('AvatarFallback.Visibility = hasPhoto ? Visibility.Collapsed : Visibility.Visible;')) {
    throw 'ChatCell must show its native XAML fallback whenever a usable avatar file is unavailable.'
}
if (-not $cell.Contains('SavedMessagesBookmarkIcon.Visibility = Visibility.Visible;') -or
    -not $cellXaml.Contains('x:Name="SavedMessagesBookmarkIcon"') -or
    -not $cellXaml.Contains('Stroke="White"') -or
    -not $cellXaml.Contains('Fill="Transparent"') -or
    -not $cellXaml.Contains('Data="M5,2 H15 C16.1,2 17,2.9 17,4 V22 L10,17 L3,22 V4 C3,2.9 3.9,2 5,2 Z"')) {
    throw 'Saved Messages must use a dedicated outlined XAML bookmark, independent of phone glyph-font coverage.'
}
if (-not $cell.Contains('DeletedAccountIcon.Visibility = isDeletedAccount ? Visibility.Visible : Visibility.Collapsed;') -or
    -not $cellXaml.Contains('x:Name="DeletedAccountIcon"') -or
    -not $cellXaml.Contains('C5.9,1 2.5,4.4 2.5,8.5 V18') -or
    -not $cellXaml.Contains('M7.2,10.5') -or
    -not $cellXaml.Contains('M12.8,10.5') -or
    -not $cellXaml.Contains('Width="52" Height="52" CornerRadius="26"')) {
    throw 'Deleted Account must use the Telegram filled ghost inside its round avatar, not a generic user silhouette.'
}
if (-not $cell.Contains('InitialNameStringConverter.Convert(chat)')) {
    throw 'Photo-less chats must use their initials in the XAML fallback.'
}
if (-not $cell.Contains('AvatarFallbackLabel.Text = "\u21A9";')) {
    throw 'Replies must use their own reply glyph in the XAML fallback.'
}
if (-not $cell.Contains('UpdateAvatarFallback(chat);')) {
    throw 'ChatCell must refresh the fallback as chat or file state updates.'
}
if (-not [regex]::IsMatch($cell, 'private void UpdateAvatarFallback\(Chat chat\)\s*\{\s*// Virtualized chat rows move between ordinary peers, Saved Messages,[\s\S]*?AvatarFallback\.Visibility = Visibility\.Collapsed;\s*SavedMessagesBookmarkIcon\.Visibility = Visibility\.Collapsed;\s*DeletedAccountIcon\.Visibility = Visibility\.Collapsed;\s*AvatarFallbackLabel\.Visibility = Visibility\.Collapsed;\s*var protoService = _protoService;')) {
    throw 'Avatar fallback update must clear all recycled identity layers before applying the next chat identity.'
}
if (-not $cellXaml.Contains('x:Name="AvatarFallback"') -or -not $cellXaml.Contains('x:Name="AvatarFallbackLabel"')) {
    throw 'ChatCell.xaml must declare the visible XAML avatar fallback overlay.'
}

if (-not $picture.Contains('if (proto.IsSavedMessages(chat) || proto.IsRepliesChat(chat))')) {
    throw 'ProfilePicture must retain explicit Saved Messages and Replies placeholders.'
}
if (-not $placeholder.Contains('return GetSavedMessages(privata.UserId, side);')) {
    throw 'Saved Messages must use its dedicated bookmark avatar.'
}
if (-not $placeholder.Contains('return GetChat(chat, side);')) {
    throw 'Chats without photos must retain their normal initials placeholder.'
}

Write-Output 'ChatCell avatar fallback source contract passed.'
