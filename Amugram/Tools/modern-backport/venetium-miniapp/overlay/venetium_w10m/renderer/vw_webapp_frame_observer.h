#ifndef VENETIUM_W10M_RENDERER_VW_WEBAPP_FRAME_OBSERVER_H_
#define VENETIUM_W10M_RENDERER_VW_WEBAPP_FRAME_OBSERVER_H_

#include <string>
#include <map>
#include <cstdint>

#include "base/memory/weak_ptr.h"
#include "content/public/renderer/render_frame_observer.h"
#include "mojo/public/cpp/bindings/associated_receiver.h"
#include "mojo/public/cpp/bindings/remote.h"
#include "venetium_w10m/common/telegram_webapp_bridge.mojom.h"
#include "v8/include/v8.h"

namespace venetium_w10m {

class VwWebAppFrameObserver final : public content::RenderFrameObserver,
                                    public mojom::TelegramWebAppFrame {
 public:
  explicit VwWebAppFrameObserver(content::RenderFrame* render_frame);
  VwWebAppFrameObserver(const VwWebAppFrameObserver&) = delete;
  VwWebAppFrameObserver& operator=(const VwWebAppFrameObserver&) = delete;
  ~VwWebAppFrameObserver() override;

  void OnDestruct() override;
  void DidCreateScriptContext(v8::Local<v8::Context> context,
                              int32_t world_id) override;
  void WillReleaseScriptContext(v8::Local<v8::Context> context,
                                int32_t world_id) override;

  void ConfigureDocument(const std::string& document_token,
                         const std::string& canonical_origin) override;
  void RevokeDocument(const std::string& document_token) override;
  void DeliverEvent(const std::string& document_token,
                    const std::string& event_type,
                    const std::string& event_data) override;
  void AllowBundledSdk(const std::string& document_token) override;

 private:
  void BindFrameReceiver(
      mojo::PendingAssociatedReceiver<mojom::TelegramWebAppFrame> receiver);
  static void PostEvent(const v8::FunctionCallbackInfo<v8::Value>& info);
  static void ExternalNotify(const v8::FunctionCallbackInfo<v8::Value>& info);
  static void RuntimeError(const v8::FunctionCallbackInfo<v8::Value>& info);
  void InstallDiagnostics(v8::Local<v8::Context> context);
  void DetachDiagnostics();
  bool IsCurrentDocument() const;
  void SnapshotCapabilities();
  void SampleHeap(unsigned phase);
  void Send(const std::string& event_type, const std::string& event_data);
  void Dispatch(const std::string& event_type, const std::string& event_data);
  void QueueInitialState(const std::string& event_type, const std::string& event_data);
  void RetryInitialStates();
  bool QueueBundledSdk(v8::Local<v8::Context>, v8::Local<v8::Object> event,
                       v8::Local<v8::Object> script);
  void RunBundledSdk();
  void WaitForBundledSdk();
  void FinishBundledSdk();

  mojo::AssociatedReceiver<mojom::TelegramWebAppFrame> frame_receiver_{static_cast<mojom::TelegramWebAppFrame*>(this)};
  mojo::Remote<mojom::TelegramWebAppHost> host_;
  std::string pending_token_;
  std::string pending_origin_;
  std::string active_token_;
  std::string active_origin_;
  v8::Global<v8::Context> context_;
  v8::Global<v8::Object> bundled_sdk_element_;
  bool bundled_sdk_attempted_ = false;
  bool bundled_sdk_allowed_ = false;
  bool bundled_sdk_running_ = false;
  // Listener data outlives the observer if the page retains the function.
  // Clear its internal pointer before releasing the document.
  v8::Global<v8::Object> diagnostic_listener_data_;
  // Retained JS functions may outlive their frame. Clear this pointer on revoke.
  v8::Global<v8::Object> bridge_data_;
  uint32_t runtime_diagnostic_mask_ = 0;
  bool script_detail_seen_[80] = {};
  unsigned script_detail_count_ = 0;
  v8::Isolate* isolate_ = nullptr;
  bool noted_post_ = false;
  bool noted_receiver_missing_ = false;
  bool noted_dispatch_failed_ = false;
  bool noted_dispatch_ok_ = false;
  bool noted_invalid_json_ = false;
  bool noted_stale_delivery_ = false;
  std::map<std::string, std::string> pending_initial_states_;
  unsigned initial_state_retries_ = 0;
  bool initial_state_retry_scheduled_ = false;
  base::WeakPtrFactory<VwWebAppFrameObserver> weak_factory_{this};
};

}  // namespace venetium_w10m
#endif  // VENETIUM_W10M_RENDERER_VW_WEBAPP_FRAME_OBSERVER_H_
