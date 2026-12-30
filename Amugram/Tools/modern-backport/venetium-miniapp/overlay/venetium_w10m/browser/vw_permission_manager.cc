// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).

#include "venetium_w10m/browser/vw_permission_manager.h"

#include <limits>
#include <map>
#include <string>
#include <utility>
#include <vector>

#include "base/functional/bind.h"
#include "base/no_destructor.h"
#include "base/task/sequenced_task_runner.h"
#include "base/time/time.h"
#include "content/public/browser/permission_request_description.h"
#include "content/public/browser/render_frame_host.h"
#include "content/public/browser/weak_document_ptr.h"
#include "url/gurl.h"
#include "url/origin.h"
#include "venetium_w10m/browser/vw_engine.h"
#include "venetium_w10m/common/vw_log.h"

namespace venetium_w10m {
namespace {

using Status = blink::mojom::PermissionStatus;
using ReplyCallback = base::OnceCallback<void(const std::vector<content::PermissionResult>&)>;

int NetworkKind(const blink::mojom::PermissionDescriptorPtr& descriptor) {
  if (!descriptor) return 0;
  if (descriptor->name == blink::mojom::PermissionName::LOCAL_NETWORK) return 5;
  if (descriptor->name == blink::mojom::PermissionName::LOOPBACK_NETWORK) return 6;
  return 0;
}

// Fixed categories only. Permission code runs on the browser UI thread.
// Bound output for the lifetime of the engine, without recording origins.
enum class PermissionNote : unsigned {
  kIneligible, kNoSink, kPrompt, kGranted, kDenied, kExpired
};
void NotePermission(int kind, PermissionNote category) {
  if (kind != 5 && kind != 6) return;
  static uint32_t seen = 0;
  unsigned index = static_cast<unsigned>(category) * 2 + (kind == 6 ? 1 : 0);
  uint32_t bit = 1u << index;
  if (seen & bit) return;
  seen |= bit;
  const char* const labels[] = {"ineligible", "no_sink", "prompt",
                                "granted", "denied", "expired"};
  NoteF("webapp: permission kind=%s state=%s",
        kind == 5 ? "local" : "loopback", labels[static_cast<unsigned>(category)]);
}

// Only the active HTTPS top-level origin may request access. An embedded
// origin cannot acquire permission on behalf of its parent.
std::string EligibleOrigin(content::RenderFrameHost* frame) {
  if (!frame || !frame->IsActive()) return {};
  const auto& origin = frame->GetLastCommittedOrigin();
  auto* main = frame->GetMainFrame();
  if (origin.opaque() || origin.scheme() != "https" || !main ||
      !origin.IsSameOriginWith(main->GetLastCommittedOrigin())) return {};
  return origin.Serialize();
}

struct WaitingDocument {
  content::WeakDocumentPtr document;
  ReplyCallback callback;
};
struct Prompt {
  std::string origin;
  int kind;
  std::vector<WaitingDocument> documents;
};
struct PermissionState {
  int32_t next_id = 1;
  int32_t active_id = 0;
  std::map<int32_t, Prompt> prompts;
  std::map<std::pair<std::string, int>, bool> decisions;
};
PermissionState& State() {
  // Browser UI thread only. The engine has one browser context.
  static base::NoDestructor<PermissionState> state;
  return *state;
}

void Complete(ReplyCallback callback, Status status) {
  std::vector<content::PermissionResult> result(1, content::PermissionResult(status));
  std::move(callback).Run(result);
}

Status Lookup(int kind, const std::string& origin) {
  if (!kind || origin.empty()) return Status::ASK;
  auto it = State().decisions.find({origin, kind});
  if (it == State().decisions.end()) return Status::ASK;
  return it->second ? Status::GRANTED : Status::DENIED;
}

void DispatchNextPrompt();

// An expired prompt or a missing shell must not become a stored user denial.
void FinishPrompt(int32_t id, bool granted, bool remember) {
  auto& state = State();
  auto it = state.prompts.find(id);
  if (it == state.prompts.end() || state.active_id != id) return;
  Prompt prompt = std::move(it->second);
  state.prompts.erase(it);
  state.active_id = 0;
  bool valid = false;
  for (auto& doc : prompt.documents) {
    auto* frame = doc.document.AsRenderFrameHostIfValid();
    valid |= EligibleOrigin(frame) == prompt.origin;
  }
  NotePermission(prompt.kind, !valid || !remember ? PermissionNote::kExpired :
      granted ? PermissionNote::kGranted : PermissionNote::kDenied);
  if (valid && remember) state.decisions[{prompt.origin, prompt.kind}] = granted;
  for (auto& doc : prompt.documents) {
    auto* frame = doc.document.AsRenderFrameHostIfValid();
    bool allow = granted && EligibleOrigin(frame) == prompt.origin;
    Complete(std::move(doc.callback), allow ? Status::GRANTED : Status::DENIED);
  }
  // The shell clears its dialog flag before replying. Dispatch on the next
  // UI task so that a second permission cannot be rejected as a concurrent UI.
  base::SequencedTaskRunner::GetCurrentDefault()->PostTask(
      FROM_HERE, base::BindOnce(&DispatchNextPrompt));
}

void DispatchNextPrompt() {
  auto& state = State();
  if (state.active_id || state.prompts.empty()) return;
  auto it = state.prompts.begin();
  const int32_t id = it->first;
  state.active_id = id;
  auto& prompt = it->second;
  bool valid = false;
  for (auto& doc : prompt.documents)
    valid |= EligibleOrigin(doc.document.AsRenderFrameHostIfValid()) == prompt.origin;
  auto sink = VwEngine::Get()->events().permission;
  if (!valid || !sink) {
    FinishPrompt(id, false, false);
    return;
  }
  // Start the timeout only when the prompt actually reaches the shell.
  base::SequencedTaskRunner::GetCurrentDefault()->PostDelayedTask(
      FROM_HERE, base::BindOnce(&FinishPrompt, id, false, false),
      base::Seconds(60));
  NotePermission(prompt.kind, PermissionNote::kPrompt);
  sink(id, prompt.kind, prompt.origin.c_str());
}
}  // namespace

VwPermissionManager::VwPermissionManager() = default;
VwPermissionManager::~VwPermissionManager() = default;

void VwPermissionManager::ResetPermission(blink::PermissionType permission,
                                          const GURL& requesting_origin,
                                          const GURL& embedding_origin) {
  int kind = permission == blink::PermissionType::LOCAL_NETWORK ? 5 :
             permission == blink::PermissionType::LOOPBACK_NETWORK ? 6 : 0;
  if (kind && requesting_origin.DeprecatedGetOriginAsURL() ==
                  embedding_origin.DeprecatedGetOriginAsURL()) {
    State().decisions.erase({url::Origin::Create(requesting_origin).Serialize(), kind});
  }
}

void VwPermissionManager::RequestPermissionsFromCurrentDocument(
    content::RenderFrameHost* frame,
    const content::PermissionRequestDescription& request,
    ReplyCallback callback) {
  if (request.permissions.size() != 1) {
    std::vector<content::PermissionResult> result(
        request.permissions.size(), content::PermissionResult(Status::ASK));
    std::move(callback).Run(result);
    return;
  }
  int kind = NetworkKind(request.permissions[0]);
  if (!kind) {
    Complete(std::move(callback), Status::ASK);
    return;
  }
  std::string origin = EligibleOrigin(frame);
  if (origin.empty() || (request.requesting_origin.is_valid() &&
      url::Origin::Create(request.requesting_origin).Serialize() != origin)) {
    NotePermission(kind, PermissionNote::kIneligible);
    Complete(std::move(callback), Status::DENIED);
    return;
  }
  Status status = Lookup(kind, origin);
  if (status != Status::ASK) {
    Complete(std::move(callback), status);
    return;
  }
  auto sink = VwEngine::Get()->events().permission;
  if (!sink) {
    NotePermission(kind, PermissionNote::kNoSink);
    Complete(std::move(callback), Status::DENIED);
    return;
  }
  auto& state = State();
  for (auto& entry : state.prompts) {
    auto& prompt = entry.second;
    if (prompt.origin == origin && prompt.kind == kind) {
      if (prompt.documents.size() >= 64) {
        Complete(std::move(callback), Status::DENIED);
        return;
      }
      prompt.documents.push_back({frame->GetWeakDocumentPtr(), std::move(callback)});
      return;
    }
  }
  if (state.prompts.size() >= 16 || state.next_id == std::numeric_limits<int32_t>::max()) {
    Complete(std::move(callback), Status::DENIED);
    return;
  }
  int32_t id = state.next_id++;
  Prompt prompt{origin, kind, {}};
  prompt.documents.push_back({frame->GetWeakDocumentPtr(), std::move(callback)});
  state.prompts.emplace(id, std::move(prompt));
  DispatchNextPrompt();
}

void VwPermissionManager::Reply(int32_t id, bool granted) {
  FinishPrompt(id, granted, true);
}

Status VwPermissionManager::GetPermissionStatus(
    const blink::mojom::PermissionDescriptorPtr& descriptor,
    const GURL& requesting, const GURL& embedding) {
  auto origin = url::Origin::Create(requesting);
  if (origin.opaque() || !origin.IsSameOriginWith(url::Origin::Create(embedding)))
    return Status::ASK;
  return Lookup(NetworkKind(descriptor), origin.Serialize());
}

content::PermissionResult VwPermissionManager::GetPermissionResultForOriginWithoutContext(
    const blink::mojom::PermissionDescriptorPtr& descriptor,
    const url::Origin& requesting, const url::Origin& embedding) {
  return content::PermissionResult(GetPermissionStatus(
      descriptor, requesting.GetURL(), embedding.GetURL()));
}

content::PermissionResult VwPermissionManager::GetPermissionResultForCurrentDocument(
    const blink::mojom::PermissionDescriptorPtr& descriptor,
    content::RenderFrameHost* frame, bool) {
  return content::PermissionResult(Lookup(NetworkKind(descriptor), EligibleOrigin(frame)));
}

content::PermissionResult VwPermissionManager::GetPermissionResultForWorker(
    const blink::mojom::PermissionDescriptorPtr& descriptor,
    content::RenderProcessHost*, const GURL& worker_origin) {
  // Workers cannot prompt. Honor only a decision explicitly made for this
  // exact HTTPS origin and permission kind by an eligible top-level document.
  const auto origin = url::Origin::Create(worker_origin);
  if (origin.opaque() || origin.scheme() != "https")
    return content::PermissionResult(Status::ASK);
  return content::PermissionResult(Lookup(NetworkKind(descriptor),
                                          origin.Serialize()));
}

content::PermissionResult VwPermissionManager::GetPermissionResultForEmbeddedRequester(
    const blink::mojom::PermissionDescriptorPtr&, content::RenderFrameHost*,
    const url::Origin&) {
  return content::PermissionResult(Status::ASK);
}

}  // namespace venetium_w10m