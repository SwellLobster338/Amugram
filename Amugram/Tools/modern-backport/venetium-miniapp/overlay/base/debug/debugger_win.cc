// Copyright 2010 The Chromium Authors
// Use of this source code is governed by a BSD-style license that can be
// found in the LICENSE file.

#include "base/debug/debugger.h"

#include <windows.h>

#include <stdlib.h>

namespace base {
namespace debug {

bool BeingDebugged() {
  return ::IsDebuggerPresent() != 0;
}

void BreakDebuggerAsyncSafe() {
  if (IsDebugUISuppressed()) {
    // Observe the existing immediate exit when hosted by Venetium.
    const auto engine = ::GetModuleHandleW(L"venetium_engine.dll");
    if (engine) {
      const auto note = reinterpret_cast<void (*)()>(
          ::GetProcAddress(engine, "VenetiumNoteDebuggerExit"));
      if (note) note();
    }
    _exit(1);
  }

  __debugbreak();
}

void VerifyDebugger() {}

}  // namespace debug
}  // namespace base
