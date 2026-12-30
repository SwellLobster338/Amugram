$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '..\..\Amugram'
$helper = Get-Content -Raw (Join-Path $root 'Common\MessageHelper.cs')
$model = Get-Content -Raw (Join-Path $root 'ViewModels\DialogViewModel.Messages.cs')
$view = Get-Content -Raw (Join-Path $root 'Views\ChatView.xaml.cs')
function Assert-Contract([string] $source, [string] $pattern, [string] $description) {
    if ($source -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Contract $helper '(?s)GetUserFull\(botId\).*?GetUserFullInfo\(botId\).*?BotInfo\?\.MenuButton' 'user-side bot menu source'
Assert-Contract $helper '(?s)const string prefix = "menu://".*?StartsWith\(prefix.*?Substring\(prefix\.Length\).*?candidate\.Scheme != "https".*?candidate\.UserInfo' 'validate TD menu wrapper and reject default/credentials'
Assert-Contract $model '(?s)GetBotWebAppMenuAsync\(ProtoService, bot\.Id\).*?TryGetBotMenuWebAppUri\(menu.*?GetInternalLinkType\(menuUri\.OriginalString\).*?Url = "menu://" \+ menuUri\.OriginalString' 'retain TD menu launch flag'
Assert-Contract $view '(?s)UpdateBotMainAppButton\(Chat chat, User user = null, UserFullInfo fullInfo = null\).*?fullInfo\.BotInfo\?\.MenuButton.*?TryGetBotMenuWebAppUri\(menu.*?Visibility\.Visible' 'render only valid menu buttons'
Assert-Contract $view 'if \(!secret\) UpdateBotMainAppButton\(chat, user, fullInfo\)' 'refresh on full user updates'
Write-Output 'Bot menu protocol source contract passed.'
