#pragma once
#include <stdint.h>
extern "C" {
typedef void (*MiniEvent)(void*, const wchar_t*, const wchar_t*, const wchar_t*);
typedef void (*MiniFailure)(void*);
void* MiniCreate(void** root, MiniEvent callback, MiniFailure failure, void* context);
int MiniFailureStage();
long MiniFailureResult();
bool MiniIsMemoryPressureFailure(void*);
void TraceMiniEngineMemory(const char*);
void MiniNavigate(void*, const wchar_t*, const wchar_t*);
void MiniSend(void*, const wchar_t*, const wchar_t*);
void MiniPermissionReply(void*, int32_t, bool);
void MiniClose(void*);
void MiniSetApplicationSuspended(bool suspended);
}
