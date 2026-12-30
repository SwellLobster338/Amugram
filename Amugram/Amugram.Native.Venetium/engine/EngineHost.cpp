// EngineHost.cpp
#include "pch.h"
#include <cstring>
#include <cstdint>
#include <cstdio>
#include <chrono>

#include "engine/EngineHost.h"
#include "engine/SystemProxy.h"

#include "client/Log.h"
#include "../MiniPresentationTrace.h"
#include "../MiniHost.h"
#include "../MiniExitDiagnostics.h"

namespace venetium_w10m::engine {

using client::Log;

std::wstring Widen(const char* utf8) {
  if (!utf8 || !*utf8) return std::wstring();
  const int length = static_cast<int>(std::strlen(utf8));
  int n = ::MultiByteToWideChar(CP_UTF8, 0, utf8, length, nullptr, 0);
  if (n <= 0) return std::wstring();
  std::wstring out(static_cast<size_t>(n), L'\0');
  ::MultiByteToWideChar(CP_UTF8, 0, utf8, length, out.data(), n);
  return out;
}

std::string Narrow(std::wstring_view text) {
  if (text.empty()) return std::string();
  int n = ::WideCharToMultiByte(CP_UTF8, 0, text.data(), (int)text.size(),
                                nullptr, 0, nullptr, nullptr);
  std::string out(static_cast<size_t>(n), '\0');
  ::WideCharToMultiByte(CP_UTF8, 0, text.data(), (int)text.size(), out.data(),
                        n, nullptr, nullptr);
  return out;
}

EngineHost& EngineHost::Get() {
  static EngineHost host;
  return host;
}

namespace {

// Bitset of defined Chromium net errors (net/base/net_error_list.h), indexed
// by the positive magnitude. Update alongside the Chromium revision.
bool IsKnownNetError(unsigned magnitude) {
  static constexpr uint32_t known[32] = {
    0x6EFFFFFEu, 0x0000003Fu, 0x00000000u, 0xFFEEFFF0u,
    0x96CA6FECu, 0x1DFF7FDFu, 0x1A7DFF00u, 0x00000000u,
    0x00000000u, 0x01C0F000u, 0xFFFF0FBFu, 0xF99CFF7Du,
    0x7FFF001Fu, 0x00000000u, 0x00000000u, 0x1FE00000u,
    0x00000000u, 0x00000000u, 0x00000000u, 0x00000000u,
    0x00000000u, 0xE0000000u, 0x0000177Fu, 0x00000000u,
    0x00000000u, 0x001FCF7Bu, 0x00000000u, 0x00000000u,
    0x000007F0u, 0x00000000u, 0x00000000u, 0x00000000u,
  };
  return magnitude > 0 && magnitude <= 999 &&
      (known[magnitude / 32] & (uint32_t{1} << (magnitude % 32)));
}

void OnEngineDiagnostic(const char* line) {
  if (!line) return;
  // Store bounded numeric diagnostics only. Engine messages can contain
  // document URLs and must never be copied verbatim into host logs.
  int seconds = 0, cpu = 0, capacity = 0;
  if (sscanf_s(line, "cpu: last %d s, %d%% of one core used (of %d00%%):",
                  &seconds, &cpu, &capacity) == 3 &&
      seconds > 0 && seconds <= 120 && cpu >= 0 && cpu <= 3200 &&
      capacity > 0 && capacity <= 32) {
    char record[96]{};
    std::snprintf(record, sizeof(record), "engine_cpu seconds=%d percent=%d cores=%d\r\n",
                  seconds, cpu, capacity);
    TraceMiniEngineMemory(record);
    return;
  }
  char thread[16]{};
  int milliseconds = 0;
  if (sscanf_s(line, "hang: the %15s thread has been in one task for %d ms",
                  thread, static_cast<unsigned>(sizeof(thread)), &milliseconds) == 2 &&
      milliseconds > 0 && milliseconds <= 3600000) {
    const int kind = std::strcmp(thread, "renderer") == 0 ? 1 :
                     std::strcmp(thread, "GPU") == 0 ? 2 : 0;
    char record[96]{};
    std::snprintf(record, sizeof(record), "engine_hang thread=%d ms=%d\r\n",
                  kind, milliseconds);
    TraceMiniEngineMemory(record);
    return;
  }
  constexpr char mapped_prefix[] = "miniapp_mapped_snapshot stage=";
  if (std::strncmp(line, mapped_prefix, sizeof(mapped_prefix) - 1) == 0) {
    int stage = -1, app = 0;
    unsigned count = 0, dropped = 0;
    unsigned long long bytes = 0, top[4]{};
    unsigned calls[4]{}, rva[4]{};
    char extra = 0;
    if (sscanf_s(line, "miniapp_mapped_snapshot stage=%d app_mb=%d "
            "bytes=%llu count=%u dropped=%u "
            "top=%llu:%u:%u,%llu:%u:%u,%llu:%u:%u,%llu:%u:%u%c",
            &stage, &app, &bytes, &count, &dropped,
            &top[0], &calls[0], &rva[0], &top[1], &calls[1], &rva[1],
            &top[2], &calls[2], &rva[2], &top[3], &calls[3], &rva[3],
            &extra, 1u) == 17 && stage >= 0 && stage <= 1 &&
        app >= 0 && app <= 4096 && count <= 1024 && dropped <= 1000000 &&
        bytes <= (1ULL << 34) &&
        top[0] <= bytes && top[1] <= bytes &&
        top[2] <= bytes && top[3] <= bytes &&
        calls[0] <= count && calls[1] <= count &&
        calls[2] <= count && calls[3] <= count &&
        rva[0] < (128u << 20) && rva[1] < (128u << 20) &&
        rva[2] < (128u << 20) && rva[3] < (128u << 20)) {
      char record[384]{};
      std::snprintf(record, sizeof(record),
          "engine_mapped_snapshot stage=%d app_mb=%d bytes=%llu count=%u "
          "dropped=%u top=%llu:%u:%u,%llu:%u:%u,%llu:%u:%u,%llu:%u:%u\r\n",
          stage, app, bytes, count, dropped,
          top[0], calls[0], rva[0], top[1], calls[1], rva[1],
          top[2], calls[2], rva[2], top[3], calls[3], rva[3]);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  constexpr char groups_prefix[] = "miniapp_dump_groups app_mb=";
  if (std::strncmp(line, groups_prefix, sizeof(groups_prefix) - 1) == 0) {
    int app = 0;
    unsigned size_nodes = 0, hash[4]{};
    unsigned long long bytes[10]{}, top[4]{};
    char extra = 0;
    if (sscanf_s(line, "miniapp_dump_groups app_mb=%d size_nodes=%u "
            "bytes=%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu "
            "top=%u:%llu,%u:%llu,%u:%llu,%u:%llu%c",
            &app, &size_nodes,
            &bytes[0], &bytes[1], &bytes[2], &bytes[3], &bytes[4],
            &bytes[5], &bytes[6], &bytes[7], &bytes[8], &bytes[9],
            &hash[0], &top[0], &hash[1], &top[1],
            &hash[2], &top[2], &hash[3], &top[3], &extra, 1u) == 20 &&
        app >= 0 && app <= 4096 && size_nodes <= 100000) {
      bool bounded = true;
      for (const auto value : bytes) bounded &= value <= (1ULL << 34);
      for (const auto value : top) bounded &= value <= (1ULL << 34);
      if (bounded) {
        char record[400]{};
        std::snprintf(record, sizeof(record),
            "engine_dump_groups app_mb=%d size_nodes=%u "
            "bytes=%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu,%llu "
            "top=%u:%llu,%u:%llu,%u:%llu,%u:%llu\r\n",
            app, size_nodes,
            bytes[0], bytes[1], bytes[2], bytes[3], bytes[4],
            bytes[5], bytes[6], bytes[7], bytes[8], bytes[9],
            hash[0], top[0], hash[1], top[1],
            hash[2], top[2], hash[3], top[3]);
        TraceMiniEngineMemory(record);
      }
    }
    return;
  }
  constexpr char snapshot_prefix[] = "miniapp_memory_snapshot app_mb=";
  if (std::strncmp(line, snapshot_prefix, sizeof(snapshot_prefix) - 1) == 0) {
    int app = 0;
    unsigned nodes = 0;
    unsigned long long malloc_bytes = 0, partition = 0, blink = 0, v8 = 0;
    unsigned long long skia = 0, gpu = 0, discardable = 0, cc = 0, net = 0;
    char extra = 0;
    if (sscanf_s(line, "miniapp_memory_snapshot app_mb=%d nodes=%u "
            "malloc=%llu partition_alloc=%llu blink_gc=%llu v8=%llu "
            "skia=%llu gpu=%llu discardable=%llu cc=%llu net=%llu%c",
            &app, &nodes, &malloc_bytes, &partition, &blink, &v8,
            &skia, &gpu, &discardable, &cc, &net, &extra, 1u) == 11 &&
        app >= 0 && app <= 4096 && nodes <= 100000 &&
        malloc_bytes <= (1ULL << 34) && partition <= (1ULL << 34) &&
        blink <= (1ULL << 34) && v8 <= (1ULL << 34) &&
        skia <= (1ULL << 34) && gpu <= (1ULL << 34) &&
        discardable <= (1ULL << 34) && cc <= (1ULL << 34) &&
        net <= (1ULL << 34)) {
      char record[400]{};
      std::snprintf(record, sizeof(record),
          "engine_memory_snapshot app_mb=%d nodes=%u malloc=%llu "
          "partition_alloc=%llu blink_gc=%llu v8=%llu skia=%llu "
          "gpu=%llu discardable=%llu cc=%llu net=%llu\r\n",
          app, nodes, malloc_bytes, partition, blink, v8, skia, gpu,
          discardable, cc, net);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  if (std::strcmp(line, "miniapp_memory_snapshot unavailable=not_initialized") == 0) {
    TraceMiniEngineMemory("engine_memory_snapshot unavailable=not_initialized\r\n");
    return;
  }
  if (std::strncmp(line, "webapp: ", 8) != 0) return;
  if (std::strncmp(line, "webapp: image detail=", 21) == 0) {
    unsigned detail = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: image detail=%2X%c", &detail, &extra, 1u) == 1 &&
        detail < 12) {
      char record[64]{};
      std::snprintf(record, sizeof(record), "engine_image_failure origin=%u format_hint=%u\r\n",
                    detail / 3, detail % 3);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  // Only these exact primary-frame lifecycle notes are accepted. In
  // particular, no URL or arbitrary suffix from the engine is persisted.
  constexpr char lifecycle_prefix[] = "webapp: lifecycle stage=";
  if (std::strncmp(line, lifecycle_prefix, sizeof(lifecycle_prefix) - 1) == 0) {
    if (std::strcmp(line, "webapp: lifecycle stage=nav_start") == 0)
      TraceMiniEngineLifecycle(0, 0);
    else if (std::strcmp(line, "webapp: lifecycle stage=nav_redirect") == 0)
      TraceMiniEngineLifecycle(1, 0);
    else if (std::strcmp(line, "webapp: lifecycle stage=context_release") == 0)
      TraceMiniEngineLifecycle(4, 0);
    else {
      char expected[112]{};
      for (unsigned authorized = 0; authorized < 2; ++authorized) {
        std::snprintf(expected, sizeof(expected),
            "webapp: lifecycle stage=nav_ready authorized=%u", authorized);
        if (std::strcmp(line, expected) == 0) {
          TraceMiniEngineLifecycle(2, authorized);
          return;
        }
        for (unsigned committed = 0; committed < 2; ++committed) {
          for (unsigned error = 0; error < 2; ++error) {
            std::snprintf(expected, sizeof(expected),
                "webapp: lifecycle stage=nav_finish committed=%u error=%u authorized=%u",
                committed, error, authorized);
            if (std::strcmp(line, expected) == 0) {
              TraceMiniEngineLifecycle(3, committed | (error << 1) | (authorized << 2));
              return;
            }
          }
        }
      }
    }
    return;
  }
  // Only accept the fixed permission categories emitted by the engine.
  constexpr const char* permissionNotes[] = {
    "webapp: permission kind=local state=ineligible",
    "webapp: permission kind=local state=no_sink",
    "webapp: permission kind=local state=prompt",
    "webapp: permission kind=local state=granted",
    "webapp: permission kind=local state=denied",
    "webapp: permission kind=local state=expired",
    "webapp: permission kind=loopback state=ineligible",
    "webapp: permission kind=loopback state=no_sink",
    "webapp: permission kind=loopback state=prompt",
    "webapp: permission kind=loopback state=granted",
    "webapp: permission kind=loopback state=denied",
    "webapp: permission kind=loopback state=expired",
  };
  for (unsigned index = 0; index < sizeof(permissionNotes) / sizeof(permissionNotes[0]); ++index) {
    const auto* note = permissionNotes[index];
    if (std::strcmp(line, note) == 0) {
      char record[96]{};
      std::snprintf(record, sizeof(record), "engine_%s\r\n", note + 8);
      TraceMiniEngineMemory(record);
      TraceMiniPermissionDiagnostic(index);
      return;
    }
  }
  constexpr char sdk_prefix[] = "webapp: sdk net=-";
  if (std::strncmp(line, sdk_prefix, sizeof(sdk_prefix) - 1) == 0) {
    const char* cursor = line + sizeof(sdk_prefix) - 1;
    unsigned error = 0, digits = 0;
    while (*cursor >= '0' && *cursor <= '9') {
      if (++digits > 3) return;
      error = error * 10 + static_cast<unsigned>(*cursor++ - '0');
    }
    if (!digits || !error || *cursor) return;
    char record[64]{};
    std::snprintf(record, sizeof(record), "engine_sdk_net error=-%u\r\n", error);
    TraceMiniEngineMemory(record);
    TraceMiniSdkNetError(error);
    return;
  }
  constexpr char cc_prefix[] = "webapp: memory cc_sample=";
  constexpr char gpu_prefix[] = "webapp: memory gpu_sample=";
  if (std::strncmp(line, gpu_prefix, sizeof(gpu_prefix) - 1) == 0) {
    unsigned sample = 0;
    unsigned long long tracked = 0, processes = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory gpu_sample=%u gpu_tracked=%llu gpu_processes=%llu%c",
        &sample, &tracked, &processes, &extra, 1u) == 3 && sample < 4 && processes <= 256) {
      char record[128]{};
      std::snprintf(record, sizeof(record), "engine_gpu_memory sample=%u tracked=%llu processes=%llu\r\n",
          sample, tracked, processes);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  if (std::strncmp(line, cc_prefix, sizeof(cc_prefix) - 1) == 0) {
    // Accept only scheduled samples and a decimal 32-bit byte count.
    // Reject signs, overflow and any trailing text before writing to the log.
    const char* cursor = line + sizeof(cc_prefix) - 1;
    if (*cursor < '0' || *cursor > '3') return;
    const unsigned sample = static_cast<unsigned>(*cursor++ - '0');
    constexpr char field[] = " cc_total=";
    if (std::strncmp(cursor, field, sizeof(field) - 1) != 0) return;
    cursor += sizeof(field) - 1;
    if (*cursor < '0' || *cursor > '9') return;
    unsigned long long total = 0;
    unsigned digits = 0;
    while (*cursor >= '0' && *cursor <= '9') {
      if (++digits > 10) return;
      const unsigned digit = static_cast<unsigned>(*cursor++ - '0');
      if (total > (0xffffffffULL - digit) / 10) return;
      total = total * 10 + digit;
    }
    if (*cursor) return;
    char record[96]{};
    std::snprintf(record, sizeof(record), "engine_cc_memory sample=%u total=%llu\r\n",
                  sample, total);
    TraceMiniEngineMemory(record);
    return;
  }
  constexpr char v8_prefix[] = "webapp: memory v8_sample=";
  if (std::strncmp(line, v8_prefix, sizeof(v8_prefix) - 1) == 0) {
    unsigned sample = 0;
    unsigned long long used = 0, physical = 0, external = 0, malloced = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory v8_sample=%u v8_used=%llu v8_physical=%llu "
        "v8_external=%llu v8_malloced=%llu%c", &sample, &used, &physical,
        &external, &malloced, &extra, 1u) == 5 && sample < 6) {
      char record[192]{};
      std::snprintf(record, sizeof(record), "engine_v8_memory sample=%u used=%llu "
          "physical=%llu external=%llu malloced=%llu\r\n",
          sample, used, physical, external, malloced);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  constexpr char allocator_prefix[] = "webapp: memory allocator_sample=";
  if (std::strncmp(line, allocator_prefix, sizeof(allocator_prefix) - 1) == 0) {
    unsigned sample = 0;
    unsigned long long resident = 0, committed = 0, active = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory allocator_sample=%u pa_resident=%llu pa_committed=%llu pa_active=%llu%c",
        &sample, &resident, &committed, &active, &extra, 1u) == 4 && sample < 2) {
      char record[192]{};
      std::snprintf(record, sizeof(record), "allocator_memory sample=%u resident=%llu committed=%llu active=%llu\r\n",
          sample, resident, committed, active);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  constexpr char native_prefix[] = "webapp: memory native_sample=";
  if (std::strncmp(line, native_prefix, sizeof(native_prefix) - 1) == 0) {
    const char* cursor = line + sizeof(native_prefix) - 1;
    auto number = [&cursor](unsigned long long& value) {
      if (*cursor < '0' || *cursor > '9') return false;
      unsigned digits = 0;
      value = 0;
      while (*cursor >= '0' && *cursor <= '9') {
        const auto digit = static_cast<unsigned>(*cursor++ - '0');
        if (++digits > 20 || value > (~0ULL - digit) / 10) return false;
        value = value * 10 + digit;
      }
      return true;
    };
    auto field = [&cursor](const char* name) {
      const auto length = std::strlen(name);
      if (std::strncmp(cursor, name, length) != 0) return false;
      cursor += length;
      return true;
    };
    unsigned long long sample = 0, objects = 0, space = 0, discardable = 0;
    if (number(sample) && sample < 6 && field(" oilpan_objects=") && number(objects) &&
        field(" oilpan_space=") && number(space) && field(" discardable=") &&
        number(discardable) && !*cursor) {
      char record[192]{};
      std::snprintf(record, sizeof(record), "engine_native_memory sample=%llu oilpan_objects=%llu "
          "oilpan_space=%llu discardable=%llu\r\n", sample, objects, space, discardable);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  constexpr char cpp_prefix[] = "webapp: memory cpp_sample=";
  if (std::strncmp(line, cpp_prefix, sizeof(cpp_prefix) - 1) == 0) {
    unsigned sample = 0, present = 0;
    unsigned long long committed = 0, resident = 0, used = 0, pooled = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory cpp_sample=%u present=%u committed=%llu resident=%llu used=%llu pooled=%llu%c",
        &sample, &present, &committed, &resident, &used, &pooled, &extra, 1u) == 6 &&
        sample < 4 && present <= 1) {
      char record[192]{};
      std::snprintf(record, sizeof(record), "engine_cpp_memory sample=%u present=%u committed=%llu resident=%llu used=%llu pooled=%llu\r\n",
          sample, present, committed, resident, used, pooled);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  constexpr char sw_image_prefix[] = "webapp: memory sw_image_sample=";
  if (std::strncmp(line, sw_image_prefix, sizeof(sw_image_prefix) - 1) == 0) {
    unsigned sample = 0, scanned = 0, truncated = 0;
    unsigned long long allocated = 0, locked = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory sw_image_sample=%u allocated=%llu locked=%llu scanned=%u truncated=%u%c",
        &sample, &allocated, &locked, &scanned, &truncated, &extra, 1u) == 5 &&
        sample < 4 && scanned <= 256 && truncated <= 1) {
      char record[192]{};
      std::snprintf(record, sizeof(record), "engine_sw_image_memory sample=%u allocated=%llu locked=%llu scanned=%u truncated=%u\r\n",
          sample, allocated, locked, scanned, truncated);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  constexpr char image_prefix[] = "webapp: memory image_sample=";
  if (std::strncmp(line, image_prefix, sizeof(image_prefix) - 1) == 0) {
    unsigned sample = 0, scanned = 0, truncated = 0;
    unsigned long long locked = 0, uploaded = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory image_sample=%u locked=%llu uploaded=%llu scanned=%u truncated=%u%c",
        &sample, &locked, &uploaded, &scanned, &truncated, &extra, 1u) == 5 &&
        sample < 4 && scanned <= 256 && truncated <= 1) {
      char record[192]{};
      std::snprintf(record, sizeof(record), "engine_image_memory sample=%u locked=%llu uploaded=%llu scanned=%u truncated=%u\r\n",
          sample, locked, uploaded, scanned, truncated);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  constexpr char code_prefix[] = "webapp: memory code_sample=";
  if (std::strncmp(line, code_prefix, sizeof(code_prefix) - 1) == 0) {
    unsigned sample = 0;
    unsigned long long code = 0, bytecode = 0, source = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory code_sample=%u v8_code=%llu v8_bytecode=%llu v8_script_source=%llu%c",
        &sample, &code, &bytecode, &source, &extra, 1u) == 4 && sample < 4) {
      char record[192]{};
      std::snprintf(record, sizeof(record), "engine_code_memory sample=%u code=%llu bytecode=%llu script_source=%llu\r\n",
          sample, code, bytecode, source);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  if (std::strncmp(line, "webapp: memory sample=", 22) == 0) {
    unsigned sample = 0;
    unsigned long long used = 0, total = 0, physical = 0, external = 0;
    unsigned long long resource = 0, font = 0;
    char extra = 0;
    if (sscanf_s(line, "webapp: memory sample=%u v8_used=%llu v8_total=%llu "
        "v8_physical=%llu v8_external=%llu skia_resource=%llu skia_font=%llu%c",
        &sample, &used, &total, &physical, &external, &resource, &font, &extra, 1u) == 7 && sample < 4) {
      char record[256]{};
      std::snprintf(record, sizeof(record), "engine_memory sample=%u v8_used=%llu v8_total=%llu "
          "v8_physical=%llu v8_external=%llu skia_resource=%llu skia_font=%llu\r\n",
          sample, used, total, physical, external, resource, font);
      TraceMiniEngineMemory(record);
    }
    return;
  }
  // Match complete fixed messages. Never forward a URL or arbitrary suffix.
  constexpr const char* subframeNotes[] = {
    "webapp: subframe destination=script failure=network",
    "webapp: subframe destination=script failure=http",
    "webapp: subframe destination=image failure=network",
    "webapp: subframe destination=image failure=http",
    "webapp: subframe destination=style failure=network",
    "webapp: subframe destination=style failure=http",
    "webapp: subframe destination=document failure=network",
    "webapp: subframe destination=document failure=http",
    "webapp: subframe destination=fetch failure=network",
    "webapp: subframe destination=fetch failure=http",
    "webapp: subframe destination=other failure=network",
    "webapp: subframe destination=other failure=http",
  };
  for (const auto* note : subframeNotes) {
    if (std::strcmp(line, note) != 0) continue;
    char record[96]{};
    std::snprintf(record, sizeof(record), "engine_%s\r\n", note + 8);
    TraceMiniEngineMemory(record);
    return;
  }
  if (std::strcmp(line, "webapp: subframe failure=network") == 0) {
    TraceMiniSubframeFailure(true);
    return;
  }
  if (std::strcmp(line, "webapp: subframe failure=http") == 0) {
    TraceMiniSubframeFailure(false);
    return;
  }
  constexpr char subframe_prefix[] = "webapp: subframe detail stage=";
  if (std::strncmp(line, subframe_prefix, sizeof(subframe_prefix) - 1) == 0) {
    char stage[16]{}, origin[16]{}, extra = 0;
    int net = 0;
    unsigned http = 0;
    if (sscanf_s(line, "webapp: subframe detail stage=%15s net=%d http=%u origin=%15s%c",
                 stage, static_cast<unsigned>(_countof(stage)), &net, &http,
                 origin, static_cast<unsigned>(_countof(origin)), &extra, 1u) == 4 &&
        net >= -1000 && net <= 0 && (http == 0 || (http >= 100 && http <= 599))) {
      const unsigned stageCode = std::strcmp(stage, "resource") == 0 ? 0u :
          std::strcmp(stage, "navigation") == 0 ? 1u : 2u;
      const unsigned originCode = std::strcmp(origin, "same") == 0 ? 0u :
          std::strcmp(origin, "cross") == 0 ? 1u :
          std::strcmp(origin, "unknown") == 0 ? 2u : 3u;
      if (stageCode < 2 && originCode < 3)
        TraceMiniSubframeDetail(stageCode, net, http, originCode);
    }
    return;
  }
  constexpr char detail_prefix[] = "webapp: script detail=";
  if (std::strncmp(line, detail_prefix, sizeof(detail_prefix) - 1) == 0) {
    const char* p = line + sizeof(detail_prefix) - 1;
    auto hex = [](char c) -> int {
      if (c >= '0' && c <= '9') return c - '0';
      if (c >= 'A' && c <= 'F') return c - 'A' + 10;
      return -1;
    };
    if (p[0] && p[1] && !p[2]) {
      int hi = hex(p[0]), lo = hex(p[1]);
      if (hi >= 0 && lo >= 0 && hi * 16 + lo < 80)
        TraceMiniScriptDetail(static_cast<unsigned>(hi * 16 + lo));
    }
    return;
  }
  static const char* const reset_origins[] = {
    "webapp: script reset origin=telegram_games",
    "webapp: script reset origin=telegram_web",
    "webapp: script reset origin=same",
    "webapp: script reset origin=cross",
    "webapp: script reset origin=unknown"
  };
  for (unsigned i = 0; i < sizeof(reset_origins) / sizeof(reset_origins[0]); ++i) {
    if (std::strcmp(line, reset_origins[i]) == 0) {
      TraceMiniScriptReset(i);
      return;
    }
  }
  constexpr char retry_prefix[] = "webapp: retry skip=";
  if (std::strncmp(line, retry_prefix, sizeof(retry_prefix) - 1) == 0) {
    const char* p = line + sizeof(retry_prefix) - 1;
    if (p[0] >= '1' && p[0] <= '8' && p[1] == '\0')
      TraceMiniRetrySkip(static_cast<unsigned>(p[0] - '0'));
    return;
  }
  // Accept only the fixed boolean fields emitted by the renderer.
  constexpr char media_prefix[] = "webapp: media iframe=";
  if (std::strncmp(line, media_prefix, sizeof(media_prefix) - 1) == 0) {
    const char* p = line + sizeof(media_prefix) - 1;
    unsigned flags = 0;
    constexpr const char* separators[] = {" image=", " video=", ""};
    for (unsigned i = 0; i < 3; ++i) {
      if (*p != '0' && *p != '1') return;
      flags |= static_cast<unsigned>(*p++ - '0') << i;
      const auto length = std::strlen(separators[i]);
      if (std::strncmp(p, separators[i], length) != 0) return;
      p += length;
    }
    if (!*p) TraceMiniMediaPresence(flags);
    return;
  }
  constexpr char document_prefix[] = "webapp: document snapshot=";
  if (std::strncmp(line, document_prefix, sizeof(document_prefix) - 1) == 0) {
    const char* p = line + sizeof(document_prefix) - 1;
    auto hex = [](char ch) -> int {
      if (ch >= '0' && ch <= '9') return ch - '0';
      if (ch >= 'A' && ch <= 'F') return ch - 'A' + 10;
      return -1;
    };
    if (!p[0] || !p[1] || p[2]) return;
    int hi = hex(p[0]), lo = hex(p[1]);
    if (hi < 0 || hi > 3 || lo < 0) return;
    TraceMiniDocumentSnapshot(static_cast<unsigned>((hi << 4) | lo));
    return;
  }
  struct RuntimeEntry { const char* text; unsigned kind; unsigned category; };
  static const RuntimeEntry runtime[] = {
    {"webapp: runtime kind=error category=wasm", 0, 0},
    {"webapp: runtime kind=error category=syntax", 0, 1},
    {"webapp: runtime kind=error category=reference", 0, 2},
    {"webapp: runtime kind=error category=type", 0, 3},
    {"webapp: runtime kind=error category=security", 0, 4},
    {"webapp: runtime kind=error category=other", 0, 5},
    {"webapp: runtime kind=rejection category=wasm", 1, 0},
    {"webapp: runtime kind=rejection category=syntax", 1, 1},
    {"webapp: runtime kind=rejection category=reference", 1, 2},
    {"webapp: runtime kind=rejection category=type", 1, 3},
    {"webapp: runtime kind=rejection category=security", 1, 4},
    {"webapp: runtime kind=rejection category=other", 1, 5},
    {"webapp: runtime kind=script category=other", 2, 5},
  };
  for (const auto& entry : runtime) {
    if (std::strcmp(line, entry.text) == 0) {
      TraceMiniRuntimeDiagnostic(entry.kind, entry.category);
      return;
    }
  }
  constexpr char net_prefix[] = "webapp: script net=-";
  if (std::strncmp(line, net_prefix, sizeof(net_prefix) - 1) == 0) {
    const char* cursor = line + sizeof(net_prefix) - 1;
    if (*cursor < '1' || *cursor > '9') return;
    unsigned magnitude = 0;
    unsigned digits = 0;
    while (*cursor >= '0' && *cursor <= '9' && digits < 3) {
      magnitude = magnitude * 10 + static_cast<unsigned>(*cursor++ - '0');
      ++digits;
    }
    if (!IsKnownNetError(magnitude)) return;
    unsigned relation;
    if (std::strcmp(cursor, " origin=same") == 0) relation = 0;
    else if (std::strcmp(cursor, " origin=cross") == 0) relation = 1;
    else if (std::strcmp(cursor, " origin=unknown") == 0) relation = 2;
    else return;
    TraceMiniScriptNetError(-static_cast<int>(magnitude), relation);
    return;
  }
  // Accept exactly eight boolean fields. Never forward the engine string.
  constexpr char snapshot[] = "webapp: snapshot";
  if (std::strncmp(line, snapshot, sizeof(snapshot) - 1) == 0) {
    static const char* const fields[] = {
      " body=", " script=", " canvas=", " wasm=", " webgl=", " webgl2=",
      " telegram=", " gameproxy="
    };
    const char* cursor = line + sizeof(snapshot) - 1;
    unsigned flags = 0;
    for (unsigned i = 0; i < sizeof(fields) / sizeof(fields[0]); ++i) {
      const auto length = std::strlen(fields[i]);
      if (std::strncmp(cursor, fields[i], length) != 0) return;
      cursor += length;
      if (*cursor != '0' && *cursor != '1') return;
      flags |= static_cast<unsigned>(*cursor++ - '0') << i;
    }
    if (*cursor == '\0') TraceMiniEngineSnapshot(flags);
    return;
  }
  // Script diagnostics are exact fixed strings, never arbitrary URLs or errors.
  struct ScriptEntry { const char* text; unsigned category; bool sdk; };
  static const ScriptEntry scripts[] = {
    {"webapp: script failure=dns sdk=0", 0, 0},
    {"webapp: script failure=dns sdk=1", 0, 1},
    {"webapp: script failure=offline sdk=0", 1, 0},
    {"webapp: script failure=offline sdk=1", 1, 1},
    {"webapp: script failure=timeout sdk=0", 2, 0},
    {"webapp: script failure=timeout sdk=1", 2, 1},
    {"webapp: script failure=connection sdk=0", 3, 0},
    {"webapp: script failure=connection sdk=1", 3, 1},
    {"webapp: script failure=tls sdk=0", 4, 0},
    {"webapp: script failure=tls sdk=1", 4, 1},
    {"webapp: script failure=certificate sdk=0", 5, 0},
    {"webapp: script failure=certificate sdk=1", 5, 1},
    {"webapp: script failure=proxy sdk=0", 6, 0},
    {"webapp: script failure=proxy sdk=1", 6, 1},
    {"webapp: script failure=blocked sdk=0", 7, 0},
    {"webapp: script failure=blocked sdk=1", 7, 1},
    {"webapp: script failure=aborted sdk=0", 8, 0},
    {"webapp: script failure=aborted sdk=1", 8, 1},
    {"webapp: script failure=network_other sdk=0", 9, 0},
    {"webapp: script failure=network_other sdk=1", 9, 1},
    {"webapp: script failure=http_4xx sdk=0", 10, 0},
    {"webapp: script failure=http_4xx sdk=1", 10, 1},
    {"webapp: script failure=http_5xx sdk=0", 11, 0},
    {"webapp: script failure=http_5xx sdk=1", 11, 1},
    {"webapp: script failure=http_other sdk=0", 12, 0},
    {"webapp: script failure=http_other sdk=1", 12, 1},
  };
  for (const auto& entry : scripts) {
    if (std::strcmp(line, entry.text) == 0) {
      TraceMiniScriptDiagnostic(entry.category, entry.sdk);
      return;
    }
  }
  struct ConnectionEntry { const char* text; unsigned category; unsigned relation; };
  static const ConnectionEntry connections[] = {
    {"webapp: connection failure=closed origin=same", 0, 0},
    {"webapp: connection failure=closed origin=cross", 0, 1},
    {"webapp: connection failure=closed origin=unknown", 0, 2},
    {"webapp: connection failure=reset origin=same", 1, 0},
    {"webapp: connection failure=reset origin=cross", 1, 1},
    {"webapp: connection failure=reset origin=unknown", 1, 2},
    {"webapp: connection failure=refused origin=same", 2, 0},
    {"webapp: connection failure=refused origin=cross", 2, 1},
    {"webapp: connection failure=refused origin=unknown", 2, 2},
    {"webapp: connection failure=aborted origin=same", 3, 0},
    {"webapp: connection failure=aborted origin=cross", 3, 1},
    {"webapp: connection failure=aborted origin=unknown", 3, 2},
    {"webapp: connection failure=failed origin=same", 4, 0},
    {"webapp: connection failure=failed origin=cross", 4, 1},
    {"webapp: connection failure=failed origin=unknown", 4, 2},
    {"webapp: connection failure=address_invalid origin=same", 5, 0},
    {"webapp: connection failure=address_invalid origin=cross", 5, 1},
    {"webapp: connection failure=address_invalid origin=unknown", 5, 2},
    {"webapp: connection failure=address_unreachable origin=same", 6, 0},
    {"webapp: connection failure=address_unreachable origin=cross", 6, 1},
    {"webapp: connection failure=address_unreachable origin=unknown", 6, 2},
  };
  for (const auto& entry : connections) {
    if (std::strcmp(line, entry.text) == 0) {
      TraceMiniConnectionDiagnostic(entry.category, entry.relation);
      return;
    }
  }
  // Never forward arbitrary engine text, URLs, payloads or page contents.
  struct Entry { const char* text; MiniEngineDiagnostic code; };
  static const Entry allowed[] = {
    {"webapp: initial retry scheduled", MiniEngineDiagnostic::RetryScheduled},
    {"webapp: initial retry cancelled", MiniEngineDiagnostic::RetryCancelled},
    {"webapp: initial retry reset", MiniEngineDiagnostic::InitialRetry},
    {"webapp: games sdk failed", MiniEngineDiagnostic::GamesSdkFailed},
    {"webapp: context ready proxy=0 wasm=0", MiniEngineDiagnostic::Proxy0Wasm0},
    {"webapp: context ready proxy=0 wasm=1", MiniEngineDiagnostic::Proxy0Wasm1},
    {"webapp: context ready proxy=1 wasm=0", MiniEngineDiagnostic::Proxy1Wasm0},
    {"webapp: context ready proxy=1 wasm=1", MiniEngineDiagnostic::Proxy1Wasm1},
    {"webapp: first page event forwarded", MiniEngineDiagnostic::FirstPost},
    {"webapp: dispatch receiver=missing", MiniEngineDiagnostic::ReceiverMissing},
    {"webapp: dispatch payload=invalid_json", MiniEngineDiagnostic::InvalidJson},
    {"webapp: dispatch callback=failed", MiniEngineDiagnostic::DispatchFailed},
    {"webapp: dispatch callback=ok", MiniEngineDiagnostic::DispatchOk},
    {"webapp: dispatch document=stale", MiniEngineDiagnostic::StaleDocument},
    {"webapp: console category=wasm", MiniEngineDiagnostic::ConsoleWasm},
    {"webapp: console category=syntax", MiniEngineDiagnostic::ConsoleSyntax},
    {"webapp: console category=reference", MiniEngineDiagnostic::ConsoleReference},
    {"webapp: console category=type", MiniEngineDiagnostic::ConsoleType},
    {"webapp: console category=security", MiniEngineDiagnostic::ConsoleSecurity},
    {"webapp: console category=load", MiniEngineDiagnostic::ConsoleLoad},
    {"webapp: console category=other", MiniEngineDiagnostic::ConsoleOther},
    {"webapp: resource category=main failure=network", MiniEngineDiagnostic::ResourceMainNetwork},
    {"webapp: resource category=main failure=http", MiniEngineDiagnostic::ResourceMainHttp},
    {"webapp: resource category=script failure=network", MiniEngineDiagnostic::ResourceScriptNetwork},
    {"webapp: resource category=script failure=http", MiniEngineDiagnostic::ResourceScriptHttp},
    {"webapp: resource category=style failure=network", MiniEngineDiagnostic::ResourceStyleNetwork},
    {"webapp: resource category=style failure=http", MiniEngineDiagnostic::ResourceStyleHttp},
    {"webapp: resource category=fetch failure=network", MiniEngineDiagnostic::ResourceFetchNetwork},
    {"webapp: resource category=fetch failure=http", MiniEngineDiagnostic::ResourceFetchHttp},
    {"webapp: resource category=other failure=network", MiniEngineDiagnostic::ResourceOtherNetwork},
    {"webapp: resource category=other failure=http", MiniEngineDiagnostic::ResourceOtherHttp},
    {"webapp: resource category=image failure=network", MiniEngineDiagnostic::ResourceImageNetwork},
    {"webapp: resource category=image failure=http", MiniEngineDiagnostic::ResourceImageHttp},
    {"webapp: resource category=image failure=subframe", MiniEngineDiagnostic::ResourceImageSubframe},
  };
  for (const auto& entry : allowed) {
    if (std::strcmp(line, entry.text) == 0) {
      TraceMiniEngineDiagnostic(entry.code);
      return;
    }
  }
}
template <typename T>
void Resolve(HMODULE module, const char* name, T& slot, int& missing) {
  slot = reinterpret_cast<T>(::GetProcAddress(module, name));
  if (!slot) {
    ++missing;
    Log::Write(L"engine: export missing", Widen(name));
  }
}

struct ThreadArgs {
  StartParams params;
  decltype(&venetium_w10m_run) run;
};

DWORD WINAPI EngineThread(LPVOID raw) {
  std::unique_ptr<ThreadArgs> args(static_cast<ThreadArgs*>(raw));
  const StartParams& p = args->params;
  venetium_w10m_config config{};
  config.install_dir = p.installDir.c_str();
  config.profile_dir = p.profileDir.c_str();
  config.cache_dir = p.cacheDir.c_str();
  config.temp_dir = p.tempDir.c_str();
  config.width = p.width;
  config.height = p.height;
  config.scale = p.scale;
  config.jit = p.jit ? 1 : 0;
  config.switches = p.switches.c_str();
  config.initial_url = p.initialUrl.c_str();
  Log::Write(L"engine: thread started, entering venetium_w10m_run");
  const int32_t rc = args->run(&config);
  Log::WriteNum(L"engine: venetium_w10m_run returned", rc);
  EngineHost::Get().OnRunReturned(rc);
  return static_cast<DWORD>(rc);
}

}  // namespace

bool EngineHost::Load(winrt::Windows::UI::Core::CoreDispatcher const& dispatcher) {
  if (module_) return true;
  dispatcher_ = dispatcher;
  const ULONGLONG started = ::GetTickCount64();
  module_ = ::LoadPackagedLibrary(L"venetium_engine.dll", 0);
  if (!module_) {
    const DWORD error = ::GetLastError();
    load_error_ = error;
    Log::WriteNum(L"engine: LoadPackagedLibrary(venetium_engine.dll) failed, "
                  L"error",
                  static_cast<long long>(error));
    return false;
  }
  Log::WriteNum(L"engine: venetium_engine.dll loaded in ms",
                static_cast<long long>(::GetTickCount64() - started));
#if defined(AMUGRAM_MINI_EXIT_DIAGNOSTICS) && \
    (defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS))
  if (mini_exit_diagnostics::logFile != INVALID_HANDLE_VALUE) {
    // Validate the diagnostic writer and ARM stack capture on the device once
    // per process, without invoking any termination function.
    static volatile LONG diagnosticProbeWritten = 0;
    if (::InterlockedCompareExchange(&diagnosticProbeWritten, 1, 0) == 0)
      mini_exit_diagnostics::Record('D', 0, 'S');
    const auto result = mini_exit_diagnostics::Install(module_, mini_exit_diagnostics::logFile);
    HMODULE crtModule = result.crtModule;
    char line[80]{};
    const int length = std::snprintf(line, sizeof(line), "iat_install matched=%u patched=%u failed=%u error=%lu\r\n",
                                     result.matched, result.patched, result.failed, result.lastError);
    DWORD written = 0;
    if (length > 0 && static_cast<size_t>(length) < sizeof(line)) {
      WriteFile(mini_exit_diagnostics::logFile, line, static_cast<DWORD>(length), &written, nullptr);
      FlushFileBuffers(mini_exit_diagnostics::logFile);
    }
    // This function is compiled into our native host DLL. Query its image
    // allocation rather than loading or resolving another module.
    MEMORY_BASIC_INFORMATION hostInfo{};
    const auto hostQuery = ::VirtualQuery(
        reinterpret_cast<const void*>(&mini_exit_diagnostics::Install),
        &hostInfo, sizeof(hostInfo));
    const bool hostValid = hostQuery && hostInfo.Type == MEM_IMAGE && hostInfo.AllocationBase;
    const DWORD hostError = hostValid ? ERROR_SUCCESS :
        (hostQuery ? ERROR_INVALID_ADDRESS : ::GetLastError());
    const auto hostResult = hostValid
        ? mini_exit_diagnostics::Install(static_cast<HMODULE>(hostInfo.AllocationBase),
                                         mini_exit_diagnostics::logFile, 3)
        : mini_exit_diagnostics::Result{};
    if (!crtModule) crtModule = hostResult.crtModule;
    char hostLine[128]{};
    const int hostLength = std::snprintf(hostLine, sizeof(hostLine),
        "iat_install module=host_dll matched=%u patched=%u failed=%u error=%lu query_error=%lu\r\n",
        hostResult.matched, hostResult.patched, hostResult.failed, hostResult.lastError, hostError);
    DWORD hostWritten = 0;
    if (hostLength > 0 && static_cast<size_t>(hostLength) < sizeof(hostLine)) {
      WriteFile(mini_exit_diagnostics::logFile, hostLine, static_cast<DWORD>(hostLength), &hostWritten, nullptr);
      FlushFileBuffers(mini_exit_diagnostics::logFile);
    }
    // These application modules have independent import tables. Retain the
    // package references while their imports are redirected.
    static HMODULE applicationModules[2]{};
    const wchar_t* applicationNames[] = {L"Telegram.Td.dll", L"Amugram.dll"};
    const char* applicationLabels[] = {"Telegram.Td", "Amugram"};
    for (unsigned i = 0; i < 2; ++i) {
      if (applicationModules[i]) continue;
      applicationModules[i] = ::LoadPackagedLibrary(applicationNames[i], 0);
      const DWORD loadError = applicationModules[i] ? ERROR_SUCCESS : ::GetLastError();
      const auto applicationResult = applicationModules[i]
          ? mini_exit_diagnostics::Install(applicationModules[i], mini_exit_diagnostics::logFile, i + 4)
          : mini_exit_diagnostics::Result{};
      if (!crtModule) crtModule = applicationResult.crtModule;
      char applicationLine[160]{};
      const int applicationLength = std::snprintf(applicationLine, sizeof(applicationLine),
          "iat_install module=%s matched=%u patched=%u failed=%u error=%lu load_error=%lu\r\n",
          applicationLabels[i], applicationResult.matched, applicationResult.patched,
          applicationResult.failed, applicationResult.lastError, loadError);
      DWORD applicationWritten = 0;
      if (applicationLength > 0 && static_cast<size_t>(applicationLength) < sizeof(applicationLine)) {
        WriteFile(mini_exit_diagnostics::logFile, applicationLine, static_cast<DWORD>(applicationLength),
                  &applicationWritten, nullptr);
        FlushFileBuffers(mini_exit_diagnostics::logFile);
      }
    }
    // ANGLE has its own import table. Keep a reference while its IAT is
    // patched so a later unload/reload cannot silently remove the hooks.
    static HMODULE angleModules[2]{};
    const wchar_t* angleNames[] = {L"libEGL.dll", L"libGLESv2.dll"};
    const char* angleLabels[] = {"libEGL", "libGLESv2"};
    for (unsigned i = 0; i < 2; ++i) {
      if (angleModules[i]) continue;
      angleModules[i] = ::LoadPackagedLibrary(angleNames[i], 0);
      const DWORD loadError = angleModules[i] ? ERROR_SUCCESS : ::GetLastError();
      const auto angleResult = angleModules[i]
          ? mini_exit_diagnostics::Install(angleModules[i], mini_exit_diagnostics::logFile, i + 1)
          : mini_exit_diagnostics::Result{};
      if (!crtModule) crtModule = angleResult.crtModule;
      char angleLine[128]{};
      const int angleLength = std::snprintf(angleLine, sizeof(angleLine),
          "iat_install module=%s matched=%u patched=%u failed=%u error=%lu load_error=%lu\r\n",
          angleLabels[i], angleResult.matched, angleResult.patched, angleResult.failed,
          angleResult.lastError, loadError);
      DWORD angleWritten = 0;
      if (angleLength > 0 && static_cast<size_t>(angleLength) < sizeof(angleLine)) {
        WriteFile(mini_exit_diagnostics::logFile, angleLine, static_cast<DWORD>(angleLength), &angleWritten, nullptr);
        FlushFileBuffers(mini_exit_diagnostics::logFile);
      }
    }
    // Optional diagnostic coverage for the resolved ucrtbase import table.
    // Only the IAT is changed in this process. No executable code is patched.
    static HMODULE diagnosedCrt = nullptr;
    if (crtModule && diagnosedCrt != crtModule) {
      const auto crtResult = mini_exit_diagnostics::Install(
          crtModule, mini_exit_diagnostics::logFile, 6);
      diagnosedCrt = crtModule;
      char crtLine[160]{};
      const int crtLength = std::snprintf(crtLine, sizeof(crtLine),
          "iat_install module=ucrtbase.dll matched=%u patched=%u failed=%u error=%lu\r\n",
          crtResult.matched, crtResult.patched, crtResult.failed, crtResult.lastError);
      DWORD crtWritten = 0;
      if (crtLength > 0 && static_cast<size_t>(crtLength) < sizeof(crtLine)) {
        WriteFile(mini_exit_diagnostics::logFile, crtLine, static_cast<DWORD>(crtLength), &crtWritten, nullptr);
        FlushFileBuffers(mini_exit_diagnostics::logFile);
      }
    } else if (!crtModule) {
      constexpr char noCrt[] = "iat_install module=ucrtbase.dll unavailable=no_resolved_crt_termination_import\r\n";
      DWORD crtWritten = 0;
      WriteFile(mini_exit_diagnostics::logFile, noCrt, sizeof(noCrt) - 1, &crtWritten, nullptr);
      FlushFileBuffers(mini_exit_diagnostics::logFile);
    }
  }
#endif
  int missing = 0;
#define VW_RESOLVE(field) \
  Resolve(module_, "venetium_w10m_" #field, api_.field, missing)
  VW_RESOLVE(set_logger);
  VW_RESOLVE(run);
  VW_RESOLVE(quit);
  VW_RESOLVE(app_state);
  VW_RESOLVE(memory_pressure);
  VW_RESOLVE(memory_status);
  VW_RESOLVE(frame_copy);
  VW_RESOLVE(resize);
  VW_RESOLVE(set_screen);
  VW_RESOLVE(set_dpi);
  VW_RESOLVE(set_scale);
  VW_RESOLVE(set_keyboard_inset);
  VW_RESOLVE(input_touch);
  VW_RESOLVE(input_mouse);
  VW_RESOLVE(input_wheel);
  VW_RESOLVE(input_key);
  VW_RESOLVE(input_text);
  VW_RESOLVE(input_composition);
  VW_RESOLVE(text_input_wanted);
  VW_RESOLVE(text_input_state);
  VW_RESOLVE(tab_create);
  VW_RESOLVE(tab_close);
  VW_RESOLVE(tab_select);
  VW_RESOLVE(tab_navigate);
  VW_RESOLVE(tab_back);
  VW_RESOLVE(tab_forward);
  VW_RESOLVE(tab_reload);
  VW_RESOLVE(tab_stop);
  VW_RESOLVE(back_button);
  VW_RESOLVE(open_url);
  VW_RESOLVE(set_search_url);
  VW_RESOLVE(set_desktop_mode);
  VW_RESOLVE(set_event_sink);
  VW_RESOLVE(launch_app);
  VW_RESOLVE(dialog_reply);
  VW_RESOLVE(permission_reply);
  VW_RESOLVE(file_reply);
  VW_RESOLVE(clipboard_phone_text);
  VW_RESOLVE(media_button);
  VW_RESOLVE(device_access_reply);
  VW_RESOLVE(set_panel);
  VW_RESOLVE(presenting);
  VW_RESOLVE(presented_frames);
#undef VW_RESOLVE
  Resolve(module_, "venetium_w10m_interface", api_.ui_owner, missing);
  if (!api_.run || !api_.frame_copy) {
    load_error_ = ERROR_PROC_NOT_FOUND;
    Log::Write(L"engine: the DLL has no venetium_w10m_run/frame_copy");
    ::FreeLibrary(module_);
    module_ = nullptr;
    return false;
  }
  if (missing) {
    Log::WriteNum(L"engine: exports missing", missing);
  }
  // Register before run() initializes Chromium. Missing exports leave proxy
  // resolution unavailable, which the engine must treat as a closed failure.
  using SetProxyCallback = void (*)(void (*)(int32_t, const char*));
  auto setProxy = reinterpret_cast<SetProxyCallback>(
      ::GetProcAddress(module_, "venetium_w10m_set_system_proxy_callback"));
  auto proxyReply = reinterpret_cast<system_proxy::Reply>(
      ::GetProcAddress(module_, "venetium_w10m_system_proxy_reply"));
  if (setProxy && proxyReply) {
    system_proxy::reply.store(proxyReply);
    setProxy(&EngineHost::OnSystemProxy);
  }
#if defined(_DEBUG) || defined(AMUGRAM_NATIVE_DIAGNOSTICS)
  if (api_.set_logger) api_.set_logger(&OnEngineDiagnostic);
#endif
  // The callback accepts only fixed diagnostic codes. Presentation
  // mode changes in their bounded local trace.
  static const venetium_w10m_events kEvents = {
      &EngineHost::OnTabState,    &EngineHost::OnTabOpened,
      &EngineHost::OnTabClosed,   &EngineHost::OnTabSelected,
      &EngineHost::OnFullscreen,  &EngineHost::OnLaunchUri,
      &EngineHost::OnDownloadDone, &EngineHost::OnDialog,
      &EngineHost::OnPermission,  &EngineHost::OnFileChooser,
      &EngineHost::OnClipboardSet, &EngineHost::OnShellCommand,
      &EngineHost::OnOpenPath,     &EngineHost::OnDownloadStarted,
      &EngineHost::OnPinApp,      &EngineHost::OnDownloadsActive,
      &EngineHost::OnMediaState,  &EngineHost::OnDeviceAccess,
  };
  if (api_.set_event_sink) {
    api_.set_event_sink(&kEvents);
  }
  return true;
}

bool EngineHost::Start(const StartParams& params) {
  if (!module_ || started_) return started_;
  system_proxy::Enable();
  auto* args = new ThreadArgs{params, api_.run};
  // 8 MB reserved, not committed: Chromium's browser UI thread runs deep
  // (layout, V8 in single-process mode), and a phone's default 1 MB is not
  // enough for it.
  HANDLE thread = ::CreateThread(nullptr, 8 * 1024 * 1024, &EngineThread, args,
                                 STACK_SIZE_PARAM_IS_A_RESERVATION, nullptr);
  if (!thread) {
    Log::WriteNum(L"engine: CreateThread failed, error",
                  static_cast<long long>(::GetLastError()));
    delete args;
    system_proxy::Stop();
    return false;
  }
  thread_ = thread;
  started_ = true;
  return true;
}

void EngineHost::Shutdown() {
  system_proxy::Stop();
  events_ = {};
  if (!thread_) return;
  if (api_.quit) api_.quit();
  const DWORD wait = ::WaitForSingleObject(thread_, 5000);
  if (wait != WAIT_OBJECT_0) {
    Log::WriteNum(L"engine: shutdown wait result", wait);
  }
  ::CloseHandle(thread_);
  thread_ = nullptr;
  if (wait == WAIT_OBJECT_0) started_ = false;
}

void EngineHost::OnRunReturned(int32_t code) {
  Post([code]() {
    EngineHost& host = Get();
    system_proxy::Stop();
    host.started_ = false;
    if (host.thread_) {
      ::CloseHandle(host.thread_);
      host.thread_ = nullptr;
    }
    if (host.events_.engineStopped) host.events_.engineStopped(code);
  });
}

void EngineHost::Post(std::function<void()> work) {
  if (!dispatcher_) return;
  dispatcher_.RunAsync(winrt::Windows::UI::Core::CoreDispatcherPriority::Normal,
                       [work = std::move(work)]() { work(); });
}

// --- events from the engine (engine threads) -----------------------------

void EngineHost::OnTabState(int32_t tab, const char* url, const char* title,
                            float progress, int32_t loading, int32_t can_back,
                            int32_t can_forward, int32_t secure) {
  // The Mini App host consumes URL, loading and certificate state only.
  // Chromium also reports title and progress changes while loading resources.
  // Avoid allocating strings and posting redundant work to the XAML dispatcher.
  struct LastState {
    int32_t tab = 0, loading = 0, secure = 0;
    std::string url;
    std::chrono::steady_clock::time_point at{};
  };
  static thread_local LastState last;
  const auto now = std::chrono::steady_clock::now();
  const char* address = url ? url : "";
  if (last.tab == tab && last.loading == loading && last.secure == secure &&
      last.url == address && now - last.at < std::chrono::milliseconds(250))
    return;
  last = {tab, loading, secure, address, now};
  auto& self = Get();
  self.Post([tab, url = Widen(url), title = Widen(title), progress, loading,
             can_back, can_forward, secure]() {
    if (Get().events_.tabState) {
      Get().events_.tabState(tab, url, title, progress, loading != 0,
                             can_back != 0, can_forward != 0, secure != 0);
    }
  });
}

void EngineHost::OnTabOpened(int32_t tab, int32_t opener, int32_t selected) {
  Get().Post([tab, opener, selected]() {
    if (Get().events_.tabOpened) Get().events_.tabOpened(tab, opener, selected != 0);
  });
}

void EngineHost::OnTabClosed(int32_t tab) {
  Get().Post([tab]() {
    if (Get().events_.tabClosed) Get().events_.tabClosed(tab);
  });
}

void EngineHost::OnTabSelected(int32_t tab) {
  Get().Post([tab]() {
    if (Get().events_.tabSelected) Get().events_.tabSelected(tab);
  });
}

void EngineHost::OnFullscreen(int32_t on) {
  Get().Post([on]() {
    if (Get().events_.fullscreen) Get().events_.fullscreen(on != 0);
  });
}

void EngineHost::OnLaunchUri(const char* uri) {
  Get().Post([uri = Widen(uri)]() {
    if (Get().events_.launchUri) Get().events_.launchUri(uri);
  });
}

void EngineHost::OnDownloadDone(const char* path, const char* mime) {
  Get().Post([path = Widen(path), mime = Widen(mime)]() {
    if (Get().events_.downloadDone) Get().events_.downloadDone(path, mime);
  });
}

void EngineHost::OnDialog(int32_t id, int32_t kind, const char* message,
                          const char* default_text) {
  Get().Post([id, kind, message = Widen(message),
              default_text = Widen(default_text)]() {
    if (Get().events_.dialog) {
      Get().events_.dialog(id, kind, message, default_text);
    } else if (Get().api_.dialog_reply) {
      Get().api_.dialog_reply(id, kind == 0 || kind == 3, "");
    }
  });
}

void EngineHost::OnSystemProxy(int32_t id, const char* url) {
  // The engine owns the input buffer only during this callback.
  if (!url || !*url || ::strnlen_s(url, 8193) > 8192) {
    if (auto send = system_proxy::reply.load()) send(id, nullptr);
    return;
  }
  int length = static_cast<int>(::strnlen_s(url, 8193));
  int size = ::MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, url, length, nullptr, 0);
  if (size <= 0) {
    if (auto send = system_proxy::reply.load()) send(id, nullptr);
    return;
  }
  std::wstring copy(static_cast<size_t>(size), L'\0');
  ::MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, url, length, copy.data(), size);
  try { Get().Post([id, copy = std::move(copy)]() { system_proxy::Start(id, copy); }); }
  catch (...) { if (auto send = system_proxy::reply.load()) send(id, nullptr); }
}
void EngineHost::OnPermission(int32_t id, int32_t kind, const char* origin) {
  Get().Post([id, kind, origin = Widen(origin)]() {
    if ((kind == 5 || kind == 6) && Get().events_.permission)
      Get().events_.permission(id, kind, origin);
    else if (Get().api_.permission_reply) Get().api_.permission_reply(id, 0);
  });
}

void EngineHost::OnFileChooser(int32_t id, const char* accept, int32_t multiple,
                               int32_t mode) {
  Get().Post([id, accept = Widen(accept), multiple, mode]() {
    if (Get().events_.fileChooser) {
      Get().events_.fileChooser(id, accept, multiple != 0, mode);
    } else if (Get().api_.file_reply) {
      Get().api_.file_reply(id, "");
    }
  });
}

void EngineHost::OnClipboardSet(const char* text) {
  Get().Post([text = Widen(text)]() {
    if (Get().events_.clipboardSet) Get().events_.clipboardSet(text);
  });
}

void EngineHost::OnShellCommand(int32_t command) {
  Get().Post([command]() {
    if (Get().events_.shellCommand) Get().events_.shellCommand(command);
  });
}

void EngineHost::OnOpenPath(const char* path, int32_t folder) {
  Get().Post([path = Widen(path), folder]() {
    if (Get().events_.openPath) Get().events_.openPath(path, folder);
  });
}

void EngineHost::OnPinApp(const char* app_id, const char* name,
                          const char* icon) {
  Get().Post([id = Widen(app_id), name = Widen(name), icon = Widen(icon)]() {
    if (Get().events_.pinApp) Get().events_.pinApp(id, name, icon);
  });
}

void EngineHost::OnDownloadsActive(int32_t count) {
  Get().Post([count]() {
    if (Get().events_.downloadsActive) Get().events_.downloadsActive(count);
  });
}

void EngineHost::OnMediaState(int32_t state, const char* title,
                              const char* artist, const char* album,
                              const char* artwork, int32_t buttons) {
  Get().Post([state, title = Widen(title), artist = Widen(artist),
              album = Widen(album), artwork = Widen(artwork), buttons]() {
    if (Get().events_.mediaState) {
      Get().events_.mediaState(state, title, artist, album, artwork, buttons);
    }
  });
}

void EngineHost::OnDeviceAccess(int32_t kind) {
  Get().Post([kind]() {
    if (Get().events_.deviceAccess) Get().events_.deviceAccess(kind);
  });
}

void EngineHost::OnDownloadStarted(const char* name) {
  Get().Post([name = Widen(name)]() {
    if (Get().events_.downloadStarted) Get().events_.downloadStarted(name);
  });
}

}  // namespace venetium_w10m::engine
