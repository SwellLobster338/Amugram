$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
$page = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Views\MiniAppPage.cs') -Raw
$ru = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Strings\ru\Resources.resw') -Raw
$en = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Strings\en\Resources.resw') -Raw
$generatedResources = Get-Content -LiteralPath (Join-Path $root 'Amugram\Amugram\Strings\en\Resources.cs') -Raw

$checks = @(
    @{ Name = 'routes request file download'; Value = $page; Pattern = 'type == "web_app_request_file_download"' },
    @{ Name = 'validates the request with TDLib before prompting'; Value = $page; Pattern = 'SendAsync\(new CheckWebAppFileDownload\(botId, fileName, address\)\)[\s\S]*?new ContentDialog' },
    @{ Name = 'requires HTTPS and bounded URL'; Value = $page; Pattern = 'address\.Length > 8192[\s\S]*?uri\.Scheme != "https"' },
    @{ Name = 'rejects unsafe file names'; Value = $page; Pattern = "IsSafeMiniAppDownloadFileName[\s\S]*?character == '/'[\s\S]*?character == '\\\\'" },
    @{ Name = 'asks before selecting destination'; Value = $page; Pattern = 'WebAppDownloadPrompt[\s\S]*?prompt\.ShowAsync\(\)[\s\S]*?FileSavePicker' },
    @{ Name = 'suggests Downloads and uses background transfer'; Value = $page; Pattern = 'PickerLocationId\.Downloads[\s\S]*?BackgroundDownloader\(\)\.CreateDownload' },
    @{ Name = 'guards asynchronous work against stale navigation'; Value = $page; Pattern = 'IsCurrentMiniAppRequest\(origin, service, generation\)' },
    @{ Name = 'emits cancelled for invalid or rejected requests while current'; Value = $page; Pattern = 'if \(!\(validation is Ok\)\) return;[\s\S]*?finally[\s\S]*?if \(!downloadStarted && IsCurrentMiniAppRequest\(origin, service, generation\)\)[\s\S]*?file_download_requested.*?cancelled' },
    @{ Name = 'emits downloading only after starting the transfer'; Value = $page; Pattern = 'StartAsync\(\);[\s\S]*?downloadStarted = true;[\s\S]*?file_download_requested.*?downloading' },
    @{ Name = 'shows a native success toast after download completes'; Value = $page; Pattern = 'await operation;[\s\S]*?ShowMiniAppFileDownloadToast\(true\)' },
    @{ Name = 'shows a native failure toast without exposing URL'; Value = $page; Pattern = 'catch \(Exception exception\)[\s\S]*?file_download\.failed type=[^"\r\n]*[\s\S]*?ShowMiniAppFileDownloadToast\(false\)' },
    @{ Name = 'creates native toast notifications'; Value = $page; Pattern = 'ToastNotificationManager\.GetTemplateContent\(ToastTemplateType\.ToastText02\)[\s\S]*?CreateToastNotifier\("App"\)\.Show' },
    @{ Name = 'Russian confirmation text is present'; Value = $ru; Pattern = 'name="WebAppDownloadPrompt"[\s\S]*?Mini App' },
    @{ Name = 'English confirmation text is present'; Value = $en; Pattern = 'name="WebAppDownloadPrompt"[\s\S]*?Mini App' },
    @{ Name = 'Russian success and failure text is present'; Value = $ru; Pattern = 'name="WebAppDownloadCompleteTitle"[\s\S]*?name="WebAppDownloadFailedTitle"' },
    @{ Name = 'English success and failure text is present'; Value = $en; Pattern = 'name="WebAppDownloadCompleteTitle"[\s\S]*?name="WebAppDownloadFailedTitle"' }
)

foreach ($check in $checks) {
    if ($check.Value -notmatch $check.Pattern) { throw "FAIL: $($check.Name)" }
    Write-Output "PASS: $($check.Name)"
}
foreach ($name in @('WebAppDownloadTitle', 'WebAppDownloadPrompt', 'WebAppDownloadCompleteTitle', 'WebAppDownloadCompletePrompt', 'WebAppDownloadFailedTitle', 'WebAppDownloadFailedPrompt')) {
    $pattern = 'public static string ' + [regex]::Escape($name) + '\s*\{[\s\S]*?GetString\("' + [regex]::Escape($name) + '"\)'
    if ($generatedResources -notmatch $pattern) { throw "FAIL: missing generated resource accessor $name" }
}
Write-Output 'PASS: all download resource keys have generated C# accessors'
