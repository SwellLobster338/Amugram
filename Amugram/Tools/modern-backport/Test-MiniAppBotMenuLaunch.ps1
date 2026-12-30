$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '../../Amugram'
$route = Get-Content (Join-Path $root 'ViewModels/DialogViewModel.Messages.cs') -Raw
$helper = Get-Content (Join-Path $root 'Common/MessageHelper.cs') -Raw
$view = Get-Content (Join-Path $root 'Views/ChatView.xaml.cs') -Raw
foreach ($token in @('if (_openingBotMenuWebApp) return true', 'MessageHelper.GetBotWebAppMenuAsync(ProtoService, bot.Id)', 'MessageHelper.TryGetBotMenuWebAppUri(menu, out var menuUri)', 'ShowBotMenuOpenErrorAsync()', 'new GetInternalLinkType(menuUri.OriginalString)', 'InternalLinkTypeWebApp', 'InternalLinkTypeMainWebApp', 'MessageHelper.OpenTelegramUrl(ProtoService, NavigationService, menuUri, Chat?.Id ?? 0L)', 'new OpenWebApp', 'ChatId = chat.Id', 'BotUserId = bot.Id', 'ReferenceEquals(origin, NavigationService.Content)', 'typeof(MiniAppPage)', '["keyboard"] = false', 'opened.LaunchId')) {
    if (!$route.Contains($token)) { throw "Bot menu route contract missing: $token" }
}
foreach ($token in @('service.GetUserFull(botId)', 'new GetUserFullInfo(botId)', 'full?.BotInfo?.MenuButton', 'candidate.Scheme != "https"', 'candidate.UserInfo')) {
    if (!$helper.Contains($token)) { throw "User bot menu lookup contract missing: $token" }
}
if (!$view.Contains('await ViewModel.OpenBotMenuWebAppAsync()') -or !$view.Contains('TextField.SetText("/", null)')) { throw 'Bot menu UI or command fallback missing.' }
$metadata = & pwsh -NoProfile -File (Join-Path $PSScriptRoot 'Inspect-TdApi.ps1') -Pattern '^(GetUserFullInfo|UserFullInfo|BotInfo|BotMenuButton)$'
if ($LASTEXITCODE -ne 0) { throw 'Could not inspect generated Telegram.Td.winmd.' }
$m = $metadata -join "`n"
foreach ($pattern in @('GetUserFullInfo properties: UserId', 'UserFullInfo properties: BotInfo', 'BotInfo properties: [^\r\n]*MenuButton', 'BotMenuButton properties: Url,Text')) {
    if ($m -notmatch $pattern) { throw "Generated WinMD user bot menu shape missing: $pattern" }
}
'PASS: user-side bot menu lookup, HTTPS validation, authorized launch and navigation guards.'