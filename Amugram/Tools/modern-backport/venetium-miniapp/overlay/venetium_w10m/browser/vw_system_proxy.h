// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).
#ifndef VENETIUM_W10M_BROWSER_VW_SYSTEM_PROXY_H_
#define VENETIUM_W10M_BROWSER_VW_SYSTEM_PROXY_H_
#include <cstdint>
namespace venetium_w10m {
using SystemProxyCallback = void (*)(int32_t id, const char* url);
void SetSystemProxyCallback(SystemProxyCallback callback);
// Browser UI thread only. Empty or malformed PAC results fail closed.
void ReplySystemProxy(int32_t id, const char* pac);
}  // namespace venetium_w10m
#endif