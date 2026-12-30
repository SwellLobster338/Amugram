# Phase24.22 — default window lookup during startup

Install over .214 without deleting the app or clearing the database.

The .214 device report confirms quick avatars. Its startup trace still records SessionService unread-counter handlers taking 4286 ms and 2681 ms while the main page is being initialized. These handlers use TLViewModelBase.BeginOnUIThread and WindowContext.Default to locate a dispatcher.

WindowContext.Default previously retrieved CoreApplication.MainView.CoreWindow.Dispatcher and each wrapper's Window.Dispatcher on the calling thread. WindowContext already records IsInMainView on the UI thread during construction. Default now selects the main wrapper using that cached managed flag, avoiding window/dispatcher property access from the native update receive path. Dispatching notifications to the UI remains asynchronous. Empty/uninitialized and secondary-window fallback behavior is preserved.

Validation: actual Default method checked with all UI/CoreWindow/Dispatcher getters throwing; 10000 concurrent background lookups; uninitialized/empty/secondary fallback; ARM32 build, package signature, block maps and native-file comparison. Native TDLib, calls, WebRTC, H264 PT104/105 and all other DLL/WinMD files stay identical to .214. Previous avatar/thread fixes remain.

Device checklist:
1. Update over .214 and open Amugram. Measure the empty-screen interval until chats appear.
2. Close and reopen twice without logging out. Check avatars, main list, folders and unread counts, including reading a chat to clear its badge.
3. If the empty screen still lasts 5–6 seconds, send PortStartup.txt before the next launch. The trace measures remaining UI construction and native loading; the device speedup is not yet confirmed.

Stories.ShowOnMainPage continues to affect only the main feed. Saved Messages topics remain removed. No Premium/purchases required.

Backup: _chat_archives/phase24.22-before.zip.
