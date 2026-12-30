// Copyright 2026 The Venetium-W10M Authors. GPL-3.0 (see LICENSE).
#ifndef VENETIUM_W10M_COMMON_VW_FATAL_MARKER_H_
#define VENETIUM_W10M_COMMON_VW_FATAL_MARKER_H_

namespace venetium_w10m {
// Open once before Chromium starts. Fatal paths use only the existing handle.
void OpenFatalMarker(const wchar_t* path);
// Wrap an existing CRT handler and forward its original arguments.
void InstallInvalidParameterMarker();
// First event wins. Reasons 1 = PartitionAlloc OOM, 2 = Chromium fatal log, 3 = Blink V8 OOM.
// The record contains numeric reason, basename FNV-1a hash, and source line.
void WriteFatalMarker(unsigned reason, const char* file, unsigned line);
}  // namespace venetium_w10m

#endif