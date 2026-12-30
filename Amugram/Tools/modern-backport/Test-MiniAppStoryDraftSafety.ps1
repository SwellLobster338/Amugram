$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$page = Get-Content -LiteralPath (Join-Path $root 'Amugram/Views/MiniAppPage.cs') -Raw
$editor = Get-Content -LiteralPath (Join-Path $root 'Amugram/Views/Popups/CreateStoryPopup.cs') -Raw
$transport = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../../Amugram/Common/PinnedHttpsDownloader.cs') -Raw
$start = $page.IndexOf('private async System.Threading.Tasks.Task OpenMiniAppStoryDraftAsync(')
$end = $page.IndexOf('private async System.Threading.Tasks.Task SendPreparedMiniAppMessageAsync(', $start)
if ($start -lt 0 -or $end -le $start) { throw 'Story handler missing' }
$handler = $page.Substring($start, $end - $start)
$checks = @(
    @{ Source=$page; Pattern='web_app_share_to_story[\s\S]*OpenMiniAppStoryDraftAsync\(story\)' },
    @{ Source=$handler; Pattern='prompt\.ShowAsync\(\)[\s\S]*ContentDialogResult\.Primary[\s\S]*PinnedHttpsDownloader\.DownloadAsync' },
    @{ Source=$handler; Pattern='signature[\s\S]*if \(!valid\)[\s\S]*GetImagePropertiesAsync[\s\S]*dimensions\.Width > 8192' },
    @{ Source=$handler; Pattern='PrepareDraftAsync\(file\)[\s\S]*ShowQueuedAsync\(navigation\)[\s\S]*finally[\s\S]*file\.DeleteAsync' },
    @{ Source=$page; Pattern='CancelMiniAppPendingActions\(\)[\s\S]*?_storyCancellation\?\.Cancel\(\)' },
    @{ Source=$transport; Pattern='IsPublicIPv4\(candidate\)[\s\S]*ConnectAsync\(new HostName\(address\)[\s\S]*UpgradeToSslAsync\(SocketProtectionLevel\.Tls12, new HostName\(host\)\)[\s\S]*WriteAsync\(request' },
    @{ Source=$editor; Pattern='PrepareDraftAsync\(StorageFile file\)[\s\S]*SetMediaAsync\(file\)[\s\S]*DiscardDraftAsync\(\)' }
)
foreach ($check in $checks) { if ($check.Source -notmatch $check.Pattern) { throw "Missing safety contract: $($check.Pattern)" } }
if ($transport -match 'IgnorableServerCertificateErrors|HttpClient|AllowAutoRedirect') { throw 'Unsafe transport option' }
& (Join-Path $PSScriptRoot 'Test-PinnedHttpRules.ps1')
'Story draft safety source contracts passed'