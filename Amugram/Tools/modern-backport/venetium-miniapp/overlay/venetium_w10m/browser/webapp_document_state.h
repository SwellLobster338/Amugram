#ifndef VENETIUM_W10M_BROWSER_WEBAPP_DOCUMENT_STATE_H_
#define VENETIUM_W10M_BROWSER_WEBAPP_DOCUMENT_STATE_H_

#include <cstdint>
#include <map>
#include <optional>
#include <string>

#include "base/unguessable_token.h"
#include "url/origin.h"

namespace venetium_w10m {

// Browser-owned state for one Telegram Mini App origin grant per tab.
// Calls are UI-thread-only. This object never stores a launch URL or initData.
class WebAppDocumentState {
 public:
  struct PendingDocument {
    int64_t navigation_id = 0;
    url::Origin origin;
    base::UnguessableToken token;
  };
  struct CurrentDocument {
    url::Origin origin;
    base::UnguessableToken token;
  };

  bool Authorize(int32_t tab_id, const url::Origin& exact_origin);
  void NavigationStarted(int32_t tab_id, int64_t navigation_id,
                         bool primary_main_frame, bool same_document);
  void Redirected(int32_t tab_id, int64_t navigation_id,
                  bool primary_main_frame);
  std::optional<PendingDocument> PrepareCommit(
      int32_t tab_id, int64_t navigation_id, const url::Origin& final_origin,
      bool primary_main_frame, bool same_document);
  bool Commit(int32_t tab_id, int64_t navigation_id,
              const url::Origin& committed_origin,
              bool primary_main_frame, bool has_committed,
              bool same_document);
  void ClearTab(int32_t tab_id);
  bool Accepts(int32_t tab_id, const url::Origin& caller_origin,
               const base::UnguessableToken& document_token,
               bool is_primary_main_frame) const;
  bool Accepts(int32_t tab_id, const url::Origin& caller_origin,
               const std::string& document_token,
               bool is_primary_main_frame) const;
  const PendingDocument* pending(int32_t tab_id) const;
  const CurrentDocument* current(int32_t tab_id) const;

 private:
  struct TabState {
    std::optional<url::Origin> authorized_origin;
    int64_t latest_navigation_id = 0;
    std::optional<PendingDocument> pending;
    std::optional<CurrentDocument> current;
  };
  std::map<int32_t, TabState> tabs_;
};

}  // namespace venetium_w10m
#endif  // VENETIUM_W10M_BROWSER_WEBAPP_DOCUMENT_STATE_H_
