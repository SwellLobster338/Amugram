#ifndef VENETIUM_W10M_BROWSER_VW_WEBAPP_HOST_H_
#define VENETIUM_W10M_BROWSER_VW_WEBAPP_HOST_H_

#include "content/public/browser/render_frame_host.h"
#include "mojo/public/cpp/bindings/pending_receiver.h"
#include "venetium_w10m/common/telegram_webapp_bridge.mojom.h"

namespace venetium_w10m {

void BindWebAppHost(
    content::RenderFrameHost* render_frame_host,
    mojo::PendingReceiver<mojom::TelegramWebAppHost> receiver);

}  // namespace venetium_w10m
#endif  // VENETIUM_W10M_BROWSER_VW_WEBAPP_HOST_H_
