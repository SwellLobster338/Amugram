#include "venetium_w10m/renderer/vw_webapp_frame_observer.h"
#include "venetium_w10m/common/vw_log.h"

#include <utility>
#include <algorithm>

#include "base/functional/bind.h"
#include "base/containers/span.h"
#include "base/location.h"
#include "base/memory/discardable_memory_allocator.h"
#include "base/task/single_thread_task_runner.h"
#include "base/time/time.h"
#include "content/public/renderer/render_frame.h"
#include "third_party/blink/public/common/associated_interfaces/associated_interface_registry.h"
#include "third_party/blink/public/platform/browser_interface_broker_proxy.h"
#include "third_party/blink/public/platform/task_type.h"
#include "third_party/blink/public/platform/web_string.h"
#include "third_party/blink/public/web/web_document.h"
#include "third_party/blink/public/web/web_element.h"
#include "third_party/blink/public/web/web_local_frame.h"
#include "third_party/blink/public/web/web_script_source.h"
#include "url/gurl.h"
#include "url/origin.h"
#include "v8/include/v8.h"
#include "v8/include/cppgc/process-heap-statistics.h"

namespace venetium_w10m {
namespace {

constexpr char kBundledTelegramSdk[] =
#include "venetium_w10m/renderer/telegram_webapp_sdk.inc"
;

bool ReadString(v8::Isolate* isolate,
                v8::Local<v8::Value> value,
                std::string* out) {
  if (!value->IsString())
    return false;
  v8::String::Utf8Value utf8(isolate, value);
  if (!*utf8)
    return false;
  out->assign(*utf8, static_cast<size_t>(utf8.length()));
  return true;
}

v8::Local<v8::String> V8String(v8::Isolate* isolate,
                               const std::string& value) {
  return v8::String::NewFromUtf8(isolate, value.c_str(),
                                 v8::NewStringType::kNormal,
                                 static_cast<int>(value.size()))
      .ToLocalChecked();
}

std::string CurrentOrigin(content::RenderFrame* frame) {
  if (!frame || !frame->GetWebFrame())
    return std::string();
  const std::string url = frame->GetWebFrame()->GetDocument().Url()
                              .GetString()
                              .Utf8();
  const url::Origin origin = url::Origin::Create(GURL(url));
  return origin.opaque() ? std::string() : origin.Serialize();
}

}  // namespace

VwWebAppFrameObserver::VwWebAppFrameObserver(
    content::RenderFrame* render_frame)
    : content::RenderFrameObserver(render_frame) {
  render_frame->GetAssociatedInterfaceRegistry()
      ->AddInterface<mojom::TelegramWebAppFrame>(
          base::BindRepeating(&VwWebAppFrameObserver::BindFrameReceiver,
                              base::Unretained(this)));
}

VwWebAppFrameObserver::~VwWebAppFrameObserver() = default;

void VwWebAppFrameObserver::OnDestruct() {
  DetachDiagnostics();
  delete this;
}

void VwWebAppFrameObserver::BindFrameReceiver(
    mojo::PendingAssociatedReceiver<mojom::TelegramWebAppFrame> receiver) {
  frame_receiver_.Bind(std::move(receiver));
}

void VwWebAppFrameObserver::ConfigureDocument(
    const std::string& document_token,
    const std::string& canonical_origin) {
  if (!content::RenderFrameObserver::render_frame() || !content::RenderFrameObserver::render_frame()->IsMainFrame())
    return;
  weak_factory_.InvalidateWeakPtrs();
  pending_initial_states_.clear();
  initial_state_retries_ = 0;
  initial_state_retry_scheduled_ = false;
  DetachDiagnostics();
  noted_post_ = false;
  noted_receiver_missing_ = false;
  noted_dispatch_failed_ = false;
  noted_dispatch_ok_ = false;
  noted_invalid_json_ = false;
  noted_stale_delivery_ = false;
  pending_token_ = document_token;
  pending_origin_ = canonical_origin;
  active_token_.clear();
  active_origin_.clear();
  context_.Reset();
  host_.reset();
}

void VwWebAppFrameObserver::RevokeDocument(
    const std::string& document_token) {
  if (pending_token_ == document_token || active_token_ == document_token)
    weak_factory_.InvalidateWeakPtrs();
  if (pending_token_ == document_token) {
    pending_token_.clear();
    pending_origin_.clear();
  }
  if (active_token_ == document_token) {
    pending_initial_states_.clear();
    initial_state_retry_scheduled_ = false;
    DetachDiagnostics();
    active_token_.clear();
    active_origin_.clear();
    context_.Reset();
    host_.reset();
  }
}

void VwWebAppFrameObserver::DidCreateScriptContext(
    v8::Local<v8::Context> context,
    int32_t world_id) {
  content::RenderFrame* frame = content::RenderFrameObserver::render_frame();
  if (!frame || !frame->IsMainFrame() || world_id != 0 ||
      pending_token_.empty() || pending_origin_.empty() ||
      CurrentOrigin(frame) != pending_origin_) {
    return;
  }

  active_token_ = std::move(pending_token_);
  active_origin_ = std::move(pending_origin_);
  pending_token_.clear();
  pending_origin_.clear();
  isolate_ = v8::Isolate::GetCurrent();
  context_.Reset(isolate_, context);
  InstallDiagnostics(context);
  host_.reset();
  frame->GetBrowserInterfaceBroker().GetInterface(
      host_.BindNewPipeAndPassReceiver());

  v8::Isolate* isolate = v8::Isolate::GetCurrent();
  v8::HandleScope handle_scope(isolate);
  v8::Context::Scope context_scope(context);
  auto bridge_shape = v8::ObjectTemplate::New(isolate);
  bridge_shape->SetInternalFieldCount(1);
  v8::Local<v8::Object> bridge_data;
  if (!bridge_shape->NewInstance(context).ToLocal(&bridge_data)) return;
  bridge_data->SetAlignedPointerInInternalField(
      0, this, v8::kEmbedderDataTypeTagDefault);
  bridge_data_.Reset(isolate, bridge_data);
  v8::Local<v8::Object> proxy = v8::Object::New(isolate);
  v8::Local<v8::Function> post_event;
  if (!v8::Function::New(context, &VwWebAppFrameObserver::PostEvent,
                         bridge_data)
           .ToLocal(&post_event)) {
    active_token_.clear();
    active_origin_.clear();
    context_.Reset();
    host_.reset();
    return;
  }
  const bool proxy_method_installed = proxy->DefineOwnProperty(
            context, V8String(isolate, "postEvent"), post_event,
            static_cast<v8::PropertyAttribute>(v8::ReadOnly | v8::DontDelete))
      .FromMaybe(false);
  const bool proxy_installed = context->Global()
      ->DefineOwnProperty(
          context, V8String(isolate, "TelegramWebviewProxy"), proxy,
          static_cast<v8::PropertyAttribute>(v8::ReadOnly | v8::DontDelete))
      .FromMaybe(false);

#if !defined(AMUGRAM_ENGINE_RELEASE)
  // Sample the authorized main-frame isolate after startup, without
  // collecting garbage or reading page data. Navigation invalidates the weak
  // pointers, and SampleHeap checks the document again on the renderer thread.
  for (unsigned phase = 2; phase <= 5; ++phase) {
    frame->GetTaskRunner(blink::TaskType::kInternalDefault)->PostDelayedTask(
        FROM_HERE, base::BindOnce(&VwWebAppFrameObserver::SampleHeap,
                                  weak_factory_.GetWeakPtr(), phase),
        base::Seconds(phase == 2 ? 2 : phase == 3 ? 5 : phase == 4 ? 12 : 18));
  }

  for (int seconds : {3, 15}) {
    frame->GetTaskRunner(blink::TaskType::kInternalDefault)->PostDelayedTask(
        FROM_HERE, base::BindOnce(&VwWebAppFrameObserver::SnapshotCapabilities,
                                  weak_factory_.GetWeakPtr()), base::Seconds(seconds));
  }
#endif

  const bool wasm_available = context->Global()
      ->HasOwnProperty(context, V8String(isolate, "WebAssembly"))
      .FromMaybe(false);
  NoteF("webapp: context ready proxy=%d wasm=%d",
        proxy_method_installed && proxy_installed, wasm_available);

  v8::Local<v8::Object> external;
  v8::Local<v8::Value> existing_external;
  if (context->Global()->Get(context, V8String(isolate, "external"))
          .ToLocal(&existing_external) &&
      existing_external->IsObject()) {
    external = existing_external.As<v8::Object>();
  } else {
    external = v8::Object::New(isolate);
    context->Global()->Set(context, V8String(isolate, "external"), external)
        .FromMaybe(false);
  }
  v8::Local<v8::Function> notify;
  if (v8::Function::New(context, &VwWebAppFrameObserver::ExternalNotify,
                        bridge_data)
          .ToLocal(&notify)) {
    external->DefineOwnProperty(
                 context, V8String(isolate, "notify"), notify,
                 static_cast<v8::PropertyAttribute>(v8::ReadOnly | v8::DontDelete))
        .FromMaybe(false);
  }
}

void VwWebAppFrameObserver::WillReleaseScriptContext(
    v8::Local<v8::Context> context,
    int32_t world_id) {
  if (world_id != 0 || context_.IsEmpty() ||
      context_.Get(v8::Isolate::GetCurrent()) != context) {
    return;
  }
  Note("webapp: lifecycle stage=context_release");
  weak_factory_.InvalidateWeakPtrs();
  pending_initial_states_.clear();
  initial_state_retry_scheduled_ = false;
  DetachDiagnostics();
  active_token_.clear();
  active_origin_.clear();
  context_.Reset();
  host_.reset();
}

void VwWebAppFrameObserver::DetachDiagnostics() {
  bundled_sdk_element_.Reset();
  bundled_sdk_attempted_ = false;
  bundled_sdk_allowed_ = false;
  bundled_sdk_running_ = false;
  if (!diagnostic_listener_data_.IsEmpty() && isolate_) {
    v8::HandleScope handles(isolate_);
    diagnostic_listener_data_.Get(isolate_)->SetAlignedPointerInInternalField(
        0, nullptr, v8::kEmbedderDataTypeTagDefault);
    diagnostic_listener_data_.Reset();
  }
  if (!bridge_data_.IsEmpty() && isolate_) {
    v8::HandleScope handles(isolate_);
    bridge_data_.Get(isolate_)->SetAlignedPointerInInternalField(
        0, nullptr, v8::kEmbedderDataTypeTagDefault);
    bridge_data_.Reset();
  }
}

void VwWebAppFrameObserver::InstallDiagnostics(v8::Local<v8::Context> context) {
  v8::Isolate* isolate = isolate_;
  v8::HandleScope handles(isolate);
  v8::Context::Scope scope(context);
  v8::TryCatch errors(isolate);
  auto shape = v8::ObjectTemplate::New(isolate);
  shape->SetInternalFieldCount(1);
  v8::Local<v8::Object> data;
  if (!shape->NewInstance(context).ToLocal(&data)) return;
  data->SetAlignedPointerInInternalField(0, this, v8::kEmbedderDataTypeTagDefault);
  diagnostic_listener_data_.Reset(isolate, data);
  runtime_diagnostic_mask_ = 0;
  std::fill(std::begin(script_detail_seen_), std::end(script_detail_seen_), false);
  script_detail_count_ = 0;
  v8::Local<v8::Value> add;
  v8::Local<v8::Function> listener;
  if (!context->Global()->Get(context, V8String(isolate, "addEventListener")).ToLocal(&add) ||
      !add->IsFunction() ||
      !v8::Function::New(context, &VwWebAppFrameObserver::RuntimeError, data).ToLocal(&listener))
    return;
#if defined(AMUGRAM_ENGINE_RELEASE)
  for (const char* type : {"error"}) {
#else
  for (const char* type : {"error", "unhandledrejection"}) {
#endif
    v8::Local<v8::Value> args[] = {V8String(isolate, type), listener, v8::True(isolate)};
    if (add.As<v8::Function>()->Call(context, context->Global(), 3, args).IsEmpty())
      errors.Reset();
  }
}

void VwWebAppFrameObserver::RuntimeError(
    const v8::FunctionCallbackInfo<v8::Value>& info) {
  if (info.Length() < 1 || !info[0]->IsObject() || !info.Data()->IsObject()) return;
  auto* self = static_cast<VwWebAppFrameObserver*>(
      info.Data().As<v8::Object>()->GetAlignedPointerFromInternalField(
          0, v8::kEmbedderDataTypeTagDefault));
  if (!self || !self->IsCurrentDocument() || self->context_.IsEmpty()) return;
  auto* isolate = info.GetIsolate();
  auto context = isolate->GetCurrentContext();
  if (self->context_.Get(isolate) != context) return;
  v8::TryCatch errors(isolate);
  auto event = info[0].As<v8::Object>();
  auto get = [&](v8::Local<v8::Object> object, const char* key,
                 v8::Local<v8::Value>* value) {
    return object->Get(context, V8String(isolate, key)).ToLocal(value);
  };
  v8::Local<v8::Value> trusted, type, target, tag;
  if (!get(event, "isTrusted", &trusted) || !trusted->IsTrue() ||
      !get(event, "type", &type) || !type->IsString()) return;
#if defined(AMUGRAM_ENGINE_RELEASE)
  // The trusted script-error listener also supplies the bundled Telegram SDK
  // fallback. Keep that behavior while omitting diagnostic classification.
  if (type->StrictEquals(V8String(isolate, "error")) &&
      get(event, "target", &target) && target->IsObject() &&
      get(target.As<v8::Object>(), "tagName", &tag) &&
      tag->StrictEquals(V8String(isolate, "SCRIPT")))
    self->QueueBundledSdk(context, event, target.As<v8::Object>());
  return;
#else
  unsigned kind = 0, category = 5;
  if (type->StrictEquals(V8String(isolate, "unhandledrejection"))) {
    kind = 1;
  } else if (type->StrictEquals(V8String(isolate, "error"))) {
    if (!get(event, "target", &target)) return;
    if (target->IsObject() && get(target.As<v8::Object>(), "tagName", &tag) &&
        tag->StrictEquals(V8String(isolate, "SCRIPT"))) {
      if (self->QueueBundledSdk(context, event, target.As<v8::Object>()))
        return;
      kind = 2;
      category = 5;
      // Inspect only trusted script failures. URLs and attribute values never
      // leave this callback. Classic does not prove parser insertion.
      auto script = target.As<v8::Object>();
      v8::Local<v8::Value> src, script_type, async, defer, document, ready;
      unsigned origin = 4, mode = 3, state = 3;
      if (get(script, "src", &src) && src->IsString()) {
        std::string url_text;
        if (src.As<v8::String>()->Length() <= 8192 &&
            ReadString(isolate, src, &url_text)) {
          GURL url(url_text);
          auto resource = url::Origin::Create(url);
          auto current = url::Origin::Create(GURL(self->active_origin_));
          if (url.SchemeIs("https") && !url.has_username() && !url.has_password() &&
              !url.has_port() && url.host() == "telegram.org" &&
              url.path() == "/js/games.js" && !url.has_query() && !url.has_ref())
            origin = 0;
          else if (url.SchemeIs("https") && !url.has_username() && !url.has_password() &&
                   !url.has_port() && (url.host() == "telegram.org" || url.host() == "core.telegram.org") &&
                   url.path() == "/js/telegram-web-app.js" && !url.has_ref()) {
            auto query = url.query();
            if (std::all_of(query.begin(), query.end(), [](char c) { return c >= '0' && c <= '9'; }))
              origin = 1;
          }
          if (origin == 4 && !resource.opaque() && !current.opaque())
            origin = resource.IsSameOriginWith(current) ? 2 : 3;
        }
      }
      if (get(script, "type", &script_type) && script_type->IsString() &&
          script_type->StrictEquals(V8String(isolate, "module"))) mode = 2;
      else if (get(script, "async", &async) && async->IsTrue()) mode = 1;
      else if (get(script, "defer", &defer) && defer->IsTrue()) mode = 0;
      else mode = 3;
      // Use the native document readyState getter through the DOM API if
      // available; a failed read is reported as unknown.
      if (get(context->Global(), "document", &document) && document->IsObject() &&
          get(document.As<v8::Object>(), "readyState", &ready) && ready->IsString()) {
        if (ready->StrictEquals(V8String(isolate, "loading"))) state = 0;
        else if (ready->StrictEquals(V8String(isolate, "interactive"))) state = 1;
        else if (ready->StrictEquals(V8String(isolate, "complete"))) state = 2;
      }
      unsigned detail = (origin * 4 + mode) * 4 + state;
      if (!self->script_detail_seen_[detail] && self->script_detail_count_ < 8) {
        self->script_detail_seen_[detail] = true;
        ++self->script_detail_count_;
        NoteF("webapp: script detail=%02X", detail);
      }
    } else if (target->IsObject() && !tag.IsEmpty() &&
               tag->StrictEquals(V8String(isolate, "IMG"))) {
      // Record only a coarse origin and extension hint for trusted image
      // errors. A DOM error does not distinguish fetch from decode failure.
      unsigned origin = 3, format = 2;
      auto image = target.As<v8::Object>();
      v8::Local<v8::Value> src;
      if (get(image, "currentSrc", &src) && src->IsString() &&
          src.As<v8::String>()->Length() > 0 &&
          src.As<v8::String>()->Length() <= 8192) {
        std::string text;
        if (ReadString(isolate, src, &text)) {
          GURL url(text);
          auto resource = url::Origin::Create(url);
          auto current = url::Origin::Create(GURL(self->active_origin_));
          if (url.SchemeIs("data") || url.SchemeIs("blob")) origin = 2;
          else if (!resource.opaque() && !current.opaque())
            origin = resource.IsSameOriginWith(current) ? 0 : 1;
          std::string path(url.path());
          std::transform(path.begin(), path.end(), path.begin(),
              [](unsigned char ch) { return ch >= 'A' && ch <= 'Z' ? ch + 32 : ch; });
          auto ends = [&path](const char* suffix) {
            size_t n = std::char_traits<char>::length(suffix);
            return path.size() >= n && path.compare(path.size() - n, n, suffix) == 0;
          };
          if (ends(".webp")) format = 0;
          else if (ends(".png") || ends(".jpg") || ends(".jpeg")) format = 1;
        }
      }
      // Bits 18..29 are reserved for these 12 image categories.
      unsigned detail = origin * 3 + format;
      uint32_t bit = uint32_t{1} << (18 + detail);
      if (!(self->runtime_diagnostic_mask_ & bit)) {
        self->runtime_diagnostic_mask_ |= bit;
        NoteF("webapp: image detail=%02X", detail);
      }
      return;
    } else if (!target->StrictEquals(context->Global())) {
      return;
    }
  } else return;
  if (kind != 2) {
    std::string prefix;
    auto append = [&](v8::Local<v8::Value> value) {
      if (value->IsString() && value.As<v8::String>()->Length() <= 256) {
        std::string part;
        if (ReadString(isolate, value, &part)) prefix += part;
      }
    };
    v8::Local<v8::Value> value;
    if (kind == 0 && get(event, "message", &value)) append(value);
    if (kind == 1 && get(event, "reason", &value)) {
      if (value->IsString()) append(value);
      else if (value->IsNativeError()) {
        auto reason = value.As<v8::Object>();
        if (get(reason, "name", &value)) append(value);
        if (get(reason, "message", &value)) append(value);
      }
    }
    std::transform(prefix.begin(), prefix.end(), prefix.begin(),
        [](unsigned char ch) { return ch >= 'A' && ch <= 'Z' ? ch + ('a' - 'A') : ch; });
    if (prefix.find("wasm") != std::string::npos || prefix.find("webassembly") != std::string::npos) category = 0;
    else if (prefix.find("syntaxerror") != std::string::npos) category = 1;
    else if (prefix.find("referenceerror") != std::string::npos) category = 2;
    else if (prefix.find("typeerror") != std::string::npos) category = 3;
    else if (prefix.find("securityerror") != std::string::npos) category = 4;
  }
  // Only fixed labels leave the renderer. Limit each kind/category to once.
  const uint32_t bit = 1u << (kind * 6 + category);
  if (self->runtime_diagnostic_mask_ & bit) return;
  self->runtime_diagnostic_mask_ |= bit;
  const char* const kinds[] = {"error", "rejection", "script"};
  const char* const categories[] = {"wasm", "syntax", "reference", "type", "security", "other"};
  NoteF("webapp: runtime kind=%s category=%s", kinds[kind], categories[category]);
#endif
}

// One read-only sample per authorized document. Do not execute page script,
// read text/attributes, create GPU contexts, or emit URLs or identifiers.
void VwWebAppFrameObserver::SampleHeap(unsigned phase) {
  if ((phase < 2 || phase > 5) || !IsCurrentDocument() ||
      context_.IsEmpty() || !isolate_)
    return;
  v8::Isolate::Scope isolate_scope(isolate_);
  v8::HandleScope handles(isolate_);
  v8::Local<v8::Context> context = context_.Get(isolate_);
  if (context.IsEmpty())
    return;
  v8::Context::Scope context_scope(context);
  v8::HeapStatistics stats;
  isolate_->GetHeapStatistics(&stats);
  NoteF("webapp: memory v8_sample=%u v8_used=%llu v8_physical=%llu "
        "v8_external=%llu v8_malloced=%llu",
        phase, static_cast<unsigned long long>(stats.used_heap_size()),
        static_cast<unsigned long long>(stats.total_physical_size()),
        static_cast<unsigned long long>(stats.external_memory()),
        static_cast<unsigned long long>(stats.malloced_memory()));
  const auto discardable = base::DiscardableMemoryAllocator::HasInstance()
      ? base::DiscardableMemoryAllocator::GetInstance()->GetBytesAllocated() : 0;
  NoteF("webapp: memory native_sample=%u oilpan_objects=%llu "
        "oilpan_space=%llu discardable=%llu", phase,
        static_cast<unsigned long long>(cppgc::ProcessHeapStatistics::TotalAllocatedObjectSize()),
        static_cast<unsigned long long>(cppgc::ProcessHeapStatistics::TotalAllocatedSpace()),
        static_cast<unsigned long long>(discardable));
}

void VwWebAppFrameObserver::SnapshotCapabilities() {
  if (!IsCurrentDocument() || context_.IsEmpty() || !isolate_)
    return;
  auto* frame = content::RenderFrameObserver::render_frame();
  const blink::WebDocument document = frame->GetWebFrame()->GetDocument();
  if (document.IsNull())
    return;
  const bool body = !document.Body().IsNull();
  const bool script = !document.QuerySelector(blink::WebString::FromUtf8("script")).IsNull();
  const bool canvas = !document.QuerySelector(blink::WebString::FromUtf8("canvas")).IsNull();
  v8::HandleScope handles(isolate_);
  v8::Local<v8::Context> context = context_.Get(isolate_);
  v8::Context::Scope scope(context);
  v8::TryCatch catch_errors(isolate_);
  auto present = [&](const char* name) {
    return context->Global()->HasOwnProperty(context, V8String(isolate_, name))
        .FromMaybe(false);
  };
  const bool wasm = present("WebAssembly");
  const bool webgl = present("WebGLRenderingContext");
  const bool webgl2 = present("WebGL2RenderingContext");
  const bool telegram = present("Telegram");
  const bool game_proxy = present("TelegramGameProxy");
  unsigned state = 3;
  v8::Local<v8::Value> doc, ready;
  if (context->Global()->Get(context, V8String(isolate_, "document")).ToLocal(&doc) &&
      doc->IsObject() &&
      doc.As<v8::Object>()->Get(context, V8String(isolate_, "readyState")).ToLocal(&ready)) {
    if (ready->StrictEquals(V8String(isolate_, "loading"))) state = 0;
    else if (ready->StrictEquals(V8String(isolate_, "interactive"))) state = 1;
    else if (ready->StrictEquals(V8String(isolate_, "complete"))) state = 2;
  }
  auto has = [&](const char* selector) {
    return !document.QuerySelector(blink::WebString::FromUtf8(selector)).IsNull();
  };
  // Presence flags only. Do not read script URLs, attributes or source text.
  unsigned scripts = (has("script[src]") ? 1u : 0u) |
      (has("script:not([src])") ? 2u : 0u) |
      (has("script[type=module]") ? 4u : 0u) |
      (has("script[type=importmap]") ? 8u : 0u);
  NoteF("webapp: document snapshot=%02X", state | (scripts << 2));
  // Presence only, without URLs or page contents. Games may render inside
  // a child frame instead of the main document.
  NoteF("webapp: media iframe=%d image=%d video=%d", has("iframe"), has("img"), has("video"));
  NoteF("webapp: snapshot body=%d script=%d canvas=%d wasm=%d webgl=%d webgl2=%d telegram=%d gameproxy=%d",
        body, script, canvas, wasm, webgl, webgl2, telegram, game_proxy);
}

bool VwWebAppFrameObserver::IsCurrentDocument() const {
  return content::RenderFrameObserver::render_frame() && content::RenderFrameObserver::render_frame()->IsMainFrame() &&
         !active_token_.empty() && !active_origin_.empty() &&
         CurrentOrigin(content::RenderFrameObserver::render_frame()) == active_origin_;
}

void VwWebAppFrameObserver::Send(const std::string& event_type,
                                 const std::string& event_data) {
  if (!IsCurrentDocument() || !host_.is_bound())
    return;
  if (!noted_post_) {
    noted_post_ = true;
    Note("webapp: first page event forwarded");
  }
  host_->PostEvent(active_token_, event_type, event_data);
}

void VwWebAppFrameObserver::PostEvent(
    const v8::FunctionCallbackInfo<v8::Value>& info) {
  if (info.Length() < 2 || !info.Data()->IsObject())
    return;
  auto* self = static_cast<VwWebAppFrameObserver*>(info.Data().As<v8::Object>()
      ->GetAlignedPointerFromInternalField(0, v8::kEmbedderDataTypeTagDefault));
  if (!self || self->context_.IsEmpty() ||
      self->context_.Get(info.GetIsolate()) != info.GetIsolate()->GetCurrentContext() ||
      !self->IsCurrentDocument()) return;
  std::string event_type;
  std::string event_data;
  if (!ReadString(info.GetIsolate(), info[0], &event_type) ||
      !ReadString(info.GetIsolate(), info[1], &event_data)) {
    return;
  }
  self->Send(event_type, event_data);
}

void VwWebAppFrameObserver::ExternalNotify(
    const v8::FunctionCallbackInfo<v8::Value>& info) {
  if (info.Length() < 1 || !info.Data()->IsObject())
    return;
  auto* self = static_cast<VwWebAppFrameObserver*>(info.Data().As<v8::Object>()
      ->GetAlignedPointerFromInternalField(0, v8::kEmbedderDataTypeTagDefault));
  if (!self || self->context_.IsEmpty() ||
      self->context_.Get(info.GetIsolate()) != info.GetIsolate()->GetCurrentContext() ||
      !self->IsCurrentDocument()) return;
  std::string raw;
  if (!ReadString(info.GetIsolate(), info[0], &raw) || raw.size() > 65536)
    return;
  v8::Isolate* isolate = info.GetIsolate();
  v8::Local<v8::Context> context = isolate->GetCurrentContext();
  v8::Local<v8::Value> parsed;
  if (!v8::JSON::Parse(context, V8String(isolate, raw)).ToLocal(&parsed) ||
      !parsed->IsObject()) {
    return;
  }
  v8::Local<v8::Object> envelope = parsed.As<v8::Object>();
  v8::Local<v8::Value> type_value;
  v8::Local<v8::Value> data_value;
  if (!envelope->Get(context, V8String(isolate, "eventType"))
           .ToLocal(&type_value) ||
      !envelope->Get(context, V8String(isolate, "eventData"))
           .ToLocal(&data_value)) {
    return;
  }
  std::string event_type;
  std::string event_data;
  if (!ReadString(isolate, type_value, &event_type) ||
      !ReadString(isolate, data_value, &event_data)) {
    return;
  }
  self->Send(event_type, event_data);
}

bool VwWebAppFrameObserver::QueueBundledSdk(v8::Local<v8::Context> context,
    v8::Local<v8::Object> event, v8::Local<v8::Object> script) {
  if (bundled_sdk_attempted_ || !IsCurrentDocument()) return false;
  auto* isolate = isolate_;
  if (!isolate) return false;
  v8::Local<v8::Value> src, stop;
  std::string text;
  if (!script->Get(context, V8String(isolate, "src")).ToLocal(&src) ||
      !src->IsString() || src.As<v8::String>()->Length() > 8192 ||
      !ReadString(isolate, src, &text)) return false;
  GURL url(text);
  if (!url.is_valid() || !url.SchemeIs("https") || url.has_username() ||
      url.has_password() || url.has_port() || url.has_ref() ||
      (url.host() != "telegram.org" && url.host() != "core.telegram.org") ||
      url.path() != "/js/telegram-web-app.js") return false;
  for (char c : url.query()) if (c < '0' || c > '9') return false;
  if (!event->Get(context, V8String(isolate, "stopImmediatePropagation")).ToLocal(&stop) ||
      !stop->IsFunction() || stop.As<v8::Function>()->Call(context, event, 0, nullptr).IsEmpty())
    return false;
  bundled_sdk_attempted_ = true;
  bundled_sdk_element_.Reset(isolate, script);
  // The browser's network completion and the DOM error can arrive in either
  // order. Wait briefly for the browser to authorize this specific failure.
  base::SingleThreadTaskRunner::GetCurrentDefault()->PostDelayedTask(
      FROM_HERE, base::BindOnce(&VwWebAppFrameObserver::WaitForBundledSdk,
                               weak_factory_.GetWeakPtr()), base::Milliseconds(500));
  if (bundled_sdk_allowed_) {
    base::SingleThreadTaskRunner::GetCurrentDefault()->PostTask(
        FROM_HERE, base::BindOnce(&VwWebAppFrameObserver::RunBundledSdk,
                                 weak_factory_.GetWeakPtr()));
  }
  return true;
}

void VwWebAppFrameObserver::AllowBundledSdk(const std::string& token) {
  if (token != active_token_ || !IsCurrentDocument()) return;
  bundled_sdk_allowed_ = true;
  if (!bundled_sdk_element_.IsEmpty()) {
    base::SingleThreadTaskRunner::GetCurrentDefault()->PostTask(
        FROM_HERE, base::BindOnce(&VwWebAppFrameObserver::RunBundledSdk,
                                 weak_factory_.GetWeakPtr()));
  }
}

void VwWebAppFrameObserver::WaitForBundledSdk() {
  if (bundled_sdk_element_.IsEmpty() || bundled_sdk_running_) return;
  if (bundled_sdk_allowed_) RunBundledSdk();
  else FinishBundledSdk();  // Deliver an error without executing any script.
}

void VwWebAppFrameObserver::RunBundledSdk() {
  if (!bundled_sdk_allowed_ || bundled_sdk_running_ || !IsCurrentDocument() ||
      context_.IsEmpty() || bundled_sdk_element_.IsEmpty() || !isolate_) return;
  bundled_sdk_running_ = true;
  {
    v8::Isolate::Scope isolate_scope(isolate_);
    v8::HandleScope handles(isolate_);
    auto context = context_.Get(isolate_);
    v8::Context::Scope context_scope(context);
    v8::TryCatch errors(isolate_);
    v8::Local<v8::Value> telegram, app;
    if (context->Global()->Get(context, V8String(isolate_, "Telegram")).ToLocal(&telegram) &&
        telegram->IsObject() && telegram.As<v8::Object>()->Get(context, V8String(isolate_, "WebApp")).ToLocal(&app) && app->IsObject()) {
      FinishBundledSdk();
      return;
    }
  }
  auto* frame = content::RenderFrameObserver::render_frame()->GetWebFrame();
  if (!frame) { FinishBundledSdk(); return; }
  // Execute only the packaged SDK after the page explicitly requested the
  // official URL and its load failed. Other network checks remain unchanged.
  blink::WebScriptSource source(blink::WebString::FromUtf8(kBundledTelegramSdk));
  frame->RequestExecuteScript(0, base::span_from_ref(source),
      blink::mojom::UserActivationOption::kDoNotActivate,
      blink::mojom::EvaluationTiming::kSynchronous,
      blink::mojom::LoadEventBlockingOption::kDoNotBlock,
      base::BindOnce([](base::WeakPtr<VwWebAppFrameObserver> self,
                        std::optional<base::Value>, base::TimeTicks) {
        if (self) self->FinishBundledSdk();
      }, weak_factory_.GetWeakPtr()),
      blink::BackForwardCacheAware::kAllow, blink::mojom::WantResultOption::kNoResult,
      blink::mojom::PromiseResultOption::kDoNotWait);
}

void VwWebAppFrameObserver::FinishBundledSdk() {
  if (!IsCurrentDocument() || context_.IsEmpty() || bundled_sdk_element_.IsEmpty() || !isolate_)
    return;
  v8::Isolate::Scope isolate_scope(isolate_);
  v8::HandleScope handles(isolate_);
  auto context = context_.Get(isolate_);
  v8::Context::Scope context_scope(context);
  v8::TryCatch errors(isolate_);
  auto element = bundled_sdk_element_.Get(isolate_);
  bundled_sdk_element_.Reset();
  v8::Local<v8::Value> telegram, app, ctor, dispatch;
  bool loaded = context->Global()->Get(context, V8String(isolate_, "Telegram")).ToLocal(&telegram) &&
      telegram->IsObject() && telegram.As<v8::Object>()->Get(context, V8String(isolate_, "WebApp")).ToLocal(&app) && app->IsObject();
  if (!context->Global()->Get(context, V8String(isolate_, "Event")).ToLocal(&ctor) || !ctor->IsFunction() ||
      !element->Get(context, V8String(isolate_, "dispatchEvent")).ToLocal(&dispatch) || !dispatch->IsFunction()) return;
  v8::Local<v8::Value> args[] = {V8String(isolate_, loaded ? "load" : "error")};
  v8::Local<v8::Object> event;
  if (!ctor.As<v8::Function>()->NewInstance(context, 1, args).ToLocal(&event)) return;
  v8::Local<v8::Value> event_arg[] = {event};
  auto* frame = content::RenderFrameObserver::render_frame()->GetWebFrame();
  if (frame) frame->RequestExecuteV8Function(context, dispatch.As<v8::Function>(), element, 1, event_arg, {});
}

void VwWebAppFrameObserver::QueueInitialState(const std::string& type,
                                               const std::string& data) {
  // Only replay idempotent state. Never retry responses or actions.
  if (type != "viewport_changed" && type != "theme_changed" &&
      type != "safe_area_changed" && type != "content_safe_area_changed")
    return;
  if (initial_state_retries_ >= 120)
    return;
  pending_initial_states_[type] = data;
  if (initial_state_retry_scheduled_)
    return;
  initial_state_retry_scheduled_ = true;
  base::SingleThreadTaskRunner::GetCurrentDefault()->PostDelayedTask(
      FROM_HERE, base::BindOnce(&VwWebAppFrameObserver::RetryInitialStates,
                               weak_factory_.GetWeakPtr()),
      base::Milliseconds(initial_state_retries_ < 10 ? 100 : 500));
}

void VwWebAppFrameObserver::RetryInitialStates() {
  initial_state_retry_scheduled_ = false;
  if (!IsCurrentDocument()) {
    pending_initial_states_.clear();
    return;
  }
  ++initial_state_retries_;
  auto pending = std::move(pending_initial_states_);
  pending_initial_states_.clear();
  for (const auto& event : pending)
    Dispatch(event.first, event.second);
}

void VwWebAppFrameObserver::Dispatch(const std::string& event_type,
                                     const std::string& event_data) {
  if (!IsCurrentDocument() || context_.IsEmpty())
    return;
  v8::Isolate* isolate = isolate_;
  if (!isolate)
    return;
  v8::Isolate::Scope isolate_scope(isolate);
  v8::HandleScope handle_scope(isolate);
  v8::Local<v8::Context> context = context_.Get(isolate);
  if (context.IsEmpty())
    return;
  v8::Context::Scope context_scope(context);
  // Telegram's SDK delivers native messages through Telegram.WebView.receiveEvent.
  v8::TryCatch try_catch(isolate);
  v8::Local<v8::Value> telegram, webview, receive;
  v8::Local<v8::Object> receiver;
  bool found = context->Global()->Get(context, V8String(isolate, "Telegram")).ToLocal(&telegram) &&
      telegram->IsObject() &&
      telegram.As<v8::Object>()->Get(context, V8String(isolate, "WebView")).ToLocal(&webview) &&
      webview->IsObject() &&
      webview.As<v8::Object>()->Get(context, V8String(isolate, "receiveEvent")).ToLocal(&receive) &&
      receive->IsFunction();
  if (found) {
    receiver = webview.As<v8::Object>();
  } else {
    // Older games expose the callback on TelegramGameProxy. Only try it
    // when the primary callback is absent. Never retry a callback that ran.
    try_catch.Reset();
    v8::Local<v8::Value> game_proxy;
    found = context->Global()->Get(context, V8String(isolate, "TelegramGameProxy")).ToLocal(&game_proxy) &&
        game_proxy->IsObject() &&
        game_proxy.As<v8::Object>()->Get(context, V8String(isolate, "receiveEvent")).ToLocal(&receive) &&
        receive->IsFunction();
    if (found)
      receiver = game_proxy.As<v8::Object>();
  }
  if (!found) {
    QueueInitialState(event_type, event_data);
    if (!noted_receiver_missing_) {
      noted_receiver_missing_ = true;
      Note("webapp: dispatch receiver=missing");
    }
    return;
  }
  v8::Local<v8::Value> detail = v8::Null(isolate);
  if (!v8::JSON::Parse(context, V8String(isolate, event_data)).ToLocal(&detail)) {
    if (!noted_invalid_json_) {
      noted_invalid_json_ = true;
      Note("webapp: dispatch payload=invalid_json");
    }
    return;
  }
  v8::Local<v8::Value> args[] = {V8String(isolate, event_type), detail};
  // Blink owns script execution and its microtask and suspension scopes.
  // Calling the V8 function directly from a Mojo message bypasses them.
  auto* frame = render_frame()->GetWebFrame();
  if (!frame)
    return;
  frame->RequestExecuteV8Function(context, receive.As<v8::Function>(),
                                  receiver, 2, args, {});
  if (!noted_dispatch_ok_) {
    noted_dispatch_ok_ = true;
    Note("webapp: dispatch callback=requested");
  }
}

void VwWebAppFrameObserver::DeliverEvent(
    const std::string& document_token, const std::string& event_type,
    const std::string& event_data) {
  if (document_token != active_token_) {
    if (!noted_stale_delivery_) {
      noted_stale_delivery_ = true;
      Note("webapp: dispatch document=stale");
    }
    return;
  }
  pending_initial_states_.erase(event_type);
  Dispatch(event_type, event_data);
}

}  // namespace venetium_w10m
