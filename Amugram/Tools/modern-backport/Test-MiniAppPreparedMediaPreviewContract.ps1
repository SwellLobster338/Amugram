$ErrorActionPreference = 'Stop'
$page = Get-Content -Raw (Join-Path $PSScriptRoot '..\..\Amugram\Views\MiniAppPage.cs')
function Assert-Contract([string] $pattern, [string] $description) {
    if ($page -notmatch $pattern) { throw "Missing contract: $description" }
}
Assert-Contract 'new MessageSendOptions\(null, false, false, false, false, 0, false, null, 0, 0, true\)' 'only_preview explicitly enabled'
Assert-Contract '(?s)SendInlineQueryResultMessage\(\s*service\.Options\.MyId, null, null, previewOptions' 'preview-only TD request'
Assert-Contract '(?s)BuildPreparedMiniAppPreviewAsync\(preview, service, Current, cancellation\.Token\).*?formattedPreview == null.*?confirmation\.ShowAsync\(\).*?picker\.PickAsync' 'preview and explicit confirmation before recipient selection'
Assert-Contract 'message\.ReplyMarkup != null[\s\S]*?ReplyMarkupInlineKeyboard inline[\s\S]*?BuildPreparedMiniAppKeyboard\(inline\)' 'only inline markup can be previewed'
Assert-Contract '(?s)BuildPreparedMiniAppKeyboard\(ReplyMarkupInlineKeyboard markup\).*?markup\.Rows\.Count > 8.*?row\.Count > 8.*?count \+ row\.Count > 32' 'bounded keyboard'
Assert-Contract '(?s)BuildPreparedMiniAppKeyboard\(ReplyMarkupInlineKeyboard markup\).*?IsHitTestVisible = false.*?InlineKeyboardButtonTypeUrl.*?InlineKeyboardButtonTypeLoginUrl.*?InlineKeyboardButtonTypeWebApp' 'inert keyboard with link destinations'
Assert-Contract 'MessageVoiceNote voice[\s\S]*?voice\.Caption' 'voice message caption'
Assert-Contract 'MessageVideoNote note && !note\.IsSecret' 'no secret video note preview'
Assert-Contract 'MessageContact contact[\s\S]*?value\.PhoneNumber[\s\S]*?value\.Vcard' 'contact details'
Assert-Contract 'MessageLocation location[\s\S]*?FormatPreparedCoordinates[\s\S]*?MessageVenue venue[\s\S]*?venue\.Venue\.Address' 'location and venue details'
Assert-Contract 'MessagePhoto photo && !photo\.HasSpoiler && !photo\.IsSecret' 'reject protected photo previews'
Assert-Contract 'MessageVideo video && !video\.HasSpoiler && !video\.IsSecret' 'reject protected video previews'
Assert-Contract 'MessageAnimation animation && !animation\.HasSpoiler && !animation\.IsSecret' 'reject protected animation previews'
Assert-Contract '(?s)maxPreviewBytes = 1024 \* 1024.*?DownloadFile\(thumbnail\.Id, 1, 0, maxPreviewBytes, true\).*?Task\.WhenAny' 'bounded thumbnail fetch'
Assert-Contract '(?s)stream\.Size > \(ulong\)maxPreviewBytes.*?DecodePixelWidth = 256.*?SetSourceAsync\(stream\)' 'bounded local thumbnail decode'
Assert-Contract '(?s)picker\.PickAsync.*?Eligible\(selected\).*?new SendInlineQueryResultMessage\(selected\.Id' 'recipient validation before sending'
$td = Join-Path $PSScriptRoot '..\..\..\..\TDLib-1.8.72\td'
$schema = Get-Content -Raw (Join-Path $td 'generate\scheme\td_api.tl')
$options = Get-Content -Raw (Join-Path $td 'telegram\MessageSendOptions.cpp')
$messages = Get-Content -Raw (Join-Path $td 'telegram\MessagesManager.cpp')
if ($schema -notmatch '(?m)^messageSendOptions [^\r\n]* sending_id:int32 only_preview:Bool = MessageSendOptions;') {
    throw 'TDLib MessageSendOptions constructor order changed'
}
if ($options -notmatch 'result\.only_preview = options->only_preview_;') { throw 'TDLib only_preview mapping changed' }
$start = $messages.IndexOf('MessagesManager::send_inline_query_result_message(')
$end = $messages.IndexOf('class MessagesManager::SendInlineQueryResultMessageLogEvent', $start)
if ($start -lt 0 -or $end -lt 0) { throw 'TDLib inline send implementation not found' }
$inline = $messages.Substring($start, $end - $start)
if ($inline -notmatch '(?s)if \(message_send_options\.only_preview\) \{\s*return get_message_object\(.*?\}\s*clear_dialog_draft_by_sent_message') {
    throw 'TDLib must return the fake preview before clearing drafts or sending'
}
Write-Output 'Prepared media preview source contract passed.'
