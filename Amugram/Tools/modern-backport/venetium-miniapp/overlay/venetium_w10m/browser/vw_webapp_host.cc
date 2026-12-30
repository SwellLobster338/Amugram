#include "venetium_w10m/browser/vw_webapp_host.h"

#include <memory>
#include <utility>

#include "content/public/browser/web_contents.h"
#include "mojo/public/cpp/bindings/self_owned_receiver.h"
#include "venetium_w10m/browser/vw_tab.h"

namespace venetium_w10m {
namespace {

class VwWebAppHost final : public mojom::TelegramWebAppHost {
 public:
  explicit VwWebAppHost(content::GlobalRenderFrameHostId frame_id)
      : frame_id_(frame_id) {}
  VwWebAppHost(const VwWebAppHost&) = delete;
  VwWebAppHost& operator=(const VwWebAppHost&) = delete;
  ~VwWebAppHost() override = default;

  void PostEvent(const std::string& document_token,
                 const std::string& event_type,
                 const std::string& event_data) override {
    content::RenderFrameHost* rfh = content::RenderFrameHost::FromID(frame_id_);
    if (!rfh)
      return;
    content::WebContents* contents =
        content::WebContents::FromRenderFrameHost(rfh);
    VwTab* tab = VwTab::FromWebContents(contents);
    if (!tab)
      return;
    tab->AcceptWebAppPostEvent(rfh, document_token, event_type, event_data);
  }

 private:
  const content::GlobalRenderFrameHostId frame_id_;
};

}  // namespace

void BindWebAppHost(
    content::RenderFrameHost* render_frame_host,
    mojo::PendingReceiver<mojom::TelegramWebAppHost> receiver) {
  if (!render_frame_host)
    return;
  mojo::MakeSelfOwnedReceiver(
      std::make_unique<VwWebAppHost>(render_frame_host->GetGlobalId()),
      std::move(receiver));
}

}  // namespace venetium_w10m
