$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$page = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Views\MiniAppPage.cs') -Raw
$picker = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Views\Popups\SharePopup.xaml.cs') -Raw

$route = [regex]::Match($page, 'if \(type == "web_app_request_chat"\)(?<body>[\s\S]*?)if \(type == "web_app_hide_keyboard"\)')
if (-not $route.Success) { throw 'FAIL: requestChat bridge event is routed' }
$handler = [regex]::Match($page, 'private async System\.Threading\.Tasks\.Task RequestChatAsync\(JsonObject request\)(?<body>[\s\S]*?)private static System\.Collections\.Generic\.List<string> GetRequestedChatRights')
if (-not $handler.Success) { throw 'FAIL: requestChat handler exists' }
$body = $handler.Groups['body'].Value

$checks = @(
    @{ Name = 'routes requestChat event data to its handler'; Value = $route.Groups['body'].Value; Pattern = 'await RequestChatAsync\(requestedChat\)' },
    @{ Name = 'validates req_id before TDLib lookup'; Value = $body; Pattern = 'request\.GetNamedString\("req_id"\)[\s\S]*?requestId\.Length > 256' },
    @{ Name = 'retrieves the prepared keyboard button'; Value = $body; Pattern = 'new GetPreparedKeyboardButton\(botId, requestId\)' },
    @{ Name = 'rejects prepared buttons of any other type'; Value = $body; Pattern = 'button\?\.Type as KeyboardButtonTypeRequestChat' },
    @{ Name = 'selects through constraint-aware request chat picker'; Value = $body; Pattern = 'PickRequestChatAsync\(service, botId, requestId, peerRequest' },
    @{ Name = 'uses the prepared request button id for final sharing'; Value = $body; Pattern = 'new ShareChatWithBot\([\s\S]{0,150}peerRequest\.Id, selected\.Id, false\)' },
    @{ Name = 'shows confirmation naming selected chat and bot'; Value = $body; Pattern = 'Share.*?chatName.*?botName' },
    @{ Name = 'describes possible bot addition and requested administrator rights'; Value = $body; Pattern = 'Telegram may add the bot[\s\S]*?Requested administrator rights for the bot' },
    @{ Name = 'requires confirmation before side-effecting TDLib share'; Value = $body; Pattern = 'confirmation != ContentDialogResult\.Primary[\s\S]*?ShareChatWithBot\([\s\S]{0,180}selected\.Id, false\)' },
    @{ Name = 'emits official success event with req_id'; Value = $body; Pattern = 'SendRequestChatResult\("requested_chat_sent", requestId, null\)' },
    @{ Name = 'emits official failure event on failure and cancellation'; Value = $body; Pattern = 'requested_chat_failed' },
    @{ Name = 'suppresses responses after origin or navigation changes'; Value = $body; Pattern = 'IsCurrentMiniAppRequest\(origin, service, generation\)' },
    @{ Name = 'picker performs onlyCheck preflight and does not share'; Value = $picker; Pattern = 'selected\.Id, true\)\);\s*return checkedResult is Ok \? selected : null' }
)

foreach ($check in $checks) {
    if ($check.Value -notmatch $check.Pattern) { throw "FAIL: $($check.Name)" }
    Write-Output "PASS: $($check.Name)"
}
