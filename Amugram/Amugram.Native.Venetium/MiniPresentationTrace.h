#pragma once

// Presentation changes are reported on the UI thread.
void InitializeMiniPresentationTrace();
void TraceMiniPresentation(int mode);

// Engine callbacks may arrive on any thread. Only these fixed codes can be stored.
enum class MiniEngineDiagnostic {
    Proxy0Wasm0, Proxy0Wasm1, Proxy1Wasm0, Proxy1Wasm1,
    FirstPost, ReceiverMissing, InvalidJson, DispatchFailed, DispatchOk, StaleDocument, ConsoleWasm, ConsoleSyntax, ConsoleReference, ConsoleType, ConsoleSecurity, ConsoleLoad, ConsoleOther, ResourceMainNetwork, ResourceMainHttp, ResourceScriptNetwork, ResourceScriptHttp, ResourceStyleNetwork, ResourceStyleHttp, ResourceFetchNetwork, ResourceFetchHttp, ResourceOtherNetwork, ResourceOtherHttp, GamesSdkFailed, InitialRetry, RetryScheduled, RetryCancelled
    , ResourceImageNetwork, ResourceImageHttp, ResourceImageSubframe
};
void TraceMiniEngineDiagnostic(MiniEngineDiagnostic code);
// Fixed primary-frame lifecycle stages; flags contain only validated booleans.
void TraceMiniEngineLifecycle(unsigned stage, unsigned flags);
void TraceMiniPermissionDiagnostic(unsigned category);
void TraceMiniSdkNetError(unsigned error);
// Eight boolean capability flags, encoded as a fixed two-digit hex code.
void TraceMiniEngineSnapshot(unsigned flags);
void TraceMiniScriptDiagnostic(unsigned category, bool sdk);
void TraceMiniConnectionDiagnostic(unsigned category, unsigned relation);
void TraceMiniScriptNetError(int error, unsigned relation);
void TraceMiniRuntimeDiagnostic(unsigned kind, unsigned category);
void TraceMiniDocumentSnapshot(unsigned flags);
void TraceMiniMediaPresence(unsigned flags);
void TraceMiniRetrySkip(unsigned reason);
void TraceMiniScriptReset(unsigned category);
void TraceMiniScriptDetail(unsigned detail);
void TraceMiniSubframeFailure(bool network);
// Fixed stages and origin relation, plus bounded numeric network/HTTP status.
void TraceMiniSubframeDetail(unsigned stage, int net, unsigned http, unsigned origin);
