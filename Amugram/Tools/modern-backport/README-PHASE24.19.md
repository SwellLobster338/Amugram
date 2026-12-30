# Phase24.19 — chat update batching and remaining logo sizes

Update the existing Amugram installation; package identity and publisher are unchanged.

Changes:
- Main-page chat row updates are merged by chat ID and update flags before entering the UI. A burst refreshes each affected visible row once instead of submitting a separate dispatcher operation for every event. Archive-label refreshes are merged too. This follows the approach in current Unigram, adapted to the legacy W10M dispatcher.
- Chat-list ordering now records immutable order values independently of mutable Chat/ChatPosition objects. Rehydrating the same chat or changing a position cannot strand an old entry or duplicate the chat in the canonical index. Logging out clears the index.
- Rows whose position has not changed are not removed/reinserted; last-message changes still refresh their contents.
- Avatar progress updates no longer scan all chats and contacts. Completion updates capture the affected owners before the service removes its mappings, and update their realized cells only. The existing settings avatar is retained.
- ARM managed compilation is optimized while retaining diagnostics and the same Debug deployment dependencies. Native DLL/WinMD files are reused unchanged.
- Native logging defaults to errors (level 1), instead of forcing informational logging (level 3). Explicit higher diagnostic levels remain available. PortStartup logging is retained and gains update/cache/UI counters, connection/load state and processing time every five seconds during its existing 120-second window. At most ten slow subscriber reports are recorded. No message bodies are added to these samples.
- Store/installer icons, all Square44 sizes and wide tile logos now fill their existing canvases, complementing the previously fixed Square71/150/310 sizes. Login continues to use the Telegram logo.

Evidence and limits:
PortStartup (5).txt is a fresh authorization session. Ready occurs at 21:06:56 UTC, Main.loaded at 21:07:00, and the first LoadChats request has not completed when the trace ends at 21:08:06. The log does not establish whether native/network waiting or downstream processing dominates. This build removes measured/code-confirmed unnecessary work and adds counters to distinguish those cases; no claim that all synchronization latency or heating is resolved. The phone still needs to download uncached avatars. Native library cold initialization remains a separate startup cost.

Upstream comparison, inspected 2026-10-11:
- https://github.com/UnigramDev/Unigram/blob/develop/Telegram/Views/MainPage.xaml.cs — batches/coalesces chat cell update flags, refreshing realized cells.
- https://github.com/UnigramDev/Unigram/blob/develop/Telegram/Services/OrderedSourceService.cs — records previous order separately from mutable cached objects.
- https://github.com/UnigramDev/Unigram/blob/develop/Telegram/Services/ChatListService.cs — paging still uses TDLib LoadChats; replacing our calls with the same calls would not itself explain/fix native delays.
- https://github.com/UnigramDev/Unigram/blob/develop/Telegram/Services/ClientService.cs — initializes 20 chats and publishes files through per-file UpdateManager subscriptions. The old ARM32 native wrapper is preserved in this port.

Validation:
ARM32 build and package signature/blockmap checks; mocked actual row-batch/owner-update methods (10000 concurrent events, latest status, invisible rows, reentrant updates, captured owner after cleanup); shared loader and immutable-position regression (mutated/replaced Chat, moves across lists); incoming-row ordering and UI paging; bounded startup logger. No paid features or purchases used in tests.

Device checklist:
1. Install over .210 without deleting the app. Check initial chat rendering, folders and archive. After synchronization finishes, close/reopen twice and compare warm startup and temperature.
2. If it is still slow, send PortStartup.txt from this build. Its new runtime lines distinguish lack of incoming chat data from time spent processing it. Do not clear the account/database before this test.
3. Check installer icon and small/medium/wide tiles. Unpin/repin once if Start keeps the old cached artwork. Confirm avatars load and remain correct when switching folders/returning to the list.
4. Send ordinary text from another account; check last-message text, unread count, typing, ordering, archive and the live tile. Read the chat to clear its preview. Test previews disabled and passcode lock.
5. Check a normal voice/video call and camera toggle. No Premium or gift purchase required.

All previous story-setting behavior and live-tile delivery limitations remain unchanged. Saved Messages topics remain removed. Existing ARM32 WebRTC/call/camera binaries and H264 PT104/105 are preserved.
Backup: _chat_archives/phase24.19-before.zip.
