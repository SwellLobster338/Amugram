# Phase24.10d — chat loading on the UI thread (.176)

## Evidence from .175
PortLastUnhandled.txt records RPC_E_WRONG_THREAD (0x8001010E):
ItemsControl.ItemsPanelRoot -> ChatsListView.SetSelectedItems ->
MainPage.SetSelectedItems -> ItemsCollection.LoadMoreItemsCoreAsync.
The exception is recorded through TaskScheduler.UnobservedTaskException.
Authorization/connection updates can invoke this detached async loader on a TDLib
worker. Previously it could read/mutate ObservableCollection and call a XAML
selection delegate on that worker after awaiting the chat-list response.

Both supplied .175 startup traces reach Main.loaded, keep producing UI pulses
and later record App.suspend. The current trace continues after the two unobserved
exceptions at 22:20:06 and 22:20:21 UTC. Therefore the captured threading bug is
real, but these files do not prove it caused the earlier splash termination.
A scan of tdlib_log(2).txt found no FATAL, Check failed, assertion failed,
out-of-memory or SQLITE_CORRUPT markers. Message contents were not printed.

## Change
LoadMoreItemsCoreAsync dispatches the entire serialized operation to the model's
UI dispatcher (or the existing default window dispatcher). This includes Count,
snapshot merging, ObservableCollection notifications, paging state and the
selection delegate, preserving UI context across both mutex and service awaits.
Without a foreground dispatcher it returns an empty result and leaves the initial
snapshot pending. Unexpected detached-load errors now reach StartupDiagnostics.
Existing .175 first-frame startup staging remains in place.

## Validation
Test-ChatListThreading.ps1 compiles the actual loader methods and DisposableMutex
with a queued UI synchronization context and mock TDLib service:
- 20 simultaneous worker calls, delayed service completions, all list mutations
  and selection delegates on UI, serialized service requests, no duplicate chats;
- a failed service request leaves the initial snapshot pending and retry succeeds;
- unexpected selection errors are observed and logged;
- background-only loading does not access UI or mark the snapshot complete.
The test passed. Phone reproduction remains necessary.

## Device checklist (no purchases/Premium)
1. Install .176 over .175 without deleting app data.
2. Fully close and reopen 3–5 times, then repeat after reboot.
3. Scroll the chat list, switch folders and archive, open a private chat.
4. Repeat opening while reconnecting from offline mode.
5. If it fails again, copy PortStartup.txt, PortStartupPrevious.txt, tdlib_log.txt
   and PortLastUnhandled.txt when present immediately after the failure.


ARM Debug build and packaging succeeded. Actual manifest: 26.10.6012.176. All 151 dependency DLL SHA256 hashes match .175, including Telegram.Native.Calls.dll; native calls/WebRTC/H264 binaries were reused. Evidence: _chat_archives/phase24.10d-build.log, phase24.10d-native-check.txt and phase24.10d-all-dll-check.txt.
Package: Amugram/AppPackages/Unigram_26.10.6012.176_Debug_Test/Unigram_26.10.6012.176_arm_Debug.appxbundle
