$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
foreach ($token in @('miniapp.custom_method.envelope_parse.before', 'miniapp.custom_method.envelope_parse.after',
    'TraceStage("parse.before")', 'TraceStage("parse.after")', 'TraceStage("request.create.before")',
    'TraceStage("request.create.after")', 'TraceStage("send.call.before")', 'TraceStage("send.call.after")',
    'TraceStage("send.await.after")', 'TraceStage("response.parse.before")', 'TraceStage("response.parse.after")',
    'TraceStage("reply.stringify.before")', 'TraceStage("reply.send.before")', 'TraceStage("reply.send.after")',
    'traceNumber <= 8', 'ingress <= 8', 'custom.Result.Length <= 65536',
    'SafeCustomMethodName(method)', 'outcome = "ok"', 'result is Error ? "api_error"',
    '"invalid_response"', 'outcomeCode = apiError.Code',
    'miniapp.launch.fragment_present=', 'init_data_present=')) {
    if (!$page.Contains($token)) { throw "Missing custom method diagnostic contract: $token" }
}
$before = $page.IndexOf('TraceStage("send.call.before")')
$call = $page.IndexOf('var pending = service.SendAsync(function);', $before)
$after = $page.IndexOf('TraceStage("send.call.after")', $call)
$await = $page.IndexOf('var result = await pending;', $after)
if ($before -lt 0 -or $call -le $before -or $after -le $call -or $await -le $after) {
    throw 'Synchronous request submission must be distinguished from async completion.'
}
$parse = $page.IndexOf('JsonObject.TryParse("{\"result\":" + custom.Result', $await)
$outcome = $page.IndexOf('outcome = "ok"', $parse)
if ($parse -lt 0 -or $outcome -le $parse) {
    throw 'Successful custom method outcome must follow response JSON validation.'
}
$loggerStart = $page.IndexOf('private static void TraceCustomMethodOutcome(')
$loggerEnd = $page.IndexOf('private static void DrainBridgeLog(', $loggerStart)
$logger = $page.Substring($loggerStart, $loggerEnd - $loggerStart)
if ($logger.Contains('parameters') -or $logger.Contains('req_id') -or $logger.Contains('custom.Result') -or
    !$logger.Contains('SafeCustomMethodName(method)')) {
    throw 'Custom method outcome log must exclude request and response data.'
}
Write-Output 'PASS: bounded custom method diagnostics distinguish parse, submission, validated outcome and reply.'
