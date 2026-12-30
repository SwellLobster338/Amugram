// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).
//
// A tab: one WebContents, its delegate and its observer. What the shell
// shows about it -- URL, title, progress, whether back and forward can go
// anywhere, whether the page is secure -- is sent whenever it changes
// (venetium_w10m_events.tab_state). Windows a page opens become tabs.

#ifndef VENETIUM_W10M_BROWSER_VW_TAB_H_
#define VENETIUM_W10M_BROWSER_VW_TAB_H_

#include <stdint.h>

#include <memory>
#include <optional>
#include <string>

#include "base/memory/raw_ptr.h"
#include "base/memory/weak_ptr.h"
#include "base/timer/timer.h"
#include "mojo/public/cpp/bindings/associated_remote.h"
#include "base/time/time.h"
#include "content/public/browser/web_contents_delegate.h"
#include "content/public/browser/web_contents_observer.h"
#include "url/gurl.h"
#include "venetium_w10m/browser/webapp_document_state.h"
#include "venetium_w10m/common/telegram_webapp_bridge.mojom.h"

namespace aura {
class Window;
}

namespace venetium_w10m {

class VwBrowser;

class VwTab : public content::WebContentsDelegate,
              public content::WebContentsObserver {
 public:
  VwTab(VwBrowser* browser,
        int32_t id,
        int32_t opener,
        std::unique_ptr<content::WebContents> contents);
  VwTab(const VwTab&) = delete;
  VwTab& operator=(const VwTab&) = delete;
  ~VwTab() override;

  int32_t id() const { return id_; }
  int32_t opener() const { return opener_; }
  content::WebContents* contents() { return contents_.get(); }
  aura::Window* view();

  void Navigate(const GURL& url);
  void GoBack();
  void GoForward();
  void Reload();
  // Follows the desktop-site switch: the page shown is loaded again with
  // the other user agent and its viewport rules, both at once.
  void SetDesktopMode(bool desktop);
  // Whether this tab's pages are the desktop ones (OverrideWebPreferences).
  bool desktop() const { return desktop_; }
  // The tab a WebContents of this browser belongs to (its delegate), or null
  // while it is being made.
  static VwTab* FromWebContents(content::WebContents* contents);
  void Stop();
  bool CanGoBack();

  bool AuthorizeWebAppOrigin(const url::Origin& exact_origin);
  void InheritWebAppOrigin(const VwTab& opener);
  bool AcceptWebAppPostEvent(content::RenderFrameHost* source_frame,
      const std::string& document_token, const std::string& event_type,
      const std::string& event_data);
  void SendWebAppEvent(const std::string& event_type,
                       const std::string& event_data);

  // Whether the page can be unloaded now without the person losing what
  // loading it again does not bring back; |why|, if given, is set to what
  // is in the way (a literal, for the log) or to null.
  bool CanDiscard(const char** why);
  // Unloads the page to give its memory back. The WebContents is destroyed
  // and an empty one takes its place, holding a copy of the session history
  // -- the URL and the title with it, the scroll position, what was typed
  // into forms -- and set to load its current entry when it is next shown.
  // The view is a new window: the caller puts it in the root. Never from
  // inside one of this tab's own callbacks (CloseContents and the like): a
  // WebContents may not be destroyed while it is telling its observers.
  void Discard();
  // Unloaded, and not loading again yet.
  bool discarded() const { return discarded_; }

  // When the tab left the screen (when it was made, if it never was on it).
  base::TimeTicks last_seen() const { return last_seen_; }
  void set_last_seen(base::TimeTicks when) { last_seen_ = when; }

  bool fullscreen() const { return fullscreen_; }
  void ExitFullscreen();

  // Sends the tab's state to the shell if anything in it changed (or always,
  // with force).
  void ReportState(bool force = false);

  // content::WebContentsDelegate:
  content::WebContents* OpenURLFromTab(
      content::WebContents* source,
      const content::OpenURLParams& params,
      base::OnceCallback<void(content::NavigationHandle&)>
          navigation_handle_callback) override;
  content::WebContents* AddNewContents(
      content::WebContents* source,
      std::unique_ptr<content::WebContents> new_contents,
      const GURL& target_url,
      WindowOpenDisposition disposition,
      const blink::mojom::WindowFeatures& window_features,
      bool user_gesture,
      bool* was_blocked) override;
  void ActivateContents(content::WebContents* contents) override;
  void CloseContents(content::WebContents* source) override;
  void LoadingStateChanged(content::WebContents* source,
                           bool should_show_loading_ui) override;
  void NavigationStateChanged(content::WebContents* source,
                              content::InvalidateTypes changed_flags) override;
  void VisibleSecurityStateChanged(content::WebContents* source) override;
  bool CanEnterFullscreenModeForTab(
      content::RenderFrameHost* requesting_frame) override;
  void EnterFullscreenModeForTab(
      content::RenderFrameHost* requesting_frame,
      const blink::mojom::FullscreenOptions& options) override;
  void ExitFullscreenModeForTab(content::WebContents* web_contents) override;
  bool IsFullscreenForTabOrPending(
      const content::WebContents* web_contents) override;
  content::JavaScriptDialogManager* GetJavaScriptDialogManager(
      content::WebContents* source) override;
  void RunFileChooser(content::RenderFrameHost* render_frame_host,
                      scoped_refptr<content::FileSelectListener> listener,
                      const blink::mojom::FileChooserParams& params) override;
  void RequestMediaAccessPermission(
      content::WebContents* web_contents,
      const content::MediaStreamRequest& request,
      content::MediaResponseCallback callback) override;
  bool CheckMediaAccessPermission(content::RenderFrameHost* render_frame_host,
                                  const url::Origin& security_origin,
                                  blink::mojom::MediaStreamType type) override;
  void BeforeUnloadFired(content::WebContents* tab,
                         bool proceed,
                         bool* proceed_to_fire_unload) override;

  // content::WebContentsObserver:
  // (Its BeforeUnloadFired, unlike the delegate's above, is not needed.)
  using content::WebContentsObserver::BeforeUnloadFired;
  void LoadProgressChanged(double progress) override;
  void TitleWasSet(content::NavigationEntry* entry) override;
  void DidStartNavigation(
      content::NavigationHandle* navigation_handle) override;
  void DidRedirectNavigation(
      content::NavigationHandle* navigation_handle) override;
  void ReadyToCommitNavigation(
      content::NavigationHandle* navigation_handle) override;
  void DidFinishNavigation(
      content::NavigationHandle* navigation_handle) override;
  void OnDidAddMessageToConsole(
      content::RenderFrameHost* source_frame,
      blink::mojom::ConsoleMessageLevel log_level,
      const std::u16string& message, int32_t line_no,
      const std::u16string& source_id,
      const std::optional<std::u16string>& untrusted_stack_trace) override;
  void ResourceLoadComplete(
      content::RenderFrameHost* render_frame_host,
      const content::GlobalRequestID& request_id,
      const blink::mojom::ResourceLoadInfo& info) override;
  void PrimaryMainFrameRenderProcessGone(
      base::TerminationStatus status) override;

 private:
  void SampleGpuMemory(base::UnguessableToken document, unsigned sample);
  // Only numeric codes and a fixed origin relation leave the browser.
  void NoteSubframeFailure(unsigned stage, int net_error, int http_status,
                           const GURL& resource_url);
  void RetryInitialDocument();
  void NoteRetrySkip(unsigned reason);
  // Makes this tab the delegate and the observer of |contents_| and gives it
  // the tab's settings: for the WebContents the tab is made with, and for
  // the empty one that takes its place in Discard.
  void AttachContents();

  raw_ptr<VwBrowser> browser_;
  const int32_t id_;
  const int32_t opener_;
  std::unique_ptr<content::WebContents> contents_;
  WebAppDocumentState webapp_document_state_;
  mojo::AssociatedRemote<mojom::TelegramWebAppFrame> webapp_frame_remote_;
  // One bit per fixed diagnostic category, reset on primary navigation.
  uint32_t diagnostic_console_mask_ = 0;
  uint32_t diagnostic_resource_mask_ = 0;
  uint32_t diagnostic_script_mask_ = 0;
  uint32_t diagnostic_connection_mask_ = 0;
  struct SubframeFailureKey {
    unsigned stage = 0;
    int net_error = 0;
    int http_status = 0;
    unsigned relation = 0;
  };
  SubframeFailureKey diagnostic_subframe_keys_[8]{};
  unsigned diagnostic_subframe_count_ = 0;
  // Keep navigation notes finite even if a page repeatedly redirects itself.
  unsigned diagnostic_lifecycle_count_ = 0;
  // Only the first redirect of a main-frame navigation is logged.
  bool diagnostic_redirect_noted_ = false;
  // At most eight distinct (defined network error, origin relation) pairs.
  int diagnostic_net_errors_[8] = {};
  unsigned diagnostic_net_error_count_ = 0;
  bool diagnostic_games_sdk_ = false;
  // A single conservative retry for a reset during the initial document load.
  bool initial_navigation_started_ = false;
  bool initial_retry_eligible_ = true;
  bool initial_retry_attempted_ = false;
  bool initial_page_event_seen_ = false;
  bool retry_skip_noted_ = false;
  std::optional<base::UnguessableToken> initial_document_token_;
  base::TimeTicks initial_interaction_;
  int retry_entry_id_ = 0;
  base::OneShotTimer initial_retry_timer_;
  bool fullscreen_ = false;
  bool desktop_ = false;
  bool discarded_ = false;
  base::TimeTicks last_seen_ = base::TimeTicks::Now();
  base::WeakPtrFactory<VwTab> weak_factory_{this};

  // What the shell was last told.
  std::string reported_url_;
  std::string reported_title_;
  float reported_progress_ = -1;
  int reported_flags_ = -1;
};

}  // namespace venetium_w10m

#endif  // VENETIUM_W10M_BROWSER_VW_TAB_H_
