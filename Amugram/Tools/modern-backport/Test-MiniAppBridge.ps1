$ErrorActionPreference = 'Stop'
$page = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.cs') -Raw
$xaml = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Views/MiniAppPage.xaml') -Raw
$project = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Amugram.csproj') -Raw
foreach ($token in @('x:Class="Amugram.Views.MiniAppPage"', 'local:HostedPage')) {
    if (!$xaml.Contains($token)) { throw "Missing Mini App XAML page declaration: $token" }
}
foreach ($token in @('Views\MiniAppPage.xaml', '<Generator>MSBuild:Compile</Generator>', 'Views\MiniAppPage.cs', '<DependentUpon>MiniAppPage.xaml</DependentUpon>')) {
    if (!$project.Contains($token)) { throw "Missing Mini App project registration: $token" }
}
if (!$page.Contains('partial class MiniAppPage : HostedPage') -or !$page.Contains('InitializeComponent();')) { throw 'Mini App generated page initialization is missing' }
$route = Get-Content (Join-Path $PSScriptRoot '../../Amugram/ViewModels/DialogViewModel.Messages.cs') -Raw
foreach ($token in @('AddWebAllowedObject', 'TelegramMiniAppProxy', 'NavigationStarting', 'AllowedScriptNotifyUris', 'CallingUri', 'StringComparison.OrdinalIgnoreCase', 'web_app_setup_back_button', 'web_app_setup_main_button', 'main_button_pressed', 'back_button_pressed', 'theme_changed', 'viewport_changed', 'web_app_open_popup', 'popup_closed', 'ShowPopupAsync', 'web_app_open_link', 'OpenLinkAsync', 'target.UserInfo', '_popupTimes', 'web_app_setup_secondary_button', 'secondary_button_pressed', 'ArrangeButtons', 'ConfigureButton', 'is_progress_visible', '_secondaryPosition', 'web_app_setup_settings_button', 'settings_button_pressed', '_settingsBar', 'web_app_invoke_custom_method', 'SendWebAppCustomRequest', 'custom_method_invoked', 'TOO_MANY_REQUESTS', 'web_app_setup_closing_behavior', '_needCloseConfirmation', 'CloseWebApp', 'SendWebAppData', 'web_app_request_phone', 'phone_requested', 'RequestPhoneAsync', 'RequestWriteAccessAsync', 'CanBotSendMessages', 'AllowBotToSendMessages', 'InputMessageContact', 'ReferenceEquals(origin, _origin)')) {
    if (!$page.Contains($token)) { throw "Missing Mini App bridge contract: $token" }
}
if ($page.Contains('window.TelegramWebviewProxy=')) { throw 'Late script overrides native bridge' }
foreach ($token in @('InlineKeyboardButtonTypeWebApp', 'KeyboardButtonTypeWebApp', 'OpenWebApp', 'GetWebAppUrl', 'typeof(MiniAppPage)')) {
    if (!$route.Contains($token)) { throw "Missing Mini App route: $token" }
}
foreach ($token in @('miniapp.keyboard request.begin', 'miniapp.keyboard request.complete type=', 'miniapp.response.valid', 'miniapp.response.invalid', 'miniapp.navigation.begin', 'miniapp.navigation.complete', 'miniapp.open.failed type=', 'ReferenceEquals(origin, NavigationService.Content)')) {
    if (!$route.Contains($token)) { throw "Missing Mini App launch diagnostic or guard: $token" }
}
if ($route.Contains('miniapp.keyboard request.begin " + url') -or $route.Contains('miniapp.keyboard request.complete " + openedUrl')) {
    throw 'Mini App diagnostics must not include URL values'
}
Write-Output 'PASS: Mini App routing, origin checks, lifecycle and basic bridge source contracts. Device behavior remains unverified.'
foreach ($token in @('message.Length > 65536', 'JsonValueType.Object', 'JsonValue.CreateStringValue', '_navigationGeneration')) {
    if (!$page.Contains($token)) { throw "Missing Mini App transport guard: $token" }
}

foreach ($token in @('web_app_ready', 'web_app_expand', 'MiniAppTheme.Create()', 'secondary_bg_color', 'header_bg_color', 'section_bg_color', 'destructive_text_color')) {
    if (!$page.Contains($token)) { throw "Missing Mini App viewport or theme contract: $token" }
}

foreach ($token in @('web_app_read_text_from_clipboard', 'ReadClipboardAsync', 'Clipboard.GetContent()', 'clipboard_text_received', 'req_id')) {
    if (!$page.Contains($token)) { throw "Missing Mini App clipboard contract: $token" }
}
foreach ($token in @('web_app_hide_keyboard', 'InputPane.GetForCurrentView().TryHide()', 'web_app_open_scan_qr_popup', 'requestedText.Length <= 64', 'new MiniAppQrScanner(promptText, value =>', 'SafeDiagnosticCount(fields, 5, 10000, "body_children")', 'SafeDiagnosticCount(fields, 20, 10000, "scripts")', 'SafeDiagnosticCount(fields, 21, 10000, "module_scripts")', 'root_present=false')) {
    if (!$page.Contains($token)) { throw "Missing Mini App keyboard, QR prompt or privacy-safe partial DOM contract: $token" }
}

foreach ($token in @('miniapp.navigation_starting.enter', 'miniapp.navigation_starting.proxy_register', 'miniapp.navigation_starting.proxy_registered', 'miniapp.navigation_starting.failed', 'miniapp.proxy_callback.enter', 'miniapp.proxy_callback.dispatch', 'miniapp.proxy_callback.failed', 'miniapp.proxy_callback.dispatch_failed', 'StartupDiagnostics.TraceImmediate')) {
    if (!$page.Contains($token)) { throw "Missing Mini App callback containment breadcrumb: $token" }
}
foreach ($control in @('main_button', 'secondary_button', 'button_bar', 'settings_bar', 'settings_button', 'layout')) {
    if (!$page.Contains("miniapp.construct.$control.before") -or !$page.Contains("miniapp.construct.$control.after")) {
        throw "Missing Mini App construction breadcrumbs for $control"
    }
}
if (!$page.Contains('miniapp.legacy_webview.create.before') -or !$page.Contains('miniapp.legacy_webview.create.after')) {
    throw 'Missing lazy WebView creation breadcrumbs.'
}
foreach ($stage in @('back_requested', 'allowed_notify_uris', 'navigate')) {
    if (!$page.Contains("miniapp.navigated_to.$stage.before") -or !$page.Contains("miniapp.navigated_to.$stage.after")) {
        throw "Missing Mini App navigation initialization breadcrumbs for $stage"
    }
}
if (!$page.Contains('catch (NotImplementedException)') -or !$page.Contains('miniapp.navigated_to.allowed_notify_uris.unsupported')) {
    throw 'Mini App unsupported AllowedScriptNotifyUris fallback is missing'
}
foreach ($token in @('miniapp.navigation_completed.success', 'miniapp.navigation_completed.failed status=', 'e.WebErrorStatus.ToString()', 'miniapp.bridge.event type=', 'type.Length > 96')) {
    if (!$page.Contains($token)) { throw "Missing privacy-safe Mini App navigation/bridge diagnostic: $token" }
}
foreach ($token in @('web.ContentLoading += WebContentLoading;', 'private void WebContentLoading(WebView sender, WebViewContentLoadingEventArgs e)', 'miniapp.content_loading', 'web.DOMContentLoaded += DocumentContentLoaded;', 'private void DocumentContentLoaded(WebView sender, WebViewDOMContentLoadedEventArgs e)', 'miniapp.dom_content_loaded', 'web.LongRunningScriptDetected += LongRunningScriptDetected;', 'private void LongRunningScriptDetected(WebView sender, WebViewLongRunningScriptDetectedEventArgs e)', 'miniapp.long_running_script elapsed_ms=', 'if (_longScriptReported) return;', '_longScriptReported = false;', 'TraceDocumentState();')) {
    if (!$page.Contains($token)) { throw "Missing Mini App DOM-content diagnostic: $token" }
}
foreach ($token in @('web_app_device_storage_save_key', 'web_app_device_storage_get_key', 'web_app_device_storage_clear', 'MiniAppDeviceStorage.SaveAsync(service.Options.MyId, botId, origin', 'MiniAppDeviceStorage.GetAsync(service.Options.MyId, botId, origin', 'MiniAppDeviceStorage.ClearAsync(service.Options.MyId, botId, origin', 'botId == _botId', 'if (!IsCurrent()) return;', 'device_storage_key_saved', 'device_storage_key_received', 'device_storage_cleared', 'device_storage_failed', 'JsonValue.CreateNullValue()', 'INVALID_REQUEST', 'STORAGE_ERROR')) {
    if (!$page.Contains($token)) { throw "Missing Mini App device storage bridge contract: $token" }
}
foreach ($token in @('web_app_secure_storage_save_key', 'web_app_secure_storage_get_key', 'web_app_secure_storage_clear', 'web_app_secure_storage_restore_key', 'HandleSecureStorageAsync', 'MiniAppSecureStorage.SaveAsync(service.Options.MyId, botId', 'MiniAppSecureStorage.GetAsync(service.Options.MyId, botId', 'MiniAppSecureStorage.ClearAsync(service.Options.MyId, botId', 'secure_storage_key_saved', 'secure_storage_key_received', 'secure_storage_cleared', 'secure_storage_failed', 'can_restore', 'JsonValue.CreateBooleanValue(false)', '"UNSUPPORTED"', 'botId == _botId', 'if (!IsCurrent()) return;')) {
    if (!$page.Contains($token)) { throw "Missing Mini App secure storage bridge contract: $token" }
}
foreach ($token in @('MiniAppLoadFailed', 'miniapp.navigation.retry', 'RetryNavigation()', '_errorPanel.Visibility = Visibility.Visible')) {
    if (!$page.Contains($token)) { throw "Missing Mini App navigation failure recovery UI: $token" }
}
foreach ($token in @('TraceDocumentState()', 'miniapp.document.state ready=', 'text_chars=', 'telegram_viewport=', 'canvas=', 'images=', 'root_size=', 'root_children=', 'body_height=', 'scripts=', 'module_scripts=', 'styles=', 'resources=', 'miniapp.viewport.skipped height=', 'miniapp.viewport.sent height=', 'IsSafeDiagnosticToken(fields[11])', 'miniapp.document.state.failed type=', 'miniapp.document.state.invalid checks=')) {
    if (!$page.Contains($token)) { throw "Missing privacy-safe Mini App DOM diagnostics: $token" }
}
if ($page.Contains('TraceImmediate("miniapp.document.state " + state')) { throw 'Mini App diagnostics must not log raw DOM state' }
foreach ($token in @('web_app_open_tg_link', 'path_full', 'path.StartsWith("//"', "path.IndexOf('\\')", 'target.UserInfo', 'target.Fragment', 'ReferenceEquals(origin, _origin)', 'MessageHelper.OpenTelegramUrl(service, navigation, target, _sourceChatId)')) {
    if (!$page.Contains($token)) { throw "Missing safe internal Telegram deep-link handling: $token" }
}
$tgLinkStart = $page.IndexOf('private async System.Threading.Tasks.Task OpenTelegramLinkAsync(')
$tgLinkEnd = $page.IndexOf('private async System.Threading.Tasks.Task ShowPopupAsync(', $tgLinkStart)
if ($tgLinkStart -lt 0 -or $tgLinkEnd -lt 0) { throw 'Telegram deep-link handler boundary is missing.' }
$tgLinkBody = $page.Substring($tgLinkStart, $tgLinkEnd - $tgLinkStart)
if ($tgLinkBody.Contains('GetNamedString("url")')) { throw 'Telegram deep-link event must consume path_full rather than url.' }
if ($tgLinkBody.Contains('Launcher.LaunchUriAsync(target)')) { throw 'Telegram deep links must use Amugram internal navigation.' }
if (!$page.Contains('Content = "t.me" + target.AbsolutePath')) { throw 'Telegram deep-link confirmation must not expose query values.' }
if (!$tgLinkBody.Contains('new SearchStickerSet(sticker.StickerSetName, true)')) { throw 'Forced sticker links must bypass the TDLib sticker cache.' }
$messageHelper = Get-Content (Join-Path $PSScriptRoot '../../Amugram/Common/MessageHelper.cs') -Raw
$internalRouteStart = $messageHelper.IndexOf('private static async Task<bool> TryOpenMiniAppLinkAsync(')
$internalRouteEnd = $messageHelper.IndexOf('private static', $internalRouteStart + 1)
if ($internalRouteStart -lt 0 -or $internalRouteEnd -lt 0) { throw 'TDLib Mini App internal route boundary is missing.' }
$internalRoute = $messageHelper.Substring($internalRouteStart, $internalRouteEnd - $internalRouteStart)
if (!$internalRoute.Contains('new GetInternalLinkType(uri.AbsoluteUri)')) { throw 'Mini App internal route must continue using TDLib link classification.' }
if (!$internalRoute.Contains('new GetWebAppLinkUrl(0, user.Id, shortName, start ?? string.Empty, false, parameters)')) { throw 'Mini App link route changed unexpectedly; verify GetWebAppLinkUrl boolean semantics before claiming force_request support.' }
if ($internalRoute.Contains('force_request')) { throw 'TDLib Mini App internal route must not claim unsupported force_request behavior.' }
$openLinkStart = $page.IndexOf('private async System.Threading.Tasks.Task OpenLinkAsync(')
$openLinkEnd = $page.IndexOf('private void RegisterMiniAppInteraction(', $openLinkStart)
if ($openLinkStart -lt 0 -or $openLinkEnd -lt 0) { throw 'Mini App external link handler boundary is missing.' }
$openLinkBody = $page.Substring($openLinkStart, $openLinkEnd - $openLinkStart)
foreach ($token in @('TimeSpan.FromSeconds(1)', '_openLinkUsedSinceInteraction', 'IsAllowedWebAppProtocol(target.Scheme)', 'ContentDialog', 'Launcher.LaunchUriAsync(target)', 'try_browser', 'no dependable API')) {
    if (!$openLinkBody.Contains($token)) { throw "Missing safe Mini App open_link contract: $token" }
}
foreach ($token in @('web.PointerPressed +=', 'RegisterMiniAppInteraction()', '_service.Config.GetNamedValue("web_app_allowed_protocols")', 'JsonValueArray protocols', 'JsonValueString value')) {
    if (!$page.Contains($token)) { throw "Missing Mini App interaction/protocol allowlist contract: $token" }
}
if ($openLinkBody.Contains('target.Scheme != "https"') -or $openLinkBody.Contains('target.Scheme != "http"')) { throw 'Mini App open_link must use the TDLib allowed scheme list.' }
foreach ($culture in @('en', 'ru')) {
    $resources = Get-Content (Join-Path $PSScriptRoot "../../Amugram/Strings/$culture/Resources.resw") -Raw
    if (!$resources.Contains('<data name="MiniAppLoadFailed"')) { throw "Missing Mini App load failure text for $culture" }
}
$navStart = $page.IndexOf('private void NavigationStarting(')
$navEnd = $page.IndexOf('protected override void OnNavigatedFrom(', $navStart)
if ($navStart -lt 0 -or $navEnd -lt 0) { throw 'Mini App callback boundary methods are missing' }
$callbackBoundary = $page.Substring($navStart, $navEnd - $navStart)
if (!$callbackBoundary.Contains('try') -or !$callbackBoundary.Contains('catch (Exception)')) { throw 'Mini App XAML callback boundary lacks synchronous exception containment' }
if (!$callbackBoundary.Contains('generation == _navigationGeneration') -or !$callbackBoundary.Contains('ReferenceEquals(expectedOrigin, _origin)')) { throw 'Mini App callback generation/origin checks are missing' }
if ($callbackBoundary.Contains('TraceImmediate(message') -or $callbackBoundary.Contains('TraceImmediate(data') -or $callbackBoundary.Contains('TraceImmediate(name')) { throw 'Mini App callback trace must not include message contents' }
