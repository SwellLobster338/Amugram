# Phase24.17 — ordered chat bootstrap and separate Amugram identity

Changes:
- Chats received from unrelated TDLib updates no longer count as proof that the first ordered page was loaded. The first snapshot waits for one shared LoadChats request; later paging uses the actual canonical cache count after successful bootstrap. LoadChats may return fewer chats than requested; requested counts are never treated as actual loaded counts.
- Chat membership without a nonzero position no longer appends rows at the end. Before the initial snapshot, unrelated UI order updates are suppressed; afterwards membership uses the existing sorted loaded-window rules. Chats below the loaded boundary stay out of the visible collection until paging reaches them.
- Hidden archive/folder collections retain update subscriptions but wait for explicit UI loading before requesting their first page. Reconnect only retries lists already requested. The service no longer eagerly primes the archive.
- Logging starts at launch as before. Standard native log tags use their default levels instead of synchronously querying every tag on the UI thread. Saved custom tag levels are still applied. PortStartup now records native stream/tag setup boundaries and each shared chat-page request duration/result.
- Package Identity.Name is SwellLobster338.Amugram, PhoneProductId is 3285f344-8f33-43fa-bd20-3a093548f6d0. Store association identity updated. DisplayName Amugram and publisher SwellLobster338 remain.

Installation: this is a SEPARATE app, explicitly requested by the user. It does not update .202 or migrate its LocalState/account database/proxies/settings. Keep the previous installation; sign in to the new Amugram. Do not uninstall the previous client just to test this package. First synchronization of this new installation must finish before warm-start comparisons.

Evidence: supplied .202 PortStartup (3).txt shows native log setup from 19:57:16.134Z to 19:57:20.567Z on UI thread 4, with UI pulse gaps above five seconds. Root content appears at 19:57:28.017Z. Those markers do not explain all later synchronization delay or establish a physical temperature cause.

Validation: actual service code with mock TDLib verifies a shared initial request, waiting despite unrelated cached rows, immediate initialized cache, independent archive, failure retry and exhaustion; actual UI membership/order methods verify bootstrap gating, sorted membership, zero-position suppression, window boundary and duplicate/removal handling; actual constructor/ready methods verify lazy archive/folder requests and retry after opening. Existing UI threading, translation lifecycle, first frame/layout, startup activation and QR checks retained. ARM32 build and package signature/blockmaps checked. All native DLL/WinMD bytes remain unchanged; working calls, camera fallback, ARM32 WebRTC and H264 PT 104/105 retained.

Device checklist without Premium or purchases:
1. Install alongside the previous app and verify Device Portal package identity contains Amugram.
2. Sign in, wait for first sync, check that the top page appears in sorted order without unrelated rows appended. Scroll several pages, switch folders and open archive.
3. Close/relaunch twice. Record time until list appears and until a recent chat displays messages. Check whether Updating ends and whether idle heating persists.
4. Check existing personal/group chats, translation through ellipsis, and a voice/video call.
5. If still slow, send the new app's PortStartup.txt and PortStartupPrevious.txt. They now contain Chats.load.begin/end timings and logging setup boundaries; collect tdlib_log.txt if Device Portal allows it. Use the new package's LocalState path.

Limits: physical-device launch time, network synchronization, battery drain and heating require retesting. The separate identity creates a fresh database, so its initial sync is not a fair warm-start comparison. No claim of complete performance resolution or modern-client parity. Channel direct-message topic navigation is unchanged by this performance package.

Backup: _chat_archives/phase24.17-before.zip; previous .202 remains separately installed if retained.
