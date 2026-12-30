#include "venetium_w10m/browser/webapp_document_state.h"

#include <utility>

namespace venetium_w10m {
namespace {
bool IsCanonicalHttps(const url::Origin& origin) {
  return !origin.opaque() && origin.scheme() == "https" &&
         !origin.host().empty();
}
}  // namespace

bool WebAppDocumentState::Authorize(int32_t tab_id,
                                    const url::Origin& exact_origin) {
  if (tab_id <= 0 || !IsCanonicalHttps(exact_origin))
    return false;
  TabState& state = tabs_[tab_id];
  state.authorized_origin = exact_origin;
  state.pending.reset();
  state.current.reset();
  return true;
}

void WebAppDocumentState::NavigationStarted(int32_t tab_id,
                                            int64_t navigation_id,
                                            bool primary_main_frame,
                                            bool same_document) {
  if (!primary_main_frame || same_document)
    return;
  auto it = tabs_.find(tab_id);
  if (it == tabs_.end())
    return;
  TabState& state = it->second;
  state.latest_navigation_id = navigation_id;
  state.pending.reset();
  state.current.reset();
}

void WebAppDocumentState::Redirected(int32_t tab_id, int64_t navigation_id,
                                     bool primary_main_frame) {
  if (!primary_main_frame)
    return;
  auto it = tabs_.find(tab_id);
  if (it == tabs_.end() || it->second.latest_navigation_id != navigation_id)
    return;
  // A redirect invalidates any provisional document identity. ReadyToCommit
  // must mint a new token from the final URL after the last redirect.
  it->second.pending.reset();
}

std::optional<WebAppDocumentState::PendingDocument>
WebAppDocumentState::PrepareCommit(int32_t tab_id, int64_t navigation_id,
                                   const url::Origin& final_origin,
                                   bool primary_main_frame,
                                   bool same_document) {
  if (!primary_main_frame || same_document || !IsCanonicalHttps(final_origin))
    return std::nullopt;
  auto it = tabs_.find(tab_id);
  if (it == tabs_.end() || !it->second.authorized_origin ||
      it->second.latest_navigation_id != navigation_id ||
      *it->second.authorized_origin != final_origin) {
    return std::nullopt;
  }
  PendingDocument pending{navigation_id, final_origin,
                          base::UnguessableToken::Create()};
  it->second.pending = pending;
  return pending;
}

bool WebAppDocumentState::Commit(int32_t tab_id, int64_t navigation_id,
                                 const url::Origin& committed_origin,
                                 bool primary_main_frame, bool has_committed,
                                 bool same_document) {
  if (!primary_main_frame || same_document)
    return true;
  auto it = tabs_.find(tab_id);
  if (it == tabs_.end())
    return false;
  TabState& state = it->second;
  if (!has_committed) {
    if (state.pending && state.pending->navigation_id == navigation_id)
      state.pending.reset();
    return false;
  }
  if (!state.pending || state.pending->navigation_id != navigation_id ||
      state.pending->origin != committed_origin ||
      !state.authorized_origin ||
      *state.authorized_origin != committed_origin) {
    state.pending.reset();
    state.current.reset();
    return false;
  }
  state.current = CurrentDocument{state.pending->origin,
                                  state.pending->token};
  state.pending.reset();
  return true;
}

void WebAppDocumentState::ClearTab(int32_t tab_id) {
  tabs_.erase(tab_id);
}

bool WebAppDocumentState::Accepts(
    int32_t tab_id, const url::Origin& caller_origin,
    const base::UnguessableToken& document_token,
    bool is_primary_main_frame) const {
  if (!is_primary_main_frame)
    return false;
  auto it = tabs_.find(tab_id);
  return it != tabs_.end() && it->second.current &&
         it->second.current->origin == caller_origin &&
         it->second.current->token == document_token;
}

bool WebAppDocumentState::Accepts(
    int32_t tab_id, const url::Origin& caller_origin,
    const std::string& document_token, bool is_primary_main_frame) const {
  if (!is_primary_main_frame)
    return false;
  auto it = tabs_.find(tab_id);
  return it != tabs_.end() && it->second.current &&
         it->second.current->origin == caller_origin &&
         it->second.current->token.ToString() == document_token;
}

const WebAppDocumentState::PendingDocument* WebAppDocumentState::pending(
    int32_t tab_id) const {
  auto it = tabs_.find(tab_id);
  return it == tabs_.end() || !it->second.pending ? nullptr
                                                  : &*it->second.pending;
}

const WebAppDocumentState::CurrentDocument* WebAppDocumentState::current(
    int32_t tab_id) const {
  auto it = tabs_.find(tab_id);
  return it == tabs_.end() || !it->second.current ? nullptr
                                                  : &*it->second.current;
}

}  // namespace venetium_w10m
