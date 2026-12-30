// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).
//
// The exports of venetium_engine.dll, other than venetium_w10m_run
// (app/vw_main.cc). Each one is safe from any thread: it either reads an
// atomic the browser keeps current, or posts its work to the browser UI
// thread through VwEngine -- queued until the browser has started.

#include "venetium_w10m/capi/venetium_w10m_capi.h"

#include <inspectable.h>

#include <atomic>
#include <cstdint>
#include <iterator>
#include <string>
#include <string_view>
#include <utility>

#include "base/functional/bind.h"
#include "base/memory/platform_shared_memory_mapper_stats.h"
#include "base/time/time.h"
#include "base/trace_event/memory_dump_manager.h"
#include "venetium_w10m/browser/vw_browser.h"
#include "venetium_w10m/browser/vw_browser_main_parts.h"
#include "venetium_w10m/browser/vw_engine.h"
#include "venetium_w10m/browser/vw_frame_sink.h"
#include "venetium_w10m/browser/vw_panel.h"
#include "venetium_w10m/browser/vw_permission_manager.h"
#include "venetium_w10m/browser/vw_system_proxy.h"
#include "venetium_w10m/browser/vw_platform.h"
#include "venetium_w10m/browser/vw_tab.h"
#if defined(VW_CHROME_INTERFACE)
#include "venetium_w10m/chrome/vw_device_access.h"
#include "venetium_w10m/chrome/vw_media_controls.h"
#include "venetium_w10m/chrome/vw_web_apps.h"
#endif
#include "venetium_w10m/common/vw_log.h"
#include "url/gurl.h"
#include "url/origin.h"

using venetium_w10m::VwBrowser;
using venetium_w10m::VwEngine;

namespace {

std::string Text(const char* utf8) {
  return utf8 ? std::string(utf8) : std::string();
}

std::u16string Text16(const uint16_t* text, int32_t length) {
  if (!text || length <= 0) {
    return std::u16string();
  }
  return std::u16string(reinterpret_cast<const char16_t*>(text),
                        static_cast<size_t>(length));
}

void Post(VwEngine::BrowserTask task) {
  VwEngine::Get()->PostToBrowser(std::move(task));
}

std::atomic_bool g_mini_dump_active{false};

void LogMiniAppMemorySnapshot(
    int app_mb,
    base::trace_event::ProcessMemoryDumpOutcome,
    uint64_t,
    std::unique_ptr<base::trace_event::ProcessMemoryDump> dump) {
  g_mini_dump_active.store(false);
  if (!dump) {
    venetium_w10m::NoteF("miniapp_memory_snapshot app_mb=%d empty=1", app_mb);
    return;
  }
  const auto& nodes = dump->allocator_dumps();
  const auto size = [&nodes](const char* name) -> uint64_t {
    const auto found = nodes.find(name);
    return found == nodes.end() ? 0 : found->second->GetSizeInternal();
  };
  // Only fixed allocator roots and numbers leave the engine. Provider names,
  // page data, URLs and allocation addresses never enter the phone log.
  venetium_w10m::NoteF(
      "miniapp_memory_snapshot app_mb=%d nodes=%zu malloc=%llu "
      "partition_alloc=%llu blink_gc=%llu v8=%llu skia=%llu gpu=%llu "
      "discardable=%llu cc=%llu net=%llu",
      app_mb, nodes.size(), size("malloc"), size("partition_alloc"),
      size("blink_gc"), size("v8"), size("skia"), size("gpu"),
      size("discardable"), size("cc"), size("net"));

  // Root dumps can lack size while their child dumps have it. Group only by
  // fixed root categories, and hash the four largest node paths. A path is
  // never logged because allocator names can contain allocation details.
  constexpr std::string_view roots[] = {
      "malloc", "partition_alloc", "blink_gc", "v8", "skia",
      "gpu", "discardable", "cc", "net"};
  uint64_t totals[10]{};
  uint32_t size_nodes = 0;
  struct LargestNode {
    uint32_t hash = 0;
    uint64_t bytes = 0;
  };
  LargestNode largest[4]{};
  for (const auto& entry : nodes) {
    const uint64_t bytes = entry.second->GetSizeInternal();
    if (!bytes) continue;
    ++size_nodes;
    const std::string_view name = entry.first;
    const auto first = name.substr(0, name.find('/'));
    size_t category = 9;
    for (size_t index = 0; index < std::size(roots); ++index) {
      if (first == roots[index]) {
        category = index;
        break;
      }
    }
    totals[category] += bytes;  // Parent and child sizes can overlap.
    if (bytes <= largest[3].bytes) continue;
    uint32_t hash = 2166136261u;
    for (const unsigned char ch : name) hash = (hash ^ ch) * 16777619u;
    for (size_t slot = 0; slot < 4; ++slot) {
      if (bytes <= largest[slot].bytes) continue;
      for (size_t move = 3; move > slot; --move)
        largest[move] = largest[move - 1];
      largest[slot] = {hash, bytes};
      break;
    }
  }
  venetium_w10m::NoteF(
      "miniapp_dump_groups app_mb=%d size_nodes=%u "
      "bytes=%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu "
      "top=%u:%llu,%u:%llu,%u:%llu,%u:%llu",
      app_mb, size_nodes, totals[0], totals[1], totals[2], totals[3],
      totals[4], totals[5], totals[6], totals[7], totals[8], totals[9],
      largest[0].hash, largest[0].bytes, largest[1].hash, largest[1].bytes,
      largest[2].hash, largest[2].bytes, largest[3].hash, largest[3].bytes);
}

void LogMappedSnapshot(int stage, int app_mb) {
  const auto summary = base::GetLargeSharedMappingSummary();
  const auto* top = summary.largest;
  venetium_w10m::NoteF(
      "miniapp_mapped_snapshot stage=%d app_mb=%d bytes=%llu count=%u "
      "dropped=%u top=%llu:%u:%u,%llu:%u:%u,%llu:%u:%u,%llu:%u:%u",
      stage, app_mb, summary.bytes, summary.count, summary.dropped,
      top[0].bytes, top[0].count, top[0].rva,
      top[1].bytes, top[1].count, top[1].rva,
      top[2].bytes, top[2].count, top[2].rva,
      top[3].bytes, top[3].count, top[3].rva);
}

}  // namespace

extern "C" {

VW_EXPORT void venetium_w10m_set_logger(venetium_w10m_log_fn fn) {
  venetium_w10m::SetShellLogger(fn);
}

VW_EXPORT void venetium_w10m_quit(void) {
  Post(base::BindOnce([](VwBrowser* browser) {
    if (browser->chrome()) {
      browser->chrome()->Quit();
    } else {
      venetium_w10m::QuitBrowserMainLoop();
    }
  }));
}

VW_EXPORT void venetium_w10m_app_state(int32_t suspended) {
  Post(base::BindOnce(
      [](bool suspended, VwBrowser* browser) {
        browser->AppStateChanged(suspended);
      },
      suspended != 0));
}

VW_EXPORT void venetium_w10m_memory_pressure(int32_t level) {
  Post(base::BindOnce(
      [](int32_t level, VwBrowser* browser) { browser->MemoryPressure(level); },
      level));
}

VW_EXPORT void venetium_w10m_memory_status(int32_t largest_free_mb,
                                           int32_t free_mb,
                                           int32_t app_mb,
                                           int32_t limit_mb) {
  // Not queued for a browser that has not started: these come every two
  // seconds for as long as the shell runs.
  if (!VwEngine::Get()->browser_running()) {
    return;
  }
  venetium_w10m::MemorySample sample;
  sample.largest = largest_free_mb;
  sample.free = free_mb;
  sample.app = app_mb;
  sample.limit = limit_mb;
  // Stamped here: one that waits long on the UI thread is out of date.
  sample.taken = base::TimeTicks::Now();
  // The UI thread may be busy rendering a page. Capture bounded mapping
  // summaries on the sampling thread before posting to the browser queue.
  const bool snapshots_enabled =
      VwEngine::Get()->config().switches.find("--vw-memory-snapshot") !=
      std::string::npos;
  const bool mapping_enabled = snapshots_enabled ||
      VwEngine::Get()->config().switches.find("--vw-no-initial-tab") !=
      std::string::npos;
  static std::atomic<unsigned> mapped_stages{0};
  if (mapping_enabled && sample.app >= 275) {
    const unsigned wanted = sample.app >= 330 ? 3u : 1u;
    const unsigned previous = mapped_stages.fetch_or(wanted);
    if (!(previous & 1u)) LogMappedSnapshot(0, sample.app);
    if ((wanted & 2u) && !(previous & 2u)) LogMappedSnapshot(1, sample.app);
  }
  Post(base::BindOnce(
      [](venetium_w10m::MemorySample sample, VwBrowser* browser) {
        browser->memory()->OnSample(sample);
        const bool snapshots_enabled =
            VwEngine::Get()->config().switches.find("--vw-memory-snapshot") !=
            std::string::npos;
        static unsigned snapshot_stages = 0;  // Browser UI thread only.
        if (snapshot_stages >= 2 || sample.app < (snapshot_stages ? 335 : 300) ||
            sample.app >= 360 || g_mini_dump_active.load() ||
            !snapshots_enabled ||
            !browser->selected()) {
          return;
        }
        ++snapshot_stages;
        g_mini_dump_active.store(true);
        auto* manager = base::trace_event::MemoryDumpManager::GetInstance();
        if (!manager->IsInitialized()) {
          g_mini_dump_active.store(false);
          venetium_w10m::Note("miniapp_memory_snapshot unavailable=not_initialized");
          return;
        }
        const base::trace_event::MemoryDumpRequestArgs args{
            static_cast<uint64_t>(base::TimeTicks::Now()
                                      .since_origin()
                                      .InMicroseconds()),
            base::trace_event::MemoryDumpType::kSummaryOnly,
            base::trace_event::MemoryDumpLevelOfDetail::kLight,
            base::trace_event::MemoryDumpDeterminism::kNone};
        manager->CreateProcessDump(
            args, base::BindOnce(&LogMiniAppMemorySnapshot, sample.app));
      },
      sample));
}

VW_EXPORT int32_t venetium_w10m_frame_copy(void* dest,
                                           int32_t capacity,
                                           int32_t* width,
                                           int32_t* height,
                                           uint64_t* serial) {
  return venetium_w10m::FrameBuffer::Get()->Copy(dest, capacity, width, height,
                                                 serial);
}

VW_EXPORT void venetium_w10m_resize(int32_t width, int32_t height) {
  if (width <= 0 || height <= 0) {
    return;
  }
  const gfx::Size size(width, height);
  VwEngine::Get()->UpdateSize(size);
  Post(base::BindOnce(
      [](gfx::Size size, VwBrowser* browser) { browser->Resize(size); },
      size));
}

VW_EXPORT void venetium_w10m_set_screen(int32_t width, int32_t height) {
  if (width <= 0 || height <= 0) {
    return;
  }
  const gfx::Size screen(width, height);
  VwEngine::Get()->UpdateScreen(screen);
  Post(base::BindOnce(
      [](gfx::Size screen, VwBrowser* browser) {
        browser->platform()->SetScreen(screen);
      },
      screen));
}

VW_EXPORT void venetium_w10m_set_dpi(int32_t dpi) {
  Post(base::BindOnce(
      [](int32_t dpi, VwBrowser* browser) { browser->platform()->SetDpi(dpi); },
      dpi));
}

VW_EXPORT void venetium_w10m_set_scale(double scale) {
  if (scale <= 0) {
    return;
  }
  VwEngine::Get()->UpdateScale(scale);
  Post(base::BindOnce(
      [](double scale, VwBrowser* browser) {
        browser->platform()->SetScale(static_cast<float>(scale));
      },
      scale));
}

VW_EXPORT void venetium_w10m_set_panel(void* swap_chain_panel) {
  venetium_w10m::PanelHost::Get()->SetPanel(
      static_cast<IInspectable*>(swap_chain_panel));
}

VW_EXPORT int32_t venetium_w10m_presenting(void) {
  return static_cast<int32_t>(venetium_w10m::PanelHost::Get()->presenting());
}

VW_EXPORT uint64_t venetium_w10m_presented_frames(void) {
  return venetium_w10m::PanelHost::Get()->presented_frames();
}

VW_EXPORT void venetium_w10m_set_keyboard_inset(int32_t pixels) {
  Post(base::BindOnce(
      [](int32_t pixels, VwBrowser* browser) {
        browser->SetKeyboardInset(pixels);
      },
      pixels));
}

VW_EXPORT void venetium_w10m_input_touch(int32_t pointer_id,
                                         int32_t state,
                                         int32_t x,
                                         int32_t y,
                                         int64_t time_qpc) {
  Post(base::BindOnce(
      [](int32_t id, int32_t state, int32_t x, int32_t y, int64_t time,
         VwBrowser* browser) {
        browser->platform()->Touch(id, state, x, y, time);
      },
      pointer_id, state, x, y, time_qpc));
}

VW_EXPORT void venetium_w10m_input_mouse(int32_t message, int32_t x, int32_t y) {
  Post(base::BindOnce(
      [](int32_t message, int32_t x, int32_t y, VwBrowser* browser) {
        browser->platform()->Mouse(message, x, y);
      },
      message, x, y));
}

VW_EXPORT void venetium_w10m_input_wheel(int32_t x,
                                         int32_t y,
                                         double dx,
                                         double dy) {
  Post(base::BindOnce(
      [](int32_t x, int32_t y, double dx, double dy, VwBrowser* browser) {
        browser->platform()->Wheel(x, y, dx, dy);
      },
      x, y, dx, dy));
}

VW_EXPORT void venetium_w10m_input_key(int32_t vkey,
                                       int32_t down,
                                       uint32_t modifiers) {
  Post(base::BindOnce(
      [](int32_t vkey, bool down, uint32_t modifiers, VwBrowser* browser) {
        browser->platform()->Key(vkey, down, modifiers);
      },
      vkey, down != 0, modifiers));
}

VW_EXPORT void venetium_w10m_input_text(const uint16_t* text, int32_t length) {
  std::u16string utf16 = Text16(text, length);
  if (utf16.empty()) {
    return;
  }
  Post(base::BindOnce(
      [](std::u16string text, VwBrowser* browser) {
        browser->platform()->Text(text);
      },
      std::move(utf16)));
}

VW_EXPORT void venetium_w10m_input_composition(const uint16_t* text,
                                               int32_t length) {
  Post(base::BindOnce(
      [](std::u16string text, VwBrowser* browser) {
        browser->platform()->Composition(text);
      },
      Text16(text, length)));
}

VW_EXPORT int32_t venetium_w10m_text_input_wanted(void) {
  return VwEngine::Get()->text_input_wanted.load();
}

VW_EXPORT uint32_t venetium_w10m_text_input_state(void) {
  return VwEngine::Get()->text_input_state.load();
}

VW_EXPORT int32_t venetium_w10m_tab_create(const char* url, int32_t select) {
  VwEngine* engine = VwEngine::Get();
  const int32_t id = engine->NextTabId();
  Post(base::BindOnce(
      [](int32_t id, std::string text, bool select, VwBrowser* browser) {
        browser->CreateTab(id, VwBrowser::ResolveText(text), select, 0);
      },
      id, Text(url), select != 0));
  return id;
}

VW_EXPORT void venetium_w10m_tab_close(int32_t tab) {
  Post(base::BindOnce(
      [](int32_t tab, VwBrowser* browser) { browser->CloseTab(tab); }, tab));
}

VW_EXPORT void venetium_w10m_tab_select(int32_t tab) {
  Post(base::BindOnce(
      [](int32_t tab, VwBrowser* browser) { browser->SelectTab(tab); }, tab));
}

VW_EXPORT void venetium_w10m_tab_navigate(int32_t tab, const char* text) {
  Post(base::BindOnce(
      [](int32_t tab, std::string text, VwBrowser* browser) {
        browser->NavigateText(tab, text);
      },
      tab, Text(text)));
}

namespace {

void WithTab(int32_t id, void (venetium_w10m::VwTab::*action)()) {
  Post(base::BindOnce(
      [](int32_t id, void (venetium_w10m::VwTab::*action)(),
         VwBrowser* browser) {
        venetium_w10m::VwTab* tab = id ? browser->tab(id) : browser->selected();
        if (tab) {
          (tab->*action)();
        }
      },
      id, action));
}

}  // namespace

VW_EXPORT void venetium_w10m_tab_back(int32_t tab) {
  WithTab(tab, &venetium_w10m::VwTab::GoBack);
}

VW_EXPORT void venetium_w10m_tab_forward(int32_t tab) {
  WithTab(tab, &venetium_w10m::VwTab::GoForward);
}

VW_EXPORT void venetium_w10m_tab_reload(int32_t tab) {
  WithTab(tab, &venetium_w10m::VwTab::Reload);
}

VW_EXPORT void venetium_w10m_tab_stop(int32_t tab) {
  WithTab(tab, &venetium_w10m::VwTab::Stop);
}

VW_EXPORT int32_t venetium_w10m_back_button(void) {
  VwEngine* engine = VwEngine::Get();
  if (!engine->browser_running() || !engine->selected_can_go_back.load()) {
    return 0;
  }
  Post(base::BindOnce([](VwBrowser* browser) { browser->BackButton(); }));
  return 1;
}

VW_EXPORT int32_t venetium_w10m_open_url(const char* url) {
  VwEngine* engine = VwEngine::Get();
  if (!engine->browser_running()) {
    return 0;
  }
  const int32_t id = engine->NextTabId();
  Post(base::BindOnce(
      [](int32_t id, std::string text, VwBrowser* browser) {
        browser->CreateTab(id, VwBrowser::ResolveText(text), true, 0);
      },
      id, Text(url)));
  return 1;
}

VW_EXPORT void venetium_w10m_set_search_url(const char* url_template) {
  if (url_template && *url_template) {
    VwEngine::Get()->SetSearchTemplate(url_template);
  }
}

VW_EXPORT void venetium_w10m_set_desktop_mode(int32_t desktop) {
  VwEngine::Get()->desktop_mode.store(desktop != 0);
  Post(base::BindOnce(
      [](bool desktop, VwBrowser* browser) {
        browser->SetDesktopMode(desktop);
      },
      desktop != 0));
}

VW_EXPORT void venetium_w10m_set_event_sink(const venetium_w10m_events* sink) {
  VwEngine::Get()->SetEventSink(sink);
}

VW_EXPORT void venetium_w10m_set_webapp_event_callback(
    venetium_w10m_webapp_event_fn callback) {
  VwEngine::Get()->SetWebAppEventCallback(callback);
}

VW_EXPORT void venetium_w10m_webapp_authorize_origin(
    int32_t tab, const char* canonical_origin) {
  if (tab <= 0 || !canonical_origin || !*canonical_origin)
    return;
  const std::string input(canonical_origin);
  const url::Origin origin = url::Origin::Create(GURL(input));
  if (origin.opaque() || origin.scheme() != "https" ||
      origin.Serialize() != input) {
    return;
  }
  Post(base::BindOnce(
      [](int32_t tab, url::Origin origin, VwBrowser* browser) {
        if (auto* target = browser->tab(tab))
          target->AuthorizeWebAppOrigin(origin);
      },
      tab, origin));
}

VW_EXPORT void venetium_w10m_webapp_send_event(
    int32_t tab, const char* event_type, const char* event_data) {
  if (tab <= 0 || !event_type || !event_data)
    return;
  Post(base::BindOnce(
      [](int32_t tab, std::string event_type, std::string event_data,
         VwBrowser* browser) {
        if (auto* target = browser->tab(tab))
          target->SendWebAppEvent(event_type, event_data);
      },
      tab, Text(event_type), Text(event_data)));
}
VW_EXPORT void venetium_w10m_launch_app(const char* app_id) {
#if defined(VW_CHROME_INTERFACE)
  if (!app_id || !*app_id) {
    return;
  }
  Post(base::BindOnce(
      [](std::string id, VwBrowser* browser) {
        if (browser->chrome()) {
          venetium_w10m::web_apps::Launch(id);
        }
      },
      std::string(app_id)));
#else
  // This C ABI remains shared with the Chrome shell target. Mini Apps do not
  // expose Chrome's installed-app launcher.
  (void)app_id;
#endif
}

VW_EXPORT void venetium_w10m_dialog_reply(int32_t id,
                                          int32_t accepted,
                                          const char* text) {
  Post(base::BindOnce(
      [](int32_t id, bool accepted, std::string text, VwBrowser* browser) {
        browser->dialogs()->Reply(id, accepted, text);
      },
      id, accepted != 0, Text(text)));
}

VW_EXPORT void venetium_w10m_set_system_proxy_callback(venetium_w10m_system_proxy_fn callback) {
  venetium_w10m::SetSystemProxyCallback(callback);
}

VW_EXPORT void venetium_w10m_system_proxy_reply(int32_t id, const char* pac) {
  // Copy before returning: the shell owns the string only during this call.
  Post(base::BindOnce([](int32_t id, std::string pac, VwBrowser*) {
    venetium_w10m::ReplySystemProxy(id, pac.c_str());
  }, id, Text(pac)));
}
VW_EXPORT void venetium_w10m_permission_reply(int32_t id, int32_t granted) {
  Post(base::BindOnce([](int32_t id, bool granted, VwBrowser*) {
    venetium_w10m::VwPermissionManager::Reply(id, granted);
  }, id, granted != 0));
}

VW_EXPORT void venetium_w10m_file_reply(int32_t id, const char* paths) {
  Post(base::BindOnce(
      [](int32_t id, std::string paths, VwBrowser* browser) {
        browser->dialogs()->FilesChosen(id, paths);
      },
      id, Text(paths)));
}

VW_EXPORT void venetium_w10m_clipboard_phone_text(const char* text) {
  Post(base::BindOnce(
      [](std::string text, VwBrowser* browser) {
        browser->clipboard()->SetPhoneText(text);
      },
      Text(text)));
}

VW_EXPORT void venetium_w10m_media_button(int32_t button) {
#if defined(VW_CHROME_INTERFACE)
  Post(base::BindOnce(
      [](int32_t button, VwBrowser* browser) {
        venetium_w10m::VwMediaControls::Press(button);
      },
      button));
#else
  (void)button;
#endif
}

VW_EXPORT void venetium_w10m_device_access_reply(int32_t kind,
                                                 int32_t allowed) {
#if defined(VW_CHROME_INTERFACE)
  Post(base::BindOnce(
      [](int32_t kind, bool allowed, VwBrowser* browser) {
        venetium_w10m::device_access::Answered(kind, allowed);
      },
      kind, allowed != 0));
#else
  (void)kind;
  (void)allowed;
#endif
}

}  // extern "C"
