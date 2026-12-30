// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).

#include "venetium_w10m/browser/vw_tab.h"

#include <algorithm>
#include <cmath>
#include <utility>

#include "base/strings/utf_string_conversions.h"
#include "base/functional/bind.h"
#include "base/json/json_reader.h"
#include "base/location.h"
#include "base/task/single_thread_task_runner.h"
#include "cc/resources/resource_pool_memory_stats.h"
#include "third_party/blink/public/common/associated_interfaces/associated_interface_provider.h"
#include "content/public/browser/gpu_data_manager.h"
#include "gpu/ipc/common/memory_stats.h"
#include "content/public/browser/file_select_listener.h"
#include "content/public/browser/media_stream_request.h"
#include "content/public/browser/navigation_controller.h"
#include "content/public/browser/navigation_entry.h"
#include "content/public/browser/navigation_handle.h"
#include "content/public/browser/render_frame_host.h"
#include "url/origin.h"
#include "content/public/browser/ssl_status.h"
#include "content/public/browser/web_contents.h"
#include "net/cert/cert_status_flags.h"
#include "net/base/net_errors.h"
#include "net/http/http_response_headers.h"
#include "third_party/blink/public/common/user_agent/user_agent_metadata.h"
#include "third_party/blink/public/mojom/mediastream/media_stream.mojom.h"
#include "third_party/blink/public/mojom/loader/resource_load_info.mojom.h"
#include "services/network/public/mojom/fetch_api.mojom.h"
#include "ui/aura/window.h"
#include "third_party/blink/public/common/renderer_preferences/renderer_preferences.h"
#include "venetium_w10m/browser/vw_browser.h"
#include "venetium_w10m/browser/vw_browser_client.h"
#include "venetium_w10m/browser/vw_dialogs.h"
#include "venetium_w10m/browser/vw_download_delegate.h"
#include "venetium_w10m/browser/vw_engine.h"
#include "venetium_w10m/common/vw_log.h"
#include "venetium_w10m/common/vw_user_agent.h"

namespace venetium_w10m {

namespace {
// These labels are fixed. Do not log URLs, raw errors, or response data.
enum class ScriptFailure : unsigned {
  kDns, kOffline, kTimeout, kConnection, kTls, kCertificate, kProxy,
  kBlocked, kAborted, kNetworkOther, kHttp4xx, kHttp5xx, kHttpOther
};
const char* ScriptFailureName(ScriptFailure failure) {
  switch (failure) {
    case ScriptFailure::kDns: return "dns";
    case ScriptFailure::kOffline: return "offline";
    case ScriptFailure::kTimeout: return "timeout";
    case ScriptFailure::kConnection: return "connection";
    case ScriptFailure::kTls: return "tls";
    case ScriptFailure::kCertificate: return "certificate";
    case ScriptFailure::kProxy: return "proxy";
    case ScriptFailure::kBlocked: return "blocked";
    case ScriptFailure::kAborted: return "aborted";
    case ScriptFailure::kNetworkOther: return "network_other";
    case ScriptFailure::kHttp4xx: return "http_4xx";
    case ScriptFailure::kHttp5xx: return "http_5xx";
    case ScriptFailure::kHttpOther: return "http_other";
  }
  return "network_other";
}
ScriptFailure ClassifyScriptFailure(int error, int status) {
  if (error >= 0) {
    if (status >= 400 && status < 500) return ScriptFailure::kHttp4xx;
    if (status >= 500 && status < 600) return ScriptFailure::kHttp5xx;
    return ScriptFailure::kHttpOther;
  }
  if (error <= net::ERR_CERT_COMMON_NAME_INVALID && error > net::ERR_CERT_END)
    return ScriptFailure::kCertificate;
  switch (error) {
    case net::ERR_NAME_NOT_RESOLVED: return ScriptFailure::kDns;
    case net::ERR_INTERNET_DISCONNECTED: return ScriptFailure::kOffline;
    case net::ERR_TIMED_OUT:
    case net::ERR_CONNECTION_TIMED_OUT: return ScriptFailure::kTimeout;
    case net::ERR_CONNECTION_CLOSED:
    case net::ERR_CONNECTION_RESET:
    case net::ERR_CONNECTION_REFUSED:
    case net::ERR_CONNECTION_ABORTED:
    case net::ERR_CONNECTION_FAILED: return ScriptFailure::kConnection;
    case net::ERR_SSL_PROTOCOL_ERROR:
    case net::ERR_SSL_VERSION_OR_CIPHER_MISMATCH:
    case net::ERR_SSL_CLIENT_AUTH_CERT_NEEDED: return ScriptFailure::kTls;
    case net::ERR_PROXY_CONNECTION_FAILED:
    case net::ERR_PROXY_AUTH_REQUESTED:
    case net::ERR_PROXY_AUTH_UNSUPPORTED: return ScriptFailure::kProxy;
    case net::ERR_BLOCKED_BY_CLIENT:
    case net::ERR_BLOCKED_BY_RESPONSE:
    case net::ERR_BLOCKED_BY_CSP:
    case net::ERR_BLOCKED_BY_ORB: return ScriptFailure::kBlocked;
    case net::ERR_ABORTED: return ScriptFailure::kAborted;
    default: return ScriptFailure::kNetworkOther;
  }
}
bool IsOfficialTelegramSdk(const GURL& url) {
  if (!url.is_valid() || !url.SchemeIs("https") || url.has_username() ||
      url.has_password() || url.has_port() || url.has_ref() ||
      (url.host() != "telegram.org" && url.host() != "core.telegram.org") ||
      url.path() != "/js/telegram-web-app.js")
    return false;
  // Official examples use an optional numeric version query.
  const auto query = url.query();
  for (char ch : query) {
    if (ch < '0' || ch > '9') return false;
  }
  return true;
}
bool IsOfficialTelegramGamesSdk(const GURL& url) {
  return url.is_valid() && url.SchemeIs("https") &&
         !url.has_username() && !url.has_password() && !url.has_port() &&
         url.host() == "telegram.org" && url.path() == "/js/games.js" &&
         !url.has_query() && !url.has_ref();
}

// Fixed labels only. Never record the resource URL or a raw error string.
const char* ConnectionFailureName(int error, unsigned* index) {
  switch (error) {
    case net::ERR_CONNECTION_CLOSED: *index = 0; return "closed";
    case net::ERR_CONNECTION_RESET: *index = 1; return "reset";
    case net::ERR_CONNECTION_REFUSED: *index = 2; return "refused";
    case net::ERR_CONNECTION_ABORTED: *index = 3; return "aborted";
    case net::ERR_CONNECTION_FAILED: *index = 4; return "failed";
    case net::ERR_ADDRESS_INVALID: *index = 5; return "address_invalid";
    case net::ERR_ADDRESS_UNREACHABLE: *index = 6; return "address_unreachable";
    default: return nullptr;
  }
}
}  // namespace

VwTab::VwTab(VwBrowser* browser,
             int32_t id,
             int32_t opener,
             std::unique_ptr<content::WebContents> contents)
    : content::WebContentsObserver(contents.get()),
      browser_(browser),
      id_(id),
      opener_(opener),
      contents_(std::move(contents)) {
  desktop_ = VwEngine::Get()->desktop_mode.load();
  AttachContents();
}

void VwTab::AttachContents() {
  Observe(contents_.get());
  contents_->SetDelegate(this);
  // The desktop agent goes with every navigation made while the desktop-site
  // switch is on (NavigationController::UA_OVERRIDE_TRUE); the mobile one is
  // the browser's own.
  contents_->SetUserAgentOverride(
      blink::UserAgentOverride{DesktopUserAgent(), DesktopUserAgentMetadata()},
      /*override_in_new_tabs=*/false);
  // navigator.languages, which the renderer takes from here.
  contents_->GetMutableRendererPrefs()->accept_languages = AcceptLanguages();
  contents_->SyncRendererPrefs();
  // The preferences were made before the tab was its delegate.
  contents_->OnWebPreferencesChanged();
}

VwTab::~VwTab() {
  initial_retry_timer_.Stop();
  weak_factory_.InvalidateWeakPtrs();
  browser_->dialogs()->ForgetContents(contents_.get());
  contents_->SetDelegate(nullptr);
  Observe(nullptr);
}

aura::Window* VwTab::view() {
  return contents_->GetNativeView();
}

// Request Chromium's existing GPU resource accounting asynchronously. These
// are tracked resource bytes, not a measurement of total driver memory.
void VwTab::SampleGpuMemory(base::UnguessableToken document, unsigned sample) {
  const auto* current = webapp_document_state_.current(id_);
  if (!current || current->token != document)
    return;
  NoteF("webapp: memory cc_sample=%u cc_total=%llu", sample,
        static_cast<unsigned long long>(cc::GetTrackedResourcePoolBytes()));
  if (!content::GpuDataManager::Initialized())
    return;
  content::GpuDataManager::GetInstance()->RequestVideoMemoryUsageStatsUpdate(
      base::BindOnce([](unsigned sample, const gpu::VideoMemoryUsageStats& stats) {
        NoteF("webapp: memory gpu_sample=%u gpu_tracked=%llu gpu_processes=%llu",
              sample, static_cast<unsigned long long>(stats.bytes_allocated),
              static_cast<unsigned long long>(stats.process_map.size()));
      }, sample));
}

void VwTab::Navigate(const GURL& url) {
  if (!url.is_valid()) {
    return;
  }
  content::NavigationController::LoadURLParams params(url);
  params.transition_type = ui::PageTransitionFromInt(
      ui::PAGE_TRANSITION_TYPED | ui::PAGE_TRANSITION_FROM_ADDRESS_BAR);
  params.override_user_agent =
      desktop_ ? content::NavigationController::UA_OVERRIDE_TRUE
               : content::NavigationController::UA_OVERRIDE_FALSE;
  contents_->GetController().LoadURLWithParams(params);
  contents_->Focus();
}

void VwTab::GoBack() {
  if (contents_->GetController().CanGoBack()) {
    contents_->GetController().GoBack();
  }
}

void VwTab::GoForward() {
  if (contents_->GetController().CanGoForward()) {
    contents_->GetController().GoForward();
  }
}

void VwTab::Reload() {
  // No repost warning to show: a page reached by a form is posted again.
  contents_->GetController().Reload(content::ReloadType::NORMAL,
                                    /*check_for_repost=*/false);
}

void VwTab::SetDesktopMode(bool desktop) {
  if (desktop == desktop_) {
    return;
  }
  desktop_ = desktop;
  content::NavigationController& controller = contents_->GetController();
  content::NavigationEntry* entry = controller.GetLastCommittedEntry();
  if (entry) {
    entry->SetIsOverridingUserAgent(desktop);
  }
  // The viewport and text-size settings (OverrideWebPreferences), which go
  // with the reload below: a page is never laid out by the other mode's
  // rules for longer than that.
  contents_->OnWebPreferencesChanged();
  if (!entry || entry->IsInitialEntry()) {
    return;
  }
  if (entry->GetHasPostData()) {
    // LoadOriginalRequestURL would ask for a repost warning there is no
    // dialog for, and do nothing.
    controller.Reload(content::ReloadType::NORMAL, /*check_for_repost=*/false);
  } else {
    // From the URL first asked for, so that a mobile redirect (m.example.com)
    // is undone, as Chrome's "Desktop site" does.
    controller.LoadOriginalRequestURL();
  }
}

// static
VwTab* VwTab::FromWebContents(content::WebContents* contents) {
  // Every WebContents here is a tab's, and its delegate is the tab.
  return contents ? static_cast<VwTab*>(contents->GetDelegate()) : nullptr;
}

void VwTab::Stop() {
  contents_->Stop();
}

bool VwTab::CanGoBack() {
  return contents_->GetController().CanGoBack();
}

bool VwTab::CanDiscard(const char** why) {
  content::NavigationController& controller = contents_->GetController();
  content::NavigationEntry* entry = controller.GetLastCommittedEntry();
  const char* reason = nullptr;
  if (discarded_) {
    reason = "unloaded already";
  } else if (!entry || entry->IsInitialEntry()) {
    // Nothing to come back to; and a window a page opened and wrote into
    // itself has no more than this.
    reason = "no page of its own loaded";
  } else if (controller.GetPendingEntry()) {
    // It would come back at the page it is leaving.
    reason = "on its way to another page";
  } else if (entry->GetHasPostData()) {
    // Such a page is loaded again from the cache only, which seldom has
    // the answer to a form: it would come back as ERR_CACHE_MISS.
    reason = "the page is the answer to a form";
  } else if (entry->GetURL().SchemeIsBlob()) {
    // The page that made the blob may be gone, and the blob with it.
    reason = "the page was made by a script (blob:)";
  } else if (fullscreen_ || contents_->HasPictureInPictureVideo()) {
    reason = "fullscreen or picture in picture";
  } else if (contents_->IsCurrentlyAudible()) {
    reason = "playing sound";
  } else if (contents_->IsBeingCaptured()) {
    reason = "being captured";
  } else if (browser_->dialogs()->HasPending(contents_.get())) {
    reason = "a dialog or a file chooser is open";
  } else if (DownloadComingInFrom(contents_.get())) {
    reason = "a download it started is coming in";
  }
  if (why) {
    *why = reason;
  }
  return !reason;
}

void VwTab::Discard() {
  content::WebContents::CreateParams params(contents_->GetBrowserContext());
  params.initially_hidden = true;
  params.desired_renderer_state =
      content::WebContents::CreateParams::kNoRendererProcess;
  params.last_active_time = contents_->GetLastActiveTime();
  params.last_active_time_ticks = contents_->GetLastActiveTimeTicks();
  std::unique_ptr<content::WebContents> empty =
      content::WebContents::Create(params);
  // needs_reload: the current entry is loaded when the WebContents is first
  // shown (NavigationController::SetActive, from VwBrowser::SelectTab's
  // Show), and as a restore: from the cache where it can be, scrolled to
  // where the page was. This is what desktop Chrome does to a tab it
  // discards (TabLifecycleUnit::FinishDiscard).
  empty->GetController().CopyStateFrom(&contents_->GetController(),
                                       /*needs_reload=*/true);
  // document.wasDiscarded, for the page when it is back.
  empty->SetWasDiscarded(true);

  browser_->dialogs()->ForgetContents(contents_.get());
  contents_->SetDelegate(nullptr);
  Observe(nullptr);
  // The page goes here: its frames, layers and tiles with the WebContents,
  // its documents and scripts at the renderer's next full collection.
  contents_ = std::move(empty);
  AttachContents();
  discarded_ = true;
}

void VwTab::ExitFullscreen() {
  if (fullscreen_) {
    contents_->ExitFullscreen(/*will_cause_resize=*/true);
  }
}

void VwTab::ReportState(bool force) {
  const GURL& url = contents_->GetVisibleURL();
  std::string url_text = url.is_valid() ? url.spec() : std::string();
  if (url_text == "about:blank") {
    url_text.clear();  // the shell shows its placeholder instead
  }
  std::string title = base::UTF16ToUTF8(contents_->GetTitle());
  const bool loading = contents_->IsLoading();
  // -1: the page is unloaded (venetium_w10m_events.tab_state).
  const float progress =
      discarded_ ? -1.0f
      : loading  ? static_cast<float>(contents_->GetLoadProgress())
                 : 1.0f;
  auto& controller = contents_->GetController();
  const bool can_back = controller.CanGoBack();
  const bool can_forward = controller.CanGoForward();
  bool secure = false;
  if (content::NavigationEntry* entry = controller.GetVisibleEntry()) {
    const content::SSLStatus& ssl = entry->GetSSL();
    secure = url.SchemeIs("https") && ssl.certificate &&
             !net::IsCertStatusError(ssl.cert_status) &&
             !(ssl.content_status &
               content::SSLStatus::RAN_INSECURE_CONTENT);
  }
  const int flags = (loading ? 1 : 0) | (can_back ? 2 : 0) |
                    (can_forward ? 4 : 0) | (secure ? 8 : 0);
  // Progress moves in small steps; a tenth is enough for a bar.
  const bool progress_moved = std::abs(progress - reported_progress_) >= 0.1f ||
                              (progress == 1.0f) != (reported_progress_ == 1.0f);
  if (!force && url_text == reported_url_ && title == reported_title_ &&
      flags == reported_flags_ && !progress_moved) {
    return;
  }
  reported_url_ = url_text;
  reported_title_ = title;
  reported_flags_ = flags;
  reported_progress_ = progress;
  browser_->OnTabStateChanged(this);
  venetium_w10m_events events = VwEngine::Get()->events();
  if (events.tab_state) {
    events.tab_state(id_, url_text.c_str(), title.c_str(), progress,
                     loading ? 1 : 0, can_back ? 1 : 0, can_forward ? 1 : 0,
                     secure ? 1 : 0);
  }
}

// --- content::WebContentsDelegate -------------------------------------------

content::WebContents* VwTab::OpenURLFromTab(
    content::WebContents* source,
    const content::OpenURLParams& params,
    base::OnceCallback<void(content::NavigationHandle&)>
        navigation_handle_callback) {
  content::WebContents* target = nullptr;
  switch (params.disposition) {
    case WindowOpenDisposition::CURRENT_TAB:
      target = source;
      break;
    case WindowOpenDisposition::NEW_POPUP:
    case WindowOpenDisposition::NEW_WINDOW:
    case WindowOpenDisposition::NEW_FOREGROUND_TAB:
    case WindowOpenDisposition::NEW_BACKGROUND_TAB: {
      const bool select =
          params.disposition != WindowOpenDisposition::NEW_BACKGROUND_TAB;
      VwTab* tab = browser_->CreateTab(VwEngine::Get()->NextTabId(), GURL(),
                                       select, id_);
      target = tab ? tab->contents() : nullptr;
      break;
    }
    default:
      return nullptr;
  }
  if (!target) {
    return nullptr;
  }
  base::WeakPtr<content::NavigationHandle> handle =
      target->GetController().LoadURLWithParams(
          content::NavigationController::LoadURLParams(params));
  if (navigation_handle_callback && handle) {
    std::move(navigation_handle_callback).Run(*handle);
  }
  return target;
}

content::WebContents* VwTab::AddNewContents(
    content::WebContents* source,
    std::unique_ptr<content::WebContents> new_contents,
    const GURL& target_url,
    WindowOpenDisposition disposition,
    const blink::mojom::WindowFeatures& window_features,
    bool user_gesture,
    bool* was_blocked) {
  // Every window a page opens is a tab, sized windows (sign-in popups)
  // included: the opener relation stays, so window.opener and
  // window.close() work as the page expects.
  content::WebContents* result = new_contents.get();
  const bool select = disposition != WindowOpenDisposition::NEW_BACKGROUND_TAB;
  browser_->AdoptContents(std::move(new_contents), id_, select);
  return result;
}

void VwTab::ActivateContents(content::WebContents* contents) {
  browser_->SelectTab(id_);
}

void VwTab::CloseContents(content::WebContents* source) {
  // After this returns: the tab owns |source|.
  browser_->CloseTabSoon(id_);
}

void VwTab::LoadingStateChanged(content::WebContents* source,
                                bool should_show_loading_ui) {
  ReportState();
}

void VwTab::NavigationStateChanged(content::WebContents* source,
                                   content::InvalidateTypes changed_flags) {
  ReportState();
}

void VwTab::VisibleSecurityStateChanged(content::WebContents* source) {
  ReportState();
}

bool VwTab::CanEnterFullscreenModeForTab(
    content::RenderFrameHost* requesting_frame) {
  return true;
}

void VwTab::EnterFullscreenModeForTab(
    content::RenderFrameHost* requesting_frame,
    const blink::mojom::FullscreenOptions& options) {
  if (fullscreen_) {
    return;
  }
  fullscreen_ = true;
  NoteF("tab %d: fullscreen", id_);
  browser_->OnFullscreenChanged(this, true);
}

void VwTab::ExitFullscreenModeForTab(content::WebContents* web_contents) {
  if (!fullscreen_) {
    return;
  }
  fullscreen_ = false;
  NoteF("tab %d: fullscreen off", id_);
  browser_->OnFullscreenChanged(this, false);
}

bool VwTab::IsFullscreenForTabOrPending(
    const content::WebContents* web_contents) {
  return fullscreen_;
}

content::JavaScriptDialogManager* VwTab::GetJavaScriptDialogManager(
    content::WebContents* source) {
  return browser_->dialogs();
}

void VwTab::RunFileChooser(content::RenderFrameHost* render_frame_host,
                           scoped_refptr<content::FileSelectListener> listener,
                           const blink::mojom::FileChooserParams& params) {
  browser_->dialogs()->ChooseFiles(contents_.get(), std::move(listener),
                                   params);
}

void VwTab::RequestMediaAccessPermission(
    content::WebContents* web_contents,
    const content::MediaStreamRequest& request,
    content::MediaResponseCallback callback) {
  // Camera and microphone come through the shell's capture consent later;
  // until then a page is told no, as a desktop browser says when the person
  // blocks it.
  NoteF("tab %d: camera/microphone requested, denied for now", id_);
  std::move(callback).Run(blink::mojom::StreamDevicesSet(),
                          blink::mojom::MediaStreamRequestResult::PERMISSION_DENIED,
                          nullptr);
}

bool VwTab::CheckMediaAccessPermission(
    content::RenderFrameHost* render_frame_host,
    const url::Origin& security_origin,
    blink::mojom::MediaStreamType type) {
  return false;
}

void VwTab::BeforeUnloadFired(content::WebContents* tab,
                              bool proceed,
                              bool* proceed_to_fire_unload) {
  *proceed_to_fire_unload = proceed;
}

// --- content::WebContentsObserver -------------------------------------------

void VwTab::LoadProgressChanged(double progress) {
  ReportState();
}

void VwTab::TitleWasSet(content::NavigationEntry* entry) {
  ReportState();
}

bool VwTab::AuthorizeWebAppOrigin(const url::Origin& exact_origin) {
  return webapp_document_state_.Authorize(id_, exact_origin);
}

void VwTab::InheritWebAppOrigin(const VwTab& opener) {
  // Only an already committed, authorized opener can grant its exact HTTPS
  // origin. The child still needs its own matching commit and document token.
  if (const auto* current = opener.webapp_document_state_.current(opener.id_))
    webapp_document_state_.Authorize(id_, current->origin);
}

bool VwTab::AcceptWebAppPostEvent(
    content::RenderFrameHost* source_frame,
    const std::string& document_token, const std::string& event_type,
    const std::string& event_data) {
  if (!source_frame || source_frame != contents_->GetPrimaryMainFrame() ||
      !source_frame->IsInPrimaryMainFrame() || event_type.empty() ||
      event_type.size() > 128 || event_data.size() > 65536) {
    return false;
  }
  const bool game_share = event_type == "share_score" || event_type == "share_game";
  if (event_type != "sendData" && !game_share && event_type.compare(0, 8, "web_app_") != 0)
    return false;
  // Telegram's games.js sends an empty string for these legacy events.
  if (game_share && event_data != "\"\"" && event_data != "{}")
    return false;
  if (!base::JSONReader::Read(event_data, base::JSON_PARSE_RFC))
    return false;
  const url::Origin& actual_origin = source_frame->GetLastCommittedOrigin();
  if (!webapp_document_state_.Accepts(id_, actual_origin, document_token, true))
    return false;
  initial_page_event_seen_ = true;
  if (initial_retry_timer_.IsRunning()) {
    Note("webapp: initial retry cancelled");
    initial_retry_timer_.Stop();
  }
  VwEngine::Get()->NotifyWebAppPostEvent(
      id_, actual_origin.Serialize(), document_token, event_type, event_data);
  return true;
}

void VwTab::SendWebAppEvent(const std::string& event_type,
                            const std::string& event_data) {
  const auto* current = webapp_document_state_.current(id_);
  if (!current || !webapp_frame_remote_.is_bound())
    return;
  webapp_frame_remote_->DeliverEvent(current->token.ToString(), event_type,
                                     event_data);
}

void VwTab::DidStartNavigation(content::NavigationHandle* navigation_handle) {
  if (navigation_handle->IsInPrimaryMainFrame()) {
    // The host creates the tab with about:blank before navigating to the
    // authorized app. That bootstrap navigation must not consume the retry.
    if (initial_navigation_started_) {
      if (initial_retry_timer_.IsRunning()) Note("webapp: initial retry cancelled");
      initial_retry_timer_.Stop();
      initial_retry_eligible_ = false;
    } else if (!navigation_handle->GetURL().IsAboutBlank()) {
      initial_navigation_started_ = true;
    }
  }
  if (navigation_handle->IsInPrimaryMainFrame() &&
      !navigation_handle->IsSameDocument()) {
    diagnostic_redirect_noted_ = false;
    if (diagnostic_lifecycle_count_ < 96) {
      ++diagnostic_lifecycle_count_;
      Note("webapp: lifecycle stage=nav_start");
    }
    diagnostic_console_mask_ = 0;
    diagnostic_resource_mask_ = 0;
    diagnostic_script_mask_ = 0;
    diagnostic_connection_mask_ = 0;
    diagnostic_subframe_count_ = 0;
    diagnostic_net_error_count_ = 0;
    diagnostic_games_sdk_ = false;
  }
  const auto* old_current = webapp_document_state_.current(id_);
  const auto* old_pending = webapp_document_state_.pending(id_);
  // Subframes and same-document navigations do not replace the primary document.
  // Revoking here would disconnect its bridge without issuing a new token.
  if (navigation_handle->IsInPrimaryMainFrame() &&
      !navigation_handle->IsSameDocument() && webapp_frame_remote_.is_bound()) {
    if (old_current)
      webapp_frame_remote_->RevokeDocument(old_current->token.ToString());
    if (old_pending &&
        (!old_current || old_pending->token != old_current->token)) {
      webapp_frame_remote_->RevokeDocument(old_pending->token.ToString());
    }
  }
  webapp_document_state_.NavigationStarted(
      id_, navigation_handle->GetNavigationId(),
      navigation_handle->IsInPrimaryMainFrame(),
      navigation_handle->IsSameDocument());
  if (navigation_handle->IsInPrimaryMainFrame() &&
      !navigation_handle->IsSameDocument()) {
    webapp_frame_remote_.reset();
  }
  // An unloaded tab's page is on its way back: the tab was selected, or
  // sent somewhere while out of sight.
  if (discarded_ && navigation_handle->IsInPrimaryMainFrame()) {
    discarded_ = false;
    NoteF("tab %d: loaded again", id_);
    ReportState(true);
  }
}

void VwTab::DidRedirectNavigation(
    content::NavigationHandle* navigation_handle) {
  if (navigation_handle->IsInPrimaryMainFrame() &&
      !diagnostic_redirect_noted_) {
    diagnostic_redirect_noted_ = true;
    if (diagnostic_lifecycle_count_ < 96) {
      ++diagnostic_lifecycle_count_;
      Note("webapp: lifecycle stage=nav_redirect");
    }
  }
  webapp_document_state_.Redirected(
      id_, navigation_handle->GetNavigationId(),
      navigation_handle->IsInPrimaryMainFrame());
}

void VwTab::ReadyToCommitNavigation(
    content::NavigationHandle* navigation_handle) {
  if (!navigation_handle->IsInPrimaryMainFrame() ||
      navigation_handle->IsSameDocument()) {
    return;
  }
  content::RenderFrameHost* rfh = navigation_handle->GetRenderFrameHost();
  if (!rfh) {
    if (diagnostic_lifecycle_count_ < 96) {
      ++diagnostic_lifecycle_count_;
      Note("webapp: lifecycle stage=nav_ready authorized=0");
    }
    return;
  }
  const url::Origin final_origin =
      url::Origin::Create(navigation_handle->GetURL());
  auto pending = webapp_document_state_.PrepareCommit(
      id_, navigation_handle->GetNavigationId(), final_origin, true, false);
  if (diagnostic_lifecycle_count_ < 96) {
    ++diagnostic_lifecycle_count_;
    NoteF("webapp: lifecycle stage=nav_ready authorized=%d",
          pending.has_value());
  }
  if (!pending)
    return;

  webapp_frame_remote_.reset();
  rfh->GetRemoteAssociatedInterfaces()->GetInterface(
      webapp_frame_remote_.BindNewEndpointAndPassReceiver());
  webapp_frame_remote_->ConfigureDocument(pending->token.ToString(),
                                          pending->origin.Serialize());
}

void VwTab::DidFinishNavigation(content::NavigationHandle* navigation_handle) {
  if (!navigation_handle->IsInPrimaryMainFrame() &&
      !navigation_handle->IsSameDocument() &&
      (webapp_document_state_.current(id_) ||
       webapp_document_state_.pending(id_))) {
    const int net_error = navigation_handle->GetNetErrorCode();
    const auto* headers = navigation_handle->GetResponseHeaders();
    const int http_status = headers ? headers->response_code() : 0;
    if (net_error < 0 || http_status >= 400 ||
        navigation_handle->IsErrorPage()) {
      NoteSubframeFailure(1, net_error, http_status,
                          navigation_handle->GetURL());
    }
  }
  if (navigation_handle->IsInPrimaryMainFrame() &&
      !navigation_handle->IsSameDocument()) {
    content::RenderFrameHost* rfh = navigation_handle->GetRenderFrameHost();
    const bool current_primary = navigation_handle->HasCommitted() &&
        !navigation_handle->IsErrorPage() && rfh &&
        rfh == contents_->GetPrimaryMainFrame();
    const auto* pending_document = webapp_document_state_.pending(id_);
    const std::string pending_token = pending_document
        ? pending_document->token.ToString() : std::string();
    const url::Origin committed_origin = current_primary
        ? rfh->GetLastCommittedOrigin() : url::Origin();
    const bool accepted = webapp_document_state_.Commit(
        id_, navigation_handle->GetNavigationId(), committed_origin,
        current_primary, current_primary, false);
    if (diagnostic_lifecycle_count_ < 96) {
      ++diagnostic_lifecycle_count_;
      NoteF("webapp: lifecycle stage=nav_finish committed=%d error=%d authorized=%d",
            navigation_handle->HasCommitted(), navigation_handle->IsErrorPage(),
            accepted);
    }
    if (accepted) {
      if (const auto* current = webapp_document_state_.current(id_)) {
        // Bounded requests per committed authorized document; weak pointers and
        // token checks discard work after navigation or tab destruction.
        for (unsigned sample = 0; sample < 4; ++sample) {
          base::SingleThreadTaskRunner::GetCurrentDefault()->PostDelayedTask(
              FROM_HERE, base::BindOnce(&VwTab::SampleGpuMemory,
                                       weak_factory_.GetWeakPtr(),
                                       current->token, sample),
              base::Seconds(sample == 0 ? 2 : sample == 1 ? 5 : sample == 2 ? 12 : 18));
        }
      }
    }
    if (accepted && initial_retry_eligible_ && !initial_document_token_) {
      if (const auto* current = webapp_document_state_.current(id_)) {
        initial_document_token_ = current->token;
        initial_interaction_ = contents_->GetLastInteractionTimeTicks();
      }
    }
    if (!accepted) {
      if (!pending_token.empty() && webapp_frame_remote_.is_bound())
        webapp_frame_remote_->RevokeDocument(pending_token);
      webapp_frame_remote_.reset();
    }
  }
  if (navigation_handle->IsInPrimaryMainFrame()) {
    if (navigation_handle->IsErrorPage()) {
      NoteF("tab %d: navigation failed, net error %d", id_,
            navigation_handle->GetNetErrorCode());
    } else if (navigation_handle->HasCommitted()) {
      NoteF("tab %d: navigation committed", id_);
    }
  }
  ReportState();
}

void VwTab::NoteSubframeFailure(unsigned stage, int net_error,
                                int http_status, const GURL& resource_url) {
  if (stage > 1 || diagnostic_subframe_count_ >= 8) return;
  const int safe_net = net_error >= -999 && net_error <= 0 ? net_error : -1000;
  const int safe_http = http_status >= 100 && http_status <= 599
                            ? http_status : 0;
  const auto* primary = contents_->GetPrimaryMainFrame();
  const url::Origin resource = url::Origin::Create(resource_url);
  const url::Origin document = primary ? primary->GetLastCommittedOrigin()
                                       : url::Origin();
  const unsigned relation = resource.opaque() || document.opaque()
      ? 2 : (resource.IsSameOriginWith(document) ? 0 : 1);
  for (unsigned index = 0; index < diagnostic_subframe_count_; ++index) {
    const auto& seen = diagnostic_subframe_keys_[index];
    if (seen.stage == stage && seen.net_error == safe_net &&
        seen.http_status == safe_http && seen.relation == relation) return;
  }
  diagnostic_subframe_keys_[diagnostic_subframe_count_++] =
      {stage, safe_net, safe_http, relation};
  constexpr const char* stages[] = {"resource", "navigation"};
  constexpr const char* relations[] = {"same", "cross", "unknown"};
  NoteF("webapp: subframe detail stage=%s net=%d http=%d origin=%s",
        stages[stage], safe_net, safe_http, relations[relation]);
}

// Console messages and URLs can contain credentials. Inspect a bounded prefix
// only to choose a fixed category; never emit the message or its metadata.
void VwTab::OnDidAddMessageToConsole(
    content::RenderFrameHost* source_frame,
    blink::mojom::ConsoleMessageLevel log_level,
    const std::u16string& message, int32_t,
    const std::u16string&, const std::optional<std::u16string>&) {
  if (source_frame != contents_->GetPrimaryMainFrame() ||
      (!webapp_document_state_.current(id_) && !webapp_document_state_.pending(id_)) ||
      log_level != blink::mojom::ConsoleMessageLevel::kError) {
    return;
  }
  std::u16string prefix = message.substr(0, 256);
  for (auto& ch : prefix) {
    if (ch >= u'A' && ch <= u'Z')
      ch += u'a' - u'A';
  }
  unsigned category = 0;
  const char* label = "other";
  if (prefix.find(u"webassembly") != std::u16string::npos ||
      prefix.find(u"wasm") != std::u16string::npos) {
    category = 1; label = "wasm";
  } else if (prefix.find(u"syntaxerror") != std::u16string::npos) {
    category = 2; label = "syntax";
  } else if (prefix.find(u"referenceerror") != std::u16string::npos) {
    category = 3; label = "reference";
  } else if (prefix.find(u"typeerror") != std::u16string::npos) {
    category = 4; label = "type";
  } else if (prefix.find(u"securityerror") != std::u16string::npos) {
    category = 5; label = "security";
  } else if (prefix.find(u"failed to load") != std::u16string::npos ||
             prefix.find(u"err_") != std::u16string::npos) {
    category = 6; label = "load";
  }
  const uint32_t bit = 1u << category;
  if (!(diagnostic_console_mask_ & bit)) {
    diagnostic_console_mask_ |= bit;
    NoteF("webapp: console category=%s", label);
  }
}

void VwTab::ResourceLoadComplete(
    content::RenderFrameHost* render_frame_host,
    const content::GlobalRequestID&,
    const blink::mojom::ResourceLoadInfo& info) {
  if (!webapp_document_state_.current(id_) && !webapp_document_state_.pending(id_))
    return;
  if (render_frame_host != contents_->GetPrimaryMainFrame()) {
    // Embedded games may load in child frames. Observe failures only, without
    // forwarding URLs or changing navigation and bridge permissions.
    const bool network_error = info.net_error < 0;
    const bool http_error = info.http_status_code >= 400;
    if (network_error || http_error) {
      NoteSubframeFailure(0, info.net_error, info.http_status_code,
                          info.original_url);
      // Record only the request kind and failure class. A child frame can
      // fail independently of the authorized main document; no URL, method,
      // origin or response body leaves the engine.
      using Destination = network::mojom::RequestDestination;
      unsigned destination = 5;
      const char* destination_name = "other";
      switch (info.request_destination) {
        case Destination::kScript:
          destination = 0; destination_name = "script"; break;
        case Destination::kImage:
          destination = 1; destination_name = "image"; break;
        case Destination::kStyle:
          destination = 2; destination_name = "style"; break;
        case Destination::kDocument:
        case Destination::kFrame:
        case Destination::kIframe:
          destination = 3; destination_name = "document"; break;
        case Destination::kEmpty:
          destination = 4; destination_name = "fetch"; break;
        default: break;
      }
      const uint32_t destination_bit =
          1u << (16 + destination * 2 + (network_error ? 0 : 1));
      if (!(diagnostic_resource_mask_ & destination_bit)) {
        diagnostic_resource_mask_ |= destination_bit;
        NoteF("webapp: subframe destination=%s failure=%s",
              destination_name, network_error ? "network" : "http");
      }
      if (info.request_destination == network::mojom::RequestDestination::kImage &&
          !(diagnostic_resource_mask_ & (1u << 14))) {
        diagnostic_resource_mask_ |= 1u << 14;
        Note("webapp: resource category=image failure=subframe");
      }
    }
    const uint32_t bit = 1u << (network_error ? 10 : 11);
    if ((network_error || http_error) && !(diagnostic_resource_mask_ & bit)) {
      diagnostic_resource_mask_ |= bit;
      NoteF("webapp: subframe failure=%s", network_error ? "network" : "http");
    }
    return;
  }
  const bool network_error = info.net_error < 0;
  const bool http_error = info.http_status_code >= 400;
  if (!network_error && !http_error)
    return;
  unsigned category = 4;
  const char* label = "other";
  using Destination = network::mojom::RequestDestination;
  switch (info.request_destination) {
    case Destination::kDocument: category = 0; label = "main"; break;
    case Destination::kScript: category = 1; label = "script"; break;
    case Destination::kStyle: category = 2; label = "style"; break;
    case Destination::kImage: category = 6; label = "image"; break;
    case Destination::kEmpty: category = 3; label = "fetch"; break;
    default: break;
  }
  if (info.request_destination == Destination::kScript) {
    // The local SDK is permitted only for this exact resource when the
    // network service explicitly reports a local-network access block.
    // CSP, certificate, HTTP and other failures must remain failures.
    if (info.net_error == net::ERR_BLOCKED_BY_LOCAL_NETWORK_ACCESS_CHECKS &&
        IsOfficialTelegramSdk(info.original_url) && webapp_frame_remote_.is_bound()) {
      const auto* current = webapp_document_state_.current(id_);
      if (current) webapp_frame_remote_->AllowBundledSdk(current->token.ToString());
    }
    if (info.net_error == net::ERR_CONNECTION_RESET) {
      const auto resource = url::Origin::Create(info.original_url);
      const auto& document = render_frame_host->GetLastCommittedOrigin();
      const char* category = IsOfficialTelegramGamesSdk(info.original_url)
          ? "telegram_games"
          : IsOfficialTelegramSdk(info.original_url) ? "telegram_web"
          : resource.opaque() || document.opaque() ? "unknown"
          : resource.IsSameOriginWith(document) ? "same" : "cross";
      NoteF("webapp: script reset origin=%s", category);
    }
    // Retry only a reset of a cross-origin script in the first authorized
    // document. A later navigation, interaction or page event cancels it.
    const auto* current = webapp_document_state_.current(id_);
    const auto& document_origin = render_frame_host->GetLastCommittedOrigin();
    const url::Origin resource_origin = url::Origin::Create(info.original_url);
    auto* entry = contents_->GetController().GetLastCommittedEntry();
    if (info.net_error == net::ERR_CONNECTION_RESET &&
        initial_retry_eligible_ && !initial_retry_attempted_ &&
        !initial_page_event_seen_ && initial_document_token_ && current &&
        current->token == *initial_document_token_ &&
        !resource_origin.opaque() && !document_origin.opaque() &&
        !resource_origin.IsSameOriginWith(document_origin) &&
        current->origin.IsSameOriginWith(document_origin) &&
        document_origin.scheme() == "https" &&
        contents_->GetLastInteractionTimeTicks() == initial_interaction_ &&
        entry && !entry->GetHasPostData() &&
        !contents_->GetController().GetPendingEntry()) {
      initial_retry_attempted_ = true;
      retry_entry_id_ = entry->GetUniqueID();
      initial_retry_timer_.Start(
          FROM_HERE, base::Seconds(2),
          base::BindOnce(&VwTab::RetryInitialDocument, weak_factory_.GetWeakPtr()));
      Note("webapp: initial retry scheduled");
    } else if (!initial_retry_attempted_ && info.net_error == net::ERR_CONNECTION_RESET &&
               !resource_origin.opaque() && !document_origin.opaque() &&
               !resource_origin.IsSameOriginWith(document_origin)) {
      // One fixed reason per tab. No URL, origin or page data is logged.
      if (!initial_retry_eligible_) NoteRetrySkip(1);
      else if (!initial_document_token_ || !current ||
               current->token != *initial_document_token_) NoteRetrySkip(2);
      else if (!current->origin.IsSameOriginWith(document_origin) ||
               document_origin.scheme() != "https") NoteRetrySkip(3);
      else if (contents_->GetLastInteractionTimeTicks() != initial_interaction_)
        NoteRetrySkip(5);
      else if (!entry || entry->GetHasPostData() ||
               contents_->GetController().GetPendingEntry()) NoteRetrySkip(6);
      else NoteRetrySkip(7);
    }
    if (info.net_error < 0 && info.net_error >= -999 &&
        net::IsOkOrDefinedError(info.net_error) &&
        diagnostic_net_error_count_ < 8) {
      const url::Origin resource_origin = url::Origin::Create(info.original_url);
      const url::Origin& document_origin = render_frame_host->GetLastCommittedOrigin();
      const unsigned relation = resource_origin.opaque() || document_origin.opaque()
          ? 2 : (resource_origin.IsSameOriginWith(document_origin) ? 0 : 1);
      const int key = -info.net_error * 3 + static_cast<int>(relation);
      bool seen = false;
      for (unsigned i = 0; i < diagnostic_net_error_count_; ++i)
        seen |= diagnostic_net_errors_[i] == key;
      if (!seen) {
        diagnostic_net_errors_[diagnostic_net_error_count_++] = key;
        const char* const relations[] = {"same", "cross", "unknown"};
        NoteF("webapp: script net=%d origin=%s", info.net_error, relations[relation]);
      }
    }
    if (!diagnostic_games_sdk_ && IsOfficialTelegramGamesSdk(info.original_url)) {
      diagnostic_games_sdk_ = true;
      NoteF("webapp: games sdk failed");
    }
    unsigned connection_index = 0;
    if (const char* connection = ConnectionFailureName(info.net_error, &connection_index)) {
      const url::Origin resource_origin = url::Origin::Create(info.original_url);
      const url::Origin& document_origin = render_frame_host->GetLastCommittedOrigin();
      const unsigned relation = resource_origin.opaque() || document_origin.opaque()
          ? 2 : (resource_origin.IsSameOriginWith(document_origin) ? 0 : 1);
      const uint32_t connection_bit = 1u << (connection_index * 3 + relation);
      if (!(diagnostic_connection_mask_ & connection_bit)) {
        diagnostic_connection_mask_ |= connection_bit;
        const char* const relations[] = {"same", "cross", "unknown"};
        NoteF("webapp: connection failure=%s origin=%s", connection, relations[relation]);
      }
    }
    const ScriptFailure failure = ClassifyScriptFailure(info.net_error, info.http_status_code);
    const bool sdk = IsOfficialTelegramSdk(info.original_url);
    const uint32_t bit = 1u << (static_cast<unsigned>(failure) * 2 + (sdk ? 1 : 0));
    if (!(diagnostic_script_mask_ & bit)) {
      diagnostic_script_mask_ |= bit;
      NoteF("webapp: script failure=%s sdk=%d", ScriptFailureName(failure), sdk);
      // Correlate the error with the exact official SDK, without its URL.
      if (sdk && info.net_error < 0 && info.net_error >= -999 &&
          net::IsOkOrDefinedError(info.net_error)) {
        NoteF("webapp: sdk net=%d", info.net_error);
      }
    }
  }
  const uint32_t bit = 1u << (category * 2 + (network_error ? 0 : 1));
  if (!(diagnostic_resource_mask_ & bit)) {
    diagnostic_resource_mask_ |= bit;
    NoteF("webapp: resource category=%s failure=%s", label,
          network_error ? "network" : "http");
  }
}

void VwTab::NoteRetrySkip(unsigned reason) {
  if (retry_skip_noted_ || reason < 1 || reason > 8) return;
  retry_skip_noted_ = true;
  NoteF("webapp: retry skip=%u", reason);
}

void VwTab::RetryInitialDocument() {
  const auto* current = webapp_document_state_.current(id_);
  auto& controller = contents_->GetController();
  const auto* entry = controller.GetLastCommittedEntry();
  auto* frame = contents_->GetPrimaryMainFrame();
  if (!initial_retry_eligible_ || !initial_retry_attempted_ ||
      initial_page_event_seen_ || !initial_document_token_ || !current ||
      current->token != *initial_document_token_ || !frame ||
      !current->origin.IsSameOriginWith(frame->GetLastCommittedOrigin()) ||
      current->origin.scheme() != "https" ||
      contents_->GetLastInteractionTimeTicks() != initial_interaction_ ||
      controller.GetPendingEntry() || !entry || entry->GetHasPostData() ||
      entry->GetUniqueID() != retry_entry_id_) {
    NoteRetrySkip(8);
    return;
  }
  // Preserve certificate checks and normal reload policy. Never repost.
  Note("webapp: initial retry reset");
  controller.Reload(content::ReloadType::NORMAL, /*check_for_repost=*/true);
}

void VwTab::PrimaryMainFrameRenderProcessGone(base::TerminationStatus status) {
  NoteF("tab %d: renderer gone, status %d", id_, static_cast<int>(status));
  ReportState(true);
}

}  // namespace venetium_w10m
